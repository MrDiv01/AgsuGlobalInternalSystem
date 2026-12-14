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
    public Task<IActionResult> List(DateTime? from, DateTime? to, string? q, string? status) => RequireFactory(async fid =>
    {
        var today = DateTime.Today;
        var query = Db.CustomerDeals.Where(x => x.FactoryId == fid);
        if (from is not null) query = query.Where(x => x.DealDate >= from.Value.Date);
        if (to is not null) query = query.Where(x => x.DealDate <= to.Value.Date);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(x =>
                x.CustomerName.Contains(term) || x.ProductName.Contains(term) ||
                x.Phone.Contains(term) || x.Email.Contains(term) ||
                x.Fin.Contains(term) || x.Serial.Contains(term));
        }
        if (status == "remaining") query = query.Where(x => x.RemainingQepik > 0);
        else if (status == "overdue") query = query.Where(x => x.RemainingQepik > 0 && x.DueDate.Date < today);
        else if (status == "paid") query = query.Where(x => x.RemainingQepik <= 0);

        var rows = await query.OrderByDescending(x => x.DealDate).ThenByDescending(x => x.Id).ToListAsync();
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

    [HttpGet("{id:int}")]
    public Task<IActionResult> Get(int id) => RequireFactory(async fid =>
    {
        var d = await Db.CustomerDeals.FirstOrDefaultAsync(x => x.Id == id && x.FactoryId == fid);
        return d is null ? NotFound() : Ok(Map(d));
    });

    [HttpPost]
    public Task<IActionResult> Create() => RequireFactory(async fid =>
    {
        var parsed = await ParseForm();
        if (parsed.Error is { } err) return err;
        var d = new CustomerDeal { FactoryId = fid };
        Apply(d, parsed);
        if (parsed.Invoice is { Length: > 0 })
            d.InvoicePath = await SaveUpload(parsed.Invoice, "invoices");
        if (parsed.IdCard is { Length: > 0 })
            d.IdCardPath = await SaveUpload(parsed.IdCard, "idcards");
        Db.CustomerDeals.Add(d);
        await Db.SaveChangesAsync();
        return Ok(Map(d));
    });

    [HttpPut("{id:int}")]
    public Task<IActionResult> Update(int id) => RequireFactory(async fid =>
    {
        var d = await Db.CustomerDeals.FirstOrDefaultAsync(x => x.Id == id && x.FactoryId == fid);
        if (d is null) return NotFound();
        var parsed = await ParseForm();
        if (parsed.Error is { } err) return err;
        var dueChanged = parsed.DueDate != d.DueDate.Date;
        Apply(d, parsed);
        if (parsed.Invoice is { Length: > 0 })
        {
            TryDeleteUpload(d.InvoicePath, "/uploads/invoices/");
            d.InvoicePath = await SaveUpload(parsed.Invoice, "invoices");
        }
        if (parsed.IdCard is { Length: > 0 })
        {
            TryDeleteUpload(d.IdCardPath, "/uploads/idcards/");
            d.IdCardPath = await SaveUpload(parsed.IdCard, "idcards");
        }
        if (d.RemainingQepik <= 0) d.ReminderSent = true;
        else if (dueChanged) d.ReminderSent = false;
        await Db.SaveChangesAsync();
        return Ok(Map(d));
    });

    [HttpDelete("{id:int}")]
    public Task<IActionResult> Delete(int id) => RequireFactory(async fid =>
    {
        var d = await Db.CustomerDeals.FirstOrDefaultAsync(x => x.Id == id && x.FactoryId == fid);
        if (d is null) return NotFound();
        TryDeleteUpload(d.InvoicePath, "/uploads/invoices/");
        TryDeleteUpload(d.IdCardPath, "/uploads/idcards/");
        Db.CustomerDeals.Remove(d);
        await Db.SaveChangesAsync();
        return Ok(new { ok = true });
    });

    private async Task<DealForm> ParseForm()
    {
        var form = await Request.ReadFormAsync();
        var customer = form["customerName"].ToString().Trim();
        var product = form["productName"].ToString().Trim();
        if (customer.Length == 0) return DealForm.Fail(BadRequest(new { message = "Müştəri adı məcburidir." }));
        if (!TryMoney(form["totalAzn"], out var totalQ))
            return DealForm.Fail(BadRequest(new { message = "Ümumi məbləğ yanlışdır." }));
        if (!TryMoney(form["officialPaidAzn"], out var offQ))
            return DealForm.Fail(BadRequest(new { message = "Rəsmi ödəniş yanlışdır." }));
        if (!TryMoney(form["unofficialPaidAzn"], out var unQ))
            return DealForm.Fail(BadRequest(new { message = "Qeyri-rəsmi ödəniş yanlışdır." }));
        if (!TryMoney(form["goodsValueAzn"], out var goodsQ))
            return DealForm.Fail(BadRequest(new { message = "Malın dəyəri yanlışdır." }));
        DateTime.TryParse(form["dealDate"], out var dealDate);
        DateTime.TryParse(form["dueDate"], out var dueDate);
        if (dealDate == default) dealDate = DateTime.Today;
        if (dueDate == default) dueDate = DateTime.Today.AddDays(7);
        return new DealForm
        {
            Customer = customer,
            Product = product,
            Phone = form["phone"].ToString().Trim(),
            Email = form["email"].ToString().Trim(),
            Fin = form["fin"].ToString().Trim().ToUpperInvariant(),
            Serial = form["serial"].ToString().Trim().ToUpperInvariant(),
            DealDate = dealDate.Date,
            DueDate = dueDate.Date,
            TotalQ = totalQ,
            OffQ = offQ,
            UnQ = unQ,
            GoodsQ = goodsQ,
            RemainingQ = LedgerCalculator.DebtRemaining(totalQ, offQ, unQ),
            Invoice = form.Files.GetFile("invoice"),
            IdCard = form.Files.GetFile("idCard")
        };
    }

    private static void Apply(CustomerDeal d, DealForm f)
    {
        d.DealDate = f.DealDate;
        d.DueDate = f.DueDate;
        d.CustomerName = f.Customer;
        d.ProductName = f.Product;
        d.Phone = f.Phone.Length > 40 ? f.Phone[..40] : f.Phone;
        d.Email = f.Email.Length > 180 ? f.Email[..180] : f.Email;
        d.Fin = f.Fin.Length > 7 ? f.Fin[..7] : f.Fin;
        d.Serial = f.Serial.Length > 40 ? f.Serial[..40] : f.Serial;
        d.TotalQepik = f.TotalQ;
        d.OfficialPaidQepik = f.OffQ;
        d.UnofficialPaidQepik = f.UnQ;
        d.GoodsValueQepik = f.GoodsQ;
        d.RemainingQepik = f.RemainingQ;
    }

    private static bool TryMoney(string? raw, out long qepik)
    {
        qepik = 0;
        if (!Money.TryFromAznString(raw, out var m) || m.Qepik < 0) return false;
        qepik = m.Qepik;
        return true;
    }

    private async Task<string> SaveUpload(IFormFile file, string folder)
    {
        var dir = Path.Combine(env.WebRootPath, "uploads", folder);
        Directory.CreateDirectory(dir);
        var name = $"{Guid.NewGuid():N}{Path.GetExtension(file.FileName)}";
        var full = Path.Combine(dir, name);
        await using var fs = System.IO.File.Create(full);
        await file.CopyToAsync(fs);
        return $"/uploads/{folder}/" + name;
    }

    private void TryDeleteUpload(string? path, string prefix)
    {
        if (string.IsNullOrWhiteSpace(path) || !path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return;
        var full = Path.Combine(env.WebRootPath, path.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
        if (System.IO.File.Exists(full)) System.IO.File.Delete(full);
    }

    private static object Map(CustomerDeal x) => new
    {
        x.Id,
        dealDate = x.DealDate.ToString("yyyy-MM-dd"),
        x.CustomerName,
        phone = x.Phone,
        email = x.Email,
        fin = x.Fin,
        serial = x.Serial,
        x.ProductName,
        x.InvoicePath,
        idCardPath = x.IdCardPath,
        totalAzn = Money.FromQepik(x.TotalQepik).ToAznString(),
        officialPaidAzn = Money.FromQepik(x.OfficialPaidQepik).ToAznString(),
        unofficialPaidAzn = Money.FromQepik(x.UnofficialPaidQepik).ToAznString(),
        goodsValueAzn = Money.FromQepik(x.GoodsValueQepik).ToAznString(),
        remainingAzn = Money.FromQepik(x.RemainingQepik).ToAznString(),
        dueDate = x.DueDate.ToString("yyyy-MM-dd"),
        overdue = x.RemainingQepik > 0 && x.DueDate.Date < DateTime.Today
    };

    private sealed class DealForm
    {
        public IActionResult? Error { get; private set; }
        public string Customer { get; set; } = "";
        public string Product { get; set; } = "";
        public DateTime DealDate { get; set; }
        public DateTime DueDate { get; set; }
        public long TotalQ { get; set; }
        public long OffQ { get; set; }
        public long UnQ { get; set; }
        public long GoodsQ { get; set; }
        public long RemainingQ { get; set; }
        public string Phone { get; set; } = "";
        public string Email { get; set; } = "";
        public string Fin { get; set; } = "";
        public string Serial { get; set; } = "";
        public IFormFile? Invoice { get; set; }
        public IFormFile? IdCard { get; set; }

        public static DealForm Fail(IActionResult err) => new() { Error = err };
    }
}
