namespace LocDang_DepotManagement.Application.DTOs.Auth;

public sealed record LoginRequest(string Username, string Password);
public sealed record LoginResponse(string AccessToken, DateTimeOffset ExpiresAtUtc, Guid UserId, string Username, string Role);
