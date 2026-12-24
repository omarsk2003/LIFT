using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace LIFT.Services;

public sealed record EmailAttachment(string FileName, byte[] Content, string ContentType);

public interface IEmailSender
{
    bool IsConfigured { get; }
    Task SendAsync(string recipient, string subject, string text, CancellationToken cancellationToken = default);
    Task SendAsync(string recipient, string subject, string text, IReadOnlyList<EmailAttachment> attachments,
        CancellationToken cancellationToken = default) => throw new NotSupportedException("This sender does not support attachments.");
}

public sealed class GmailEmailSender(IConfiguration configuration) : IEmailSender
{
    public bool IsConfigured => !string.IsNullOrWhiteSpace(configuration["Email:Gmail:Address"])
        && !string.IsNullOrWhiteSpace(configuration["Email:Gmail:AppPassword"]);

    public Task SendAsync(string recipient, string subject, string text, CancellationToken cancellationToken = default)
        => SendAsync(recipient, subject, text, [], cancellationToken);

    public async Task SendAsync(string recipient, string subject, string text, IReadOnlyList<EmailAttachment> attachments,
        CancellationToken cancellationToken = default)
    {
        if (!IsConfigured) throw new InvalidOperationException("Gmail SMTP credentials are not configured.");
        var address = configuration["Email:Gmail:Address"]!;
        var message = BuildMessage(address, recipient, subject, text, attachments);
        using var smtp = new SmtpClient { Timeout = 15000 };
        await smtp.ConnectAsync("smtp.gmail.com", 587, SecureSocketOptions.StartTls, cancellationToken);
        await smtp.AuthenticateAsync(address, configuration["Email:Gmail:AppPassword"]!.Replace(" ", ""), cancellationToken);
        await smtp.SendAsync(new MailKit.SendRequest(message), cancellationToken);
        await smtp.DisconnectAsync(true, cancellationToken);
    }

    public static MimeMessage BuildMessage(string address, string recipient, string subject, string text,
        IReadOnlyList<EmailAttachment> attachments)
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress("LIFT", address));
        message.To.Add(MailboxAddress.Parse(recipient));
        message.Subject = subject;
        var body = new BodyBuilder { TextBody = text };
        foreach (var attachment in attachments)
            body.Attachments.Add(attachment.FileName, attachment.Content, ContentType.Parse(attachment.ContentType));
        message.Body = body.ToMessageBody();
        return message;
    }
}
