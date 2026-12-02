using FBus.Api.Infrastructure;
using FBus.Api.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;

namespace FBus.Api.Features.Auth.Repositories;

// Email luôn lưu chữ thường (seed + đăng nhập) ⇒ so sánh trực tiếp để dùng được unique index.
public sealed class AuthRepository(AppDbContext db)
{
    private readonly AppDbContext _db = db;

    public async Task<User?> FindByGoogleSubjectOrEmailAsync(
        string googleSubject,
        string normalizedEmail,
        CancellationToken ct = default)
    {
        var user = await _db.Users
            .FirstOrDefaultAsync(u => u.GoogleSubject == googleSubject, ct);

        if (user is not null)
        {
            return user;
        }

        return await _db.Users
            .FirstOrDefaultAsync(u => u.Email == normalizedEmail, ct);
    }

    public Task<User?> FindByEmailAsync(string normalizedEmail, CancellationToken ct = default) =>
        _db.Users.FirstOrDefaultAsync(u => u.Email == normalizedEmail, ct);

    public void AddUser(User user) => _db.Users.Add(user);

    public void Detach(User user) => _db.Entry(user).State = EntityState.Detached;

    public Task<int> SaveChangesAsync(CancellationToken ct = default) => _db.SaveChangesAsync(ct);
}
