using AgsuGlobalInternalSystem.Data;
using AgsuGlobalInternalSystem.Domain;
using AgsuGlobalInternalSystem.Finance;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AgsuGlobalInternalSystem.Controllers.Api;

[Route("api/blend")]
public class BlendController(AppDbContext db) : FactoryApiController(db)
{
    public record SpiritIn(decimal? Liter, decimal? Ton, decimal? PriceAzn);
    public record DrinkIn(string Kind, decimal? Liter, decimal? Ton, decimal? PriceAzn, DateTime? At);
    public record UnexpectedIn(string Reason, decimal? Liter, decimal? Ton);

    [HttpGet]
    public Task<IActionResult> Get() => RequireFactory(async fid =>
    {
        var stock = await StockAsync(fid);
        var drinks = await Db.BlendDrinks.Where(x => x.FactoryId == fid)
            .OrderByDescending(x => x.At).ThenByDescending(x => x.Id).ToListAsync();
        var history = await Db.BlendSpiritMoves.Where(x => x.FactoryId == fid)
            .OrderByDescending(x => x.At).ThenByDescending(x => x.Id).ToListAsync();
        return Ok(new
        {
            spirit = MapSpirit(stock),
            drinks = drinks.Select(MapDrink),
            history = history.Select(MapMove)
        });
    });

    [HttpPost("spirit")]
    public Task<IActionResult> AddSpirit(SpiritIn dto) => RequireFactory(async fid =>
    {
        try
        {
            await using var tx = await Db.Database.BeginTransactionAsync();
            var stock = await StockAsync(fid);
            var (liter, ton) = RequireQty(dto.Liter, dto.Ton);
            ApplyDelta(stock, liter, ton);
            if (dto.PriceAzn is not null) stock.PriceQepik = Money.FromAzn(dto.PriceAzn.Value).Qepik;
            AddMove(fid, BlendSpiritMoveKind.Receipt, liter, ton, stock, "Spirt əlavə edildi", null);
            await Db.SaveChangesAsync();
            await tx.CommitAsync();
            return Ok(MapSpirit(stock));
        }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    });

    [HttpPut("spirit")]
    public Task<IActionResult> UpdateSpirit(SpiritIn dto) => RequireFactory(async fid =>
    {
        try
        {
            await using var tx = await Db.Database.BeginTransactionAsync();
            var stock = await StockAsync(fid);
            var (liter, ton) = RequireQty(dto.Liter, dto.Ton);
            var dLiter = BlendUnits.Round(liter - stock.Liter);
            var dTon = BlendUnits.Round(ton - stock.Ton);
            stock.Liter = liter;
            stock.Ton = ton;
            if (dto.PriceAzn is not null) stock.PriceQepik = Money.FromAzn(dto.PriceAzn.Value).Qepik;
            else stock.PriceQepik = null;
            if (stock.Ton > stock.ScaleMaxTon) stock.ScaleMaxTon = stock.Ton;
            AddMove(fid, BlendSpiritMoveKind.Adjust, dLiter, dTon, stock, "Spirt miqdarı yeniləndi", null);
            await Db.SaveChangesAsync();
            await tx.CommitAsync();
            return Ok(MapSpirit(stock));
        }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    });

    [HttpPost("drinks")]
    public Task<IActionResult> CreateDrink(DrinkIn dto) => RequireFactory(async fid =>
    {
        try
        {
            await using var tx = await Db.Database.BeginTransactionAsync();
            var kind = ParseKind(dto.Kind);
            var (liter, ton) = BlendUnits.Normalize(dto.Liter, dto.Ton);
            if (kind is BlendDrinkKind.Araq or BlendDrinkKind.Spirt)
                (liter, ton) = RequireQty(dto.Liter, dto.Ton);

            var drink = new BlendDrink
            {
                FactoryId = fid,
                Kind = kind,
                Liter = liter,
                Ton = ton,
                PriceQepik = dto.PriceAzn is null ? null : Money.FromAzn(dto.PriceAzn.Value).Qepik,
                At = dto.At?.Date ?? DateTime.Today,
                UpdatedAt = DateTime.UtcNow
            };
            Db.BlendDrinks.Add(drink);
            await Db.SaveChangesAsync();
            await ApplyDrinkEffect(fid, drink, reverse: false);
            await Db.SaveChangesAsync();
            await tx.CommitAsync();
            return Ok(MapDrink(drink));
        }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    });

