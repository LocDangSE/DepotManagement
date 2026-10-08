using CleanArchitecture.Domain.Entities.Users;
using LocDang_DepotManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Infrastructure.Persistence.Repositories;

public sealed class UserRepository(AppDbContext db)
    : Repository<User>(db), IUserRepository
{
    public async Task<User?> GetByUsernameAsync(string username, CancellationToken ct = default) =>
        await Db.Users.AsNoTracking()
            .SingleOrDefaultAsync(user => user.Username == username.Trim(), ct);

    public override async Task<User?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        await Db.Users.AsNoTracking().SingleOrDefaultAsync(user => user.Id == id, ct);

    public async Task<bool> ExistsByUsernameAsync(string username, CancellationToken ct = default) =>
        await Db.Users.AsNoTracking().AnyAsync(user => user.Username == username.Trim(), ct);
}
