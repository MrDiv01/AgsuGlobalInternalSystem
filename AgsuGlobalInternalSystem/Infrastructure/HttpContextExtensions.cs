using System.Security.Claims;

namespace AgsuGlobalInternalSystem.Infrastructure;

public static class HttpContextExtensions
{
    public static int UserId(this ClaimsPrincipal user)
        => int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");

    public static string RoleName(this ClaimsPrincipal user)
        => user.FindFirstValue(ClaimTypes.Role) ?? "";

    public static bool IsAdmin(this ClaimsPrincipal user)
        => user.RoleName() == "Admin";

    public static int? FactoryId(this HttpContext http)
    {
        if (http.Request.Cookies.TryGetValue("agsu.factory", out var v) && int.TryParse(v, out var id))
            return id;
        return null;
    }
}
