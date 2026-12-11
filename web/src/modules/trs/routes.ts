// Treasury (redesigned from FINOVA app 210, agreed with Ahmed 5 Nov 2026): its Home card opens Banks (11 Dec 2026). Bank Limits (facilities as a
// tree of tranches and sublimits) stays only for Factoring until it is revisited; it is no longer in the menu.
import type { RouteRecordRaw } from 'vue-router'

const meta = (functionName: string) => ({ moduleName: 'TREASURY', functionName })

export const trsRoutes: RouteRecordRaw[] = [
  { path: 'trs', redirect: { name: 'trs-banks' } },
  // Treasury > Banks (10 Dec 2026): each bank's default rate, GL accounts, current accounts, facilities and tranches
  { path: 'trs/banks', name: 'trs-banks', component: () => import('./pages/TrsBanksPage.vue'), meta: meta('Banks') },
  { path: 'trs/bank-limits', name: 'trs-bank-limits', component: () => import('./pages/TrsBankLimitsPage.vue'), meta: meta('Bank Limits') },
  // the Treasury Disburse step of DISBURSEMENT_REQUEST_WF opens here (BPMN route trs-disburse, disbursementId = ENTITY_ID)
  {
    path: 'trs/disbursements/:disbursementId(\\d+)/funding', name: 'trs-disburse', component: () => import('./pages/TrsDisbursePage.vue'),
    meta: meta('Treasury Disburse')
  }
]
