using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// The reasons a cheque bounces or is rejected (Ahmed, 12 Dec 2026): Cheques Collection now picks the reason from
    /// CHQ_LKP_REJECTION_REASONS, so the common ones are there. Existing reasons are kept.
    /// </summary>
    public partial class ChqRejectionReasons : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                INSERT INTO "CHQ_LKP_REJECTION_REASONS" ("REASON_CODE", "NAME_EN", "NAME_AR", "DISPLAY_ORDER", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                VALUES ('INSUFFICIENT_FUNDS', 'Insufficient funds', 'رصيد غير كاف', 10, true, 'SYSTEM', now(), 1),
                ('SIGNATURE_MISMATCH', 'Signature does not match', 'التوقيع غير مطابق', 20, true, 'SYSTEM', now(), 1),
                ('ACCOUNT_CLOSED', 'Account closed', 'الحساب مغلق', 30, true, 'SYSTEM', now(), 1),
                ('PAYMENT_STOPPED', 'Payment stopped by the drawer', 'إيقاف صرف من الساحب', 40, true, 'SYSTEM', now(), 1),
                ('AMOUNT_MISMATCH', 'Amount in words and figures differ', 'اختلاف المبلغ بالحروف والأرقام', 50, true, 'SYSTEM', now(), 1),
                ('STALE_OR_POST_DATED', 'Stale or post-dated', 'شيك متقادم أو مؤجل التاريخ', 60, true, 'SYSTEM', now(), 1),
                ('ALTERED', 'Cheque altered', 'الشيك به كشط أو تعديل', 70, true, 'SYSTEM', now(), 1),
                ('OTHER', 'Other (see notes)', 'أخرى (انظر الملاحظات)', 80, true, 'SYSTEM', now(), 1)
                ON CONFLICT ("REASON_CODE") DO NOTHING;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
