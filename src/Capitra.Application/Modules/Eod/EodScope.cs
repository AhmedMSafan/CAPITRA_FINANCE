namespace Capitra.Application.Modules.Eod;

/// <summary>
/// Marks the code the night batch runs (Ahmed, 11 Dec 2026): while a night batch job runs, GL postings from anywhere else are refused, so
/// no entry lands on a day being closed; the batch's own postings go through.
/// </summary>
public static class EodScope
{
    private static readonly AsyncLocal<bool> Inside = new();

    public static bool IsActive => Inside.Value;

    public static IDisposable Enter()
    {
        Inside.Value = true;
        return new Leave();
    }

    private sealed class Leave : IDisposable
    {
        public void Dispose() => Inside.Value = false;
    }
}
