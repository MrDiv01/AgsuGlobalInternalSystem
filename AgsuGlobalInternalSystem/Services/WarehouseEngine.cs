using AgsuGlobalInternalSystem.Data;
using AgsuGlobalInternalSystem.Domain;
using AgsuGlobalInternalSystem.Finance;
using Microsoft.EntityFrameworkCore;

namespace AgsuGlobalInternalSystem.Services;

public record MaterialNeed(int? StockId, MaterialCategory Category, string Name, decimal Qty);

public class WarehouseEngine(AppDbContext db, MailService mail)
{
    public async Task<RawStock> ReceiveAsync(
        int factoryId, int? partyId, MaterialCategory cat, string manufacturer, string name,
        string boxName, decimal innerCount, string volume, decimal qty, decimal damageQty,
        decimal unitAzn, decimal minQty, DateTime at)
    {
        if (cat != MaterialCategory.Excise && partyId is null)
            throw new InvalidOperationException("Xammal mütləq müştəriyə bağlanmalıdır.");
        if (qty <= 0) throw new InvalidOperationException("Say 0-dan böyük olmalıdır.");
        var usable = LedgerCalculator.UsableQty(qty, damageQty);
        var pct = LedgerCalculator.DamagePercent(qty, damageQty);
        var price = Money.FromAzn(unitAzn).Qepik;
        name = name.Trim();
        boxName = boxName.Trim();

        var stock = await db.RawStocks.FirstOrDefaultAsync(s =>
            s.FactoryId == factoryId && s.PartyId == partyId && s.Category == cat &&
            s.Name == name && s.BoxName == boxName);

        if (stock is null)
        {
            stock = new RawStock
            {
                FactoryId = factoryId,
                PartyId = partyId,
                Category = cat,
                Name = name,
                BoxName = boxName
            };
            db.RawStocks.Add(stock);
        }

        stock.Manufacturer = manufacturer.Trim();
        stock.InnerCount = innerCount;
        stock.Volume = volume.Trim();
        stock.UnitPriceQepik = price;
        stock.MinQty = minQty;
        stock.Qty += usable;
        if (stock.Qty > stock.MinQty) stock.AlertSent = false;

        db.StockMoves.Add(new StockMove
        {
            FactoryId = factoryId,
            Stock = stock,
            Type = StockMoveType.Receipt,
            Qty = usable,
            DamageQty = damageQty,
            DamagePercent = pct,
            At = at.Date,
            Note = $"Gələn {qty}, zərər {damageQty} ({pct}%)"
        });
        await db.SaveChangesAsync();
        await MaybeAlert(stock);
        return stock;
    }

    public async Task<(ProductionOrder Order, List<WarehouseLoan> Loans)> ProduceAsync(
        int factoryId, int partyId, string productName, decimal outputQty, List<MaterialNeed> needs, DateTime at)
    {
        if (outputQty <= 0) throw new InvalidOperationException("İstehsal sayı yanlışdır.");
        if (needs.Count == 0) throw new InvalidOperationException("Xammal seçin.");
        await using var tx = await db.Database.BeginTransactionAsync();

        var order = new ProductionOrder
        {
            FactoryId = factoryId,
            PartyId = partyId,
            ProductName = productName.Trim(),
            OutputQty = outputQty,
            At = at.Date
        };
        db.ProductionOrders.Add(order);

        var loans = new List<WarehouseLoan>();
        foreach (var need in needs)
        {
            if (need.Qty <= 0) throw new InvalidOperationException("Xammal sayı yanlışdır.");
            var remaining = need.Qty;
            List<RawStock> pool;
            if (need.StockId is > 0)
            {
                var one = await db.RawStocks.FirstOrDefaultAsync(s => s.Id == need.StockId && s.FactoryId == factoryId)
                    ?? throw new InvalidOperationException("Stok tapılmadı.");
                pool = await db.RawStocks.Where(s => s.FactoryId == factoryId && s.Category == one.Category && s.Name == one.Name)
                    .OrderBy(s => s.PartyId == partyId ? 0 : 1).ThenBy(s => s.Id).ToListAsync();
            }
            else
            {
                pool = await db.RawStocks.Where(s => s.FactoryId == factoryId && s.Category == need.Category && s.Name == need.Name)
                    .OrderBy(s => s.PartyId == partyId ? 0 : 1).ThenBy(s => s.Id).ToListAsync();
            }

            var own = pool.Where(s => s.PartyId == partyId && s.Qty > 0).ToList();
            remaining = Deduct(factoryId, own, remaining, at, "İstehsalat məxarici");

            if (remaining > 0)
            {
                var others = pool.Where(s => s.PartyId != partyId && s.PartyId != null && s.Qty > 0).ToList();
                foreach (var s in others)
                {
                    if (remaining <= 0) break;
                    var take = remaining < s.Qty ? remaining : s.Qty;
                    s.Qty -= take;
                    remaining -= take;
                    db.StockMoves.Add(new StockMove
                    {
                        FactoryId = factoryId,
                        StockId = s.Id,
                        Type = StockMoveType.Issue,
                        Qty = take,
                        At = at.Date,
                        Note = "Anbar borcu ilə məxaric"
                    });
                    var loan = new WarehouseLoan
                    {
                        FactoryId = factoryId,
                        BorrowerPartyId = partyId,
                        LenderPartyId = s.PartyId!.Value,
                        Category = s.Category,
                        MaterialName = s.Name,
                        Qty = take,
                        OpenQty = take,
                        At = at.Date
                    };
                    db.WarehouseLoans.Add(loan);
                    loans.Add(loan);
                }
            }

            if (remaining > 0)
                throw new InvalidOperationException($"'{need.Name}' üçün anbarda kifayət qədər xammal yoxdur. Çatışmayan: {remaining}");
        }

        await db.SaveChangesAsync();
        await tx.CommitAsync();
        foreach (var s in await db.RawStocks.Where(x => x.FactoryId == factoryId).ToListAsync())
            await MaybeAlert(s);
        return (order, loans);
    }

