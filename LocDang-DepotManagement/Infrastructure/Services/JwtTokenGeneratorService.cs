using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using CleanArchitecture.Domain.Entities.Users;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using LocDang_DepotManagement.Application.Interfaces;

namespace CleanArchitecture.Infrastructure.Services;

public sealed class JwtTokenGeneratorService(IOptions<JwtOptions> options) : IJwtTokenGenerator
{
    public (string Token, DateTimeOffset ExpiresAtUtc) Generate(User user)
    {
        var jwt = options.Value;
        var expires = DateTimeOffset.UtcNow.AddMinutes(jwt.ExpiryMinutes);
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim("username", user.Username),
            new Claim(ClaimTypes.Role, user.Role.ToString())
        };

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key));
        var token = new JwtSecurityToken(
            issuer: jwt.Issuer,
            audience: jwt.Audience,
            claims: claims,
            expires: expires.UtcDateTime,
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        return (new JwtSecurityTokenHandler().WriteToken(token), expires);
    }
}
