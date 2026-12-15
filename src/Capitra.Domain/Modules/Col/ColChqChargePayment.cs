using Capitra.Domain.Common;

namespace Capitra.Domain.Modules.Col;

/// <summary>
/// COL_CHQ_CHARGE_PAYMENTS (Ahmed, 15 Dec 2026): one payment source's part of a returned cheque charge paid in Collection › Pay Customer
/// Dues (CHQ_BANK_CHARGES type RETURN_FEE). The parts of one payment share its GL transaction set; IS_REVERSED once the payment is reversed.
/// </summary>
public class ColChqChargePayment : AuditableEntity
{
    public long ChargePaymentId { get; set; }

    public long ChargeId { get; set; }

    public long ClientId { get; set; }

    public long RepaymentSourceId { get; set; }

    public long RepaymentTxnId { get; set; }

    public DateOnly PaymentDate { get; set; }

    public decimal PaymentAmount { get; set; }

    public string GlTranSetId { get; set; } = string.Empty;

    public bool IsReversed { get; set; }
}
