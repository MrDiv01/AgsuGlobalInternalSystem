using AgsuGlobalInternalSystem.Data;
using AgsuGlobalInternalSystem.Domain;
using AgsuGlobalInternalSystem.Finance;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AgsuGlobalInternalSystem.Controllers.Api;

[Route("api/customers")]
public class CustomersController(AppDbContext db, IWebHostEnvironment env) : FactoryApiController(db)
{
    [HttpGet]
    public Task<IActionResult> List() => RequireFactory(async fid =>
    {
        var rows = await Db.CustomerDeals.Where(x => x.FactoryId == fid)
            .OrderByDescending(x => x.DealDate).ThenByDescending(x => x.Id).ToListAsync();
        var debt = rows.Sum(x => x.RemainingQepik);
        var total = rows.Sum(x => x.TotalQepik);
        return Ok(new
        {
            rows = rows.Select(Map),
            totals = new
            {
                totalAzn = Money.FromQepik(total).ToAznString(),
                remainingAzn = Money.FromQepik(debt).ToAznString()
            }
        });
    });

    [HttpPost]
    public Task<IActionResult> Create() => RequireFactory(async fid =>
    {
        var form = await Request.ReadFormAsync();
        var customer = form["customerName"].ToString().Trim();
        var product = form["productName"].ToString().Trim();
        if (customer.Length == 0) return BadRequest(new { message = "Müştəri adı məcburidir." });
        if (!decimal.TryParse(form["totalAzn"].ToString().Replace(',', '.'), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var totalAzn))
            return BadRequest(new { message = "Ümumi məbləğ yanlışdır." });
        decimal.TryParse(form["officialPaidAzn"].ToString().Replace(',', '.'), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var off);
        decimal.TryParse(form["unofficialPaidAzn"].ToString().Replace(',', '.'), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var unoff);
        decimal.TryParse(form["goodsValueAzn"].ToString().Replace(',', '.'), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var goods);
        DateTime.TryParse(form["dealDate"], out var dealDate);
        DateTime.TryParse(form["dueDate"], out var dueDate);
        if (dealDate == default) dealDate = DateTime.Today;
        if (dueDate == default) dueDate = DateTime.Today.AddDays(7);

        var totalQ = Money.FromAzn(totalAzn).Qepik;
        var offQ = Money.FromAzn(off).Qepik;
        var unQ = Money.FromAzn(unoff).Qepik;
        var rem = LedgerCalculator.DebtRemaining(totalQ, offQ, unQ);

        string? path = null;
        var file = form.Files.GetFile("invoice");
        if (file is { Length: > 0 })
        {
            var dir = Path.Combine(env.WebRootPath, "uploads", "invoices");
            Directory.CreateDirectory(dir);
            var name = $"{Guid.NewGuid():N}{Path.GetExtension(file.FileName)}";
            var full = Path.Combine(dir, name);
            await using var fs = System.IO.File.Create(full);
            await file.CopyToAsync(fs);
            path = "/uploads/invoices/" + name;
        }

        var d = new CustomerDeal
        {
            FactoryId = fid,
            DealDate = dealDate.Date,
            CustomerName = customer,
            ProductName = product,
            InvoicePath = path,
            TotalQepik = totalQ,
            OfficialPaidQepik = offQ,
            UnofficialPaidQepik = unQ,
            GoodsValueQepik = Money.FromAzn(goods).Qepik,
            RemainingQepik = rem,
            DueDate = dueDate.Date
        };
        Db.CustomerDeals.Add(d);
        await Db.SaveChangesAsync();
        return Ok(new { d.Id, remainingAzn = Money.FromQepik(rem).ToAznString() });
    });

    [HttpDelete("{id:int}")]
    public Task<IActionResult> Delete(int id) => RequireFactory(async fid =>
    {
        var d = await Db.CustomerDeals.FirstOrDefaultAsync(x => x.Id == id && x.FactoryId == fid);
        if (d is null) return NotFound();
        Db.CustomerDeals.Remove(d);
        await Db.SaveChangesAsync();
        return Ok(new { ok = true });
    });

    private static object Map(CustomerDeal x) => new
    {
        x.Id,
        dealDate = x.DealDate.ToString("yyyy-MM-dd"),
        x.CustomerName,
        x.ProductName,
        x.InvoicePath,
        totalAzn = Money.FromQepik(x.TotalQepik).ToAznString(),
        officialPaidAzn = Money.FromQepik(x.OfficialPaidQepik).ToAznString(),
        unofficialPaidAzn = Money.FromQepik(x.UnofficialPaidQepik).ToAznString(),
        goodsValueAzn = Money.FromQepik(x.GoodsValueQepik).ToAznString(),
        remainingAzn = Money.FromQepik(x.RemainingQepik).ToAznString(),
        dueDate = x.DueDate.ToString("yyyy-MM-dd"),
        overdue = x.RemainingQepik > 0 && x.DueDate.Date < DateTime.Today
    };
}
