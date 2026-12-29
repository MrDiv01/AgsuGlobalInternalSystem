using AgsuGlobalInternalSystem.Data;
using AgsuGlobalInternalSystem.Domain;
using AgsuGlobalInternalSystem.Finance;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AgsuGlobalInternalSystem.Controllers.Api;

[Route("api/payables")]
public class PayablesController(AppDbContext db, IWebHostEnvironment env) : FactoryApiController(db)
{
    [HttpGet]
    public Task<IActionResult> List(int? year, int? month) => RequireFactory(async fid =>
    {
        var q = Db.PayablePayments.Where(x => x.FactoryId == fid);
        if (year is > 0) q = q.Where(x => x.PaidAt.Year == year);
        if (month is >= 1 and <= 12) q = q.Where(x => x.PaidAt.Month == month);
        var rows = await q.OrderByDescending(x => x.PaidAt).ThenByDescending(x => x.Id).ToListAsync();
        var mapped = rows.Select(Map).ToList();
        return Ok(new
        {
            rows = mapped,
            totals = new
            {
                totalAzn = Money.FromQepik(rows.Sum(TotalQepik)).ToAznString(),
                cashAzn = Money.FromQepik(rows.Sum(x => x.CashQepik)).ToAznString(),
                bankAzn = Money.FromQepik(rows.Sum(x => x.BankQepik)).ToAznString(),
                paidAzn = Money.FromQepik(rows.Sum(x => x.CashQepik + x.BankQepik)).ToAznString(),
                remainingAzn = Money.FromQepik(rows.Sum(x => Math.Max(0, TotalQepik(x) - x.CashQepik - x.BankQepik))).ToAznString()
            }
        });
    });

    [HttpPost]
    [RequestSizeLimit(8_000_000)]
    public Task<IActionResult> Create([FromForm] PayIn dto) => RequireFactory(async fid =>
    {
        var parsed = Parse(dto);
        if (parsed.Error is not null) return BadRequest(new { message = parsed.Error });
        var row = new PayablePayment { FactoryId = fid };
        Apply(row, parsed);
        if (dto.Receipt is { Length: > 0 })
            row.ReceiptPath = await SaveUpload(dto.Receipt);
        Db.PayablePayments.Add(row);
        await Db.SaveChangesAsync();
        return Ok(Map(row));
    });

    [HttpPut("{id:int}")]
    [RequestSizeLimit(8_000_000)]
    public Task<IActionResult> Update(int id, [FromForm] PayIn dto) => RequireFactory(async fid =>
    {
        var row = await Db.PayablePayments.FirstOrDefaultAsync(x => x.Id == id && x.FactoryId == fid);
        if (row is null) return NotFound(new { message = "Ödəniş tapılmadı." });
        var parsed = Parse(dto);
        if (parsed.Error is not null) return BadRequest(new { message = parsed.Error });
        Apply(row, parsed);
        if (dto.Receipt is { Length: > 0 })
        {
            TryDeleteUpload(row.ReceiptPath);
            row.ReceiptPath = await SaveUpload(dto.Receipt);
        }
        await Db.SaveChangesAsync();
        return Ok(Map(row));
    });

    [HttpDelete("{id:int}")]
    public Task<IActionResult> Delete(int id) => RequireFactory(async fid =>
    {
        var row = await Db.PayablePayments.FirstOrDefaultAsync(x => x.Id == id && x.FactoryId == fid);
        if (row is null) return NotFound(new { message = "Ödəniş tapılmadı." });
        TryDeleteUpload(row.ReceiptPath);
        Db.PayablePayments.Remove(row);
        await Db.SaveChangesAsync();
        return Ok(new { ok = true });
    });

