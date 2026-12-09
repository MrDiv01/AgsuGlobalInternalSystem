using AgsuGlobalInternalSystem.Data;
using AgsuGlobalInternalSystem.Domain;
using AgsuGlobalInternalSystem.Finance;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AgsuGlobalInternalSystem.Controllers.Api;

[Route("api/expenses")]
public class ExpensesController(AppDbContext db) : FactoryApiController(db)
{
    public record ExpDto(string Category, string Name, decimal Quantity, decimal UnitPriceAzn, DateTime SpentAt, string? Note);

    [HttpGet]
    public Task<IActionResult> List(string? category) => RequireFactory(async fid =>
    {
        var q = Db.Expenses.Where(x => x.FactoryId == fid);
        if (category == "Household") q = q.Where(x => x.Category == ExpenseCategory.Household);
        if (category == "Business") q = q.Where(x => x.Category == ExpenseCategory.Business);
        var rows = await q.OrderByDescending(x => x.SpentAt).ThenByDescending(x => x.Id).ToListAsync();
        var house = rows.Where(x => x.Category == ExpenseCategory.Household).Sum(x => x.TotalQepik);
        var biz = rows.Where(x => x.Category == ExpenseCategory.Business).Sum(x => x.TotalQepik);
        return Ok(new
        {
            rows = rows.Select(x => new
            {
                x.Id,
                category = x.Category.ToString(),
                x.Name,
                quantity = x.Quantity,
                unitPriceAzn = Money.FromQepik(x.UnitPriceQepik).ToAznString(),
                totalAzn = Money.FromQepik(x.TotalQepik).ToAznString(),
                spentAt = x.SpentAt.ToString("yyyy-MM-dd"),
                x.Note
            }),
            totals = new
            {
                householdAzn = Money.FromQepik(house).ToAznString(),
                businessAzn = Money.FromQepik(biz).ToAznString(),
                allAzn = Money.FromQepik(house + biz).ToAznString()
            }
        });
    });

    [HttpPost]
    public Task<IActionResult> Create(ExpDto dto) => RequireFactory(async fid =>
    {
        if (string.IsNullOrWhiteSpace(dto.Name)) return BadRequest(new { message = "Məhsul/xidmət adı məcburidir." });
        if (dto.Quantity <= 0) return BadRequest(new { message = "Say 0-dan böyük olmalıdır." });
        var cat = dto.Category == "Business" ? ExpenseCategory.Business : ExpenseCategory.Household;
        var unit = Money.FromAzn(dto.UnitPriceAzn).Qepik;
        var total = LedgerCalculator.LineTotal(unit, dto.Quantity);
        var e = new Expense
        {
            FactoryId = fid,
            Category = cat,
            Name = dto.Name.Trim(),
            Quantity = dto.Quantity,
            UnitPriceQepik = unit,
            TotalQepik = total,
            SpentAt = dto.SpentAt.Date,
            Note = dto.Note?.Trim() ?? ""
        };
        Db.Expenses.Add(e);
        await Db.SaveChangesAsync();
        return Ok(new { e.Id, totalAzn = Money.FromQepik(total).ToAznString() });
    });

    [HttpDelete("{id:int}")]
    public Task<IActionResult> Delete(int id) => RequireFactory(async fid =>
    {
        var e = await Db.Expenses.FirstOrDefaultAsync(x => x.Id == id && x.FactoryId == fid);
        if (e is null) return NotFound();
        Db.Expenses.Remove(e);
        await Db.SaveChangesAsync();
        return Ok(new { ok = true });
    });
}
