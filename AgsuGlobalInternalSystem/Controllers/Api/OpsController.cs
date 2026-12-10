using AgsuGlobalInternalSystem.Data;
using AgsuGlobalInternalSystem.Domain;
using AgsuGlobalInternalSystem.Finance;
using AgsuGlobalInternalSystem.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AgsuGlobalInternalSystem.Controllers.Api;

[Route("api/staff")]
public class StaffController(AppDbContext db) : FactoryApiController(db)
{
    public record StaffIn(string FullName, string? Title);
    public record WithdrawIn(int StaffMemberId, decimal AmountAzn, string Note, DateTime TakenAt);

    [HttpGet]
    public Task<IActionResult> List() => RequireFactory(async fid =>
    {
        var people = await Db.StaffMembers.Where(x => x.FactoryId == fid).OrderBy(x => x.FullName).ToListAsync();
        var draws = await Db.StaffWithdrawals.Where(x => x.FactoryId == fid).OrderByDescending(x => x.TakenAt).ToListAsync();
        return Ok(new
        {
            people = people.Select(p => new { p.Id, p.FullName, p.Title, p.IsActive }),
            withdrawals = draws.Select(d => new
            {
                d.Id,
                d.StaffMemberId,
                staff = people.FirstOrDefault(p => p.Id == d.StaffMemberId)?.FullName,
                amountAzn = Money.FromQepik(d.AmountQepik).ToAznString(),
                d.Note,
                takenAt = d.TakenAt.ToString("yyyy-MM-dd")
            }),
            totalAzn = Money.FromQepik(draws.Sum(x => x.AmountQepik)).ToAznString()
        });
    });

    [HttpPost]
    public Task<IActionResult> Create(StaffIn dto) => RequireFactory(async fid =>
    {
        if (string.IsNullOrWhiteSpace(dto.FullName)) return BadRequest(new { message = "Ad məcburidir." });
        var s = new StaffMember { FactoryId = fid, FullName = dto.FullName.Trim(), Title = dto.Title?.Trim() ?? "" };
        Db.StaffMembers.Add(s);
        await Db.SaveChangesAsync();
        return Ok(new { s.Id });
    });

    [HttpPost("withdraw")]
    public Task<IActionResult> Withdraw(WithdrawIn dto) => RequireFactory(async fid =>
    {
        if (string.IsNullOrWhiteSpace(dto.Note)) return BadRequest(new { message = "Qeyd məcburidir." });
        var amt = Money.FromAzn(dto.AmountAzn).Qepik;
        if (amt <= 0) return BadRequest(new { message = "Məbləğ 0-dan böyük olmalıdır." });
        if (!await Db.StaffMembers.AnyAsync(x => x.Id == dto.StaffMemberId && x.FactoryId == fid))
            return BadRequest(new { message = "Heyət üzvü tapılmadı." });
        Db.StaffWithdrawals.Add(new StaffWithdrawal
        {
            FactoryId = fid,
            StaffMemberId = dto.StaffMemberId,
            AmountQepik = amt,
            Note = dto.Note.Trim(),
            TakenAt = dto.TakenAt.Date
        });
        await Db.SaveChangesAsync();
        return Ok(new { amountAzn = Money.FromQepik(amt).ToAznString() });
    });

    [HttpPut("withdraw/{id:int}")]
    public Task<IActionResult> UpdateWithdraw(int id, WithdrawIn dto) => RequireFactory(async fid =>
    {
        var row = await Db.StaffWithdrawals.FirstOrDefaultAsync(x => x.Id == id && x.FactoryId == fid);
        if (row is null) return NotFound(new { message = "Məbləğ tapılmadı." });
        if (string.IsNullOrWhiteSpace(dto.Note)) return BadRequest(new { message = "Qeyd məcburidir." });
        var amt = Money.FromAzn(dto.AmountAzn).Qepik;
        if (amt <= 0) return BadRequest(new { message = "Məbləğ 0-dan böyük olmalıdır." });
        if (!await Db.StaffMembers.AnyAsync(x => x.Id == dto.StaffMemberId && x.FactoryId == fid))
            return BadRequest(new { message = "Heyət üzvü tapılmadı." });
        row.StaffMemberId = dto.StaffMemberId;
        row.AmountQepik = amt;
        row.Note = dto.Note.Trim();
        row.TakenAt = dto.TakenAt.Date;
        await Db.SaveChangesAsync();
        return Ok(new { amountAzn = Money.FromQepik(amt).ToAznString() });
    });

