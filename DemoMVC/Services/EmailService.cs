using System.Net.Sockets;
using DemoMVC.Configuration;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace DemoMVC.Services;

public sealed class EmailService : IEmailService
{
    private readonly EmailSettings _settings;
    private readonly ILogger<EmailService> _logger;

    public EmailService(
        IOptions<EmailSettings> settings,
        ILogger<EmailService> logger)
    {
        _settings = settings.Value;
        _logger = logger;
    }

    public Task SendEmailAsync(
        string recipient,
        string subject,
        string body,
        CancellationToken cancellationToken = default)
    {
        return SendEmailAsync(
            new[] { recipient },
            subject,
            body,
            isHtml: false,
            cancellationToken);
    }

    public Task SendHtmlEmailAsync(
        string recipient,
        string subject,
        string htmlBody,
        CancellationToken cancellationToken = default)
    {
        return SendEmailAsync(
            new[] { recipient },
            subject,
            htmlBody,
            isHtml: true,
            cancellationToken);
    }

    public async Task SendEmailAsync(
        IEnumerable<string> recipients,
        string subject,
        string body,
        bool isHtml,
        CancellationToken cancellationToken = default)
    {
        ValidateSettings();

        var recipientList = recipients
            .Where(address => !string.IsNullOrWhiteSpace(address))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (recipientList.Length == 0)
        {
            throw new ArgumentException(
                "At least one valid recipient is required.",
                nameof(recipients));
        }

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(_settings.SenderName, _settings.SenderEmail));
        message.Subject = subject;

        foreach (var address in recipientList)
        {
            message.To.Add(MailboxAddress.Parse(address));
        }

        message.Body = isHtml
            ? new BodyBuilder { HtmlBody = body }.ToMessageBody()
            : new TextPart("plain") { Text = body };

        using var client = new SmtpClient();

        try
        {
            await client.ConnectAsync(
                _settings.SmtpServer,
                _settings.SmtpPort,
                _settings.EnableSsl ? SecureSocketOptions.Auto : SecureSocketOptions.None,
                cancellationToken);

            if (!string.IsNullOrWhiteSpace(_settings.Username))
            {
                await client.AuthenticateAsync(
                    _settings.Username,
                    _settings.Password!,
                    cancellationToken);
            }

            await client.SendAsync(new SmtpSendRequest(message), cancellationToken);
            await client.DisconnectAsync(true, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (
            exception is SmtpCommandException
                or SmtpProtocolException
                or IOException
                or SocketException
                or MailKit.Security.AuthenticationException
                or System.Security.Authentication.AuthenticationException)
        {
            _logger.LogError(
                "SMTP delivery failed ({ExceptionType}).",
                exception.GetType().Name);

            throw new EmailDeliveryException(
                "The email could not be delivered by the configured SMTP server.",
                exception);
        }
    }

    private void ValidateSettings()
    {
        if (string.IsNullOrWhiteSpace(_settings.SmtpServer)
            || _settings.SmtpPort is < 1 or > 65535
            || string.IsNullOrWhiteSpace(_settings.SenderName)
            || string.IsNullOrWhiteSpace(_settings.SenderEmail))
        {
            throw new InvalidOperationException(
                "SMTP server, port, sender name, and sender email must be configured.");
        }

        if (string.IsNullOrWhiteSpace(_settings.Username)
            && !string.IsNullOrWhiteSpace(_settings.Password))
        {
            throw new InvalidOperationException(
                "SMTP username and password must either both be configured or both be empty.");
        }

        if (!string.IsNullOrWhiteSpace(_settings.Username)
            && string.IsNullOrWhiteSpace(_settings.Password))
        {
            throw new InvalidOperationException(
                "SMTP username and password must either both be configured or both be empty.");
        }

        try
        {
            _ = MailboxAddress.Parse(_settings.SenderEmail);
        }
        catch (FormatException exception)
        {
            throw new InvalidOperationException(
                "The configured sender email address is invalid.",
                exception);
        }
    }
}
