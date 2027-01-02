using Capitra.Application.Abstractions;

namespace Capitra.Infrastructure.Communication;

/// <summary>A user's email to a customer (Collections reminder), in the system email layout, logged as COL_REMINDER in CMC_EMAIL_LOGS.</summary>
public sealed class CustomerEmailSender(SystemEmails emails) : ICustomerEmailSender
{
    public async Task<(string Status, string? Error)> SendAsync(string to, string subject, string englishText, string arabicText, CancellationToken ct)
    {
        var log = await emails.SendLoggedAsync(to, null, "COL_REMINDER", subject, Html(englishText), Html(arabicText), ct);
        return (log.StatusCode, log.ErrorText);
    }

    /// <summary>Plain text as HTML paragraphs (encoded; line breaks kept).</summary>
    private static string Html(string text) => string.Join("", text.Replace("\r\n", "\n", StringComparison.Ordinal).Split("\n\n")
        .Where(p => p.Trim().Length > 0)
        .Select(p => $"<p style=\"margin:0 0 12px\">{SystemEmails.E(p.Trim()).Replace("\n", "<br>", StringComparison.Ordinal)}</p>"));
}
