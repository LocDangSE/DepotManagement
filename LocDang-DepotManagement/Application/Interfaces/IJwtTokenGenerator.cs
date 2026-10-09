using CleanArchitecture.Domain.Entities.Users;

namespace LocDang_DepotManagement.Application.Interfaces;

public interface IJwtTokenGenerator
{
    (string Token, DateTimeOffset ExpiresAtUtc) Generate(User user);
}
