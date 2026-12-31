using Capitra.Application.Modules.Gl.Journals;
using Capitra.Application.Modules.Apex;
using Capitra.Application.Modules.Gl.Setup;
using Capitra.Application.Modules.Adm.Lookups;
using Capitra.Application.Modules.Wfe;
using Microsoft.Extensions.DependencyInjection;

namespace Capitra.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddCapitraApplication(this IServiceCollection services)
    {
        services.AddScoped<IAdmLookupService, AdmLookupService>();
        services.AddScoped<Modules.Adm.Currencies.AdmCurrencyService>();
        services.AddScoped<Modules.Adm.Rates.AdmRateIndexService>();
        services.AddScoped<Modules.Adm.Calendar.AdmCalendarService>();
        services.AddScoped<Modules.Adm.Calendar.BusinessDay>();
        services.AddScoped<Modules.Adm.Settings.IModuleSettings, Modules.Adm.Settings.ModuleSettings>();
        services.AddScoped<Modules.Adm.Settings.AdmModuleSettingService>();
        services.AddScoped<Modules.Fin.FinCompanyService>();
        services.AddScoped<Modules.Lnd.LndParameterService>();
        services.AddScoped<Modules.Lnd.ILndParameters>(sp => sp.GetRequiredService<Modules.Lnd.LndParameterService>());
        services.AddScoped<Modules.Lnd.LndProductVersionService>();
        services.AddScoped<Modules.Lnd.LndLoanService>();
        services.AddScoped<Modules.Lnd.LndDisbursementService>();
        services.AddScoped<Modules.Lnd.LndReceiptService>();
        services.AddScoped<Modules.Lnd.LndEodService>();
        // End of Day: the night batch of every application; each application adds its jobs (IEodJob)
        services.AddScoped<Modules.Eod.EodService>();
        services.AddScoped<Modules.Eod.IEodJob, Modules.Lnd.LndDailyEodJob>();
        services.AddScoped<Modules.Eod.IEodJob, Modules.Scr.ScrInvoicesEodJob>();
        services.AddScoped<Modules.Eod.IEodJob, Modules.Trs.TrsInterestEodJob>();
        services.AddScoped<Modules.Eod.IEodJob, Modules.Fct.ColSettlementsEodJob>();
        services.AddScoped<Modules.Eod.IEodJob, Modules.Fct.ColRemindersEodJob>();
        services.AddScoped<Modules.Eod.IEodJob, Modules.Fct.ColAutoAssignEodJob>();
        services.AddScoped<Modules.Eod.IEodJob, Modules.Lnd.LndProvisionsEodJob>();
        services.AddScoped<Modules.Lnd.LndWriteOffService>();
        services.AddScoped<Modules.Lnd.LndCfCancellationService>();
        services.AddScoped<Modules.Lnd.LndCfSupplierFinances>();
        services.AddScoped<Modules.Reg.RegIscoreFileService>();
        services.AddScoped<Modules.Reg.RegReportFileService>();
        services.AddScoped<Modules.Lnd.LndClearanceService>();
        services.AddScoped<Modules.Lnd.LndHardshipService>();
        services.AddScoped<Modules.Lnd.LndLateFeeWaiverService>();
        services.AddScoped<Modules.Lnd.LndProvisionService>();
        services.AddScoped<Modules.Wfe.WfeConflictsService>();
        services.AddScoped<Modules.Lnd.LndReceiptReversalService>();
        services.AddScoped<Modules.Lnd.LndWorkspaceService>();
        services.AddScoped<Modules.Tls.TlsLoanScenarioService>();
        services.AddScoped<Modules.Adm.Products.AdmChargeService>();
        services.AddScoped<Modules.Adm.Products.AdmProductService>();
        services.AddScoped<Modules.Adm.Products.AdmProductEventRuleService>();
        services.AddScoped<Modules.Adm.Products.AdmProductActionService>();
        services.AddScoped<Modules.Adm.Products.ProductActionPosting>();

        // Factoring (FINOVA_FINANCEING factoring module).
        services.AddScoped<Modules.Crm.CrmClientService>();
        services.AddScoped<Modules.Crm.CrmCustomer360Service>();
        services.AddScoped<Modules.Crm.CrmConsentService>();
        services.AddScoped<Modules.Crm.CrmComplaintService>();
        services.AddScoped<Modules.Crm.IIscoreClient, Modules.Crm.IscoreClient>();
        services.AddScoped<Modules.Crm.CrmIscoreService>();
        services.AddScoped<Modules.Crm.LndIscoreService>();
        services.AddScoped<Modules.Crm.CrmCustomerOverviewService>();
        services.AddScoped<Modules.Trs.TrsLimitsService>();
        services.AddScoped<Modules.Trs.TrsBanksService>();
        services.AddScoped<Modules.Trs.TrsInterestService>();
        services.AddScoped<Modules.Trs.TrsDisburseService>();
        services.AddScoped<Modules.Wfe.IWfeTaskCompletionHandler, Modules.Trs.TrsDisburseCompletionHandler>();
        services.AddScoped<Modules.Crm.CrmDisbursementRequestService>();
        services.AddScoped<Modules.Crm.CrmInvoiceEntryService>();
        services.AddScoped<Modules.Crm.CrmDisbursementProcessService>();
        services.AddScoped<Modules.Fct.FctCustomerClaimService>();
        services.AddScoped<Modules.Fct.FctDisbursementSummaryService>();
        services.AddScoped<Modules.Crm.CrmDisbursementCompletionService>();
        services.AddScoped<Modules.Wfe.IWfeTaskCompletionHandler, Modules.Crm.CrmInvoiceUploadCompletionHandler>();
        services.AddScoped<Modules.Fct.FctCollectionRepaymentService>();
        services.AddScoped<Modules.Fct.FctWorkspaceService>();
        services.AddScoped<Modules.Fct.FctApplicationService>();
        services.AddScoped<Modules.Fct.FctReviewService>();
        services.AddScoped<Modules.Fct.FctDocumentService>();
        services.AddScoped<Modules.Fct.FctStepService>();
        services.AddScoped<Modules.Wfe.IWfeTaskCompletionHandler, Modules.Fct.FctLegalReviewCompletionHandler>();
        services.AddScoped<Modules.Scr.ScrStaffService>();
        services.AddScoped<Modules.Scr.ScrStepService>();
        services.AddScoped<Modules.Scr.ScrInquiryService>();
        services.AddScoped<Modules.Scr.ScrApiClientService>();
        services.AddScoped<Modules.Scr.ScrCompanyService>();
        services.AddScoped<Modules.Scr.ScrBillingService>();
        services.AddScoped<Modules.Wfe.IWfeTaskCompletionHandler, Modules.Scr.ScrDecisionWorkflowHandler>();
        services.AddScoped<Modules.Crm.CfSuppliers.CrmCfSupplierService>();
        services.AddScoped<Modules.Wfe.IWfeTaskCompletionHandler, Modules.Crm.CfSuppliers.CrmCfSupplierWorkflowHandler>();
        services.AddScoped<Modules.Fct.ColBankTransferService>();
        services.AddScoped<Modules.Fct.ColCustomerAccountService>();
        services.AddScoped<Modules.Fct.ColCustomerDuesService>();
        services.AddScoped<Modules.Fct.ColReturnedChequeCharges>();
        services.AddScoped<Modules.Trs.TrsTransactionPostingService>();
        services.AddScoped<Modules.Fct.ColBankTransferPosting>();
        services.AddScoped<Modules.Wfe.IWfeTaskCompletionHandler, Modules.Lnd.LndCfFinanceWorkflowHandler>();
        services.AddScoped<Modules.Lnd.LndCfFinanceService>();
        services.AddScoped<Modules.Lnd.LndCfChargesPlanner>();
        services.AddScoped<Modules.Lnd.LndCfFundingService>();
        services.AddScoped<Modules.Lnd.LndFinanceSummaryService>();
        services.AddScoped<Modules.Lnd.LndDuesPaymentService>();
        services.AddScoped<Modules.Fct.ColPaymentReversalService>();
        services.AddScoped<Modules.Fct.ColPendingActions>();
        services.AddScoped<Modules.Fct.ColCustomerRefundService>();
        services.AddScoped<Modules.Fct.ColCollectionsService>();
        services.AddScoped<Modules.Lnd.LndSettlementService>();
        services.AddScoped<Modules.Fct.ColSettlementService>();
        services.AddScoped<Modules.Fct.ColPhase3Service>();
        services.AddScoped<Modules.Wfe.IWfeTaskClaimHandler, Modules.Fct.ColSettlementClaimHandler>();
        services.AddScoped<Modules.Fct.ColLegalService>();
        services.AddScoped<Modules.Fct.ColReversalService>();
        services.AddScoped<Modules.Lnd.LndCfControls>();
        services.AddScoped<Modules.Lnd.LndDisclosureService>();
        services.AddScoped<Modules.Lnd.LndCfEligibilityCheck>();
        services.AddScoped<Modules.Lnd.LndIncomeCheck>();
        services.AddScoped<Modules.Lnd.LndLegalRules>();
        services.AddScoped<Modules.Lnd.LndCommercialPaperService>();
        services.AddScoped<Modules.Crm.CrmClientIdImageService>();
        services.AddScoped<Modules.Lnd.LndLoanDocumentService>();
        services.AddScoped<Modules.Lnd.LndCfRulesService>();
        services.AddScoped<Modules.Lnd.LndCfClaimService>();
        services.AddScoped<Modules.Lnd.LndCfStepsService>();



        // Portfolio workflow steps: one service per step.

        // General ledger (APEX App 120).
        services.AddScoped<GlCoaSetup>();
        services.AddScoped<GlPeriodSetup>();
        services.AddScoped<GlPeriodControl>();
        services.AddScoped<GlCoaCombination>();
        services.AddScoped<GlJournalProcessing>();
        services.AddScoped<GlPostingEngine>();
        services.AddScoped<GlPostingApi>();
        services.AddScoped<GlTranSetIds>();
        services.AddScoped<Modules.Gl.Sources.GlJournalSourcesService>();
        services.AddScoped<Modules.Gl.Balances.GlAccountBalancesService>();

        services.AddScoped<WfeRuntime>();
        services.AddScoped<WfeDefinitions>();
        services.AddScoped<WfeInbox>();
        // the generic approval (Ahmed, 19 Dec 2026): one workflow, one screen; each module adds an IWfeApprovalHandler
        services.AddScoped<WfeApprovals>();
        services.AddScoped<WfeRecall>();
        services.AddScoped<Modules.Wfe.IWfeTaskClaimHandler, Modules.Wfe.WfeApprovalClaimHandler>();
        services.AddScoped<Modules.Wfe.IWfeApprovalHandler, Modules.Trs.TrsApprovalHandler>();
        services.AddScoped<Modules.Wfe.IWfeApprovalHandler, Modules.Fct.ColApprovalHandler>();
        services.AddScoped<Modules.Wfe.IWfeApprovalHandler, Modules.Lnd.LndApprovalHandler>();
        services.AddScoped<Modules.Wfe.IWfeApprovalHandler, Modules.Mtg.Developers.MppApprovalHandler>();
        services.AddScoped<Modules.Mtg.Developers.MtgDeveloperService>();
        services.AddScoped<Modules.Mtg.Developers.MppTermsService>();
        services.AddScoped<Modules.Mtg.Developers.MtgPortfolioFundingService>();
        services.AddScoped<Modules.Wfe.IWfeApprovalHandler, Modules.Crm.CrmApprovalHandler>();
        // payments from bank limits (Ahmed, 19 Dec 2026): the checks and usages, and Going above a rule
        services.AddScoped<Modules.Trs.TrsLimitFunding>();
        services.AddScoped<Modules.Wfe.IWfeApprovalHandler, Modules.Trs.TrsLimitOverrideHandler>();
        services.AddScoped<WfeOutOfOfficeService>();
        services.AddScoped<WfeDataSources>();
        services.AddScoped<WfeForms>();
        services.AddScoped<WfeSla>();
        services.AddScoped<WfeMonitor>();
        services.AddScoped<WfeAlerts>();

        // Copied APEX pages: every on-demand process found in this assembly, looked up by app, page and name.
        foreach (var type in typeof(DependencyInjection).Assembly.GetTypes()
                     .Where(t => t is { IsClass: true, IsAbstract: false, IsPublic: true } && typeof(IApexProcess).IsAssignableFrom(t)))
            services.AddScoped(typeof(IApexProcess), type);

        // Wizard-built reports and forms of the copied pages.
        foreach (var region in Modules.Gl.Pages.GlApexRegions.All.Concat(Modules.Mtg.Pages.MtgApexRegions.All).Concat(Modules.Mff.Pages.MffApexRegions.All).Concat(Modules.Chq.Pages.ChqApexRegions.All))
            services.AddSingleton(region);
        foreach (var lov in Modules.Gl.Pages.GlApexRegions.Lovs.Concat(Modules.Mtg.Pages.MtgApexRegions.Lovs).Concat(Modules.Mff.Pages.MffApexRegions.Lovs).Concat(Modules.Chq.Pages.ChqApexRegions.Lovs))
            services.AddSingleton(lov);

        // Reports on a SQL query and SQL select lists, translated from Oracle (MtgApexSql), and the page processes around the forms.
        foreach (var report in Modules.Mtg.Pages.MtgApexSql.Reports.Concat(Modules.Mff.Pages.MffApexSql.Reports).Concat(Modules.Chq.Pages.ChqApexSql.Reports))
            services.AddSingleton(report);
        foreach (var lov in Modules.Mtg.Pages.MtgApexSql.Lovs.Concat(Modules.Mff.Pages.MffApexSql.Lovs).Concat(Modules.Chq.Pages.ChqApexSql.Lovs))
            services.AddSingleton(lov);
        foreach (var load in Modules.Mtg.Pages.MtgApexSql.Loads.Concat(Modules.Mff.Pages.MffApexSql.Loads).Concat(Modules.Chq.Pages.ChqApexSql.Loads))
            services.AddSingleton(load);
        foreach (var type in typeof(DependencyInjection).Assembly.GetTypes()
                     .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IApexFormHooks).IsAssignableFrom(t)))
            services.AddScoped(typeof(IApexFormHooks), type);
        services.AddScoped<ApexProcessRegistry>();
        services.AddSingleton<ApexSessionStore>();
        services.AddScoped<ApexSession>();

        // The PL/SQL packages App 105 calls, ported.
        services.AddScoped<Modules.Mtg.Packages.MtgFinancePackage>();
        services.AddScoped<Modules.Mtg.Packages.MtgPurchasedPortfolioPackage>();
        services.AddScoped<Modules.Mtg.Packages.MtgValidationPackage>();
        services.AddScoped<Modules.Mtg.Packages.MtgWorkflowSteps>();
        services.AddScoped<Modules.Mtg.Packages.MtgApprovalPackage>();
        services.AddScoped<Modules.Mtg.Packages.MtgSettlementPackage>();
        services.AddScoped<Modules.Mtg.Packages.MtgDisbursementPackage>();
        services.AddScoped<Modules.Mff.Packages.MffParamPackage>();
        services.AddScoped<Modules.Mff.Packages.MffRulesPackage>();
        services.AddScoped<Modules.Mff.Packages.MffWorkflowPackage>();
        services.AddScoped<Modules.Mff.Packages.MffControlPackage>();
        services.AddScoped<Modules.Mff.Packages.MffAmortPackage>();
        services.AddScoped<Modules.Mff.Packages.MffCalcPackage>();
        services.AddScoped<Modules.Chq.Packages.ChqEventPackage>();
        services.AddScoped<Modules.Chq.Packages.ChqActionPackage>();
        services.AddScoped<Modules.Chq.Packages.ChqUploadPackage>();
        services.AddScoped<Modules.Mff.Packages.MffServicingPackage>();
        services.AddScoped<Modules.Mff.Packages.MffAuditPackage>();
        services.AddScoped<Modules.Mff.Packages.MffImportPackage>();

        return services;
    }
}
