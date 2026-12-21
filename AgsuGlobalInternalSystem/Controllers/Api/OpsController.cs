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
        return Ok(new { p.Id, p.Name, p.Phone, p.Note });
    });

    [HttpPut("{id:int}")]
    public Task<IActionResult> Update(int id, PartyIn dto) => RequireFactory(async fid =>
    {
        var p = await Db.Parties.FirstOrDefaultAsync(x => x.Id == id && x.FactoryId == fid);
        if (p is null) return NotFound();
        if (string.IsNullOrWhiteSpace(dto.Name)) return BadRequest(new { message = "Müştəri adı məcburidir." });
        p.Name = dto.Name.Trim();
        p.Phone = dto.Phone?.Trim() ?? "";
        p.Note = dto.Note?.Trim() ?? "";
        p.IsActive = true;
        await Db.SaveChangesAsync();
        return Ok(new { p.Id, p.Name, p.Phone, p.Note });
    });

    [HttpDelete("{id:int}")]
    public Task<IActionResult> Delete(int id) => RequireFactory(async fid =>
    {
        var p = await Db.Parties.FirstOrDefaultAsync(x => x.Id == id && x.FactoryId == fid);
        if (p is null) return NotFound();
        var used = await Db.RawStocks.AnyAsync(s => s.PartyId == id)
            || await Db.ProductionOrders.AnyAsync(s => s.PartyId == id)
            || await Db.FinishedStocks.AnyAsync(s => s.PartyId == id)
            || await Db.WarehouseLoans.AnyAsync(s => s.BorrowerPartyId == id || s.LenderPartyId == id);
        if (used) p.IsActive = false;
        else Db.Parties.Remove(p);
        await Db.SaveChangesAsync();
        return Ok(new { ok = true });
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
        var ids = rows.Select(s => s.Id).ToList();
        var receipts = ids.Count == 0
            ? []
            : await Db.StockMoves
                .Where(m => m.FactoryId == fid && m.Type == StockMoveType.Receipt && m.StockId != null && ids.Contains(m.StockId.Value))
                .Select(m => new { m.StockId, m.Qty, m.DamageQty, m.At })
                .ToListAsync();
        var byStock = receipts.GroupBy(m => m.StockId!.Value).ToDictionary(g => g.Key, g => g.ToList());
        return Ok(rows.Select(s =>
        {
            var recs = byStock.GetValueOrDefault(s.Id);
            var dmg = recs?.Sum(x => x.DamageQty) ?? 0;
            var gross = recs?.Sum(x => x.Qty + x.DamageQty) ?? 0;
            var last = recs?.OrderByDescending(x => x.At).FirstOrDefault();
            var pct = gross > 0 ? decimal.Round(dmg * 100m / gross, 4, MidpointRounding.AwayFromZero) : 0;
            return Map(s, dmg, pct, last?.At, gross);
        }));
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

    [HttpPut("stock/{id:int}")]
    public Task<IActionResult> Update(int id, ReceiptIn dto) => RequireFactory(async fid =>
    {
        if (!Enum.TryParse<MaterialCategory>(dto.Category, true, out var cat))
            return BadRequest(new { message = "Kateqoriya yanlışdır." });
        try
        {
            var s = await engine.UpdateAsync(fid, id, dto.PartyId, cat, dto.Manufacturer ?? "", dto.Name ?? "",
                dto.BoxName ?? "", dto.InnerCount, dto.Volume ?? "", dto.Qty, dto.DamageQty, dto.UnitPriceAzn, dto.MinQty, dto.At);
            return Ok(new { s.Id, qty = s.Qty });
        }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    });

    [HttpDelete("stock/{id:int}")]
    public Task<IActionResult> Delete(int id) => RequireFactory(async fid =>
    {
        try
        {
            await engine.DeleteAsync(fid, id);
            return Ok(new { ok = true });
        }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    });

    [HttpGet("stock/{id:int}/history")]
    public Task<IActionResult> History(int id) => RequireFactory(async fid =>
    {
        var stock = await Db.RawStocks.Include(s => s.Party).FirstOrDefaultAsync(s => s.Id == id && s.FactoryId == fid);
        if (stock is null) return NotFound();
        var moves = await Db.StockMoves.Where(m => m.FactoryId == fid && m.StockId == id)
            .OrderByDescending(m => m.At).ThenByDescending(m => m.Id).ToListAsync();
        var loans = await Db.WarehouseLoans.Include(x => x.Borrower).Include(x => x.Lender)
            .Where(x => x.FactoryId == fid && x.Category == stock.Category && x.MaterialName == stock.Name)
            .ToListAsync();
        var orders = await Db.ProductionOrders.Include(x => x.Party)
            .Where(x => x.FactoryId == fid).ToListAsync();

        var rows = moves.Select(m =>
        {
            string kind;
            string reason = m.Note ?? "";
            string? to = null;
            if (m.Type == StockMoveType.Receipt) kind = "Receipt";
            else if (m.Type == StockMoveType.Return) kind = "Return";
            else if (m.Type == StockMoveType.DebtUse) kind = "DebtUse";
            else if (m.Type == StockMoveType.Issue)
            {
                var loan = loans.FirstOrDefault(l =>
                    l.At.Date == m.At.Date && l.LenderPartyId == stock.PartyId && l.Qty == m.Qty);
                if (loan is not null || reason.Contains("borc", StringComparison.OrdinalIgnoreCase))
                {
                    kind = "Loan";
                    to = loan?.Borrower.Name;
                    if (string.IsNullOrWhiteSpace(reason) || reason == "Anbar borcu ilə məxaric")
                        reason = to is null ? "Anbar borcu" : $"Borca verildi — {to}";
                }
                else
                {
                    kind = "Issue";
                    var sameDay = orders.Where(o => o.At.Date == m.At.Date).ToList();
                    if ((string.IsNullOrWhiteSpace(reason) || reason == "İstehsalat məxarici") && sameDay.Count == 1)
                        reason = $"İstehsalat — {sameDay[0].ProductName} ({sameDay[0].Party.Name})";
                    else if (string.IsNullOrWhiteSpace(reason))
                        reason = "İstehsalat məxarici";
                }
            }
            else kind = m.Type.ToString();

            return new
            {
                m.Id,
                type = kind,
                qty = m.Qty,
                at = m.At.ToString("yyyy-MM-dd"),
                reason,
                to,
                note = m.Note
            };
        }).ToList();

        return Ok(new
        {
            id = stock.Id,
            name = stock.Name,
            owner = stock.Party?.Name,
            rows
        });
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
            var open = await engine.FactoryDebtQty(fid, s.Id);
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
                stockQty = s.Qty,
                issuedAt = lastIssue?.At.ToString("yyyy-MM-dd")
            });
        }
        return Ok(list);
    });

    public record DebtIn(int StockId, decimal Qty, DateTime At, string? Note);
    public record DebtEdit(decimal Qty, DateTime At);

    [HttpPost("factory-debt")]
    public Task<IActionResult> CreateDebt(DebtIn dto) => RequireFactory(async fid =>
    {
        try
        {
            await engine.IssueAsync(fid, dto.StockId, dto.Qty, dto.At, dto.Note ?? "Zavod borcu");
            return Ok(new { ok = true });
        }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    });

    [HttpPut("factory-debt/{stockId:int}")]
    public Task<IActionResult> UpdateDebt(int stockId, DebtEdit dto) => RequireFactory(async fid =>
    {
        try
        {
            await engine.SetOpenIssueAsync(fid, stockId, dto.Qty, dto.At);
            return Ok(new { ok = true });
        }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    });

    [HttpDelete("factory-debt/{stockId:int}")]
    public Task<IActionResult> DeleteDebt(int stockId) => RequireFactory(async fid =>
    {
        try
        {
            await engine.CloseDebtAsync(fid, stockId, DateTime.Today);
            return Ok(new { ok = true });
        }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    });

    private static object Map(RawStock s, decimal damageQty = 0, decimal damagePercent = 0, DateTime? lastAt = null, decimal receivedQty = 0)
    {
        var say = receivedQty > 0 ? receivedQty : s.Qty;
        var totalQ = LedgerCalculator.LineTotal(s.UnitPriceQepik, say);
        var damageQ = LedgerCalculator.LineTotal(s.UnitPriceQepik, damageQty);
        var remainQ = checked(totalQ - damageQ);
        return new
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
            totalAzn = Money.FromQepik(totalQ).ToAznString(),
            damageAzn = Money.FromQepik(damageQ).ToAznString(),
            remainingAzn = Money.FromQepik(remainQ).ToAznString(),
            qty = s.Qty,
            minQty = s.MinQty,
            damageQty,
            damagePercent,
            receivedQty,
            lastAt = lastAt?.ToString("yyyy-MM-dd"),
            low = s.MinQty > 0 && s.Qty <= s.MinQty
        };
    }
}

