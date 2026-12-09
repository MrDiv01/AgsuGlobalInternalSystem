using AgsuGlobalInternalSystem.Data;
using AgsuGlobalInternalSystem.Domain;
using AgsuGlobalInternalSystem.Finance;
using AgsuGlobalInternalSystem.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AgsuGlobalInternalSystem.Controllers.Api;

[Authorize]
[ApiController]
[Route("api")]
public class AdminController(AppDbContext db) : ControllerBase
{
    private readonly PasswordHasher<AppUser> _hasher = new();

    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard()
    {
        var fid = HttpContext.FactoryId();
        if (fid is null) return Conflict(new { message = "Zavod seçilməyib.", code = "FACTORY_REQUIRED" });

        var empCount = await db.Employees.CountAsync(e => e.FactoryId == fid);
        var exp = await db.Expenses.Where(e => e.FactoryId == fid).SumAsync(e => (long?)e.TotalQepik) ?? 0;
        var debt = await db.CustomerDeals.Where(e => e.FactoryId == fid).SumAsync(e => (long?)e.RemainingQepik) ?? 0;
        var adv = await db.SalaryAssignments.Where(e => e.FactoryId == fid).SumAsync(e => (long?)e.AdvanceQepik) ?? 0;
        var cash = await db.SalaryPayments.Where(e => e.FactoryId == fid).SumAsync(e => (long?)(e.CashQepik + e.InKindQepik)) ?? 0;
        var payrollPaid = adv + cash;
        var dueSoon = await db.CustomerDeals.CountAsync(e => e.FactoryId == fid && e.RemainingQepik > 0 && e.DueDate.Date <= DateTime.Today.AddDays(1));
        var staff = await db.StaffWithdrawals.Where(e => e.FactoryId == fid).SumAsync(e => (long?)e.AmountQepik) ?? 0;
        var rawLow = await db.RawStocks.CountAsync(e => e.FactoryId == fid && e.MinQty > 0 && e.Qty <= e.MinQty);
        var loans = await db.WarehouseLoans.CountAsync(e => e.FactoryId == fid && e.OpenQty > 0);

        return Ok(new
        {
            empCount,
            expenseAzn = Money.FromQepik(exp).ToAznString(),
            payrollPaidAzn = Money.FromQepik(payrollPaid).ToAznString(),
            debtAzn = Money.FromQepik(debt).ToAznString(),
            staffAzn = Money.FromQepik(staff).ToAznString(),
            dueSoon,
            rawLow,
            openLoans = loans
        });
    }

    [HttpGet("factories")]
    public async Task<IActionResult> Factories()
    {
        if (!User.IsAdmin()) return Forbid();
        var rows = await db.Factories.OrderBy(f => f.Name).Select(f => new { f.Id, f.Name, f.Code, f.IsActive }).ToListAsync();
        return Ok(rows);
    }

    public record FactoryIn(string Name, string Code, bool IsActive);

    [HttpPost("factories")]
    public async Task<IActionResult> CreateFactory(FactoryIn dto)
    {
        if (!User.IsAdmin()) return Forbid();
        if (string.IsNullOrWhiteSpace(dto.Name) || string.IsNullOrWhiteSpace(dto.Code))
            return BadRequest(new { message = "Ad və kod məcburidir." });
        var f = new Factory { Name = dto.Name.Trim(), Code = dto.Code.Trim().ToUpperInvariant(), IsActive = dto.IsActive };
        db.Factories.Add(f);
        await db.SaveChangesAsync();
        return Ok(new { f.Id });
    }

    [HttpGet("users")]
    public async Task<IActionResult> Users()
    {
        if (!User.IsAdmin()) return Forbid();
        var rows = await db.Users.Include(u => u.Factories).ThenInclude(f => f.Factory)
            .OrderBy(u => u.Email)
            .Select(u => new
            {
                u.Id,
                u.Email,
                role = u.Role.ToString(),
                u.IsActive,
                factories = u.Factories.Select(x => new { x.Factory.Id, x.Factory.Name })
            }).ToListAsync();
        return Ok(rows);
    }

    public record UserIn(string Email, string Password, string Password2, string Role, int[] FactoryIds);

    [HttpPost("users")]
    public async Task<IActionResult> CreateUser(UserIn dto)
    {
        if (!User.IsAdmin()) return Forbid();
        var email = (dto.Email ?? "").Trim().ToLowerInvariant();
        if (!email.Contains('@')) return BadRequest(new { message = "E-poçt yanlışdır." });
        if (string.IsNullOrWhiteSpace(dto.Password) || dto.Password.Length < 6)
            return BadRequest(new { message = "Şifrə ən az 6 simvol olmalıdır." });
        if (dto.Password != dto.Password2)
            return BadRequest(new { message = "Şifrələr eyni deyil." });
        if (await db.Users.AnyAsync(u => u.Email == email))
            return BadRequest(new { message = "Bu e-poçt artıq mövcuddur." });

        var user = new AppUser
        {
            Email = email,
            Role = dto.Role == "Admin" ? UserRole.Admin : UserRole.Operator,
            IsActive = true
        };
        user.PasswordHash = _hasher.HashPassword(user, dto.Password);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        foreach (var fid in dto.FactoryIds?.Distinct() ?? [])
            db.UserFactories.Add(new UserFactory { UserId = user.Id, FactoryId = fid });
        await db.SaveChangesAsync();
        return Ok(new { user.Id });
    }

    [HttpPost("users/{id:int}/toggle")]
    public async Task<IActionResult> Toggle(int id)
    {
        if (!User.IsAdmin()) return Forbid();
        var u = await db.Users.FindAsync(id);
        if (u is null) return NotFound();
        u.IsActive = !u.IsActive;
        await db.SaveChangesAsync();
        return Ok(new { u.IsActive });
    }
}
