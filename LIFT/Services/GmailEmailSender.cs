using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace LIFT.Services;

public interface IEmailSender
{
    bool IsConfigured { get; }
    Task SendAsync(string recipient, string subject, string text, CancellationToken cancellationToken = default);
}

public sealed class GmailEmailSender(IConfiguration configuration) : IEmailSender
{
    public bool IsConfigured => !string.IsNullOrWhiteSpace(configuration["Email:Gmail:Address"])
        && !string.IsNullOrWhiteSpace(configuration["Email:Gmail:AppPassword"]);

    public async Task SendAsync(string recipient, string subject, string text, CancellationToken cancellationToken = default)
    {
        if (!IsConfigured) throw new InvalidOperationException("Gmail SMTP credentials are not configured.");
        var address = configuration["Email:Gmail:Address"]!;
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress("LIFT", address));
        message.To.Add(MailboxAddress.Parse(recipient));
        message.Subject = subject;
        message.Body = new TextPart("plain") { Text = text };
        using var smtp = new SmtpClient { Timeout = 15000 };
        await smtp.ConnectAsync("smtp.gmail.com", 587, SecureSocketOptions.StartTls, cancellationToken);
        await smtp.AuthenticateAsync(address, configuration["Email:Gmail:AppPassword"]!.Replace(" ", ""), cancellationToken);
        await smtp.SendAsync(new MailKit.SendRequest(message), cancellationToken);
        await smtp.DisconnectAsync(true, cancellationToken);
    }
}
