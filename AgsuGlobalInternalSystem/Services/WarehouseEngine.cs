using AgsuGlobalInternalSystem.Data;
using AgsuGlobalInternalSystem.Domain;
using AgsuGlobalInternalSystem.Finance;
using Microsoft.EntityFrameworkCore;

namespace AgsuGlobalInternalSystem.Services;

public record MaterialNeed(int? StockId, MaterialCategory Category, string Name, decimal Qty, bool FromFactoryDebt = false);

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

    public async Task<RawStock> UpdateAsync(
        int factoryId, int id, int? partyId, MaterialCategory cat, string manufacturer, string name,
        string boxName, decimal innerCount, string volume, decimal qty, decimal damageQty,
        decimal unitAzn, decimal minQty, DateTime at)
    {
        var stock = await db.RawStocks.FirstOrDefaultAsync(s => s.Id == id && s.FactoryId == factoryId)
            ?? throw new InvalidOperationException("Mal tapılmadı.");
        if (cat != MaterialCategory.Excise && partyId is null)
            throw new InvalidOperationException("Xammal mütləq müştəriyə bağlanmalıdır.");
        if (qty <= 0) throw new InvalidOperationException("Say 0-dan böyük olmalıdır.");
        var usable = LedgerCalculator.UsableQty(qty, damageQty);
        var pct = LedgerCalculator.DamagePercent(qty, damageQty);
        name = name.Trim();
        boxName = boxName.Trim();
        if (string.IsNullOrWhiteSpace(name)) throw new InvalidOperationException("Ad məcburidir.");

        var clash = await db.RawStocks.AnyAsync(s =>
            s.FactoryId == factoryId && s.Id != id && s.PartyId == partyId && s.Category == cat &&
            s.Name == name && s.BoxName == boxName);
        if (clash) throw new InvalidOperationException("Bu mal artıq anbarda var.");

        stock.PartyId = cat == MaterialCategory.Excise ? null : partyId;
        stock.Category = cat;
        stock.Manufacturer = manufacturer.Trim();
        stock.Name = name;
        stock.BoxName = cat == MaterialCategory.Box ? boxName : "";
        stock.InnerCount = cat == MaterialCategory.Box ? innerCount : 0;
        stock.Volume = volume.Trim();
        stock.UnitPriceQepik = cat == MaterialCategory.Excise ? 0 : Money.FromAzn(unitAzn).Qepik;
        stock.MinQty = minQty;

        var recs = await db.StockMoves
            .Where(m => m.FactoryId == factoryId && m.StockId == id && m.Type == StockMoveType.Receipt)
            .OrderBy(m => m.At).ThenBy(m => m.Id)
            .ToListAsync();
        var oldUsable = recs.Sum(m => m.Qty);
        var issued = oldUsable - stock.Qty;
        if (issued < 0) issued = 0;
        stock.Qty = usable - issued;
        if (stock.Qty < 0)
            throw new InvalidOperationException("Düzəlişdən sonra anbar qalığı mənfi olur.");
        if (stock.Qty > stock.MinQty) stock.AlertSent = false;

        if (recs.Count == 0)
        {
            db.StockMoves.Add(new StockMove
            {
                FactoryId = factoryId,
                StockId = stock.Id,
                Type = StockMoveType.Receipt,
                Qty = usable,
                DamageQty = damageQty,
                DamagePercent = pct,
                At = at.Date,
                Note = $"Gələn {qty}, zərər {damageQty} ({pct}%)"
            });
        }
        else
        {
            for (var i = 0; i < recs.Count - 1; i++)
            {
                recs[i].Qty = 0;
                recs[i].DamageQty = 0;
                recs[i].DamagePercent = 0;
            }
            var last = recs[^1];
            last.Qty = usable;
            last.DamageQty = damageQty;
            last.DamagePercent = pct;
            last.At = at.Date;
            last.Note = $"Gələn {qty}, zərər {damageQty} ({pct}%)";
        }

        await db.SaveChangesAsync();
        await MaybeAlert(stock);
        return stock;
    }

    public async Task DeleteAsync(int factoryId, int id)
    {
        var stock = await db.RawStocks.FirstOrDefaultAsync(s => s.Id == id && s.FactoryId == factoryId)
            ?? throw new InvalidOperationException("Mal tapılmadı.");
        var open = await OpenIssueQty(factoryId, id);
        if (open > 0)
            throw new InvalidOperationException($"Bu malın açıq məxarici {open} ədəddir, əvvəlcə istehsalatı bağlayın və ya borcu qaytarın.");
        var hasLoan = await db.WarehouseLoans.AnyAsync(x =>
            x.FactoryId == factoryId && x.OpenQty > 0 && x.MaterialName == stock.Name &&
            x.Category == stock.Category && (x.LenderPartyId == stock.PartyId || x.BorrowerPartyId == stock.PartyId));
        if (hasLoan) throw new InvalidOperationException("Bu mal üzrə açıq anbar borcu var.");

        var moves = await db.StockMoves.Where(m => m.StockId == id).ToListAsync();
        db.StockMoves.RemoveRange(moves);
        db.RawStocks.Remove(stock);
        await db.SaveChangesAsync();
    }

    public async Task<(ProductionOrder Order, List<WarehouseLoan> Loans)> ProduceAsync(
        int factoryId, int partyId, string productName, List<MaterialNeed> needs, DateTime at)
    {
        if (string.IsNullOrWhiteSpace(productName)) throw new InvalidOperationException("Malın adı məcburidir.");
        if (needs.Count == 0) throw new InvalidOperationException("Xammal seçin.");
        await using var tx = await db.Database.BeginTransactionAsync();

        var order = new ProductionOrder
        {
            FactoryId = factoryId,
            PartyId = partyId,
            ProductName = productName.Trim(),
            OutputQty = 0,
            At = at.Date,
            IsCompleted = false
        };
        db.ProductionOrders.Add(order);
        await db.SaveChangesAsync();
        var loans = await ApplyMaterialsAsync(factoryId, order, needs, at);
        await tx.CommitAsync();
        foreach (var s in await db.RawStocks.Where(x => x.FactoryId == factoryId).ToListAsync())
            await MaybeAlert(s);
        return (order, loans);
    }

    public async Task<(ProductionOrder Order, List<WarehouseLoan> Loans)> UpdateProductionAsync(
        int factoryId, int id, int partyId, string productName, List<MaterialNeed> needs, DateTime at)
    {
        if (string.IsNullOrWhiteSpace(productName)) throw new InvalidOperationException("Malın adı məcburidir.");
        if (needs.Count == 0) throw new InvalidOperationException("Xammal seçin.");
        await using var tx = await db.Database.BeginTransactionAsync();
        var order = await db.ProductionOrders.Include(x => x.Party)
            .FirstOrDefaultAsync(x => x.Id == id && x.FactoryId == factoryId)
            ?? throw new InvalidOperationException("İstehsalat tapılmadı.");
        if (order.IsCompleted)
            throw new InvalidOperationException("Qəbul edilmiş istehsalatı dəyişmək olmaz.");
        await ReverseProductionEffectsAsync(factoryId, order);
        order.PartyId = partyId;
        order.ProductName = productName.Trim();
        order.OutputQty = 0;
        order.At = at.Date;
        await db.SaveChangesAsync();
        var loans = await ApplyMaterialsAsync(factoryId, order, needs, at);
        await tx.CommitAsync();
        foreach (var s in await db.RawStocks.Where(x => x.FactoryId == factoryId).ToListAsync())
            await MaybeAlert(s);
        return (order, loans);
    }

    public async Task DeleteProductionAsync(int factoryId, int id)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var order = await db.ProductionOrders.Include(x => x.Party)
            .FirstOrDefaultAsync(x => x.Id == id && x.FactoryId == factoryId)
            ?? throw new InvalidOperationException("İstehsalat tapılmadı.");
        if (order.IsCompleted)
            throw new InvalidOperationException("Qəbul edilmiş istehsalatı silmək olmaz.");
        await ReverseProductionEffectsAsync(factoryId, order);
        db.ProductionOrders.Remove(order);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    public async Task<List<StockMove>> LoadProductionMovesAsync(int factoryId, ProductionOrder order)
    {
        var partyName = order.Party?.Name
            ?? (await db.Parties.FirstOrDefaultAsync(p => p.Id == order.PartyId))?.Name
            ?? "";
        var prodNote = $"İstehsalat — {order.ProductName} ({partyName})";
        var loanNote = $"Borca verildi — {partyName} / {order.ProductName}";
        return await db.StockMoves.Where(m => m.FactoryId == factoryId && (
            (m.Type == StockMoveType.DebtUse && m.ProductionOrderId == order.Id) ||
            (m.Type == StockMoveType.Issue && (
                m.ProductionOrderId == order.Id ||
                (m.ProductionOrderId == null && m.At == order.At.Date && (m.Note == prodNote || m.Note == loanNote))
            ))
        )).ToListAsync();
    }

    public async Task ReturnAsync(int factoryId, int stockId, decimal qty, DateTime at)
    {
        if (qty <= 0) throw new InvalidOperationException("Qaytarılan say yanlışdır.");
        var stock = await db.RawStocks.FirstOrDefaultAsync(s => s.Id == stockId && s.FactoryId == factoryId)
            ?? throw new InvalidOperationException("Mal tapılmadı.");
        var open = await FactoryDebtQty(factoryId, stockId);
        if (qty > open) throw new InvalidOperationException($"Zavod borcu {open} ədəddir, {qty} qaytarıla bilməz.");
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

    public record MaterialUsage(int MoveId, decimal UsedQty);

    public async Task<FinishedStock> ReceiveFromProductionAsync(
        int factoryId, int productionOrderId, decimal qty, DateTime at, List<MaterialUsage> usage)
    {
        if (qty <= 0) throw new InvalidOperationException("Say yanlışdır.");
        await using var tx = await db.Database.BeginTransactionAsync();
        var order = await db.ProductionOrders.Include(x => x.Party)
            .FirstOrDefaultAsync(x => x.Id == productionOrderId && x.FactoryId == factoryId)
            ?? throw new InvalidOperationException("İstehsalat tapılmadı.");
        if (order.IsCompleted)
            throw new InvalidOperationException("Bu istehsalat artıq qəbul edilib.");

        var moves = await LoadProductionMovesAsync(factoryId, order);
        if (moves.Count == 0)
            throw new InvalidOperationException("Bu istehsalata göndərilmiş xammal tapılmadı.");

        var usedByMove = usage.ToDictionary(x => x.MoveId, x => x.UsedQty);
        foreach (var m in moves)
        {
            var used = usedByMove.TryGetValue(m.Id, out var u) ? u : m.Qty;
            if (used < 0) throw new InvalidOperationException("İstifadə olunan say 0-dan kiçik ola bilməz.");
            if (used - m.Qty > 0.0001m)
                throw new InvalidOperationException($"İstifadə olunan say göndərilən saydan çox ola bilməz ({m.Qty}).");
            m.UsedQty = used;
        }

        var name = order.ProductName.Trim();
        var fs = await db.FinishedStocks.FirstOrDefaultAsync(x =>
            x.FactoryId == factoryId && x.PartyId == order.PartyId && x.Name == name);
        if (fs is null)
        {
            fs = new FinishedStock { FactoryId = factoryId, PartyId = order.PartyId, Name = name };
            db.FinishedStocks.Add(fs);
            await db.SaveChangesAsync();
        }
        fs.Qty += qty;
        db.StockMoves.Add(new StockMove
        {
            FactoryId = factoryId,
            FinishedId = fs.Id,
            Type = StockMoveType.FinishedIn,
            Qty = qty,
            At = at.Date,
            Note = $"{name} / {order.Party.Name}",
            ProductionOrderId = order.Id
        });

        order.OutputQty = qty;
        order.IsCompleted = true;
        order.CompletedAt = at.Date;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return fs;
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
            await db.SaveChangesAsync();
        }
        fs.Qty += qty;
        db.StockMoves.Add(new StockMove
        {
            FactoryId = factoryId,
            FinishedId = fs.Id,
            Type = StockMoveType.FinishedIn,
            Qty = qty,
            At = at.Date,
            Note = $"{name} / party {partyId}"
        });
        await db.SaveChangesAsync();
        return fs;
    }

    public async Task<FinishedStock> UpdateFinishedAsync(int factoryId, int id, int partyId, string name, decimal qty)
    {
        if (qty < 0) throw new InvalidOperationException("Say 0-dan kiçik ola bilməz.");
        name = name.Trim();
        if (string.IsNullOrWhiteSpace(name)) throw new InvalidOperationException("Ad məcburidir.");
        var fs = await db.FinishedStocks.FirstOrDefaultAsync(x => x.Id == id && x.FactoryId == factoryId)
            ?? throw new InvalidOperationException("Hazır məhsul tapılmadı.");
        var clash = await db.FinishedStocks.AnyAsync(x =>
            x.FactoryId == factoryId && x.Id != id && x.PartyId == partyId && x.Name == name);
        if (clash) throw new InvalidOperationException("Bu hazır məhsul artıq var.");
        fs.PartyId = partyId;
        fs.Name = name;
        fs.Qty = qty;
        await db.SaveChangesAsync();
        return fs;
    }

    public async Task DeleteFinishedAsync(int factoryId, int id)
    {
        var fs = await db.FinishedStocks.FirstOrDefaultAsync(x => x.Id == id && x.FactoryId == factoryId)
            ?? throw new InvalidOperationException("Hazır məhsul tapılmadı.");
        var hasSales = await db.StockMoves.AnyAsync(m => m.FactoryId == factoryId && m.FinishedId == id && m.Type == StockMoveType.Sale);
        if (hasSales) throw new InvalidOperationException("Bu məhsulun satışı var, əvvəlcə satışları silin.");
        var ins = await db.StockMoves.Where(m => m.FinishedId == id && m.Type == StockMoveType.FinishedIn).ToListAsync();
        db.StockMoves.RemoveRange(ins);
        db.FinishedStocks.Remove(fs);
        await db.SaveChangesAsync();
    }

    public async Task SellAsync(int factoryId, int finishedId, decimal qty, DateTime at, string? note = null)
    {
        if (qty <= 0) throw new InvalidOperationException("Satış sayı yanlışdır.");
        var fs = await db.FinishedStocks.Include(x => x.Party).FirstOrDefaultAsync(x => x.Id == finishedId && x.FactoryId == factoryId)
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
            Note = string.IsNullOrWhiteSpace(note) ? $"Satış — {fs.Name} ({fs.Party.Name})" : note.Trim()
        });
        await db.SaveChangesAsync();
    }

    public async Task UpdateSaleAsync(int factoryId, int moveId, decimal qty, DateTime at, string? note)
    {
        if (qty <= 0) throw new InvalidOperationException("Satış sayı yanlışdır.");
        var m = await db.StockMoves.FirstOrDefaultAsync(x => x.Id == moveId && x.FactoryId == factoryId && x.Type == StockMoveType.Sale)
            ?? throw new InvalidOperationException("Satış tapılmadı.");
        var fs = await db.FinishedStocks.FirstOrDefaultAsync(x => x.Id == m.FinishedId && x.FactoryId == factoryId)
            ?? throw new InvalidOperationException("Hazır məhsul tapılmadı.");
        var delta = qty - m.Qty;
        if (delta > 0 && fs.Qty < delta) throw new InvalidOperationException($"Stokda yalnız {fs.Qty} ədəd var.");
        fs.Qty -= delta;
        m.Qty = qty;
        m.At = at.Date;
        if (note is not null) m.Note = note.Trim();
        await db.SaveChangesAsync();
    }

    public async Task DeleteSaleAsync(int factoryId, int moveId)
    {
        var m = await db.StockMoves.FirstOrDefaultAsync(x => x.Id == moveId && x.FactoryId == factoryId && x.Type == StockMoveType.Sale)
            ?? throw new InvalidOperationException("Satış tapılmadı.");
        if (m.FinishedId is int fid)
        {
            var fs = await db.FinishedStocks.FirstOrDefaultAsync(x => x.Id == fid && x.FactoryId == factoryId);
            if (fs is not null) fs.Qty += m.Qty;
        }
        db.StockMoves.Remove(m);
        await db.SaveChangesAsync();
    }

    public async Task UpdateReturnAsync(int factoryId, int moveId, int stockId, decimal qty, DateTime at)
    {
        var m = await db.StockMoves.FirstOrDefaultAsync(x => x.Id == moveId && x.FactoryId == factoryId && x.Type == StockMoveType.Return)
            ?? throw new InvalidOperationException("Qaytarılma tapılmadı.");
        var oldStock = await db.RawStocks.FirstOrDefaultAsync(s => s.Id == m.StockId && s.FactoryId == factoryId)
            ?? throw new InvalidOperationException("Mal tapılmadı.");
        if (oldStock.Qty < m.Qty) throw new InvalidOperationException("Anbarda qaytarılan qədər qalıq yoxdur.");
        oldStock.Qty -= m.Qty;
        m.StockId = null;
        await db.SaveChangesAsync();
        try
        {
            await ReturnAsync(factoryId, stockId, qty, at);
            db.StockMoves.Remove(m);
            await db.SaveChangesAsync();
        }
        catch
        {
            oldStock.Qty += m.Qty;
            m.StockId = oldStock.Id;
            await db.SaveChangesAsync();
            throw;
        }
    }

    public async Task DeleteReturnAsync(int factoryId, int moveId)
    {
        var m = await db.StockMoves.FirstOrDefaultAsync(x => x.Id == moveId && x.FactoryId == factoryId && x.Type == StockMoveType.Return)
            ?? throw new InvalidOperationException("Qaytarılma tapılmadı.");
        var stock = await db.RawStocks.FirstOrDefaultAsync(s => s.Id == m.StockId && s.FactoryId == factoryId)
            ?? throw new InvalidOperationException("Mal tapılmadı.");
        if (stock.Qty < m.Qty) throw new InvalidOperationException("Anbarda qaytarılan qədər qalıq yoxdur.");
        stock.Qty -= m.Qty;
        db.StockMoves.Remove(m);
        await db.SaveChangesAsync();
    }

    public async Task IssueAsync(int factoryId, int stockId, decimal qty, DateTime at, string note)
    {
        if (qty <= 0) throw new InvalidOperationException("Say yanlışdır.");
        var stock = await db.RawStocks.FirstOrDefaultAsync(s => s.Id == stockId && s.FactoryId == factoryId)
            ?? throw new InvalidOperationException("Mal tapılmadı.");
        if (stock.Qty < qty) throw new InvalidOperationException($"Anbarda yalnız {stock.Qty} ədəd var.");
        stock.Qty -= qty;
        db.StockMoves.Add(new StockMove
        {
            FactoryId = factoryId,
            StockId = stock.Id,
            Type = StockMoveType.Issue,
            Qty = qty,
            At = at.Date,
            Note = string.IsNullOrWhiteSpace(note) ? "Zavod borcu" : note.Trim()
        });
        await db.SaveChangesAsync();
    }

    public async Task SetOpenIssueAsync(int factoryId, int stockId, decimal openQty, DateTime at)
    {
        if (openQty < 0) throw new InvalidOperationException("Say 0-dan kiçik ola bilməz.");
        var current = await FactoryDebtQty(factoryId, stockId);
        var diff = openQty - current;
        if (diff > 0) await IssueAsync(factoryId, stockId, diff, at, "Zavod borcu düzəliş");
        else if (diff < 0) await ReturnAsync(factoryId, stockId, -diff, at);
    }

    public async Task CloseDebtAsync(int factoryId, int stockId, DateTime at)
    {
        var open = await FactoryDebtQty(factoryId, stockId);
        if (open <= 0) return;
        await ReturnAsync(factoryId, stockId, open, at);
    }

    public async Task<decimal> OpenIssueQty(int factoryId, int stockId)
    {
        var issued = await db.StockMoves.Where(m => m.FactoryId == factoryId && m.StockId == stockId && m.Type == StockMoveType.Issue)
            .SumAsync(m => (decimal?)m.Qty) ?? 0;
        var consumed = await ConsumedQty(factoryId, stockId);
        var returned = await db.StockMoves.Where(m => m.FactoryId == factoryId && m.StockId == stockId && m.Type == StockMoveType.Return)
            .SumAsync(m => (decimal?)m.Qty) ?? 0;
        var open = issued - consumed - returned;
        return open < 0 ? 0 : open;
    }

    public async Task<decimal> FactoryDebtQty(int factoryId, int stockId)
    {
        var issues = await db.StockMoves
            .Where(m => m.FactoryId == factoryId && m.StockId == stockId && m.Type == StockMoveType.Issue)
            .ToListAsync();

        decimal leftover = 0;
        decimal manual = 0;
        foreach (var m in issues)
        {
            if (m.UsedQty is decimal used)
                leftover += m.Qty - used;
            else if (!IsProductionIssue(m))
                manual += m.Qty;
        }

        var returned = await db.StockMoves.Where(m => m.FactoryId == factoryId && m.StockId == stockId && m.Type == StockMoveType.Return)
            .SumAsync(m => (decimal?)m.Qty) ?? 0;
        var debtUses = await db.StockMoves
            .Where(m => m.FactoryId == factoryId && m.StockId == stockId && m.Type == StockMoveType.DebtUse)
            .ToListAsync();
        var usedFromDebt = debtUses.Sum(m => m.UsedQty ?? m.Qty);
        var debt = leftover + manual - returned - usedFromDebt;
        return debt < 0 ? 0 : debt;
    }

    private async Task<decimal> ConsumedQty(int factoryId, int stockId)
    {
        var fromIssue = await db.StockMoves
            .Where(m => m.FactoryId == factoryId && m.StockId == stockId && m.Type == StockMoveType.Issue && m.UsedQty != null)
            .SumAsync(m => (decimal?)m.UsedQty) ?? 0;
        var fromDebt = await db.StockMoves
            .Where(m => m.FactoryId == factoryId && m.StockId == stockId && m.Type == StockMoveType.DebtUse && m.UsedQty != null)
            .SumAsync(m => (decimal?)m.UsedQty) ?? 0;
        return fromIssue + fromDebt;
    }

    private static bool IsProductionIssue(StockMove m)
    {
        if (m.ProductionOrderId != null) return true;
        var note = m.Note ?? "";
        return note.StartsWith("İstehsalat", StringComparison.OrdinalIgnoreCase)
            || note.StartsWith("Borca verildi", StringComparison.OrdinalIgnoreCase);
    }

    private async Task<List<WarehouseLoan>> ApplyMaterialsAsync(
        int factoryId, ProductionOrder order, List<MaterialNeed> needs, DateTime at)
    {
        var party = await db.Parties.FirstOrDefaultAsync(p => p.Id == order.PartyId && p.FactoryId == factoryId)
            ?? throw new InvalidOperationException("Müştəri tapılmadı.");
        var prodNote = $"İstehsalat — {order.ProductName} ({party.Name})";
        var loans = new List<WarehouseLoan>();
        var reservedDebt = new Dictionary<int, decimal>();
        foreach (var need in needs)
        {
            if (need.Qty <= 0) throw new InvalidOperationException("Xammal sayı yanlışdır.");
            if (need.FromFactoryDebt)
            {
                if (need.StockId is not > 0) throw new InvalidOperationException("Zavod borcu üçün xammal seçin.");
                var stock = await db.RawStocks.FirstOrDefaultAsync(s => s.Id == need.StockId && s.FactoryId == factoryId)
                    ?? throw new InvalidOperationException("Stok tapılmadı.");
                var available = await FactoryDebtQty(factoryId, stock.Id) - reservedDebt.GetValueOrDefault(stock.Id);
                if (need.Qty - available > 0.0001m)
                    throw new InvalidOperationException($"'{stock.Name}' üçün zavod borcu {available} ədəddir.");
                reservedDebt[stock.Id] = reservedDebt.GetValueOrDefault(stock.Id) + need.Qty;
                db.StockMoves.Add(new StockMove
                {
                    FactoryId = factoryId,
                    StockId = stock.Id,
                    Type = StockMoveType.DebtUse,
                    Qty = need.Qty,
                    At = at.Date,
                    Note = $"Zavod borcundan istifadə — {order.ProductName} ({party.Name})",
                    ProductionOrderId = order.Id
                });
                continue;
            }
            var remaining = need.Qty;
            List<RawStock> pool;
            if (need.StockId is > 0)
            {
                var one = await db.RawStocks.FirstOrDefaultAsync(s => s.Id == need.StockId && s.FactoryId == factoryId)
                    ?? throw new InvalidOperationException("Stok tapılmadı.");
                pool = await db.RawStocks.Where(s => s.FactoryId == factoryId && s.Category == one.Category && s.Name == one.Name)
                    .OrderBy(s => s.PartyId == order.PartyId ? 0 : 1).ThenBy(s => s.Id).ToListAsync();
            }
            else
            {
                pool = await db.RawStocks.Where(s => s.FactoryId == factoryId && s.Category == need.Category && s.Name == need.Name)
                    .OrderBy(s => s.PartyId == order.PartyId ? 0 : 1).ThenBy(s => s.Id).ToListAsync();
            }

            var own = pool.Where(s => s.PartyId == order.PartyId && s.Qty > 0).ToList();
            remaining = Deduct(factoryId, own, remaining, at, prodNote, order.Id);

            if (remaining > 0)
            {
                var others = pool.Where(s => s.PartyId != order.PartyId && s.PartyId != null && s.Qty > 0).ToList();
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
                        Note = $"Borca verildi — {party.Name} / {order.ProductName}",
                        ProductionOrderId = order.Id
                    });
                    var loan = new WarehouseLoan
                    {
                        FactoryId = factoryId,
                        BorrowerPartyId = order.PartyId,
                        LenderPartyId = s.PartyId!.Value,
                        Category = s.Category,
                        MaterialName = s.Name,
                        Qty = take,
                        OpenQty = take,
                        At = at.Date,
                        ProductionOrderId = order.Id
                    };
                    db.WarehouseLoans.Add(loan);
                    loans.Add(loan);
                }
            }

            var label = string.IsNullOrWhiteSpace(need.Name) ? "xammal" : need.Name;
            if (remaining > 0)
                throw new InvalidOperationException($"'{label}' üçün anbarda kifayət qədər xammal yoxdur. Çatışmayan: {remaining}");
        }

        await db.SaveChangesAsync();
        return loans;
    }

    private async Task ReverseProductionEffectsAsync(int factoryId, ProductionOrder order)
    {
        var moves = await LoadProductionMovesAsync(factoryId, order);
        var loansRaw = await db.WarehouseLoans.Where(l => l.FactoryId == factoryId && (
            l.ProductionOrderId == order.Id ||
            (l.ProductionOrderId == null && l.At == order.At.Date && l.BorrowerPartyId == order.PartyId)
        )).ToListAsync();
        var loans = loansRaw.Where(l =>
            l.ProductionOrderId == order.Id ||
            moves.Any(m => m.Qty == l.Qty && m.At.Date == l.At.Date &&
                m.Note.Contains(l.MaterialName, StringComparison.OrdinalIgnoreCase))
        ).ToList();

        foreach (var loan in loans)
        {
            if (loan.OpenQty + 0.0001m < loan.Qty)
                throw new InvalidOperationException("Bu istehsalatın anbar borcu qismən bağlanıb, əvvəlcə borcu bağlayın.");
        }

        foreach (var g in moves.Where(m => m.StockId != null).GroupBy(m => m.StockId!.Value))
        {
            var open = await OpenIssueQty(factoryId, g.Key);
            var take = g.Sum(x => x.Qty);
            if (open + 0.0001m < take)
                throw new InvalidOperationException("Bu istehsalatın xammalı qaytarılıb, əvvəlcə qaytarılmanı silin.");
        }

        foreach (var m in moves)
        {
            if (m.Type == StockMoveType.DebtUse) continue;
            if (m.StockId is int sid)
            {
                var stock = await db.RawStocks.FirstOrDefaultAsync(s => s.Id == sid && s.FactoryId == factoryId);
                if (stock is null) continue;
                stock.Qty += m.Qty;
                if (stock.Qty > stock.MinQty) stock.AlertSent = false;
            }
        }
        db.StockMoves.RemoveRange(moves);
        db.WarehouseLoans.RemoveRange(loans);
        await db.SaveChangesAsync();
    }

    private decimal Deduct(int factoryId, List<RawStock> own, decimal remaining, DateTime at, string note, int? productionOrderId = null)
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
                Note = note,
                ProductionOrderId = productionOrderId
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
