namespace OrderFlow.OrderService.Application.Common;

public static class EmailMask
{
    /// <summary>
    /// The read endpoints have no authentication, so they never return a full address:
    /// "alice@example.com" becomes "a***@example.com".
    /// </summary>
    public static string Mask(string email)
    {
        var at = email.LastIndexOf('@');
        return at <= 0 ? "***" : $"{email[0]}***{email[at..]}";
    }
}
