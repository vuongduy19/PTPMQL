namespace DemoMVC.Services;

public interface IEmailService
{
    Task SendEmailAsync(
        string recipient,
        string subject,
        string body,
        CancellationToken cancellationToken = default);

    Task SendEmailAsync(
        IEnumerable<string> recipients,
        string subject,
        string body,
        bool isHtml,
        CancellationToken cancellationToken = default);

    Task SendHtmlEmailAsync(
        string recipient,
        string subject,
        string htmlBody,
        CancellationToken cancellationToken = default);
}
