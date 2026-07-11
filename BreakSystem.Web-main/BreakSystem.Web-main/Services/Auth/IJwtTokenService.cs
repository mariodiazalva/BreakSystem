using BreakSystem.Web.Models;
using System.Security.Claims;

namespace BreakSystem.Web.Services.Auth;

public interface IJwtTokenService
{
    bool IsEnabled { get; }

    string CreateToken(Usuario usuario, string roleName);

    ClaimsPrincipal? ValidateToken(string token);
}
