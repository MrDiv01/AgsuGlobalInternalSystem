using AgsuGlobalInternalSystem.Data;
using AgsuGlobalInternalSystem.Finance;
using Microsoft.EntityFrameworkCore;

namespace AgsuGlobalInternalSystem.Services;

public class DebtReminderHostedService(IServiceProvider sp, ILogger<DebtReminderHostedService> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await Tick(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            catch (Exception ex) { log.LogError(ex, "Debt reminder tick failed"); }
            try { await Task.Delay(TimeSpan.FromHours(1), stoppingToken); }
            catch (OperationCanceledException) { return; }
        }
    }

    private async Task Tick(CancellationToken ct)
    {
        using var scope = sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var mail = scope.ServiceProvider.GetRequiredService<MailService>();
        var tomorrow = DateTime.Today.AddDays(1);
        var deals = await db.CustomerDeals
            .Include(x => x.Factory)
            .Where(x => !x.ReminderSent && x.RemainingQepik > 0 && x.DueDate.Date == tomorrow)
            .ToListAsync(ct);

        var admins = await db.Users.Where(u => u.IsActive && u.Role == Domain.UserRole.Admin)
            .Select(u => u.Email).ToListAsync(ct);

        foreach (var d in deals)
        {
            var total = Money.FromQepik(d.TotalQepik).ToAznString();
            var paid = Money.FromQepik(d.OfficialPaidQepik + d.UnofficialPaidQepik).ToAznString();
            var rest = Money.FromQepik(d.RemainingQepik).ToAznString();
            var subj = $"Borc ödənişi xatırlatması ({d.Factory.Name}) — {d.CustomerName}";
            var html = $"""
                <p>{d.CustomerName} — qalıq borc ödənilmə tarixi sabahdır ({d.DueDate:dd.MM.yyyy}).</p>
                <table border="1" cellpadding="6">
                <tr><th>Malın adı</th><th>Total dəyəri</th><th>Ödənildi</th><th>Qalıq borc</th></tr>
                <tr><td>{d.ProductName}</td><td>{total} AZN</td><td>{paid} AZN</td><td>{rest} AZN</td></tr>
                </table>
                """;
            foreach (var to in admins)
                await mail.SendAsync(to, subj, html, ct);
            d.ReminderSent = true;
        }
        if (deals.Count > 0) await db.SaveChangesAsync(ct);

        var lows = await db.RawStocks.Include(s => s.Party)
            .Where(s => s.MinQty > 0 && s.Qty <= s.MinQty && !s.AlertSent)
            .ToListAsync(ct);
        foreach (var s in lows)
        {
            var body = $"<p>Bu mal azalıb, yenidən sifariş vermək lazımdır.</p><p><b>{s.Name}</b> ({s.Party?.Name}) — qalıq: {s.Qty}, minimum: {s.MinQty}</p>";
            foreach (var to in admins)
                await mail.SendAsync(to, $"Minimum stok: {s.Name}", body, ct);
            s.AlertSent = true;
        }
        if (lows.Count > 0) await db.SaveChangesAsync(ct);
    }
}
