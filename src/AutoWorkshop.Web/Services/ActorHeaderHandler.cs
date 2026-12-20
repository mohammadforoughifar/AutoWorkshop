using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;

namespace AutoWorkshop.Web.Services;

/// <summary>
/// نام کاربری و نقش لاگین فعلی را روی درخواست‌های API می‌گذارد. claims درخواست HTTP
/// منبع اول است و AuthenticationState فقط زمانی استفاده می‌شود که در circuit موجود نباشد.
/// </summary>
public class ActorHeaderHandler(AuthenticationStateProvider authState, IHttpContextAccessor httpContextAccessor) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var httpUser = httpContextAccessor.HttpContext?.User;
        var username = httpUser?.FindFirst(ClaimTypes.Name)?.Value ?? httpUser?.Identity?.Name;
        var role = httpUser?.FindFirst(ClaimTypes.Role)?.Value;

        if ((string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(role))
            && httpContextAccessor.HttpContext is null)
        {
            try
            {
                var state = await authState.GetAuthenticationStateAsync();
                if (string.IsNullOrWhiteSpace(username)) username = state.User.FindFirst(ClaimTypes.Name)?.Value;
                if (string.IsNullOrWhiteSpace(role)) role = state.User.FindFirst(ClaimTypes.Role)?.Value;
            }
            catch
            {
                // در برخی circuitهای اولیه provider هنوز مقداردهی نشده است؛ درخواست بدون هدر ادامه می‌یابد.
            }
        }

        if (!string.IsNullOrWhiteSpace(username) && !request.Headers.Contains("X-Acting-User"))
            request.Headers.Add("X-Acting-User", username);
        if (!string.IsNullOrWhiteSpace(role) && !request.Headers.Contains("X-Acting-Role"))
            request.Headers.Add("X-Acting-Role", role);
        return await base.SendAsync(request, cancellationToken);
    }
}
