using Capitra.Domain.Modules.Adm;

namespace Capitra.Application.Modules.Adm.Lookups;

/// <summary>
/// Every lookup served by the generic lookup API and screen: global lists that no APEX page maintains.
/// The App 105 reference data (pages 11 to 40) are copied APEX pages.
/// Add one entry here when a module adds a lookup table.
/// </summary>
public static class LookupRegistry
{
    public static IReadOnlyDictionary<string, LookupDefinition> All { get; } =
        new[]
        {
            LookupDefinition.For<AdmLkpCountry>("country", "ADM", "Countries", "") with
            {
                CodeMaxLength = 2,
                NameMaxLength = 100,
                ShowDisplayOrder = false,
            },
            // Organisation lists used by the general ledger (APEX App 120 set them up by script).
            LookupDefinition.For<AdmLkpLegalEntity>("legal-entity", "GL", "Legal Entities", "") with
            {
                NameMaxLength = 240,
                Fields =
                [
                    new("baseCurrencyCode", "Base Currency", LookupFieldType.Text, MaxLength: 3),
                    new("countryCode", "Country", LookupFieldType.Lookup, LookupName: "country"),
                ],
            },
            LookupDefinition.For<AdmLkpBusinessLine>("business-line", "GL", "Business Lines", "") with { NameMaxLength = 240 },
            // Classes of the Admin Setup charges (FINOVA_FINANCEING Charge Component Types).
            LookupDefinition.For<AdmLkpChargeType>("charge-type", "ADM", "Charge Types", "") with { NameMaxLength = 100, ShowDescription = true },
            // What consumer finance finances: the financed item's category on a consumer finance loan.
            LookupDefinition.For<Capitra.Domain.Modules.Lnd.LndLkpGoodsCategory>("goods-category", "LND", "Consumer Finance Goods Categories", "") with
            {
                NameMaxLength = 100,
                ShowDescription = true,
            },
            // Collections legal cases (Ahmed, 17 Dec 2026): kept in Admin > Core Services > Collection
            LookupDefinition.For<Capitra.Domain.Modules.Col.ColLkpLawyer>("lawyer", "COL", "Lawyers", "") with { NameMaxLength = 200, ShowDescription = true },
            LookupDefinition.For<Capitra.Domain.Modules.Col.ColLkpLegalCaseType>("legal-case-type", "COL", "Legal Case Types", "") with { NameMaxLength = 100 },
            // Purchased Portfolio's own lists and the shared document lists, copied from APEX with their own columns (Ahmed, 31 Dec 2026):
            // the standard lookup screen instead of the old mortgage pages.
            LookupDefinition.Mapped<Capitra.Domain.Modules.Mtg.MtgLkpInquiryType>("inquiry-type", "MTG", "Inquiry Types", "17",
                "InquiryTypeCode", "InquiryNameAr", "InquiryNameEn", "DisplaySeq") with { CodeMaxLength = 50 },
            LookupDefinition.Mapped<Capitra.Domain.Modules.Mtg.MtgLkpDdCheckType>("dd-check-type", "MTG", "Due Diligence Check Types", "19",
                "CheckTypeCode", "CheckNameAr", "CheckNameEn", "DisplaySeq") with
            {
                CodeMaxLength = 50, NameMaxLength = 300, Fields = [new("isMandatory", "Mandatory", LookupFieldType.Boolean)],
            },
            LookupDefinition.Mapped<Capitra.Domain.Modules.Mtg.MtgLkpValuationType>("valuation-type", "MTG", "Valuation Types", "21",
                "ValuationTypeCode", "ValuationNameAr", "ValuationNameEn", "DisplaySeq"),
            LookupDefinition.Mapped<Capitra.Domain.Modules.Mtg.MtgLkpUnitType>("unit-type", "MTG", "Unit Types", "39",
                "UnitTypeCode", "UnitTypeNameAr", "UnitTypeNameEn") with { NameMaxLength = 100 },
            LookupDefinition.Mapped<AdmLkpDecisionType>("decision-type", "MTG", "Decision Types", "25", "DecisionCode", "DecisionNameAr", "DecisionNameEn"),
            LookupDefinition.Mapped<AdmLkpGuaranteeType>("guarantee-type", "MTG", "Guarantee Types", "27",
                "GuaranteeTypeCode", "GuaranteeNameAr", "GuaranteeNameEn", "DisplaySeq") with
            {
                CodeMaxLength = 50, NameMaxLength = 300, Fields = [new("isMandatory", "Mandatory", LookupFieldType.Boolean)],
            },
            LookupDefinition.Mapped<AdmLkpInsuranceType>("insurance-type", "MTG", "Insurance Types", "29", "InsuranceTypeCode", "InsuranceNameAr", "InsuranceNameEn"),
            LookupDefinition.Mapped<AdmLkpRiskLevel>("risk-level", "MTG", "Risk Levels", "31", "RiskLevelCode", "RiskLevelNameAr", "RiskLevelNameEn", "SortOrder") with
            {
                CodeMaxLength = 20, NameMaxLength = 100,
            },
            LookupDefinition.Mapped<AdmLkpPaymentStatus>("payment-status", "MTG", "Payment Statuses", "33", "PaymentStatusCode", "PaymentStatusAr", "PaymentStatusEn") with
            {
                CodeMaxLength = 20, NameMaxLength = 100,
            },
            LookupDefinition.Mapped<AdmLkpChequeStatus>("cheque-status", "MTG", "Cheque Statuses", "35", "ChequeStatusCode", "ChequeStatusAr", "ChequeStatusEn") with
            {
                CodeMaxLength = 20, NameMaxLength = 100,
            },
            LookupDefinition.Mapped<AdmLkpDocumentGroup>("document-group", "ADM", "Document Groups", "13", "GroupCode", "GroupNameAr", "GroupNameEn", "DisplaySeq"),
            LookupDefinition.Mapped<AdmLkpDocumentType>("document-type", "ADM", "Document Types", "15",
                "DocumentTypeCode", "DocumentTypeNameAr", "DocumentTypeName", "SortOrder", "Description") with
            {
                NameMaxLength = 100,
                Fields =
                [
                    new("groupCode", "Group", LookupFieldType.Lookup, LookupName: "document-group"),
                    new("isMandatory", "Mandatory", LookupFieldType.Boolean),
                    new("isExpiryRequired", "Expiry date required", LookupFieldType.Boolean),
                    new("maxFileSizeMb", "Max file size (MB)", LookupFieldType.Number, Min: 1, Max: 100),
                    new("allowedExtensions", "Allowed extensions", LookupFieldType.Text, MaxLength: 200),
                    new("documentCategory", "Category", LookupFieldType.Text, MaxLength: 50),
                ],
            },
        }.ToDictionary(x => x.LookupName, StringComparer.OrdinalIgnoreCase);
}
