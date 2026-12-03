using FBus.Api.Common;

namespace FBus.Tests.Common;

public class ErrorCodesTests
{
    // Bảng docs/05-API-SPEC.md §1.2
    [Theory]
    [InlineData(ErrorCodes.ValidationError, 400)]
    [InlineData(ErrorCodes.Unauthorized, 401)]
    [InlineData(ErrorCodes.ForbiddenRole, 403)]
    [InlineData(ErrorCodes.BookingBanned, 403)]
    [InlineData(ErrorCodes.ResourceNotFound, 404)]
    [InlineData(ErrorCodes.TripFull, 409)]
    [InlineData(ErrorCodes.TargetTripFull, 409)]
    [InlineData(ErrorCodes.SlotConflict, 409)]
    [InlineData(ErrorCodes.VehicleConflict, 409)]
    [InlineData(ErrorCodes.InvalidStateTransition, 409)]
    [InlineData(ErrorCodes.BookingWindowClosed, 422)]
    [InlineData(ErrorCodes.CancellationWindowClosed, 422)]
    [InlineData(ErrorCodes.ServiceUnavailable, 503)]
    [InlineData(ErrorCodes.InternalError, 500)]
    public void StatusFor_SpecCode_ReturnsSpecStatus(string code, int expected) =>
        Assert.Equal(expected, ErrorCodes.StatusFor(code));
}