    private static Parsed Parse(PayIn dto)
    {
        if (string.IsNullOrWhiteSpace(dto.SupplierName))
            return new Parsed(Error: "Təchizatçı adı məcburidir.");
        if (string.IsNullOrWhiteSpace(dto.ProductName))
            return new Parsed(Error: "Malın adı məcburidir.");
        if (!Enum.TryParse<MaterialCategory>(dto.Category, true, out var cat))
            return new Parsed(Error: "Kateqoriya yanlışdır.");
        if (dto.Qty <= 0)
            return new Parsed(Error: "Say 0-dan böyük olmalıdır.");
        var unit = Money.FromAzn(dto.UnitPriceAzn).Qepik;
        var cash = Money.FromAzn(dto.CashAzn).Qepik;
        var bank = Money.FromAzn(dto.BankAzn).Qepik;
        if (cash < 0 || bank < 0 || unit < 0)
            return new Parsed(Error: "Məbləğ mənfi ola bilməz.");
        if (cash == 0 && bank == 0)
            return new Parsed(Error: "Əldən və ya bank ödənişi daxil edin.");
        return new Parsed(
            PaidAt: dto.PaidAt.Date,
            SupplierName: dto.SupplierName.Trim(),
            Category: cat,
            ProductName: dto.ProductName.Trim(),
            Qty: dto.Qty,
            Unit: unit,
            Cash: cash,
            Bank: bank,
            Note: dto.Note?.Trim() ?? "");
    }

    private static void Apply(PayablePayment row, Parsed p)
    {
        row.PaidAt = p.PaidAt;
        row.SupplierName = p.SupplierName;
        row.Category = p.Category;
        row.ProductName = p.ProductName;
        row.Qty = p.Qty;
        row.UnitPriceQepik = p.Unit;
        row.CashQepik = p.Cash;
        row.BankQepik = p.Bank;
        row.Note = p.Note;
    }

    private static long TotalQepik(PayablePayment x) => LedgerCalculator.LineTotal(x.UnitPriceQepik, x.Qty);

    private static object Map(PayablePayment x)
    {
        var total = TotalQepik(x);
        var paid = x.CashQepik + x.BankQepik;
        var remain = Math.Max(0, total - paid);
        return new
        {
            x.Id,
            paidAt = x.PaidAt.ToString("yyyy-MM-dd"),
            x.SupplierName,
            category = x.Category.ToString(),
            x.ProductName,
            qty = x.Qty,
            unitPriceAzn = Money.FromQepik(x.UnitPriceQepik).ToAznString(),
            totalAzn = Money.FromQepik(total).ToAznString(),
            cashAzn = Money.FromQepik(x.CashQepik).ToAznString(),
            bankAzn = Money.FromQepik(x.BankQepik).ToAznString(),
            paidAzn = Money.FromQepik(paid).ToAznString(),
            remainingAzn = Money.FromQepik(remain).ToAznString(),
            x.ReceiptPath,
            x.Note
        };
    }

    private async Task<string> SaveUpload(IFormFile file)
    {
        var dir = Path.Combine(env.WebRootPath, "uploads", "receipts");
        Directory.CreateDirectory(dir);
        var ext = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(ext)) ext = ".jpg";
        var name = $"{Guid.NewGuid():N}{ext}";
        var full = Path.Combine(dir, name);
        await using var fs = System.IO.File.Create(full);
        await file.CopyToAsync(fs);
        return "/uploads/receipts/" + name;
    }

    private void TryDeleteUpload(string? path)
    {
        const string prefix = "/uploads/receipts/";
        if (string.IsNullOrWhiteSpace(path) || !path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return;
        var full = Path.Combine(env.WebRootPath, path.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
        if (System.IO.File.Exists(full)) System.IO.File.Delete(full);
    }

    public class PayIn
    {
        public DateTime PaidAt { get; set; }
        public string? SupplierName { get; set; }
        public string? Category { get; set; }
        public string? ProductName { get; set; }
        public decimal Qty { get; set; }
        public decimal UnitPriceAzn { get; set; }
        public decimal CashAzn { get; set; }
        public decimal BankAzn { get; set; }
        public string? Note { get; set; }
        public IFormFile? Receipt { get; set; }
    }

    private readonly record struct Parsed(
        DateTime PaidAt = default,
        string SupplierName = "",
        MaterialCategory Category = MaterialCategory.Bottle,
        string ProductName = "",
        decimal Qty = 0,
        long Unit = 0,
        long Cash = 0,
        long Bank = 0,
        string Note = "",
        string? Error = null);
}
