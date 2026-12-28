using System.Security.Claims;
using Frpm.Abstractions.Services;

namespace Frpm.Auth;

internal sealed class WebUserIdentity(IHttpContextAccessor httpContextAccessor) : ICurrentUserIdentity
{
    public Task<string?> GetUserIdAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var userId = httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Task.FromResult(string.IsNullOrWhiteSpace(userId) ? null : userId);
    }
}
