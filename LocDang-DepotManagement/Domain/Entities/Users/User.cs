using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Authorization;

namespace CleanArchitecture.Domain.Entities.Users;

public sealed class User
{
    private User(Guid id, string username, string passwordHash, string fullName, string email, bool isActive, UserRole role, DateTimeOffset? lastLoginAt)
    {
        Id = id;
        Username = username;
        PasswordHash = passwordHash;
        FullName = fullName;
        Email = email;
        IsActive = isActive;
        Role = role;
        LastLoginAt = lastLoginAt;
    }

    private User() { Username = null!; PasswordHash = null!; FullName = null!; Email = null!; }

    public Guid Id { get; private set; }
    public string Username { get; private set; }
    public string PasswordHash { get; private set; }
    public string FullName { get; private set; }
    public string Email { get; private set; }
    public bool IsActive { get; private set; }
    public UserRole Role { get; private set; }
    public DateTimeOffset? LastLoginAt { get; private set; }

    public static User Create(string username, string passwordHash, string fullName, string email, UserRole role = UserRole.Viewer)
    {
        username = Normalize(username);
        passwordHash = Normalize(passwordHash);
        fullName = Normalize(fullName);
        email = Normalize(email);

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(passwordHash) ||
            string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(email))
        {
            throw new DomainException(ErrorCodes.InvalidValue, "Các trường hồ sơ người dùng là bắt buộc.");
        }

        return new User(Guid.NewGuid(), username, passwordHash, fullName, email, true, role, null);
    }

    public void ChangePassword(string passwordHash)
    {
        passwordHash = Normalize(passwordHash);
        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new DomainException(ErrorCodes.InvalidValue, "Chuỗi băm mật khẩu là bắt buộc.");

        PasswordHash = passwordHash;
    }

    public void Activate() => IsActive = true;
    public void Deactivate() => IsActive = false;
    public void AssignRole(UserRole role) => Role = role;
    public void RecordLogin(DateTimeOffset utcNow) => LastLoginAt = utcNow;

    private static string Normalize(string? value) => value?.Trim() ?? string.Empty;
}