    public async Task ReturnAsync(int factoryId, int stockId, decimal qty, DateTime at)
    {
        if (qty <= 0) throw new InvalidOperationException("Qaytarılan say yanlışdır.");
        var stock = await db.RawStocks.FirstOrDefaultAsync(s => s.Id == stockId && s.FactoryId == factoryId)
            ?? throw new InvalidOperationException("Mal tapılmadı.");
        var open = await OpenIssueQty(factoryId, stockId);
        if (qty > open) throw new InvalidOperationException($"Açıq məxaric {open} ədəddir, {qty} qaytarıla bilməz.");
        stock.Qty += qty;
        if (stock.Qty > stock.MinQty) stock.AlertSent = false;
        db.StockMoves.Add(new StockMove
        {
            FactoryId = factoryId,
            StockId = stock.Id,
            Type = StockMoveType.Return,
            Qty = qty,
            At = at.Date,
            Note = "İstehsalatdan qaytarılma"
        });
        await db.SaveChangesAsync();
    }

    public async Task<FinishedStock> ReceiveFinishedAsync(int factoryId, int partyId, string name, decimal qty, DateTime at)
    {
        if (qty <= 0) throw new InvalidOperationException("Say yanlışdır.");
        name = name.Trim();
        var fs = await db.FinishedStocks.FirstOrDefaultAsync(x => x.FactoryId == factoryId && x.PartyId == partyId && x.Name == name);
        if (fs is null)
        {
            fs = new FinishedStock { FactoryId = factoryId, PartyId = partyId, Name = name };
            db.FinishedStocks.Add(fs);
        }
        fs.Qty += qty;
        db.StockMoves.Add(new StockMove
        {
            FactoryId = factoryId,
            Type = StockMoveType.FinishedIn,
            Qty = qty,
            At = at.Date,
            Note = $"{name} / party {partyId}"
        });
        await db.SaveChangesAsync();
        return fs;
    }

    public async Task SellAsync(int factoryId, int finishedId, decimal qty, DateTime at)
    {
        if (qty <= 0) throw new InvalidOperationException("Satış sayı yanlışdır.");
        var fs = await db.FinishedStocks.FirstOrDefaultAsync(x => x.Id == finishedId && x.FactoryId == factoryId)
            ?? throw new InvalidOperationException("Hazır məhsul tapılmadı.");
        if (fs.Qty < qty) throw new InvalidOperationException($"Stokda yalnız {fs.Qty} ədəd var.");
        fs.Qty -= qty;
        db.StockMoves.Add(new StockMove
        {
            FactoryId = factoryId,
            FinishedId = fs.Id,
            Type = StockMoveType.Sale,
            Qty = qty,
            At = at.Date,
            Note = "Satış"
        });
        await db.SaveChangesAsync();
    }

    public async Task<decimal> OpenIssueQty(int factoryId, int stockId)
    {
        var issued = await db.StockMoves.Where(m => m.FactoryId == factoryId && m.StockId == stockId && m.Type == StockMoveType.Issue)
            .SumAsync(m => (decimal?)m.Qty) ?? 0;
        var returned = await db.StockMoves.Where(m => m.FactoryId == factoryId && m.StockId == stockId && m.Type == StockMoveType.Return)
            .SumAsync(m => (decimal?)m.Qty) ?? 0;
        return issued - returned;
    }

    private decimal Deduct(int factoryId, List<RawStock> own, decimal remaining, DateTime at, string note)
    {
        foreach (var s in own)
        {
            if (remaining <= 0) break;
            var take = remaining < s.Qty ? remaining : s.Qty;
            if (take <= 0) continue;
            s.Qty -= take;
            remaining -= take;
            db.StockMoves.Add(new StockMove
            {
                FactoryId = factoryId,
                StockId = s.Id,
                Type = StockMoveType.Issue,
                Qty = take,
                At = at.Date,
                Note = note
            });
        }
        return remaining;
    }

    private async Task MaybeAlert(RawStock stock)
    {
        if (stock.MinQty <= 0 || stock.Qty > stock.MinQty || stock.AlertSent) return;
        var admins = await db.Users.Where(u => u.IsActive && u.Role == UserRole.Admin).Select(u => u.Email).ToListAsync();
        var body = $"<p>Bu mal azalıb, yenidən sifariş vermək lazımdır.</p><p><b>{stock.Name}</b> — qalıq: {stock.Qty}, minimum: {stock.MinQty}</p>";
        foreach (var to in admins)
            await mail.SendAsync(to, $"Minimum stok: {stock.Name}", body);
        stock.AlertSent = true;
        await db.SaveChangesAsync();
    }
}
