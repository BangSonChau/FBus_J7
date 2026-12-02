using FBus.Api.Features.Coordinator.Dtos;
using FBus.Api.Infrastructure;
using FBus.Api.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;

namespace FBus.Api.Features.Coordinator.Repositories;

public sealed class CoordinatorRepository(AppDbContext db)
{
    private readonly AppDbContext _db = db;

    public async Task<RosterResponse?> GetRosterAsync(Guid tripId, CancellationToken ct = default)
    {
        var trip = await _db.Trips.AsNoTracking().FirstOrDefaultAsync(t => t.Id == tripId, ct);
        if (trip is null)
        {
            return null;
        }

        var rows = await _db.Bookings
            .AsNoTracking()
            .Where(b => b.TripId == tripId
                        && (b.Status == BookingStatus.CONFIRMED || b.Status == BookingStatus.BOARDED
                            || b.Status == BookingStatus.NO_SHOW || b.Status == BookingStatus.WAITLISTED))
            .Select(b => new
            {
                b.Id,
                b.StudentId,
                b.Student.StudentCode,
                b.Student.FullName,
                b.Status,
                b.BoardedAt,
                b.QueueSeq,
                b.CreatedAt,
            })
            .ToListAsync(ct);

        var confirmedList = rows
            .Where(r => r.Status != BookingStatus.WAITLISTED)
            .OrderBy(r => r.FullName).ThenBy(r => r.CreatedAt).ThenBy(r => r.Id)
            .Select(r => new RosterTicketDto(r.Id, r.StudentId, r.StudentCode, r.FullName, r.Status, r.BoardedAt))
            .ToList();

        var waitlist = rows
            .Where(r => r.Status == BookingStatus.WAITLISTED)
            .OrderBy(r => r.QueueSeq).ThenBy(r => r.CreatedAt)
            .Select((r, i) => new RosterWaitlistDto(
                r.Id, r.StudentId, r.StudentCode, r.FullName, r.QueueSeq ?? 0, i + 1, r.Status))
            .ToList();

        var counts = CountsOf(rows.Select(r => r.Status));
        return new RosterResponse(ToRosterTrip(trip, counts), confirmedList, waitlist);
    }

    /// <summary>LOCKED → BOARDING (UC-04). Khóa dòng trip để tuần tự hóa với điểm danh.</summary>
    public async Task<StartBoardingAttempt> TryStartBoardingAsync(Guid tripId, DateTimeOffset now, CancellationToken ct = default)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        var trip = await LockTripAsync(tripId, ct);
        if (trip is null)
        {
            return new StartBoardingAttempt(CoordinatorOutcome.NotFound);
        }

        if (trip.Status != TripStatus.LOCKED)
        {
            return new StartBoardingAttempt(CoordinatorOutcome.InvalidState);
        }

        trip.Status = TripStatus.BOARDING;
        trip.UpdatedAt = now;
        await _db.SaveChangesAsync(ct);

        var counts = await GetCountsAsync(tripId, ct);
        await tx.CommitAsync(ct);
        return new StartBoardingAttempt(CoordinatorOutcome.Ok, ToRosterTrip(trip, counts));
    }

    public async Task<AttendanceAttempt> TrySetAttendanceAsync(
        Guid tripId,
        Guid bookingId,
        BookingStatus target,
        Guid coordinatorId,
        DateTimeOffset now,
        CancellationToken ct = default)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        var trip = await LockTripAsync(tripId, ct);
        if (trip is null)
        {
            return new AttendanceAttempt(CoordinatorOutcome.NotFound);
        }

        var booking = await _db.Bookings.FirstOrDefaultAsync(b => b.Id == bookingId && b.TripId == tripId, ct);
        if (booking is null)
        {
            return new AttendanceAttempt(CoordinatorOutcome.NotFound);
        }

        if (trip.Status != TripStatus.BOARDING
            || booking.Status is not (BookingStatus.CONFIRMED or BookingStatus.BOARDED or BookingStatus.NO_SHOW))
        {
            return new AttendanceAttempt(CoordinatorOutcome.InvalidState);
        }

        if (booking.Status != target)
        {
            booking.Status = target;
            booking.BoardedAt = target == BookingStatus.BOARDED ? now : null;
            booking.CheckedBy = target == BookingStatus.CONFIRMED ? null : coordinatorId;
            booking.UpdatedAt = now;
            await _db.SaveChangesAsync(ct);
        }

        var counts = await GetCountsAsync(tripId, ct);
        await tx.CommitAsync(ct);

        return new AttendanceAttempt(
            CoordinatorOutcome.Ok,
            new AttendanceResponse(
                booking.Id, booking.Status, booking.BoardedAt, booking.CheckedBy,
                counts.BoardedCount, counts.ConfirmedCount, counts.NoShowCount, trip.Capacity));
    }

    private Task<Trip?> LockTripAsync(Guid tripId, CancellationToken ct) =>
        _db.Trips
            .FromSqlInterpolated($"SELECT * FROM trips WHERE id = {tripId} FOR UPDATE")
            .FirstOrDefaultAsync(ct);

    private async Task<TripCountsDto> GetCountsAsync(Guid tripId, CancellationToken ct) =>
        CountsOf(await _db.Bookings.Where(b => b.TripId == tripId).Select(b => b.Status).ToListAsync(ct));

    private static TripCountsDto CountsOf(IEnumerable<BookingStatus> statuses)
    {
        int confirmed = 0, boarded = 0, noShow = 0, waitlist = 0;
        foreach (var status in statuses)
        {
            switch (status)
            {
                case BookingStatus.CONFIRMED: confirmed++; break;
                case BookingStatus.BOARDED: confirmed++; boarded++; break;
                case BookingStatus.NO_SHOW: confirmed++; noShow++; break;
                case BookingStatus.WAITLISTED: waitlist++; break;
            }
        }

        return new TripCountsDto(confirmed, boarded, noShow, waitlist);
    }

    private static RosterTripDto ToRosterTrip(Trip trip, TripCountsDto c) => new(
        trip.Id, trip.TripCode, trip.Status, trip.Capacity, c.ConfirmedCount, c.BoardedCount, c.NoShowCount, c.WaitlistCount);
}

public enum CoordinatorOutcome
{
    Ok,
    NotFound,
    InvalidState,
}

public sealed record StartBoardingAttempt(CoordinatorOutcome Outcome, RosterTripDto? Trip = null);

public sealed record AttendanceAttempt(CoordinatorOutcome Outcome, AttendanceResponse? Response = null);
