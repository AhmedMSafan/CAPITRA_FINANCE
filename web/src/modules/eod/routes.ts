// End of Day: the night batch of every application (Retail Lending, Screening ...), run by an administrator. Its setup (the tasks and the
// weekend setting) is in Admin > Core Services > End of Day (Ahmed, 11 Dec 2026).
import type { RouteRecordRaw } from 'vue-router'

const meta = (functionName: string) => ({ moduleName: 'END OF DAY', functionName })

export const eodRoutes: RouteRecordRaw[] = [
  { path: 'eod', name: 'eod-home', component: () => import('./pages/EodPage.vue'), meta: meta('End of Day') },
  { path: 'eod/jobs', redirect: { name: 'eod-jobs' } }
]
