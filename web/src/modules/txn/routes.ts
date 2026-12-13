// Transactions (agreed with Ahmed, 13 Dec 2026): built-in transaction types with fixed GL entries, like T24's Funds Transfer.
import type { RouteRecordRaw } from 'vue-router'

export const txnRoutes: RouteRecordRaw[] = [
  { path: 'transactions', name: 'transactions', component: () => import('./pages/TransactionsPage.vue'), meta: { moduleName: 'TRANSACTIONS', functionName: 'Transactions' } }
]
