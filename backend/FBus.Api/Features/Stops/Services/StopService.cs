using FBus.Api.Common;
using FBus.Api.Features.Stops.Dtos;
using FBus.Api.Features.Stops.Repositories;
using FBus.Api.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FBus.Api.Features.Stops.Services;

public sealed class StopService(StopRepository repository)
{
    private const int MaxCodeLength = 30;
    private const int MaxNameLength = 150;
    private const int MaxAddressLength = 255;

    private readonly StopRepository _repository = repository;

    public async Task<IReadOnlyList<StopResponse>> GetStopsAsync(
        bool includeInactive,
        UserRole callerRole,
        CancellationToken ct = default)
    {
        var effectiveIncludeInactive = includeInactive && callerRole == UserRole.ADMIN;
        var stops = await _repository.GetStopsAsync(effectiveIncludeInactive, ct);
        return stops.Select(ToResponse).ToList();
    }

    public async Task<StopResponse> CreateStopAsync(CreateStopRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Code) || string.IsNullOrWhiteSpace(request.Name))
        {
            throw new AppException(ErrorCodes.ValidationError);
        }

        var normalizedCode = request.Code.Trim().ToUpperInvariant();
        var trimmedName = request.Name.Trim();
        var normalizedAddress = NormalizeAddress(request.Address);

        if (normalizedCode.Length > MaxCodeLength
            || trimmedName.Length > MaxNameLength
            || (normalizedAddress is not null && normalizedAddress.Length > MaxAddressLength))
        {
            throw new AppException(ErrorCodes.ValidationError);
        }

        if (await _repository.ExistsByCodeAsync(normalizedCode, ct))
        {
            throw new AppException(ErrorCodes.ValidationError, "Mã trạm đã tồn tại.");
        }

        var stop = new Stop
        {
            Id = Guid.NewGuid(),
            Code = normalizedCode,
            Name = trimmedName,
            Address = normalizedAddress,
            IsCampus = request.IsCampus,
            IsActive = true,
        };

        _repository.Add(stop);
        try
        {
            await _repository.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new AppException(ErrorCodes.ValidationError, "Mã trạm đã tồn tại.");
        }

        return ToResponse(stop);
    }

    public async Task<StopResponse> UpdateStopAsync(
        Guid stopId,
        UpdateStopRequest request,
        CancellationToken ct = default)
    {
        var stop = await _repository.FindByIdAsync(stopId, ct)
            ?? throw new AppException(ErrorCodes.ResourceNotFound);

        if (request.Name is not null)
        {
            var trimmedName = request.Name.Trim();
            if (trimmedName.Length == 0 || trimmedName.Length > MaxNameLength)
            {
                throw new AppException(ErrorCodes.ValidationError);
            }

            stop.Name = trimmedName;
        }

        if (request.Address is not null)
        {
            var trimmedAddress = request.Address.Trim();
            if (trimmedAddress.Length > MaxAddressLength)
            {
                throw new AppException(ErrorCodes.ValidationError);
            }

            stop.Address = trimmedAddress.Length == 0 ? null : trimmedAddress;
        }

        if (request.IsActive.HasValue)
        {
            stop.IsActive = request.IsActive.Value;
        }

        await _repository.SaveChangesAsync(ct);
        return ToResponse(stop);
    }

    private static string? NormalizeAddress(string? rawAddress)
    {
        if (string.IsNullOrWhiteSpace(rawAddress))
        {
            return null;
        }

        return rawAddress.Trim();
    }

    private static StopResponse ToResponse(Stop stop) =>
        new(stop.Id, stop.Code, stop.Name, stop.Address, stop.IsCampus, stop.IsActive);
}
