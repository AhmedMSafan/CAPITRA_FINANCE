using System.Globalization;
using Capitra.Application.Modules.Eod;

namespace Capitra.Application.Modules.Trs;

/// <summary>End of Day job TRS_INTEREST: Treasury's daily bank interest accrual (<see cref="TrsInterestService"/>; Ahmed, 11 Dec 2026).</summary>
public sealed class TrsInterestEodJob(TrsInterestService interest) : IEodJob
{
    public string JobCode => "TRS_INTEREST";
    public string ModuleCode => "TRS";
    public string NameEn => "Treasury: daily bank interest accrual";
    public string NameAr => "الخزينة: استحقاق فوائد البنوك اليومي";
    public string DescriptionEn => "Interest of every active tranche for the day (outstanding × the rate of the day ÷ the day basis); missed days are caught up. "
        + "GL: one CAP-TRS set for the day, one journal per bank, Dr interest expense / Cr accrued interest payable per tranche.";
    public string DescriptionAr => "فوائد كل شريحة مفعلة عن اليوم (الرصيد × سعر اليوم ÷ أساس الأيام)، مع استدراك الأيام الفائتة. "
        + "القيد: مجموعة CAP-TRS واحدة لليوم، وقيد لكل بنك، مدين مصروف الفوائد / دائن الفوائد المستحقة لكل شريحة.";
    public IReadOnlyList<EodParameterDefinition> Parameters => [];

    public async Task<EodJobOutcome> RunAsync(EodJobContext context, CancellationToken cancellationToken)
    {
        var r = await interest.AccrueAsync(context.BusinessDate, cancellationToken);
        if (r.Tranches == 0) return new EodJobOutcome(0, "No active tranche to accrue.");
        var text = string.Create(CultureInfo.InvariantCulture, $"{r.Tranches} tranches, {r.Days} tranche-days: interest {r.Interest:#,0.00}.")
            + (r.GlTranSetId is null ? string.Empty : $" GL: {r.GlTranSetId}.");
        return new EodJobOutcome(r.Tranches, text);
    }
}