[Route("api/production")]
public class ProductionController(AppDbContext db, WarehouseEngine engine) : FactoryApiController(db)
{
    public record NeedIn(int? StockId, string? Category, string? Name, decimal Qty, bool FromFactoryDebt = false);
    public record ProduceIn(int PartyId, string ProductName, DateTime At, List<NeedIn> Materials);

    [HttpGet]
    public Task<IActionResult> List(bool? open) => RequireFactory(async fid =>
    {
        var q = Db.ProductionOrders.Include(x => x.Party).Where(x => x.FactoryId == fid);
        if (open == true) q = q.Where(x => !x.IsCompleted);
        var rows = await q.OrderByDescending(x => x.At).ThenByDescending(x => x.Id).ToListAsync();
        return Ok(rows.Select(x => new
        {
            x.Id,
            partyId = x.PartyId,
            customer = x.Party.Name,
            x.ProductName,
            outputQty = x.OutputQty,
            isCompleted = x.IsCompleted,
            completedAt = x.CompletedAt?.ToString("yyyy-MM-dd"),
            at = x.At.ToString("yyyy-MM-dd")
        }));
    });

    [HttpGet("{id:int}")]
    public Task<IActionResult> One(int id) => RequireFactory(async fid =>
    {
        var x = await Db.ProductionOrders.Include(o => o.Party)
            .FirstOrDefaultAsync(o => o.Id == id && o.FactoryId == fid);
        if (x is null) return NotFound();
        var moves = await engine.LoadProductionMovesAsync(fid, x);
        var stockIds = moves.Where(m => m.StockId != null).Select(m => m.StockId!.Value).Distinct().ToList();
        var stocks = stockIds.Count == 0
            ? new List<RawStock>()
            : await Db.RawStocks.Include(s => s.Party).Where(s => stockIds.Contains(s.Id)).ToListAsync();
        var byId = stocks.ToDictionary(s => s.Id);
        return Ok(new
        {
            x.Id,
            partyId = x.PartyId,
            customer = x.Party.Name,
            x.ProductName,
            outputQty = x.OutputQty,
            isCompleted = x.IsCompleted,
            completedAt = x.CompletedAt?.ToString("yyyy-MM-dd"),
            at = x.At.ToString("yyyy-MM-dd"),
            materials = moves.Select(m =>
            {
                byId.TryGetValue(m.StockId ?? 0, out var s);
                var used = m.UsedQty;
                return new
                {
                    moveId = m.Id,
                    stockId = m.StockId,
                    name = s?.Name ?? "",
                    owner = s?.Party?.Name ?? "",
                    qty = m.Qty,
                    usedQty = used,
                    leftoverQty = used is null ? (decimal?)null : m.Qty - used.Value,
                    fromFactoryDebt = m.Type == StockMoveType.DebtUse
                };
            }).ToList()
        });
    });

