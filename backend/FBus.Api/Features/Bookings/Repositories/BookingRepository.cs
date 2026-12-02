using FBus.Api.Features.Bookings.Dtos;
using FBus.Api.Infrastructure;
using FBus.Api.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;

namespace FBus.Api.Features.Bookings.Repositories;

public sealed class BookingRepository(AppDbContext db)
{
    private readonly AppDbContext _db = db;

    public Task<User?> FindUserByIdAsync(Guid userId, CancellationToken ct = default) =>
        _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);

    public Task<Trip?> FindTripByIdAsync(Guid tripId, CancellationToken ct = default) =>
        _db.Trips.AsNoTracking().FirstOrDefaultAsync(t => t.Id == tripId, ct);

    public async Task<CreateBookingAttemptResult> TryCreateBookingAsync(
        Trip trip,
        Guid studentId,
        bool joinWaitlistIfFull,
        DateTimeOffset now,
        CancellationToken ct = default)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        var updatedRows = await _db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE trips
            SET available_seats = available_seats - 1, updated_at = {now}
            WHERE id = {trip.Id}
              AND status = 'OPEN'
              AND available_seats > 0
              AND NOT EXISTS (
                  SELECT 1 FROM bookings
                  WHERE trip_id = {trip.Id} AND status = 'WAITLISTED'
              )
            """, ct);

        if (updatedRows == 1)
        {
            var confirmedBooking = new Booking
            {
                Id = Guid.NewGuid(),
                TripId = trip.Id,
                StudentId = studentId,
                ServiceDate = trip.ServiceDate,
                SlotKey = trip.SlotKey,
                Direction = trip.Direction,
                Status = BookingStatus.CONFIRMED,
                QueueSeq = null,
                CreatedAt = now,
                UpdatedAt = now,
            };

            _db.Bookings.Add(confirmedBooking);
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            return CreateBookingAttemptResult.Succeeded(
                new CreateBookingResponse(
                    confirmedBooking.Id,
                    confirmedBooking.TripId,
                    confirmedBooking.Status,
                    null,
                    confirmedBooking.CreatedAt));
        }

        if (!joinWaitlistIfFull)
        {
            var isOpen = await _db.Trips
                .AsNoTracking()
                .Where(t => t.Id == trip.Id)
                .Select(t => t.Status == TripStatus.OPEN)
                .FirstOrDefaultAsync(ct);

            return isOpen
                ? CreateBookingAttemptResult.TripFull()
                : CreateBookingAttemptResult.WindowClosed();
        }

        var allocatedSeq = await _db.Database
            .SqlQuery<int>($"""
                UPDATE trips
                SET next_queue_seq = next_queue_seq + 1, updated_at = {now}
                WHERE id = {trip.Id} AND status = 'OPEN'
                RETURNING next_queue_seq - 1 AS "Value"
                """)
            .ToListAsync(ct);

        if (allocatedSeq.Count == 0)
        {
            return CreateBookingAttemptResult.WindowClosed();
        }

        var queueSeq = allocatedSeq[0];
        var waitlistedBooking = new Booking
        {
            Id = Guid.NewGuid(),
            TripId = trip.Id,
            StudentId = studentId,
            ServiceDate = trip.ServiceDate,
            SlotKey = trip.SlotKey,
            Direction = trip.Direction,
            Status = BookingStatus.WAITLISTED,
            QueueSeq = queueSeq,
            CreatedAt = now,
            UpdatedAt = now,
        };

        _db.Bookings.Add(waitlistedBooking);
        await _db.SaveChangesAsync(ct);

        var waitlistPosition = await _db.Bookings
            .CountAsync(
                b => b.TripId == trip.Id
                     && b.Status == BookingStatus.WAITLISTED
                     && b.QueueSeq <= queueSeq,
                ct);

        await tx.CommitAsync(ct);

        return CreateBookingAttemptResult.Succeeded(
            new CreateBookingResponse(
                waitlistedBooking.Id,
                waitlistedBooking.TripId,
                waitlistedBooking.Status,
                waitlistPosition,
                waitlistedBooking.CreatedAt));
    }
}

public sealed record CreateBookingAttemptResult(
    CreateBookingOutcome Outcome,
    CreateBookingResponse? Response = null)
{
    public static CreateBookingAttemptResult Succeeded(CreateBookingResponse response) =>
        new(CreateBookingOutcome.Created, response);

    public static CreateBookingAttemptResult TripFull() =>
        new(CreateBookingOutcome.TripFull);

    public static CreateBookingAttemptResult WindowClosed() =>
        new(CreateBookingOutcome.WindowClosed);
}

public enum CreateBookingOutcome
{
    Created,
    TripFull,
    WindowClosed,
}
