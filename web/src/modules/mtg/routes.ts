// The pages of App 105 (Mortgage): /mortgage is page 1, /mortgage/p<page> every other page, named mtg-<page>
// (the workflow tasks open their step pages by that name).
import type { RouteRecordRaw } from 'vue-router'
import { appPages } from './apex/pages'

// pages rebuilt in CAPITRA's own screens (Ahmed, 31 Dec 2026: one code standard, as in consumer finance); the APEX page's link opens them
const rebuilt: Record<number, RouteRecordRaw['component']> = {
  101: () => import('./pages/MtgDevelopersPage.vue'),
  // the Disbursement step: pay the developer from a bank limit or our own funds (31 Dec 2026)
  217: () => import('./pages/MtgDisbursementPage.vue')
}

export const mtgRoutes: RouteRecordRaw[] = [
  ...appPages.map((p) => ({
    path: p.page === 1 ? 'mortgage' : `mortgage/p${p.page}`,
    name: `mtg-${p.page}`,
    component: rebuilt[p.page] ?? (() => import('./apex/MtgPage.vue')),
    props: rebuilt[p.page] ? {} : { page: p.page },
    meta: { moduleName: 'MORTGAGE', functionName: p.title }
  }) as RouteRecordRaw),
  { path: 'mortgage/developers', name: 'mtg-developers', component: () => import('./pages/MtgDevelopersPage.vue'), meta: { moduleName: 'MORTGAGE', functionName: 'Real Estate Developers' } },
  { path: 'mortgage/developers/new', name: 'mtg-developer-new', component: () => import('./pages/MtgDeveloperPage.vue'), meta: { moduleName: 'MORTGAGE', functionName: 'Real Estate Developers' } },
  {
    path: 'mortgage/developers/:developerId(\\d+)', name: 'mtg-developer', component: () => import('./pages/MtgDeveloperPage.vue'),
    props: (r) => ({ developerId: Number(r.params.developerId) }), meta: { moduleName: 'MORTGAGE', functionName: 'Real Estate Developers' }
  }
]