    [HttpPost]
    public Task<IActionResult> Run(ProduceIn dto) => RequireFactory(async fid =>
    {
        try
        {
            var needs = MapNeeds(dto.Materials);
            var (order, loans) = await engine.ProduceAsync(fid, dto.PartyId, dto.ProductName, needs, dto.At);
            return Ok(new
            {
                order.Id,
                loans = loans.Select(l => new { l.LenderPartyId, l.BorrowerPartyId, l.MaterialName, qty = l.Qty })
            });
        }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    });

    [HttpPut("{id:int}")]
    public Task<IActionResult> Update(int id, ProduceIn dto) => RequireFactory(async fid =>
    {
        try
        {
            var needs = MapNeeds(dto.Materials);
            var (order, loans) = await engine.UpdateProductionAsync(fid, id, dto.PartyId, dto.ProductName, needs, dto.At);
            return Ok(new
            {
                order.Id,
                loans = loans.Select(l => new { l.LenderPartyId, l.BorrowerPartyId, l.MaterialName, qty = l.Qty })
            });
        }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    });

    [HttpDelete("{id:int}")]
    public Task<IActionResult> Delete(int id) => RequireFactory(async fid =>
    {
        try
        {
            await engine.DeleteProductionAsync(fid, id);
            return Ok(new { ok = true });
        }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    });

