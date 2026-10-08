using System.Security.Claims;
using LocDang_DepotManagement.Application.Interfaces;
using Microsoft.AspNetCore.Http;

namespace CleanArchitecture.Infrastructure.Services;

public sealed class CurrentUserService(IHttpContextAccessor accessor) : ICurrentUserService
{
    public Guid? UserId
    {
        get
        {
            var value = accessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? accessor.HttpContext?.User.FindFirstValue("sub");
            return Guid.TryParse(value, out var id) ? id : null;
        }
    }

    public string? Username => accessor.HttpContext?.User.FindFirstValue("username");
    public string? Role => accessor.HttpContext?.User.FindFirstValue(ClaimTypes.Role);
}
