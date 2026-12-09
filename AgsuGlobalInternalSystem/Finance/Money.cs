using System.Globalization;

namespace AgsuGlobalInternalSystem.Finance;

/// <summary>
/// Bütün pul 100 qəpik = 1 AZN olaraq tam ədədlə saxlanır və hesablanır.
/// double/float heç vaxt istifadə olunmur.
/// </summary>
public readonly struct Money : IEquatable<Money>, IComparable<Money>
{
    public const int Scale = 100;
    public long Qepik { get; }

    public Money(long qepik) => Qepik = qepik;

    public static Money Zero => new(0);

    public static Money FromQepik(long qepik) => new(qepik);

    public static Money FromAzn(decimal azn)
    {
        var q = decimal.Round(azn * Scale, 0, MidpointRounding.AwayFromZero);
        return new Money(decimal.ToInt64(q));
    }

    public static bool TryFromAznString(string? raw, out Money money)
    {
        money = Zero;
        if (string.IsNullOrWhiteSpace(raw)) return true;
        var s = raw.Trim().Replace(" ", "").Replace(',', '.');
        if (!decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out var d))
            return false;
        money = FromAzn(d);
        return true;
    }

    public static Money ParseAzn(string? raw)
    {
        if (!TryFromAznString(raw, out var m))
            throw new FormatException("Məbləğ formatı yanlışdır.");
        return m;
    }

    public decimal ToAzn() => Qepik / (decimal)Scale;

    public string ToAznString() => ToAzn().ToString("0.00", CultureInfo.InvariantCulture);

    public static Money operator +(Money a, Money b) => new(checked(a.Qepik + b.Qepik));
    public static Money operator -(Money a, Money b) => new(checked(a.Qepik - b.Qepik));
    public static Money operator -(Money a) => new(checked(-a.Qepik));
    public static bool operator >(Money a, Money b) => a.Qepik > b.Qepik;
    public static bool operator <(Money a, Money b) => a.Qepik < b.Qepik;
    public static bool operator >=(Money a, Money b) => a.Qepik >= b.Qepik;
    public static bool operator <=(Money a, Money b) => a.Qepik <= b.Qepik;
    public static bool operator ==(Money a, Money b) => a.Qepik == b.Qepik;
    public static bool operator !=(Money a, Money b) => a.Qepik != b.Qepik;

    /// <summary>Vahid qiymət × say — nəticə ən yaxın qəpiyə (AwayFromZero).</summary>
    public static Money Times(Money unitPrice, decimal quantity)
    {
        var raw = unitPrice.Qepik * quantity;
        var q = decimal.Round(raw, 0, MidpointRounding.AwayFromZero);
        return new Money(decimal.ToInt64(q));
    }

    public bool Equals(Money other) => Qepik == other.Qepik;
    public override bool Equals(object? obj) => obj is Money m && Equals(m);
    public override int GetHashCode() => Qepik.GetHashCode();
    public int CompareTo(Money other) => Qepik.CompareTo(other.Qepik);
    public override string ToString() => ToAznString();
}
