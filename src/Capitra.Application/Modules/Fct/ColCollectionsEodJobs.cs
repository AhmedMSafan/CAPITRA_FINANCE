using System.Globalization;
using Capitra.Application.Modules.Eod;

namespace Capitra.Application.Modules.Fct;

/// <summary>End of Day job COL_SETTLEMENTS (Collections Phase 2, 17 Dec 2026): settlements paid are completed, the ones not paid by their date expire.</summary>
public sealed class ColSettlementsEodJob(ColSettlementService settlements) : IEodJob
{
    public string JobCode => "COL_SETTLEMENTS";
    public string ModuleCode => "COL";
    public string NameEn => "Collections: settlements";
    public string NameAr => "التحصيل: التسويات";
    public string DescriptionEn => "An approved settlement whose finance's payments since it was proposed reach its amount is completed: what is left on the "
        + "finance is waived (the product's rule LND_SETTLEMENT_WAIVER) and the finance closes. One not paid by its pay-by date expires; nothing is waived.";
    public string DescriptionAr => "تسوية معتمدة سدد العميل مبلغها منذ اقتراحها تكتمل: يتم التنازل عن الباقي ويغلق التمويل. والتسوية التي لم تسدد حتى تاريخها تنتهي دون تنازل.";
    public IReadOnlyList<EodParameterDefinition> Parameters => [];

    public async Task<EodJobOutcome> RunAsync(EodJobContext context, CancellationToken cancellationToken)
    {
        var (completed, expired) = await settlements.DailyAsync(context.BusinessDate, cancellationToken);
        return new EodJobOutcome(completed + expired, completed + expired == 0 ? "No settlement paid or expired."
            : string.Create(CultureInfo.InvariantCulture, $"{completed} settlement(s) paid and the finances closed; {expired} expired."));
    }
}

/// <summary>End of Day job COL_REMINDERS (Collections Phase 2, 17 Dec 2026, Preview 12): the automatic email reminders.</summary>
public sealed class ColRemindersEodJob(ColCollectionsService collections) : IEodJob
{
    public string JobCode => "COL_REMINDERS";
    public string ModuleCode => "COL";
    public string NameEn => "Collections: automatic email reminders";
    public string NameAr => "التحصيل: رسائل التذكير الآلية بالبريد";
    public string DescriptionEn => "Emails the customers whose instalment is due soon and those overdue (Collection Settings > Automatic reminders), with the "
        + "ready reminder, through the Communication Center's mail server. Each is logged in the contact history as Email · Sent (automatic). No email "
        + "in CRM, a finance in legal, or the contacts a week reached: skipped.";
    public string DescriptionAr => "يرسل التذكير الجاهز بالبريد للعملاء الذين يقترب موعد قسطهم أو تأخروا في السداد، ويسجل في سجل الاتصالات.";
    public IReadOnlyList<EodParameterDefinition> Parameters => [];

    public async Task<EodJobOutcome> RunAsync(EodJobContext context, CancellationToken cancellationToken)
    {
        var (sent, skipped, failed, stopped) = await collections.RemindAsync(context.BusinessDate, cancellationToken);
        if (stopped is not null) return new EodJobOutcome(sent, stopped);
        return new EodJobOutcome(sent, string.Create(CultureInfo.InvariantCulture, $"{sent} reminder(s) emailed; {skipped} skipped; {failed} not sent."));
    }
}