    [HttpDelete("withdraw/{id:int}")]
    public Task<IActionResult> DeleteWithdraw(int id) => RequireFactory(async fid =>
    {
        var row = await Db.StaffWithdrawals.FirstOrDefaultAsync(x => x.Id == id && x.FactoryId == fid);
        if (row is null) return NotFound(new { message = "Məbləğ tapılmadı." });
        Db.StaffWithdrawals.Remove(row);
        await Db.SaveChangesAsync();
        return Ok(new { ok = true });
    });
}

[Route("api/parties")]
public class PartiesController(AppDbContext db) : FactoryApiController(db)
{
    public record PartyIn(string Name, string? Phone, string? Note);

    [HttpGet]
    public Task<IActionResult> List() => RequireFactory(async fid =>
    {
        var rows = await Db.Parties.Where(x => x.FactoryId == fid && x.IsActive)
            .OrderBy(x => x.Name)
            .Select(x => new { x.Id, x.Name, x.Phone, x.Note }).ToListAsync();
        return Ok(rows);
    });

    [HttpPost]
    public Task<IActionResult> Create(PartyIn dto) => RequireFactory(async fid =>
    {
        if (string.IsNullOrWhiteSpace(dto.Name)) return BadRequest(new { message = "Müştəri adı məcburidir." });
        var p = new Party { FactoryId = fid, Name = dto.Name.Trim(), Phone = dto.Phone?.Trim() ?? "", Note = dto.Note?.Trim() ?? "" };
        Db.Parties.Add(p);
        await Db.SaveChangesAsync();
        return Ok(new { p.Id, p.Name });
    });
}

[Route("api/warehouse")]
public class WarehouseController(AppDbContext db, WarehouseEngine engine) : FactoryApiController(db)
{
    public record ReceiptIn(int? PartyId, string Category, string Manufacturer, string Name, string? BoxName,
        decimal InnerCount, string? Volume, decimal Qty, decimal DamageQty, decimal UnitPriceAzn, decimal MinQty, DateTime At);

    [HttpGet("stock")]
    public Task<IActionResult> Stock(string? category) => RequireFactory(async fid =>
    {
        var q = Db.RawStocks.Include(s => s.Party).Where(s => s.FactoryId == fid);
        if (Enum.TryParse<MaterialCategory>(category, true, out var cat)) q = q.Where(s => s.Category == cat);
        var rows = await q.OrderBy(s => s.Category).ThenBy(s => s.Name).ToListAsync();
        return Ok(rows.Select(s => Map(s)));
    });

    [HttpPost("receipt")]
    public Task<IActionResult> Receipt(ReceiptIn dto) => RequireFactory(async fid =>
    {
        if (!Enum.TryParse<MaterialCategory>(dto.Category, true, out var cat))
            return BadRequest(new { message = "Kateqoriya yanlışdır." });
        try
        {
            var s = await engine.ReceiveAsync(fid, dto.PartyId, cat, dto.Manufacturer ?? "", dto.Name ?? "",
                dto.BoxName ?? "", dto.InnerCount, dto.Volume ?? "", dto.Qty, dto.DamageQty, dto.UnitPriceAzn, dto.MinQty, dto.At);
            return Ok(new
            {
                s.Id,
                qty = s.Qty,
                damagePercent = LedgerCalculator.DamagePercent(dto.Qty, dto.DamageQty)
            });
        }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    });

    [HttpGet("loans")]
    public Task<IActionResult> Loans() => RequireFactory(async fid =>
    {
        var rows = await Db.WarehouseLoans.Include(x => x.Borrower).Include(x => x.Lender)
            .Where(x => x.FactoryId == fid).OrderByDescending(x => x.At).ToListAsync();
        return Ok(rows.Select(x => new
        {
            x.Id,
            borrower = x.Borrower.Name,
            lender = x.Lender.Name,
            category = x.Category.ToString(),
            x.MaterialName,
            qty = x.Qty,
            openQty = x.OpenQty,
            at = x.At.ToString("yyyy-MM-dd")
        }));
    });

    [HttpGet("factory-debt")]
    public Task<IActionResult> FactoryDebt() => RequireFactory(async fid =>
    {
        var stocks = await Db.RawStocks.Include(s => s.Party).Where(s => s.FactoryId == fid).ToListAsync();
        var list = new List<object>();
        foreach (var s in stocks)
        {
            var open = await engine.OpenIssueQty(fid, s.Id);
            if (open <= 0) continue;
            var lastIssue = await Db.StockMoves.Where(m => m.FactoryId == fid && m.StockId == s.Id && m.Type == StockMoveType.Issue)
                .OrderByDescending(m => m.At).FirstOrDefaultAsync();
            list.Add(new
            {
                stockId = s.Id,
                name = s.Name,
                category = s.Category.ToString(),
                owner = s.Party?.Name,
                qty = open,
                issuedAt = lastIssue?.At.ToString("yyyy-MM-dd")
            });
        }
        return Ok(list);
    });

