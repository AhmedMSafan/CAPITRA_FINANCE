// Collection and Repayments (APEX App 136): Customer Payment Sources (pages 5, 7, 6), Cheques Collection (page 712), Collection Batches,
// and Customer Payments (claims of disbursement charges paid from payment sources).
import type { RouteRecordRaw } from 'vue-router'

const meta = (functionName: string) => ({ moduleName: 'COLLECTION AND REPAYMENTS', functionName })

export const collectionRoutes: RouteRecordRaw[] = [
  { path: 'collection-repayments/payment-sources', name: 'collection-repayments', component: () => import('./pages/RepaymentsPage.vue'), meta: meta('Customer Payment Sources') },
  { path: 'collection-repayments/payment-sources/new', name: 'collection-bank-transfer', component: () => import('./pages/BankTransferPage.vue'), meta: meta('New Bank Transfer') },
  // a bank transfer: any user other than the one who saved it approves or rejects it here (11 Dec 2026)
  {
    path: 'collection-repayments/bank-transfers/:repaymentTxnId(\\d+)', name: 'collection-bank-transfer-approval',
    component: () => import('./pages/BankTransferApprovalPage.vue'),
    props: (r) => ({ repaymentTxnId: Number(r.params.repaymentTxnId) }), meta: meta('Bank Transfer')
  },
  { path: 'collection-repayments/payment-sources/:repaymentTxnId(\\d+)', name: 'collection-repayment', component: () => import('./pages/RepaymentPage.vue'), props: (r) => ({ repaymentTxnId: Number(r.params.repaymentTxnId) }), meta: meta('Payment Source') },
  { path: 'collection-repayments/cheques', name: 'collection-cheques', component: () => import('./pages/ChequesCollectionPage.vue'), meta: meta('Cheques Collection') },
  { path: 'collection-repayments/batches', name: 'collection-batches', component: () => import('./pages/CollectionBatchesPage.vue'), meta: meta('Cheque Collection History') },
  { path: 'collection-repayments/batches/:collectionBatchId(\\d+)', name: 'collection-batch', component: () => import('./pages/CollectionBatchPage.vue'), props: (r) => ({ collectionBatchId: Number(r.params.collectionBatchId) }), meta: meta('Cheque Collection History') },
  // Administration > Collection > Assignment rules (Collections Phase 3 A, 18 Dec 2026)
  { path: 'admin/collection/assignment-rules', name: 'collection-assignment-rules', component: () => import('./pages/CollectionAssignRulesPage.vue'), meta: meta('Assignment rules') },
  { path: 'collection-repayments/customer-payments', name: 'collection-customer-payments', component: () => import('./pages/CustomerPaymentsPage.vue'), meta: meta('Pay Customer Dues') },
  { path: 'collection-repayments/payments-history', name: 'collection-payments-history', component: () => import('./pages/PaymentsHistoryPage.vue'), meta: meta('Customer Payments History') },
  // Collections Phase 1 (16 Dec 2026): worklist, customer collection page, demand letter, dashboard
  { path: 'collection-repayments/collections', name: 'collections-worklist', component: () => import('./pages/CollectionsWorklistPage.vue'), meta: meta('Collections Worklist') },
  { path: 'collection-repayments/collections/dashboard', name: 'collections-dashboard', component: () => import('./pages/CollectionsDashboardPage.vue'), meta: meta('Collections Dashboard') },
  {
    path: 'collection-repayments/collections/:loanId(\\d+)', name: 'collection-case', component: () => import('./pages/CollectionCasePage.vue'),
    props: (r) => ({ loanId: Number(r.params.loanId) }), meta: meta('Collections Worklist')
  },
  {
    path: 'collection-repayments/collections/:loanId(\\d+)/letter', name: 'collection-letter', component: () => import('./pages/CollectionLetterPage.vue'),
    props: (r) => ({ loanId: Number(r.params.loanId) }), meta: meta('Collections Worklist')
  }
]
