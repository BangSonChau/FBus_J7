using FBus.Api.Common;
using FBus.Api.Features.Violations.Dtos;
using FBus.Api.Features.Violations.Repositories;

namespace FBus.Api.Features.Violations.Services;

public sealed class ViolationService(ViolationRepository repository, ILogger<ViolationService> logger)
{
    private const int MaxReasonLength = 500;

    private readonly ViolationRepository _repository = repository;
    private readonly ILogger<ViolationService> _logger = logger;

    public async Task<StudentViolationsResponse> GetStudentViolationsAsync(
        Guid studentId,
        CancellationToken ct = default)
    {
        var student = await _repository.FindStudentByIdAsync(studentId, ct)
            ?? throw new AppException(ErrorCodes.ResourceNotFound, "Không tìm thấy sinh viên.");

        var violations = await _repository.ListByStudentIdAsync(studentId, ct);

        return new StudentViolationsResponse(
            student.Id,
            student.FullName,
            student.StudentCode,
            student.BookingBannedUntil,
            violations);
    }

    public async Task<UnbanStudentResponse> UnbanStudentAsync(
        Guid studentId,
        Guid adminUserId,
        UnbanStudentRequest request,
        CancellationToken ct = default)
    {
        var reason = request.Reason?.Trim();
        if (string.IsNullOrEmpty(reason) || reason.Length > MaxReasonLength)
        {
            throw new AppException(
                ErrorCodes.ValidationError,
                $"Lý do gỡ khóa bắt buộc và tối đa {MaxReasonLength} ký tự.",
                new { field = "reason" });
        }

        var student = await _repository.FindStudentForUpdateAsync(studentId, ct)
            ?? throw new AppException(ErrorCodes.ResourceNotFound, "Không tìm thấy sinh viên.");

        if (student.BookingBannedUntil.HasValue)
        {
            student.BookingBannedUntil = null;
            await _repository.SaveChangesAsync(ct);
        }

        // BR-22: chưa có cột DB cho lý do gỡ khóa — ghi log kiểm toán kèm adminId và studentId.
        _logger.LogInformation(
            "Admin {AdminId} unbanned student {StudentId}. Reason: {Reason}",
            adminUserId,
            studentId,
            reason);

        return new UnbanStudentResponse(student.Id, student.BookingBannedUntil);
    }
}