    private static object Map(RawStock s) => new
    {
        s.Id,
        partyId = s.PartyId,
        owner = s.Party?.Name ?? "—",
        category = s.Category.ToString(),
        s.Manufacturer,
        s.Name,
        s.BoxName,
        innerCount = s.InnerCount,
        s.Volume,
        unitPriceAzn = Money.FromQepik(s.UnitPriceQepik).ToAznString(),
        qty = s.Qty,
        minQty = s.MinQty,
        low = s.MinQty > 0 && s.Qty <= s.MinQty
    };
}

[Route("api/production")]
public class ProductionController(AppDbContext db, WarehouseEngine engine) : FactoryApiController(db)
{
    public record NeedIn(int? StockId, string? Category, string? Name, decimal Qty);
    public record ProduceIn(int PartyId, string ProductName, decimal OutputQty, DateTime At, List<NeedIn> Materials);

    [HttpGet]
    public Task<IActionResult> List() => RequireFactory(async fid =>
    {
        var rows = await Db.ProductionOrders.Include(x => x.Party).Where(x => x.FactoryId == fid)
            .OrderByDescending(x => x.At).ToListAsync();
        return Ok(rows.Select(x => new
        {
            x.Id,
            customer = x.Party.Name,
            x.ProductName,
            outputQty = x.OutputQty,
            at = x.At.ToString("yyyy-MM-dd")
        }));
    });

    [HttpPost]
    public Task<IActionResult> Run(ProduceIn dto) => RequireFactory(async fid =>
    {
        try
        {
            var needs = (dto.Materials ?? []).Select(m =>
            {
                Enum.TryParse<MaterialCategory>(m.Category, true, out var c);
                return new MaterialNeed(m.StockId, c, m.Name ?? "", m.Qty);
            }).ToList();
            var (order, loans) = await engine.ProduceAsync(fid, dto.PartyId, dto.ProductName, dto.OutputQty, needs, dto.At);
            return Ok(new
            {
                order.Id,
                loans = loans.Select(l => new { l.LenderPartyId, l.BorrowerPartyId, l.MaterialName, qty = l.Qty })
            });
        }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    });
}

[Route("api/finished")]
public class FinishedController(AppDbContext db, WarehouseEngine engine) : FactoryApiController(db)
{
    public record FinIn(int PartyId, string Name, decimal Qty, DateTime At);
    public record SellIn(int FinishedId, decimal Qty, DateTime At);

    [HttpGet]
    public Task<IActionResult> List(int? partyId) => RequireFactory(async fid =>
    {
        var q = Db.FinishedStocks.Include(x => x.Party).Where(x => x.FactoryId == fid);
        if (partyId is > 0) q = q.Where(x => x.PartyId == partyId);
        var rows = await q.OrderBy(x => x.Name).ToListAsync();
        return Ok(rows.Select(x => new
        {
            x.Id,
            x.PartyId,
            owner = x.Party.Name,
            x.Name,
            qty = x.Qty
        }));
    });

    [HttpPost]
    public Task<IActionResult> Receive(FinIn dto) => RequireFactory(async fid =>
    {
        try
        {
            var fs = await engine.ReceiveFinishedAsync(fid, dto.PartyId, dto.Name, dto.Qty, dto.At);
            return Ok(new { fs.Id, qty = fs.Qty });
        }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    });

    [HttpPost("sell")]
    public Task<IActionResult> Sell(SellIn dto) => RequireFactory(async fid =>
    {
        try
        {
            await engine.SellAsync(fid, dto.FinishedId, dto.Qty, dto.At);
            return Ok(new { ok = true });
        }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    });
}

[Route("api/returns")]
public class ReturnsController(AppDbContext db, WarehouseEngine engine) : FactoryApiController(db)
{
    public record RetIn(int StockId, decimal Qty, DateTime At);