    [HttpPut("drinks/{id:int}")]
    public Task<IActionResult> UpdateDrink(int id, DrinkIn dto) => RequireFactory(async fid =>
    {
        try
        {
            await using var tx = await Db.Database.BeginTransactionAsync();
            var drink = await Db.BlendDrinks.FirstOrDefaultAsync(x => x.Id == id && x.FactoryId == fid);
            if (drink is null) return NotFound(new { message = "İçki tapılmadı." });
            await ApplyDrinkEffect(fid, drink, reverse: true);

            var kind = ParseKind(dto.Kind);
            var (liter, ton) = BlendUnits.Normalize(dto.Liter, dto.Ton);
            if (kind is BlendDrinkKind.Araq or BlendDrinkKind.Spirt)
                (liter, ton) = RequireQty(dto.Liter, dto.Ton);

            drink.Kind = kind;
            drink.Liter = liter;
            drink.Ton = ton;
            drink.PriceQepik = dto.PriceAzn is null ? null : Money.FromAzn(dto.PriceAzn.Value).Qepik;
            if (dto.At is not null) drink.At = dto.At.Value.Date;
            drink.UpdatedAt = DateTime.UtcNow;
            await ApplyDrinkEffect(fid, drink, reverse: false);
            await Db.SaveChangesAsync();
            await tx.CommitAsync();
            return Ok(MapDrink(drink));
        }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    });

    [HttpDelete("drinks/{id:int}")]
    public Task<IActionResult> DeleteDrink(int id) => RequireFactory(async fid =>
    {
        try
        {
            await using var tx = await Db.Database.BeginTransactionAsync();
            var drink = await Db.BlendDrinks.FirstOrDefaultAsync(x => x.Id == id && x.FactoryId == fid);
            if (drink is null) return NotFound(new { message = "İçki tapılmadı." });
            await ApplyDrinkEffect(fid, drink, reverse: true);
            Db.BlendDrinks.Remove(drink);
            await Db.SaveChangesAsync();
            await tx.CommitAsync();
            return Ok(new { ok = true });
        }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    });

    [HttpPost("unexpected")]
    public Task<IActionResult> Unexpected(UnexpectedIn dto) => RequireFactory(async fid =>
    {
        try
        {
            if (string.IsNullOrWhiteSpace(dto.Reason))
                return BadRequest(new { message = "Səbəb məcburidir." });
            await using var tx = await Db.Database.BeginTransactionAsync();
            var stock = await StockAsync(fid);
            var (liter, ton) = RequireQty(dto.Liter, dto.Ton);
            ApplyDelta(stock, -liter, -ton);
            AddMove(fid, BlendSpiritMoveKind.Unexpected, liter, ton, stock, dto.Reason.Trim(), null);
            await Db.SaveChangesAsync();
            await tx.CommitAsync();
            return Ok(MapSpirit(stock));
        }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    });

    private async Task ApplyDrinkEffect(int fid, BlendDrink drink, bool reverse)
    {
        if (drink.Kind is not (BlendDrinkKind.Araq or BlendDrinkKind.Spirt)) return;
        var stock = await StockAsync(fid);
        if (drink.Kind == BlendDrinkKind.Spirt)
        {
            var liter = drink.Liter ?? 0;
            var ton = drink.Ton ?? 0;
            if (reverse)
            {
                ApplyDelta(stock, -liter, -ton);
                AddMove(fid, BlendSpiritMoveKind.Adjust, -liter, -ton, stock, "Spirt qeydi silindi / dəyişdi", drink.Id);
            }
            else
            {
                ApplyDelta(stock, liter, ton);
                AddMove(fid, BlendSpiritMoveKind.Receipt, liter, ton, stock, "Spirt əlavə edildi", drink.Id);
            }
            return;
        }

        var araqTon = drink.Ton ?? 0;
        var spiritTon = BlendUnits.SpiritNeededForAraq(araqTon);
        var spiritLiter = BlendUnits.Round(spiritTon * BlendUnits.LitersPerTon);
        if (reverse)
        {
            ApplyDelta(stock, spiritLiter, spiritTon);
            AddMove(fid, BlendSpiritMoveKind.Adjust, spiritLiter, spiritTon, stock, "Araq qeydi silindi / dəyişdi", drink.Id);
        }
        else
        {
            ApplyDelta(stock, -spiritLiter, -spiritTon);
            AddMove(fid, BlendSpiritMoveKind.AraqUse, spiritLiter, spiritTon, stock, "Araq üçün spirt sərf olundu", drink.Id);
        }
    }

