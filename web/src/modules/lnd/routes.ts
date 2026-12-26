// Retail Lending (microfinance and consumer finance, new development agreed with Ahmed 4 Nov 2026). Its first page is Parameters:
// the legal figures and policy values the lending engine reads, each with an effective date and a second user's approval.
import type { RouteRecordRaw } from 'vue-router'

const meta = (functionName: string) => ({ moduleName: 'RETAIL LENDING', functionName })

export const lndRoutes: RouteRecordRaw[] = [
  { path: 'lnd', redirect: { name: 'lnd-workspace' } },
  // the Consumer Finance Workspace, as the Factoring Workspace: the customers, then one customer's loans and payments
  { path: 'lending', name: 'lnd-workspace', component: () => import('./pages/LendingWorkspacePage.vue'), meta: meta('Consumer Finance Workspace') },
  {
    path: 'lending/customer/:clientId(\\d+)', name: 'lnd-customer', component: () => import('./pages/LendingCustomerWorkspace.vue'),
    props: (r) => ({ clientId: Number(r.params.clientId) }), meta: meta('Consumer Finance Customer Workspace')
  },
  { path: 'lnd/parameters', name: 'lnd-parameters', component: () => import('./pages/LndParametersPage.vue'), meta: meta('Consumer Finance Parameters') },
  // the month-end provisions and the written-off finances (23 Dec 2026)
  { path: 'lnd/provisions', name: 'lnd-provisions', component: () => import('./pages/LndProvisionsPage.vue'), meta: meta('Provisions') },
  { path: 'lnd/eod', name: 'lnd-eod', component: () => import('./pages/LndEodPage.vue'), meta: meta('End of Day') },
  // New Finance: a full page; from a customer, the customer comes filled in (?clientId=)
  { path: 'lending/finance/new', name: 'lnd-finance-new', component: () => import('./pages/LndFinanceNewPage.vue'), meta: meta('New Finance') },
  { path: 'lnd/loans', name: 'lnd-loans', component: () => import('./pages/LndLoansPage.vue'), meta: meta('All finances') },
  {
    path: 'lnd/loans/:loanId(\\d+)', name: 'lnd-loan', component: () => import('./pages/LndLoanPage.vue'),
    props: (r) => ({ loanId: Number(r.params.loanId) }), meta: meta('Loan')
  },
  {
    // the finance summary (14 Dec 2026): a page of its own, Back returns to the page it was opened from
    path: 'lnd/loans/:loanId(\\d+)/summary', name: 'lnd-finance-summary', component: () => import('./pages/LndFinanceSummaryPage.vue'),
    props: (r) => ({ loanId: Number(r.params.loanId) }), meta: meta('Finance summary')
  },
  {
    // a finance's customer documents: key facts, early settlement quote, statement, clearance letter (9 Dec 2026)
    path: 'lnd/loans/:loanId(\\d+)/document/:kind(key-facts|payoff|statement|clearance|schedule)', name: 'lnd-document', component: () => import('./pages/LndDocumentPage.vue'),
    props: (r) => ({ loanId: Number(r.params.loanId), kind: String(r.params.kind) }), meta: meta('Finance documents')
  }
]