    [HttpGet]
    public Task<IActionResult> List() => RequireFactory(async fid =>
    {
        var rows = await Db.StockMoves.Include(m => m.Stock).ThenInclude(s => s!.Party)
            .Where(m => m.FactoryId == fid && m.Type == StockMoveType.Return)
            .OrderByDescending(m => m.At).ThenByDescending(m => m.Id).ToListAsync();
        return Ok(rows.Select(m => new
        {
            m.Id,
            name = m.Stock?.Name,
            owner = m.Stock?.Party?.Name,
            qty = m.Qty,
            at = m.At.ToString("yyyy-MM-dd")
        }));
    });

    [HttpPost]
    public Task<IActionResult> Create(RetIn dto) => RequireFactory(async fid =>
    {
        try
        {
            await engine.ReturnAsync(fid, dto.StockId, dto.Qty, dto.At);
            return Ok(new { ok = true });
        }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    });
}

[Route("api/stats")]
public class StatsController(AppDbContext db) : FactoryApiController(db)
{
    [HttpGet]
    public Task<IActionResult> Get(string? preset, DateTime? from, DateTime? to) => RequireFactory(async fid =>
    {
        var (a, b) = Range(preset, from, to);
        var expenses = await Db.Expenses.Where(x => x.FactoryId == fid && x.SpentAt >= a && x.SpentAt <= b).ToListAsync();
        var pays = await Db.SalaryPayments.Where(x => x.FactoryId == fid && x.PaidAt >= a && x.PaidAt <= b).ToListAsync();
        var adv = await Db.SalaryAssignments.Where(x => x.FactoryId == fid && x.HasAdvance &&
            x.CreatedAt >= a && x.CreatedAt <= b.AddDays(1)).ToListAsync();
        var draws = await Db.StaffWithdrawals.Include(x => x.StaffMember)
            .Where(x => x.FactoryId == fid && x.TakenAt >= a && x.TakenAt <= b).ToListAsync();

        var expQ = expenses.Sum(x => x.TotalQepik);
        var payQ = pays.Sum(x => x.CashQepik + x.InKindQepik) + adv.Sum(x => x.AdvanceQepik);
        var drawQ = draws.Sum(x => x.AmountQepik);
        var total = expQ + payQ + drawQ;

        var lines = new List<object>();
        lines.AddRange(expenses.Select(x => new
        {
            kind = x.Category == ExpenseCategory.Household ? "household" : "business",
            title = x.Name,
            amountAzn = Money.FromQepik(x.TotalQepik).ToAznString(),
            amountQepik = x.TotalQepik,
            at = x.SpentAt.ToString("yyyy-MM-dd"),
            note = x.Note
        }));
        lines.AddRange(pays.Select(x => new
        {
            kind = "payroll",
            title = "Əməkhaqqı ödənişi",
            amountAzn = Money.FromQepik(x.CashQepik + x.InKindQepik).ToAznString(),
            amountQepik = x.CashQepik + x.InKindQepik,
            at = x.PaidAt.ToString("yyyy-MM-dd"),
            note = x.Note
        }));
        lines.AddRange(adv.Select(x => new
        {
            kind = "advance",
            title = "Öncədən ödəniş",
            amountAzn = Money.FromQepik(x.AdvanceQepik).ToAznString(),
            amountQepik = x.AdvanceQepik,
            at = x.CreatedAt.ToString("yyyy-MM-dd"),
            note = ""
        }));
        lines.AddRange(draws.Select(x => new
        {
            kind = "staff",
            title = x.StaffMember.FullName,
            amountAzn = Money.FromQepik(x.AmountQepik).ToAznString(),
            amountQepik = x.AmountQepik,
            at = x.TakenAt.ToString("yyyy-MM-dd"),
            note = x.Note
        }));

        return Ok(new
        {
            from = a.ToString("yyyy-MM-dd"),
            to = b.ToString("yyyy-MM-dd"),
            expenseAzn = Money.FromQepik(expQ).ToAznString(),
            payrollAzn = Money.FromQepik(payQ).ToAznString(),
            staffAzn = Money.FromQepik(drawQ).ToAznString(),
            totalAzn = Money.FromQepik(total).ToAznString(),
            totalQepik = total,
            lines = lines.OrderByDescending(x => ((dynamic)x).at)
        });
    });

    private static (DateTime from, DateTime to) Range(string? preset, DateTime? from, DateTime? to)
    {
        var today = DateTime.Today;
        return preset switch
        {
            "week" => (today.AddDays(-(((int)today.DayOfWeek + 6) % 7)), today),
            "month" => (new DateTime(today.Year, today.Month, 1), today),
            "year" => (new DateTime(today.Year, 1, 1), today),
            _ => (from?.Date ?? today.AddMonths(-1), to?.Date ?? today)
        };
    }
}
