namespace LocDang_DepotManagement.Application.DTOs.Auth;

public sealed record RegisterRequest(string Username, string Password, string FullName, string Email);
public sealed record RegisterResponse(Guid UserId, string Username, string FullName, string Email, string Role);
