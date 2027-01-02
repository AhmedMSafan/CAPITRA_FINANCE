// Treasury (redesigned from FINOVA app 210, agreed with Ahmed 5 Nov 2026): its Home card opens the Treasury home, Banks and Transaction Posting (18 Dec 2026). Bank Limits (facilities as a
// tree of tranches and sublimits) stays only for Factoring until it is revisited; it is no longer in the menu.
import type { RouteRecordRaw } from 'vue-router'

const meta = (functionName: string) => ({ moduleName: 'TREASURY', functionName })

export const trsRoutes: RouteRecordRaw[] = [
  // Treasury home (18 Dec 2026): two cards, Banks and Transaction Posting
  { path: 'trs', name: 'trs-home', component: () => import('@/modules/home/pages/HomePage.vue'), props: { group: 'treasury' }, meta: meta('Treasury') },
  // Treasury > Banks (10 Dec 2026): each bank's default rate, GL accounts, current accounts, facilities and tranches
  { path: 'trs/banks', name: 'trs-banks', component: () => import('./pages/TrsBanksPage.vue'), meta: meta('Banks') },
  // Treasury > Transaction Posting (18 Dec 2026; the Transactions module until then): capital increase and insurance premium to the insurer
  { path: 'trs/transaction-posting', name: 'trs-transaction-posting', component: () => import('./pages/TrsTransactionPostingPage.vue'), meta: meta('Transaction Posting') },
  { path: 'trs/transaction-posting/history', name: 'trs-transaction-history', component: () => import('./pages/TrsTransactionHistoryPage.vue'), meta: meta('Transaction Posting History') },
  { path: 'trs/bank-limits', name: 'trs-bank-limits', component: () => import('./pages/TrsBankLimitsPage.vue'), meta: meta('Bank Limits') },
  // the Treasury Disburse step of DISBURSEMENT_REQUEST_WF opens here (BPMN route trs-disburse, disbursementId = ENTITY_ID)
  {
    path: 'trs/disbursements/:disbursementId(\\d+)/funding', name: 'trs-disburse', component: () => import('./pages/TrsDisbursePage.vue'),
    meta: meta('Treasury Disburse')
  }
]
