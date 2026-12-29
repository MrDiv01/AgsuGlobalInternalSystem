using System.Security.Claims;
using AgsuGlobalInternalSystem.Data;
using AgsuGlobalInternalSystem.Domain;
using AgsuGlobalInternalSystem.Infrastructure;
using AgsuGlobalInternalSystem.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AgsuGlobalInternalSystem.Controllers.Api;

[ApiController]
[Route("api/auth")]
public class AuthController(AppDbContext db, MailService mail, IHostEnvironment env) : ControllerBase
{
    private readonly PasswordHasher<AppUser> _hasher = new();

    public record LoginDto(string Email, string Password);
    public record OtpDto(string Email, string Code);
    public record FactoryDto(int FactoryId);

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginDto dto)
    {
        var email = (dto.Email ?? "").Trim().ToLowerInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email);
        if (user is null || !user.IsActive)
            return BadRequest(new { message = "E-poçt və ya şifrə yanlışdır." });

        var vr = _hasher.VerifyHashedPassword(user, user.PasswordHash, dto.Password ?? "");
        if (vr == PasswordVerificationResult.Failed)
            return BadRequest(new { message = "E-poçt və ya şifrə yanlışdır." });

        var rng = Random.Shared.Next(1000, 10000).ToString();
        db.Otps.Add(new OtpCode
        {
            UserId = user.Id,
            Code = rng,
            ExpiresAt = DateTime.UtcNow.AddMinutes(10)
        });
        await db.SaveChangesAsync();
        await mail.SendAsync(user.Email, "AgsuGlobal OTP", $"<p>Təsdiq kodunuz: <b>{rng}</b></p><p>24 saatlıq sessiya üçün daxil edin.</p>");
        var showOtp = env.IsDevelopment() || !mail.Enabled;
        return Ok(new { needsOtp = true, email = user.Email, devOtp = showOtp ? rng : null });
    }

    [HttpPost("otp")]
    public async Task<IActionResult> Otp(OtpDto dto)
    {
        var email = (dto.Email ?? "").Trim().ToLowerInvariant();
        var user = await db.Users.Include(u => u.Factories).ThenInclude(f => f.Factory)
            .FirstOrDefaultAsync(u => u.Email == email);
        if (user is null) return BadRequest(new { message = "Kod yanlışdır." });

        var otp = await db.Otps
            .Where(o => o.UserId == user.Id && !o.Used && o.ExpiresAt > DateTime.UtcNow)
            .OrderByDescending(o => o.Id)
            .FirstOrDefaultAsync();
        if (otp is null || otp.Code != (dto.Code ?? "").Trim())
            return BadRequest(new { message = "OTP kodu yanlışdır və ya vaxtı bitib." });

        otp.Used = true;
        await db.SaveChangesAsync();

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role.ToString())
        };
        var id = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(id),
            new AuthenticationProperties
            {
                IsPersistent = true,
                ExpiresUtc = DateTimeOffset.UtcNow.AddHours(24)
            });

        var factories = user.Role == UserRole.Admin
            ? await db.Factories.Where(f => f.IsActive).Select(f => new { f.Id, f.Name, f.Code }).ToListAsync()
            : user.Factories.Where(x => x.Factory.IsActive).Select(x => new { x.Factory.Id, x.Factory.Name, x.Factory.Code }).ToList();

        return Ok(new { ok = true, role = user.Role.ToString(), email = user.Email, factories });
    }

    [Authorize]
    [HttpPost("factory")]
    public async Task<IActionResult> SelectFactory(FactoryDto dto)
    {
        var allowed = await AllowedFactoryIds();
        if (!allowed.Contains(dto.FactoryId))
            return BadRequest(new { message = "Bu zavoda giriş icazəniz yoxdur." });

        Response.Cookies.Append("agsu.factory", dto.FactoryId.ToString(), new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            Expires = DateTimeOffset.UtcNow.AddHours(24)
        });
        var f = await db.Factories.FindAsync(dto.FactoryId);
        return Ok(new { ok = true, factory = new { f!.Id, f.Name, f.Code } });
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> Me()
    {
        var id = User.UserId();
        var user = await db.Users.Include(u => u.Factories).ThenInclude(f => f.Factory).FirstOrDefaultAsync(u => u.Id == id);
        if (user is null) return Unauthorized();
        var factories = user.Role == UserRole.Admin
            ? await db.Factories.Where(f => f.IsActive).Select(f => new { f.Id, f.Name, f.Code }).ToListAsync()
            : user.Factories.Where(x => x.Factory.IsActive).Select(x => new { x.Factory.Id, x.Factory.Name, x.Factory.Code }).ToList();
        var fid = HttpContext.FactoryId();
        var current = fid is null ? null : factories.FirstOrDefault(x => x.Id == fid);
        return Ok(new { email = user.Email, role = user.Role.ToString(), factories, factory = current });
    }

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync();
        Response.Cookies.Delete("agsu.factory");
        return Ok(new { ok = true });
    }

    private async Task<HashSet<int>> AllowedFactoryIds()
    {
        if (User.IsAdmin())
            return await db.Factories.Where(f => f.IsActive).Select(f => f.Id).ToHashSetAsync();
        var uid = User.UserId();
        return await db.UserFactories.Where(x => x.UserId == uid).Select(x => x.FactoryId).ToHashSetAsync();
    }
}
