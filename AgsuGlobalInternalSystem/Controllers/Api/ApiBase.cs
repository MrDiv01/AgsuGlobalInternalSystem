using AgsuGlobalInternalSystem.Data;
using AgsuGlobalInternalSystem.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AgsuGlobalInternalSystem.Controllers.Api;

[Authorize]
[ApiController]
public abstract class FactoryApiController(AppDbContext db) : ControllerBase
{
    protected AppDbContext Db => db;

    protected async Task<IActionResult> RequireFactory(Func<int, Task<IActionResult>> next)
    {
        var fid = HttpContext.FactoryId();
        if (fid is null) return Conflict(new { message = "Zavod seçilməyib.", code = "FACTORY_REQUIRED" });

        if (!User.IsAdmin())
        {
            var ok = await db.UserFactories.AnyAsync(x => x.UserId == User.UserId() && x.FactoryId == fid);
            if (!ok) return Forbid();
        }
        return await next(fid.Value);
    }
}
