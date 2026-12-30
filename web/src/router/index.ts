import { createRouter, createWebHistory } from 'vue-router'
import AppLayout from '@/shared/layout/AppLayout.vue'
import { isAuthenticated, isCompanyUser, mustChangePassword } from '@/shared/auth/session'
import { mtgRoutes } from '@/modules/mtg/routes'
import { mffRoutes } from '@/modules/mff/routes'
import { chqRoutes } from '@/modules/chq/routes'
import { crmRoutes } from '@/modules/crm/routes'
import { fctRoutes } from '@/modules/fct/routes'
import { collectionRoutes } from '@/modules/collection/routes'
import { trsRoutes } from '@/modules/trs/routes'
import { lndRoutes } from '@/modules/lnd/routes'
import { tlsRoutes } from '@/modules/tls/routes'
import { scrRoutes } from '@/modules/scr/routes'
import { cmcRoutes } from '@/modules/cmc/routes'
import { regRoutes } from '@/modules/reg/routes'
import { eodRoutes } from '@/modules/eod/routes'

// Every page lives under AppLayout and needs a signed-in user, except the login page.
// Module routes are added here as each module is built (src/modules/{module}).
const router = createRouter({
  history: createWebHistory(import.meta.env.BASE_URL),
  routes: [
    {
      path: '/login',
      name: 'login',
      component: () => import('@/modules/sec/pages/LoginPage.vue'),
      meta: { public: true, moduleName: 'CAPITRA', functionName: 'Login' }
    },
    // opened from e-mailed links, before signing in: a new account chooses its first password, or a user a new one
    {
      path: '/activate',
      name: 'activate',
      component: () => import('@/modules/sec/pages/AccountLinkPage.vue'),
      meta: { public: true, moduleName: 'CAPITRA', functionName: 'Activate account' }
    },
    {
      path: '/reset-password',
      name: 'reset-password',
      component: () => import('@/modules/sec/pages/AccountLinkPage.vue'),
      meta: { public: true, moduleName: 'CAPITRA', functionName: 'Reset password' }
    },
    {
      // the second step of signing in: the authenticator app's code, or its first set-up
      path: '/sign-in/code',
      name: 'sign-in-code',
      component: () => import('@/modules/sec/pages/SecondStepPage.vue'),
      meta: { public: true, moduleName: 'CAPITRA', functionName: 'Sign-in code' }
    },
    {
      path: '/forgot-password',
      name: 'forgot-password',
      component: () => import('@/modules/sec/pages/ForgotPasswordPage.vue'),
      meta: { public: true, moduleName: 'CAPITRA', functionName: 'Forgot password' }
    },
    {
      // outside the layout: a user with a temporary password may call nothing else, so no header, menu or inbox here
      path: '/change-password',
      name: 'change-password',
      component: () => import('@/modules/sec/pages/ChangePasswordPage.vue'),
      meta: { moduleName: 'CAPITRA', functionName: 'Change password' }
    },
    {
      path: '/',
      component: AppLayout,
      children: [
        {
          path: '',
          name: 'home',
          component: () => import('@/modules/home/pages/HomePage.vue'),
          meta: { moduleName: 'HOME', functionName: 'My workspace' }
        },
        // the Mortgage card of Home: the same page with the three mortgage applications
        {
          path: 'mortgage-applications',
          name: 'home-mortgage',
          component: () => import('@/modules/home/pages/HomePage.vue'),
          props: { group: 'mortgage' },
          meta: { moduleName: 'HOME', functionName: 'Mortgage' }
        },
        // the Collection and Repayments card of Home: the same page with App 136's two functions
        {
          path: 'collection-repayments',
          name: 'home-collection',
          component: () => import('@/modules/home/pages/HomePage.vue'),
          props: { group: 'collection' },
          meta: { moduleName: 'HOME', functionName: 'Collection and Repayments' }
        },
        // the Consumer Finance card of Home opens the Consumer Finance Workspace
        { path: 'retail-lending', redirect: { name: 'lnd-workspace' } },
        // the CRM card of Home opens Customers
        { path: 'crm', name: 'home-crm', redirect: { name: 'crm-customers' } },
        // Mortgage (APEX App 105).
        ...mtgRoutes,
        // Mortgage Finance (APEX App 110).
        ...mffRoutes,
        ...chqRoutes,
        // CRM and Factoring (FINOVA_FINANCEING).
        ...crmRoutes,
        ...fctRoutes,
        // Collection and Repayments (APEX App 136).
        ...collectionRoutes,
        // Treasury: bank limits.
        ...trsRoutes,
        // Consumer Finance (Microfinance removed 16 Dec 2026).
        ...lndRoutes,
        // Tools: the Loan Calculator.
        ...tlsRoutes,
        // Screening: the Federation Final List and the member companies' Screening Portal (merged from FINOVA).
        ...scrRoutes,
        ...cmcRoutes,
        // Regulatory Reports (30 Dec 2026): the iScore monthly data file, the FRA reports later.
        ...regRoutes,
        ...eodRoutes,
        // General ledger (APEX App 120).
        {
          path: 'gl',
          name: 'gl-home',
          component: () => import('@/modules/gl/apex/P0001Home.vue'),
          meta: { moduleName: 'GENERAL LEDGER', functionName: 'General Ledger' }
        },
        {
          path: 'gl/account-structure',
          name: 'gl-account-structure',
          component: () => import('@/modules/gl/apex/P0040AccountStructure.vue'),
          meta: { moduleName: 'GENERAL LEDGER', functionName: 'Account Structure & Segments' }
        },
        {
          path: 'gl/chart-of-accounts',
          name: 'gl-chart-of-accounts',
          component: () => import('@/modules/gl/apex/P0002ChartOfAccounts.vue'),
          meta: { moduleName: 'GENERAL LEDGER', functionName: 'Chart of Accounts' }
        },
        {
          path: 'gl/accounting-periods',
          name: 'gl-accounting-periods',
          component: () => import('@/modules/gl/apex/P0030AccountingPeriods.vue'),
          meta: { moduleName: 'GENERAL LEDGER', functionName: 'Accounting Periods' }
        },
        {
          path: 'gl/ledgers',
          name: 'gl-ledgers',
          component: () => import('@/modules/gl/pages/LedgersPage.vue'),
          meta: { moduleName: 'GENERAL LEDGER', functionName: 'Ledgers' }
        },
        {
          path: 'gl/journals',
          name: 'gl-journals',
          component: () => import('@/modules/gl/apex/P0051Journals.vue'),
          meta: { moduleName: 'GENERAL LEDGER', functionName: 'Journals' }
        },
        {
          path: 'gl/journal-entry',
          name: 'gl-journal-entry',
          component: () => import('@/modules/gl/apex/P0050JournalEntry.vue'),
          meta: { moduleName: 'GENERAL LEDGER', functionName: 'Journal Entry' }
        },
        {
          path: 'gl/account-ledger',
          name: 'gl-account-ledger',
          component: () => import('@/modules/gl/apex/P0052AccountLedger.vue'),
          meta: { moduleName: 'GENERAL LEDGER', functionName: 'Account Ledger' }
        },
        {
          path: 'gl/account-balances',
          name: 'gl-account-balances',
          // CAPITRA page (17 Dec 2026, Preview 16), was the APEX report of page 20
          component: () => import('@/modules/gl/pages/GlAccountBalancesPage.vue'),
          meta: { moduleName: 'GENERAL LEDGER', functionName: 'Account Balances' }
        },
        {
          path: 'gl/account-details',
          name: 'gl-p3',
          component: () => import('@/modules/gl/apex/wizard/GlWizardPage.vue'),
          props: { page: 3 },
          meta: { moduleName: 'GENERAL LEDGER', functionName: 'Account Details' }
        },
        {
          // GL > Journal sources (11 Dec 2026): the sources of GL entries in the CAPITRA style
          path: 'gl/journal-sources',
          name: 'gl-journal-sources',
          component: () => import('@/modules/gl/pages/GlJournalSourcesPage.vue'),
          meta: { moduleName: 'GENERAL LEDGER', functionName: 'Module posting controls' }
        },
        // replaced by GL > Journal sources (11 Dec 2026)
        { path: 'gl/event-sources', name: 'gl-p600', redirect: { name: 'gl-journal-sources' } },
        // replaced by GL > Journal sources (11 Dec 2026)
        { path: 'gl/event-source', name: 'gl-p601', redirect: { name: 'gl-journal-sources' } },
        // the old FINOVA auto-accounting pages (accounting events, source values, rule sets, generated entries; Ahmed, 11 Dec 2026):
        // not used by CAPITRA, whose applications post through post_tran_set with Admin > Product Event Rules; old links open GL setup
        ...['accounting-events', 'accounting-event', 'source-values', 'source-value', 'rule-sets', 'rule-set', 'rule-lines', 'generated-entries',
          'generated-entry', 'generated-entry-lines', 'generated-entry-line', 'rule-line']
          .map((x) => ({ path: `gl/${x}`, redirect: { name: 'adm-module', params: { code: 'gl' } } })),
        {
          path: 'gl/financial-statements',
          name: 'gl-financial-statements',
          component: () => import('@/modules/gl/apex/P0056FinancialStatements.vue'),
          meta: { moduleName: 'GENERAL LEDGER', functionName: 'Financial Statements' }
        },
        {
          path: 'gl/help',
          name: 'gl-help',
          component: () => import('@/modules/gl/apex/P0090Help.vue'),
          meta: { moduleName: 'GENERAL LEDGER', functionName: 'General Ledger Help' }
        },
        {
          path: 'gl/reference-data',
          name: 'gl-reference-data',
          component: () => import('@/modules/adm/pages/ReferenceDataPage.vue'),
          props: { module: 'GL' },
          meta: { moduleName: 'GENERAL LEDGER', functionName: 'Reference Data' }
        },
        {
          path: 'gl/reference-data/:lookupName',
          name: 'gl-lookup',
          component: () => import('@/modules/adm/pages/LookupPage.vue'),
          props: true,
          meta: { moduleName: 'GENERAL LEDGER', functionName: 'Reference Data' }
        },
        // Administration: global settings shared by every application.
        {
          path: 'admin',
          name: 'adm-home',
          component: () => import('@/modules/adm/pages/AdministrationPage.vue'),
          meta: { moduleName: 'ADMINISTRATION', functionName: 'Administration' }
        },
        // Module settings: one module's rules on its own page (11 Dec 2026); a change needs a second user's approval.
        // The old page with a tab per module sends ?tab=X to that module's page.
        {
          path: 'admin/module-settings',
          name: 'adm-module-settings',
          redirect: (to) => to.query.tab && String(to.query.tab).toUpperCase() !== 'HISTORY'
            ? { name: 'adm-module-settings-one', params: { code: String(to.query.tab).toLowerCase() } }
            : { name: 'adm-home' }
        },
        {
          path: 'admin/module-settings/:code([a-z]+)',
          name: 'adm-module-settings-one',
          component: () => import('@/modules/adm/pages/ModuleSettingsPage.vue'),
          props: (route) => ({ code: String(route.params.code).toUpperCase() }),
          meta: { moduleName: 'ADMINISTRATION', functionName: 'Module Settings' }
        },
        // Admin > Core Services (15 Dec 2026): the services every business line uses
        {
          path: 'admin/business-lines/consumer-finance/parameters',
          name: 'adm-cf-line-parameters',
          component: () => import('@/modules/adm/pages/CfLineParametersPage.vue'),
          meta: { moduleName: 'ADMINISTRATION', functionName: 'Module Setup' }
        },
        {
          path: 'admin/core-services',
          name: 'adm-core-services',
          component: () => import('@/modules/adm/pages/CoreServicesPage.vue'),
          meta: { moduleName: 'ADMINISTRATION', functionName: 'Module Setup' }
        },
        // one core service's setup, or a business line's Line parameters (11 Dec 2026; 15 Dec 2026)
        {
          path: 'admin/setup/:code([a-z]+)',
          name: 'adm-module',
          component: () => import('@/modules/adm/pages/ModuleSetupPage.vue'),
          props: (route) => ({ code: String(route.params.code).toUpperCase() }),
          meta: { moduleName: 'ADMINISTRATION', functionName: 'Module Setup' }
        },
        // Product and charge setup (FINOVA_FINANCEING Admin Setup)
        {
          // Products by Business Line (14 Dec 2026): the business lines, then one line's products
          path: 'admin/products',
          name: 'adm-products',
          component: () => import('@/modules/adm/pages/ProductLinesPage.vue'),
          meta: { moduleName: 'ADMINISTRATION', functionName: 'Product Catalog' }
        },
        {
          path: 'admin/products/line/:line',
          name: 'adm-products-line',
          component: () => import('@/modules/adm/pages/ProductsPage.vue'),
          props: true,
          meta: { moduleName: 'ADMINISTRATION', functionName: 'Product Catalog' }
        },
        {
          path: 'admin/products/mortgage-portfolio-purchasing',
          name: 'adm-product-mpp',
          component: () => import('@/modules/adm/pages/MortgagePortfolioPurchasingProductPage.vue'),
          meta: { moduleName: 'ADMINISTRATION', functionName: 'Product Parameters' }
        },
        // a Consumer Finance product's versioned terms: its Consumer Finance Terms row action in the Product Catalog
        {
          path: 'admin/products/:productId(\\d+)/lending-terms',
          name: 'adm-product-lending-terms',
          component: () => import('@/modules/adm/pages/LendingProductTermsPage.vue'),
          props: route => ({ lendingProductId: Number(route.params.productId) }),
          meta: { moduleName: 'ADMINISTRATION', functionName: 'Consumer Finance Terms' }
        },
        { path: 'admin/products/lending', redirect: { name: 'adm-products' } },
        {
          path: 'admin/products/:productId(\\d+)/actions',
          name: 'adm-product-actions',
          component: () => import('@/modules/adm/pages/ProductActionsPage.vue'),
          props: route => ({ productId: Number(route.params.productId) }),
          meta: { moduleName: 'ADMINISTRATION', functionName: 'Product Actions' }
        },
        {
          path: 'admin/charges',
          name: 'adm-charges',
          component: () => import('@/modules/adm/pages/ChargesPage.vue'),
          meta: { moduleName: 'ADMINISTRATION', functionName: 'Charges' }
        },
        // End of Day setup (Ahmed, 11 Dec 2026): one Admin link, a small page with its tasks and its setting
        { path: 'admin/end-of-day', name: 'adm-eod', redirect: { name: 'adm-module', params: { code: 'eod' } } },
        {
          path: 'admin/end-of-day/tasks',
          name: 'eod-jobs',
          component: () => import('@/modules/eod/pages/EodJobsPage.vue'),
          meta: { moduleName: 'ADMINISTRATION', functionName: 'End of Day tasks' }
        },
        // the company CAPITRA works for (21 Dec 2026): profile, licence, owners, board, logo and checks
        {
          path: 'admin/company',
          name: 'adm-company',
          component: () => import('@/modules/adm/pages/CompanyProfilePage.vue'),
          meta: { moduleName: 'ADMINISTRATION', functionName: 'Company profile' }
        },
        // the business calendar of all of CAPITRA: weekend days and holidays
        {
          path: 'admin/business-calendar',
          name: 'adm-calendar',
          component: () => import('@/modules/adm/pages/BusinessCalendarPage.vue'),
          meta: { moduleName: 'ADMINISTRATION', functionName: 'Business Calendar' }
        },
        {
          path: 'admin/rate-indexes',
          name: 'adm-rate-indexes',
          component: () => import('@/modules/adm/pages/RateIndexesPage.vue'),
          meta: { moduleName: 'ADMINISTRATION', functionName: 'Rate Maintenance' }
        },
        {
          path: 'admin/product-event-rules',
          name: 'adm-product-event-rules',
          component: () => import('@/modules/adm/pages/ProductEventRulesPage.vue'),
          meta: { moduleName: 'ADMINISTRATION', functionName: 'Product Event Rules' }
        },
        {
          path: 'admin/reference-data',
          name: 'adm-reference-data',
          component: () => import('@/modules/adm/pages/ReferenceDataPage.vue'),
          props: { module: 'ADM' },
          meta: { moduleName: 'ADMINISTRATION', functionName: 'Reference Data' }
        },
        {
          path: 'admin/reference-data/currencies',
          name: 'adm-currencies',
          component: () => import('@/modules/adm/pages/CurrencyPage.vue'),
          meta: { moduleName: 'ADMINISTRATION', functionName: 'Reference Data' }
        },
        {
          path: 'admin/reference-data/:lookupName',
          name: 'adm-lookup',
          component: () => import('@/modules/adm/pages/LookupPage.vue'),
          props: true,
          meta: { moduleName: 'ADMINISTRATION', functionName: 'Reference Data' }
        },
        // Workflow engine (C# BPMN, from FINOVA_FINANCEING): it replaces the APEX workflow engine (App 118).
        {
          path: 'workflowengine',
          name: 'workflow-engine',
          component: () => import('@/modules/wfe/pages/WorkflowHomePage.vue'),
          meta: { moduleName: 'WORKFLOW ENGINE', functionName: 'Home' }
        },
        {
          path: 'workflowengine/registry',
          name: 'workflow-registry',
          component: () => import('@/modules/wfe/pages/WorkflowDefinitionsPage.vue'),
          meta: { moduleName: 'WORKFLOW ENGINE', functionName: 'Workflow Definitions' }
        },
        {
          path: 'workflowengine/designer/:id',
          name: 'workflow-engine-designer',
          component: () => import('@/modules/wfe/pages/WorkflowDesignerPage.vue'),
          props: true,
          meta: { moduleName: 'WORKFLOW ENGINE', functionName: 'Workflow Designer' }
        },
        {
          path: 'workflowengine/forms',
          name: 'workflow-forms',
          component: () => import('@/modules/wfe/pages/WorkflowFormsPage.vue'),
          meta: { moduleName: 'WORKFLOW ENGINE', functionName: 'Document Designer' }
        },
        {
          path: 'workflowengine/monitor',
          name: 'workflow-monitor',
          component: () => import('@/modules/wfe/pages/WorkflowMonitorPage.vue'),
          meta: { moduleName: 'WORKFLOW ENGINE', functionName: 'Process monitor' }
        },
        {
          path: 'workflowengine/data-sources',
          name: 'workflow-data-sources',
          component: () => import('@/modules/wfe/pages/WorkflowDataSourcesPage.vue'),
          meta: { moduleName: 'WORKFLOW ENGINE', functionName: 'Data Sources' }
        },
        {
          path: 'admin/users',
          name: 'admin-users',
          component: () => import('@/modules/sec/pages/UserManagementPage.vue'),
          meta: { moduleName: 'ADMINISTRATION', functionName: 'User Management' }
        },
        {
          // the consents a customer gives (26 Dec 2026, RFP 4.B.2)
          path: 'admin/consent-types',
          name: 'admin-consent-types',
          component: () => import('@/modules/adm/pages/ConsentTypesPage.vue'),
          meta: { moduleName: 'ADMINISTRATION', functionName: 'Consent types' }
        },
        {
          // the maker-checker conflicts report (23 Dec 2026)
          path: 'admin/maker-checker-conflicts',
          name: 'admin-conflicts',
          component: () => import('@/modules/wfe/pages/MakerCheckerConflictsPage.vue'),
          meta: { moduleName: 'ADMINISTRATION', functionName: 'Segregation of duties' }
        },
        {
          path: 'admin/roles',
          name: 'admin-roles',
          component: () => import('@/modules/sec/pages/RoleManagementPage.vue'),
          meta: { moduleName: 'ADMINISTRATION', functionName: 'Role Management' }
        },
        {
          path: 'workflow/inbox',
          name: 'workflow-inbox',
          component: () => import('@/modules/wfe/pages/WorkflowInboxPage.vue'),
          meta: { moduleName: 'WORKFLOW', functionName: 'My Workflow Inbox' }
        },
        {
          path: 'workflow/start',
          name: 'workflow-start',
          component: () => import('@/modules/wfe/pages/WorkflowStartPage.vue'),
          meta: { moduleName: 'WORKFLOW', functionName: 'Start a request' }
        },
        {
          path: 'workflow/out-of-office',
          name: 'workflow-out-of-office',
          component: () => import('@/modules/wfe/pages/WorkflowOutOfOfficePage.vue'),
          meta: { moduleName: 'WORKFLOW', functionName: 'Out of Office' }
        },
        {
          path: 'workflow/tasks/:inboxId',
          name: 'workflow-task',
          component: () => import('@/modules/wfe/pages/WorkflowTaskPage.vue'),
          props: true,
          meta: { moduleName: 'WORKFLOW', functionName: 'Workflow Task' }
        },
        {
          // the generic approval screen (Ahmed, 19 Dec 2026): opened from the Inbox in one click
          path: 'workflow/approvals/:inboxId',
          name: 'workflow-approval',
          component: () => import('@/modules/wfe/pages/WorkflowApprovalPage.vue'),
          props: true,
          meta: { moduleName: 'WORKFLOW', functionName: 'Approval' }
        }
      ]
    },
    {
      path: '/:pathMatch(.*)*',
      redirect: '/'
    }
  ]
})

router.beforeEach(to => {
  const signedIn = isAuthenticated()

  if (!to.meta.public && !signedIn) return { name: 'login', query: { redirect: to.fullPath } }
  // a temporary password must be replaced before anything else
  if (signedIn && mustChangePassword() && to.name !== 'change-password' && !to.meta.public)
    return { name: 'change-password', query: { forced: '1', redirect: to.fullPath } }
  if (to.name === 'login' && signedIn) return { name: isCompanyUser() ? 'scr-portal' : 'home' }
  if (to.name === 'change-password') return true
  // a member company's users screen and nothing else: every page not made for them leads to the Screening Portal
  if (signedIn && isCompanyUser() && !to.meta.public && to.name !== 'scr-portal' && !to.meta.forCompanies) return { name: 'scr-portal' }

  return true
})

export default router
