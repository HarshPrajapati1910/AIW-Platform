using System.Security.Claims;
using AIW.Application.Interfaces;

namespace AIW.Api.Services;

public sealed class HttpCurrentUserContext(IHttpContextAccessor httpContextAccessor) : ICurrentUserContext
{
    private ClaimsPrincipal? User => httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated => User?.Identity?.IsAuthenticated ?? false;

    public Guid UserId
    {
        get
        {
            var idClaim = User?.FindFirstValue(ClaimTypes.NameIdentifier)
                          ?? User?.FindFirstValue("sub");

            return Guid.TryParse(idClaim, out var userId)
                ? userId
                : throw new UnauthorizedAccessException("Authenticated user identifier claim is missing or invalid.");
        }
    }

    public Guid? ActiveWorkspaceId
    {
        get
        {
            var header = httpContextAccessor.HttpContext?.Request.Headers["X-Workspace-Id"].FirstOrDefault();
            return Guid.TryParse(header, out var workspaceId) ? workspaceId : null;
        }
    }

    public string Role => User?.FindFirstValue(ClaimTypes.Role) ?? "Member";
}