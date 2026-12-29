using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;

namespace AgsuGlobalInternalSystem.Services;

public class MailOptions
{
    public bool Enabled { get; set; }
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public string User { get; set; } = "";
    public string Password { get; set; } = "";
    public string From { get; set; } = "AgsuGlobal <noreply@agsuglobal.az>";
}

public class MailService(IOptions<MailOptions> options, ILogger<MailService> logger)
{
    private readonly MailOptions _opt = options.Value;
    public bool Enabled => _opt.Enabled && !string.IsNullOrWhiteSpace(_opt.Host);

    public async Task SendAsync(string to, string subject, string html, CancellationToken ct = default)
    {
        if (!_opt.Enabled || string.IsNullOrWhiteSpace(_opt.Host))
        {
            logger.LogInformation("MAIL[dry-run] to={To} subject={Subject}\n{Body}", to, subject, html);
            return;
        }

        using var client = new SmtpClient(_opt.Host, _opt.Port)
        {
            EnableSsl = true,
            Credentials = new NetworkCredential(_opt.User, _opt.Password)
        };
        using var msg = new MailMessage
        {
            From = new MailAddress(ExtractEmail(_opt.From), ExtractName(_opt.From)),
            Subject = subject,
            Body = html,
            IsBodyHtml = true
        };
        msg.To.Add(to);
        await client.SendMailAsync(msg, ct);
    }

    private static string ExtractEmail(string from)
    {
        var i = from.IndexOf('<');
        var j = from.IndexOf('>');
        if (i >= 0 && j > i) return from[(i + 1)..j];
        return from;
    }

    private static string ExtractName(string from)
    {
        var i = from.IndexOf('<');
        return i > 0 ? from[..i].Trim() : "AgsuGlobal";
    }
}
