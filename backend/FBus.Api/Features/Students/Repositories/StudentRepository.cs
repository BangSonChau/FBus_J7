using FBus.Api.Features.Students.Dtos;
using FBus.Api.Infrastructure;
using FBus.Api.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;

namespace FBus.Api.Features.Students;

public sealed class StudentRepository(AppDbContext db)
{
    private readonly AppDbContext _db = db;

    /// <summary>Tìm sinh viên (chứa chuỗi, không phân biệt hoa/thường) theo email, họ tên hoặc mã sinh viên.</summary>
    public async Task<IReadOnlyList<StudentSearchItemDto>> SearchAsync(string search, int limit, CancellationToken ct = default)
    {
        // Escape ký tự đại diện của LIKE để "50%" hay "a_b" được hiểu theo nghĩa đen.
        var pattern = "%" + search.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";

        return await _db.Users
            .AsNoTracking()
            .Where(u => u.Role == UserRole.STUDENT
                        && (EF.Functions.ILike(u.Email, pattern, "\\")
                            || EF.Functions.ILike(u.FullName, pattern, "\\")
                            || (u.StudentCode != null && EF.Functions.ILike(u.StudentCode, pattern, "\\"))))
            .OrderBy(u => u.FullName)
            .ThenBy(u => u.Id)
            .Take(limit)
            .Select(u => new StudentSearchItemDto(u.Id, u.FullName, u.Email, u.StudentCode, u.BookingBannedUntil))
            .ToListAsync(ct);
    }
}
