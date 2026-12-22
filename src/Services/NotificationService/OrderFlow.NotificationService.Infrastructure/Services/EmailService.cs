using OrderFlow.NotificationService.Application.Interfaces.Services;
using OrderFlow.NotificationService.Infrastructure.Configuration;
using OrderFlow.BuildingBlocks.Observability;
using System.Diagnostics;
using System.Net.Mail;
using System.Net;
using Microsoft.Extensions.Options;

namespace OrderFlow.NotificationService.Infrastructure.Services;

public class EmailService : IEmailService
{
    private readonly EmailOptions _options;

    public EmailService(IOptions<EmailOptions> options)
    {
        _options = options.Value;
    }

    public async Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken = default)
    {
        using var activity = TelemetryExtensions.Source.StartActivity("send email", ActivityKind.Client);
        using var client = new SmtpClient(_options.Host, _options.Port);
        if (!string.IsNullOrEmpty(_options.Username))
            client.Credentials = new NetworkCredential(_options.Username, _options.Password);
        client.EnableSsl = _options.UseSsl;
        client.Timeout = 5000;
        using var message = new MailMessage();
        message.From = new MailAddress(_options.From);
        message.To.Add(to);
        message.Subject = subject;
        message.Body = body;

        try
        {
            await client.SendMailAsync(message, cancellationToken);
        }
        catch (Exception ex)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            throw;
        }
    }
}