    private static List<MaterialNeed> MapNeeds(List<NeedIn>? materials) =>
        (materials ?? []).Select(m =>
        {
            Enum.TryParse<MaterialCategory>(m.Category, true, out var c);
            return new MaterialNeed(m.StockId, c, m.Name ?? "", m.Qty, m.FromFactoryDebt);
        }).ToList();
}

[Route("api/finished")]
public class FinishedController(AppDbContext db, WarehouseEngine engine) : FactoryApiController(db)
{
    public record FinIn(int ProductionOrderId, decimal Qty, DateTime At, List<UsageIn>? Materials);
    public record UsageIn(int MoveId, decimal UsedQty);
    public record FinEdit(int PartyId, string Name, decimal Qty);
    public record SellIn(int FinishedId, decimal Qty, DateTime At, string? Note);
    public record SaleEdit(decimal Qty, DateTime At, string? Note);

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
            var usage = (dto.Materials ?? []).Select(m => new WarehouseEngine.MaterialUsage(m.MoveId, m.UsedQty)).ToList();
            var fs = await engine.ReceiveFromProductionAsync(fid, dto.ProductionOrderId, dto.Qty, dto.At, usage);
            return Ok(new { fs.Id, qty = fs.Qty });
        }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    });

    [HttpPut("{id:int}")]
    public Task<IActionResult> Update(int id, FinEdit dto) => RequireFactory(async fid =>
    {
        try
        {
            var fs = await engine.UpdateFinishedAsync(fid, id, dto.PartyId, dto.Name ?? "", dto.Qty);
            return Ok(new { fs.Id, qty = fs.Qty });
        }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    });

    [HttpDelete("{id:int}")]
    public Task<IActionResult> Delete(int id) => RequireFactory(async fid =>
    {
        try
        {
            await engine.DeleteFinishedAsync(fid, id);
            return Ok(new { ok = true });
        }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    });

    [HttpGet("sales")]
    public Task<IActionResult> Sales(int? partyId, DateTime? from, DateTime? to, string? q) => RequireFactory(async fid =>
    {
        var query = Db.StockMoves.Where(m => m.FactoryId == fid && m.Type == StockMoveType.Sale);
        if (from is not null) query = query.Where(m => m.At >= from.Value.Date);
        if (to is not null) query = query.Where(m => m.At <= to.Value.Date);
        var rows = await query.OrderByDescending(m => m.At).ThenByDescending(m => m.Id).ToListAsync();
        var finIds = rows.Where(m => m.FinishedId != null).Select(m => m.FinishedId!.Value).Distinct().ToList();
        List<FinishedStock> fins = finIds.Count == 0
            ? []
            : await Db.FinishedStocks.Include(x => x.Party).Where(x => finIds.Contains(x.Id)).ToListAsync();
        var byId = fins.ToDictionary(x => x.Id);
        IEnumerable<StockMove> filtered = rows;
        if (partyId is > 0)
            filtered = filtered.Where(m => m.FinishedId is int id && byId.TryGetValue(id, out var f) && f.PartyId == partyId);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            filtered = filtered.Where(m =>
            {
                if (m.Note.Contains(term)) return true;
                if (m.FinishedId is int id && byId.TryGetValue(id, out var f))
                    return f.Name.Contains(term) || f.Party.Name.Contains(term);
                return false;
            });
        }
        var list = filtered.Select(m =>
        {
            byId.TryGetValue(m.FinishedId ?? 0, out var f);
            return new
            {
                m.Id,
                finishedId = m.FinishedId,
                at = m.At.ToString("yyyy-MM-dd"),
                qty = m.Qty,
                name = f?.Name ?? "",
                owner = f?.Party?.Name ?? "",
                partyId = f?.PartyId,
                note = m.Note
            };
        }).ToList();
        return Ok(new { rows = list, totalQty = list.Sum(x => x.qty) });
    });

    [HttpPost("sell")]
    public Task<IActionResult> Sell(SellIn dto) => RequireFactory(async fid =>
    {
        try
        {
            await engine.SellAsync(fid, dto.FinishedId, dto.Qty, dto.At, dto.Note);
            return Ok(new { ok = true });
        }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    });

    [HttpPut("sales/{id:int}")]
    public Task<IActionResult> UpdateSale(int id, SaleEdit dto) => RequireFactory(async fid =>
    {
        try
        {
            await engine.UpdateSaleAsync(fid, id, dto.Qty, dto.At, dto.Note);
            return Ok(new { ok = true });
        }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    });

    [HttpDelete("sales/{id:int}")]
    public Task<IActionResult> DeleteSale(int id) => RequireFactory(async fid =>
    {
        try
        {
            await engine.DeleteSaleAsync(fid, id);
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
        var completed = await Db.ProductionOrders.Include(x => x.Party)
            .Where(x => x.FactoryId == fid && x.IsCompleted)
            .OrderByDescending(x => x.CompletedAt).ThenByDescending(x => x.Id)
            .ToListAsync();
        var history = new List<object>();
        foreach (var order in completed)
        {
            var moves = await engine.LoadProductionMovesAsync(fid, order);
            var stockIds = moves.Where(m => m.StockId != null).Select(m => m.StockId!.Value).Distinct().ToList();
            var stocks = stockIds.Count == 0
                ? new List<RawStock>()
                : await Db.RawStocks.Include(s => s.Party).Where(s => stockIds.Contains(s.Id)).ToListAsync();
            var byId = stocks.ToDictionary(s => s.Id);
            foreach (var m in moves)
            {
                byId.TryGetValue(m.StockId ?? 0, out var s);
                var used = m.UsedQty ?? m.Qty;
                var leftover = m.Qty - used;
                if (leftover <= 0) continue;
                history.Add(new
                {
                    id = m.Id,
                    productionOrderId = order.Id,
                    stockId = m.StockId,
                    name = s?.Name ?? "",
                    owner = s?.Party?.Name ?? "",
                    customer = order.Party.Name,
                    productName = order.ProductName,
                    sentQty = m.Qty,
                    usedQty = used,
                    leftoverQty = leftover,
                    qty = leftover,
                    at = (order.CompletedAt ?? order.At).ToString("yyyy-MM-dd")
                });
            }
        }

        var returns = await Db.StockMoves.Include(m => m.Stock).ThenInclude(s => s!.Party)
            .Where(m => m.FactoryId == fid && m.Type == StockMoveType.Return)
            .OrderByDescending(m => m.At).ThenByDescending(m => m.Id).ToListAsync();
        foreach (var m in returns)
        {
            history.Add(new
            {
                id = m.Id,
                productionOrderId = (int?)null,
                stockId = m.StockId,
                name = m.Stock?.Name,
                owner = m.Stock?.Party?.Name,
                customer = m.Stock?.Party?.Name,
                productName = m.Note,
                sentQty = (decimal?)null,
                usedQty = (decimal?)null,
                leftoverQty = m.Qty,
                qty = m.Qty,
                at = m.At.ToString("yyyy-MM-dd")
            });
        }

        return Ok(history);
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

    [HttpPut("{id:int}")]
    public Task<IActionResult> Update(int id, RetIn dto) => RequireFactory(async fid =>
    {
        try
        {
            await engine.UpdateReturnAsync(fid, id, dto.StockId, dto.Qty, dto.At);
            return Ok(new { ok = true });
        }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    });

    [HttpDelete("{id:int}")]
    public Task<IActionResult> Delete(int id) => RequireFactory(async fid =>
    {
        try
        {
            await engine.DeleteReturnAsync(fid, id);
            return Ok(new { ok = true });
        }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    });
}

[Route("api/stats")]
public class StatsController(AppDbContext db) : FactoryApiController(db)
{
    [HttpGet]
    public Task<IActionResult> Get(string? preset, DateTime? from, DateTime? to, int? year, int? year2, int? month) => RequireFactory(async fid =>
    {
        var today = DateTime.Today;
        var y = year is >= 2000 and <= 2100 ? year.Value : today.Year;
        var m = month is >= 1 and <= 12 ? month.Value : today.Month;
        var y2 = year2 is >= 2000 and <= 2100 && year2.Value != y ? year2.Value : (int?)null;
        var mode = (preset ?? "month").ToLowerInvariant();
        if (y2 is not null) mode = "year";

        string grain;
        DateTime a;
        DateTime b;
        int[] seriesYears;

        if (mode == "week")
        {
            grain = "day";
            a = WeekStart(today);
            b = a.AddDays(6);
            seriesYears = [a.Year];
        }
        else if (mode == "year")
        {
            grain = "month";
            seriesYears = y2 is int other ? [y, other] : [y];
            a = new DateTime(seriesYears.Min(), 1, 1);
            b = new DateTime(seriesYears.Max(), 12, 31);
        }
        else if (mode == "custom")
        {
            a = (from ?? today.AddMonths(-1)).Date;
            b = (to ?? today).Date;
            if (b < a) (a, b) = (b, a);
            grain = (b - a).TotalDays > 45 ? "month" : "day";
            seriesYears = [a.Year];
        }
        else
        {
            grain = "day";
            a = new DateTime(y, m, 1);
            b = a.AddMonths(1).AddDays(-1);
            seriesYears = [y];
        }

        var endEx = b.AddDays(1);
        var expenses = await Db.Expenses.Where(x => x.FactoryId == fid && x.SpentAt >= a && x.SpentAt < endEx).ToListAsync();
        var pays = await Db.SalaryPayments.Where(x => x.FactoryId == fid && x.PaidAt >= a && x.PaidAt < endEx).ToListAsync();
        var adv = await Db.SalaryAssignments.Where(x => x.FactoryId == fid && x.HasAdvance &&
            x.CreatedAt >= a && x.CreatedAt < endEx).ToListAsync();
        var draws = await Db.StaffWithdrawals.Include(x => x.StaffMember)
            .Where(x => x.FactoryId == fid && x.TakenAt >= a && x.TakenAt < endEx).ToListAsync();

        var dualYear = grain == "month" && seriesYears.Length == 2;
        var buckets = new List<DateTime>();
        if (grain == "month")
        {
            if (dualYear)
            {
                for (var i = 1; i <= 12; i++) buckets.Add(new DateTime(2000, i, 1));
            }
            else
            {
                var cur = new DateTime(a.Year, a.Month, 1);
                var last = new DateTime(b.Year, b.Month, 1);
                while (cur <= last)
                {
                    buckets.Add(cur);
                    cur = cur.AddMonths(1);
                }
            }
        }
        else
        {
            for (var d = a; d <= b; d = d.AddDays(1)) buckets.Add(d);
        }

        var n = seriesYears.Length;
        var cells = new (long E, long P, long S)[n, buckets.Count];

        int SeriesIndex(DateTime at)
        {
            if (!dualYear) return 0;
            if (at.Year == seriesYears[0]) return 0;
            if (at.Year == seriesYears[1]) return 1;
            return -1;
        }

        int BucketIndex(DateTime at)
        {
            if (grain == "month")
            {
                if (dualYear) return at.Month - 1;
                var key = new DateTime(at.Year, at.Month, 1);
                return buckets.FindIndex(x => x == key);
            }
            return buckets.FindIndex(x => x == at.Date);
        }

        void Acc(DateTime at, long e, long p, long s)
        {
            var si = SeriesIndex(at);
            if (si < 0) return;
            var bi = BucketIndex(at);
            if (bi < 0) return;
            var cur = cells[si, bi];
            cells[si, bi] = (cur.E + e, cur.P + p, cur.S + s);
        }

        foreach (var x in expenses) Acc(x.SpentAt, x.TotalQepik, 0, 0);
        foreach (var x in pays) Acc(x.PaidAt, 0, x.CashQepik + x.InKindQepik, 0);
        foreach (var x in adv) Acc(x.CreatedAt, 0, x.AdvanceQepik, 0);
        foreach (var x in draws) Acc(x.TakenAt, 0, 0, x.AmountQepik);

        object Point(int si, int bi)
        {
            var (e, p, s) = cells[si, bi];
            var at = dualYear ? new DateTime(seriesYears[si], buckets[bi].Month, 1) : buckets[bi];
            return new
            {
                at = grain == "month" ? at.ToString("yyyy-MM") : at.ToString("yyyy-MM-dd"),
                expenseQepik = e,
                payrollQepik = p,
                staffQepik = s,
                totalQepik = e + p + s,
                expenseAzn = Money.FromQepik(e).ToAznString(),
                payrollAzn = Money.FromQepik(p).ToAznString(),
                staffAzn = Money.FromQepik(s).ToAznString(),
                totalAzn = Money.FromQepik(e + p + s).ToAznString()
            };
        }

        (long E, long P, long S) SumSeries(int si)
        {
            long e = 0, p = 0, s = 0;
            for (var bi = 0; bi < buckets.Count; bi++)
            {
                e += cells[si, bi].E;
                p += cells[si, bi].P;
                s += cells[si, bi].S;
            }
            return (e, p, s);
        }

        object MoneyBlock(long e, long p, long s) => new
        {
            expenseAzn = Money.FromQepik(e).ToAznString(),
            payrollAzn = Money.FromQepik(p).ToAznString(),
            staffAzn = Money.FromQepik(s).ToAznString(),
            totalAzn = Money.FromQepik(e + p + s).ToAznString(),
            totalQepik = e + p + s
        };

        var series = seriesYears.Select((yy, si) =>
        {
            var (e, p, s) = SumSeries(si);
            return new
            {
                key = yy.ToString(),
                label = yy.ToString(),
                totals = MoneyBlock(e, p, s),
                points = buckets.Select((_, bi) => Point(si, bi)).ToList()
            };
        }).ToList();

        var card = SumSeries(0);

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
            preset = mode,
            grain,
            year = y,
            year2 = y2,
            month = m,
            from = a.ToString("yyyy-MM-dd"),
            to = b.ToString("yyyy-MM-dd"),
            expenseAzn = Money.FromQepik(card.E).ToAznString(),
            payrollAzn = Money.FromQepik(card.P).ToAznString(),
            staffAzn = Money.FromQepik(card.S).ToAznString(),
            totalAzn = Money.FromQepik(card.E + card.P + card.S).ToAznString(),
            totalQepik = card.E + card.P + card.S,
            series,
            lines = lines.OrderByDescending(x => ((dynamic)x).at)
        });
    });

    private static DateTime WeekStart(DateTime day)
    {
        var d = day.Date;
        return d.AddDays(-(((int)d.DayOfWeek + 6) % 7));
    }
}
