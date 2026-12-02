using FBus.Api.Common;
using FBus.Api.Features.Students.Dtos;

namespace FBus.Api.Features.Students;

public sealed class StudentService(StudentRepository repository)
{
    private const int MinSearchLength = 2;
    private const int MaxResults = 20;

    private readonly StudentRepository _repository = repository;

    public Task<IReadOnlyList<StudentSearchItemDto>> SearchAsync(string? search, CancellationToken ct = default)
    {
        var term = search?.Trim();
        if (string.IsNullOrEmpty(term) || term.Length < MinSearchLength)
        {
            throw new AppException(
                ErrorCodes.ValidationError,
                $"Từ khóa tìm kiếm (search) phải có ít nhất {MinSearchLength} ký tự.",
                new { field = "search" });
        }

        return _repository.SearchAsync(term, MaxResults, ct);
    }
}