    private async Task<BlendSpiritStock> StockAsync(int fid)
    {
        var stock = await Db.BlendSpiritStocks.FirstOrDefaultAsync(x => x.FactoryId == fid);
        if (stock is not null) return stock;
        stock = new BlendSpiritStock { FactoryId = fid };
        Db.BlendSpiritStocks.Add(stock);
        await Db.SaveChangesAsync();
        return stock;
    }

    private static (decimal Liter, decimal Ton) RequireQty(decimal? liter, decimal? ton)
    {
        var n = BlendUnits.Normalize(liter, ton);
        if (n.Liter is null || n.Ton is null)
            throw new InvalidOperationException("Litr və ya ton daxil edin.");
        if (n.Liter < 0 || n.Ton < 0)
            throw new InvalidOperationException("Miqdar mənfi ola bilməz.");
        return (n.Liter.Value, n.Ton.Value);
    }

    private static void ApplyDelta(BlendSpiritStock stock, decimal liter, decimal ton)
    {
        var nextLiter = BlendUnits.Round(stock.Liter + liter);
        var nextTon = BlendUnits.Round(stock.Ton + ton);
        if (nextLiter < 0 || nextTon < 0)
            throw new InvalidOperationException("Anbarda kifayət qədər spirt yoxdur.");
        stock.Liter = nextLiter;
        stock.Ton = nextTon;
        if (stock.Ton > stock.ScaleMaxTon) stock.ScaleMaxTon = stock.Ton;
    }

    private void AddMove(int fid, BlendSpiritMoveKind kind, decimal liter, decimal ton, BlendSpiritStock stock, string reason, int? drinkId)
    {
        Db.BlendSpiritMoves.Add(new BlendSpiritMove
        {
            FactoryId = fid,
            Kind = kind,
            Liter = BlendUnits.Round(liter),
            Ton = BlendUnits.Round(ton),
            BalanceLiter = stock.Liter,
            BalanceTon = stock.Ton,
            Reason = reason,
            DrinkId = drinkId,
            At = DateTime.Now
        });
    }

    private static BlendDrinkKind ParseKind(string? raw) =>
        Enum.TryParse<BlendDrinkKind>(raw, true, out var kind)
            ? kind
            : throw new InvalidOperationException("İçki növü yanlışdır.");

    private static object MapSpirit(BlendSpiritStock s)
    {
        var max = s.ScaleMaxTon > 0 ? s.ScaleMaxTon : s.Ton;
        var pct = max > 0 ? BlendUnits.Round(s.Ton * 100m / max) : 0;
        return new
        {
            liter = s.Liter,
            ton = s.Ton,
            priceAzn = s.PriceQepik is null ? null : Money.FromQepik(s.PriceQepik.Value).ToAznString(),
            scaleMaxTon = max,
            scalePercent = pct,
            araqTon = BlendUnits.AraqYieldTon(s.Ton)
        };
    }

    private static object MapDrink(BlendDrink d) => new
    {
        d.Id,
        kind = d.Kind.ToString(),
        liter = d.Liter,
        ton = d.Ton,
        priceAzn = d.PriceQepik is null ? null : Money.FromQepik(d.PriceQepik.Value).ToAznString(),
        at = d.At.ToString("yyyy-MM-dd")
    };

    private static (decimal Liter, decimal Ton) SignedDelta(BlendSpiritMove m) =>
        m.Kind is BlendSpiritMoveKind.AraqUse or BlendSpiritMoveKind.Unexpected
            ? (-m.Liter, -m.Ton)
            : (m.Liter, m.Ton);

    private static object MapMove(BlendSpiritMove m)
    {
        var (dLiter, dTon) = SignedDelta(m);
        return new
        {
            m.Id,
            kind = m.Kind.ToString(),
            liter = m.Liter,
            ton = m.Ton,
            beforeLiter = BlendUnits.Round(m.BalanceLiter - dLiter),
            beforeTon = BlendUnits.Round(m.BalanceTon - dTon),
            balanceLiter = m.BalanceLiter,
            balanceTon = m.BalanceTon,
            reason = m.Reason,
            at = m.At.ToString("yyyy-MM-dd HH:mm")
        };
    }
}
