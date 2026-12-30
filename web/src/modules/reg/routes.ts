// Regulatory Reports (30 Dec 2026): the reports the company sends to iScore and the FRA, starting with the iScore monthly data file.
import type { RouteRecordRaw } from 'vue-router'

const meta = (functionName: string) => ({ moduleName: 'REGULATORY REPORTS', functionName })

export const regRoutes: RouteRecordRaw[] = [
  { path: 'regulatory-reports', name: 'reg-home', component: () => import('./pages/RegHomePage.vue'), meta: meta('Regulatory Reports') },
  { path: 'regulatory-reports/fra-monthly-activity', name: 'reg-fra-monthly', component: () => import('./pages/RegFraMonthlyPage.vue'), meta: meta('FRA monthly operational activity') },
  { path: 'regulatory-reports/iscore', name: 'reg-iscore', component: () => import('./pages/RegIscorePage.vue'), meta: meta('iScore monthly data file') }
]
