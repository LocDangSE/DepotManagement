using CleanArchitecture.Domain.Authorization;
using CleanArchitecture.Domain;
using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Users;
using CleanArchitecture.Domain.Entities.Audits;
using LocDang_DepotManagement.Application.DTOs.Auth;
using LocDang_DepotManagement.Application.Interfaces;

namespace LocDang_DepotManagement.Application.Services;

public sealed class AuthService(
    IUserRepository users,
    IAuditLogRepository auditLogs,
    IPasswordHasher passwordHasher,
    IJwtTokenGenerator tokenGenerator,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : IAuthService
{
    public async Task<LoginResponse> LoginAsync(LoginRequest request, string? ipAddress, CancellationToken ct = default)
    {
        var username = request.Username?.Trim() ?? string.Empty;
        var user = await users.GetByUsernameAsync(username, ct);
        var now = clock.UtcNow;

        if (user is null || !user.IsActive || !passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            await auditLogs.AddAsync(AuditLog.Create(null, string.IsNullOrWhiteSpace(username) ? "[unknown]" : username, AuditAction.LoginFailed, nameof(User), null, "Login failed", null, null, ipAddress, now), ct);
            await unitOfWork.SaveChangesAsync(ct);
            throw new DomainException(ErrorCodes.AuthenticationFailed, "Invalid username or password.");
        }

        user.RecordLogin(now);
        users.Update(user);
        var token = tokenGenerator.Generate(user);
        await auditLogs.AddAsync(AuditLog.Create(user.Id, user.Username, AuditAction.Login, nameof(User), user.Id.ToString(), "Login succeeded", null, null, ipAddress, now), ct);
        await unitOfWork.SaveChangesAsync(ct);
        return new LoginResponse(token.Token, token.ExpiresAtUtc, user.Id, user.Username, user.Role.ToString());
    }

    public async Task<RegisterResponse> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        var username = request.Username?.Trim() ?? string.Empty;
        var fullName = request.FullName?.Trim() ?? string.Empty;
        var email = request.Email?.Trim() ?? string.Empty;
        var password = request.Password ?? string.Empty;

        if (username.Length is < 3 or > 100)
            throw new DomainException(ErrorCodes.InvalidValue, "Username must be between 3 and 100 characters.");
        if (password.Length is < 8 or > 128)
            throw new DomainException(ErrorCodes.InvalidValue, "Password must be between 8 and 128 characters.");
        if (fullName.Length is 0 or > 200)
            throw new DomainException(ErrorCodes.InvalidValue, "Full name is required (max 200 characters).");
        if (email.Length > 200 || !System.Net.Mail.MailAddress.TryCreate(email, out var parsed) || parsed.Address != email)
            throw new DomainException(ErrorCodes.InvalidValue, "A valid email is required (max 200 characters).");

        if (await users.ExistsByUsernameAsync(username, ct))
            throw new DomainException(ErrorCodes.UsernameAlreadyExists, "Username is already taken.");

        // Public registration never grants elevated roles.
        var user = User.Create(username, passwordHasher.Hash(password), fullName, email, UserRole.Viewer);
        await users.AddAsync(user, ct);
        await unitOfWork.SaveChangesAsync(ct);
        return new RegisterResponse(user.Id, user.Username, user.FullName, user.Email, user.Role.ToString());
    }
}
