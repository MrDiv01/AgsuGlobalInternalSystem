namespace AgsuGlobalInternalSystem.Finance;

public static class BlendUnits
{
    public const decimal LitersPerTon = 1000m;
    public const decimal AraqPerSpiritTon = 2.5m;

    public static decimal Round(decimal value) =>
        decimal.Round(value, 4, MidpointRounding.AwayFromZero);

    public static (decimal? Liter, decimal? Ton) Normalize(decimal? liter, decimal? ton)
    {
        if (liter is null && ton is null) return (null, null);
        if (liter is not null && ton is null) return (Round(liter.Value), Round(liter.Value / LitersPerTon));
        if (ton is not null && liter is null) return (Round(ton.Value * LitersPerTon), Round(ton.Value));
        return (Round(liter!.Value), Round(ton!.Value));
    }

    public static decimal RequireTon(decimal? liter, decimal? ton)
    {
        var n = Normalize(liter, ton);
        if (n.Ton is null) throw new InvalidOperationException("Litr və ya ton daxil edin.");
        if (n.Ton < 0 || n.Liter < 0) throw new InvalidOperationException("Miqdar mənfi ola bilməz.");
        return n.Ton.Value;
    }

    public static decimal AraqYieldTon(decimal spiritTon) => Round(spiritTon * AraqPerSpiritTon);

    public static decimal SpiritNeededForAraq(decimal araqTon) => Round(araqTon / AraqPerSpiritTon);
}
