namespace Capitra.Application.Abstractions;

/// <summary>
/// An email to a customer sent by a user (Collections reminder, 16 Dec 2026), through the Communication Center's mail server and recorded in
/// its email log. Status: SENT, FAILED, NOT_CONFIGURED or NO_ADDRESS; Error: the mail server's message when FAILED.
/// </summary>
public interface ICustomerEmailSender
{
    Task<(string Status, string? Error)> SendAsync(string to, string subject, string englishText, string arabicText, CancellationToken ct);
}
