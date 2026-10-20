using System.Security.Claims;
using LocDang_DepotManagement.Application.Interfaces;

namespace CleanArchitecture.Web.Services;

public sealed class CurrentUserService(IHttpContextAccessor httpContextAccessor) : ICurrentUserService
{
    private ClaimsPrincipal? User => httpContextAccessor.HttpContext?.User;

    public Guid? UserId
    {
        get
        {
            var value = User?.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? User?.FindFirstValue("sub");

            return Guid.TryParse(value, out var userId) ? userId : null;
        }
    }

    public string? Username =>
        User?.FindFirstValue(ClaimTypes.Name)
        ?? User?.FindFirstValue("preferred_username");

    public string? Role => User?.FindFirstValue(ClaimTypes.Role);
}
