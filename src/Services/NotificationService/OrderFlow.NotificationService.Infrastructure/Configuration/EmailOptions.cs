namespace OrderFlow.NotificationService.Infrastructure.Configuration;

public class EmailOptions
{
    public required string Host { get; set; }
    public required int Port { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public required string From { get; set; }

    /// <summary>Disable only for a local catch-all inbox that has no TLS.</summary>
    public bool UseSsl { get; set; } = true;
}
