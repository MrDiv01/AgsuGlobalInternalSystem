namespace AgsuGlobalInternalSystem.Finance;

/// <summary>
/// Bütün biznes hesablamaları qəpik (long) üzərində — qalıq, xərc, maaş, borc.
/// </summary>
public static class LedgerCalculator
{
    public static long LineTotal(long unitPriceQepik, decimal quantity)
        => Money.Times(Money.FromQepik(unitPriceQepik), quantity).Qepik;

    public static long Sum(params long[] parts)
    {
        long total = 0;
        foreach (var p in parts) total = checked(total + p);
        return total;
    }

    public static long DebtRemaining(long totalQepik, long officialPaidQepik, long unofficialPaidQepik)
    {
        var paid = checked(officialPaidQepik + unofficialPaidQepik);
        return checked(totalQepik - paid);
    }

    public static PayrollSnapshot Payroll(
        long assignedSalaryQepik,
        long advanceQepik,
        long deductionsQepik,
        long cashPaidQepik,
        long inKindQepik)
    {
        var net = checked(assignedSalaryQepik - deductionsQepik);
        var paid = checked(advanceQepik + cashPaidQepik + inKindQepik);
        var remaining = checked(net - paid);
        return new PayrollSnapshot(assignedSalaryQepik, advanceQepik, deductionsQepik, cashPaidQepik, inKindQepik, net, paid, remaining);
    }

    public static long DailyAssigned(long dailyRateQepik, int workedDays)
    {
        if (workedDays < 0) throw new ArgumentOutOfRangeException(nameof(workedDays));
        return checked(dailyRateQepik * workedDays);
    }

    public static decimal DamagePercent(decimal qty, decimal damaged)
    {
        if (qty <= 0) throw new ArgumentOutOfRangeException(nameof(qty), "Say 0-dan böyük olmalıdır.");
        if (damaged < 0 || damaged > qty) throw new ArgumentOutOfRangeException(nameof(damaged), "Zərər sayı yanlışdır.");
        return decimal.Round(damaged * 100m / qty, 4, MidpointRounding.AwayFromZero);
    }

    public static decimal UsableQty(decimal qty, decimal damaged)
    {
        if (qty < 0 || damaged < 0 || damaged > qty) throw new ArgumentOutOfRangeException(nameof(damaged));
        return qty - damaged;
    }
}

public readonly record struct PayrollSnapshot(
    long AssignedQepik,
    long AdvanceQepik,
    long DeductionsQepik,
    long CashPaidQepik,
    long InKindQepik,
    long NetQepik,
    long PaidQepik,
    long RemainingQepik);
