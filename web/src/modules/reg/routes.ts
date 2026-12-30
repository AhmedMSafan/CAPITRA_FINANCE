// Regulatory Reports (30 Dec 2026): the reports the company sends to iScore and the FRA, starting with the iScore monthly data file.
import type { RouteRecordRaw } from 'vue-router'

const meta = (functionName: string) => ({ moduleName: 'REGULATORY REPORTS', functionName })

export const regRoutes: RouteRecordRaw[] = [
  { path: 'regulatory-reports', name: 'reg-home', component: () => import('./pages/RegHomePage.vue'), meta: meta('Regulatory Reports') },
  {
    path: 'regulatory-reports/fra-monthly-activity', name: 'reg-fra-monthly', component: () => import('./pages/RegReportPage.vue'), meta: meta('FRA monthly operational activity'),
    props: { code: 'FRA_MONTHLY_ACTIVITY', title: 'FRA monthly operational activity', icon: 'fa-bar-chart',
      descr: 'Contracts, financed values, active clients, governorates and payments received in the month.',
      help: 'Credit limits granted come with the Factoring column; the solvency indicators come from the financial statements, outside the system.' }
  },
  {
    path: 'regulatory-reports/fra-quarterly-aging', name: 'reg-fra-aging', component: () => import('./pages/RegReportPage.vue'), meta: meta('FRA quarterly portfolio aging and provisions'),
    props: { code: 'FRA_QUARTERLY_AGING', title: 'FRA quarterly portfolio aging and provisions', icon: 'fa-hourglass-half',
      descr: 'Consumer finance by days late, stage and bucket, with the provisions, from the last provision run of the quarter.' }
  },
  { path: 'regulatory-reports/iscore', name: 'reg-iscore', component: () => import('./pages/RegIscorePage.vue'), meta: meta('iScore monthly data file') }
]
