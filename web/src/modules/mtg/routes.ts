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

// the reference lists now in the standard lookup screen (Ahmed, 31 Dec 2026): the old list page opens it
const lookups: Record<number, string> = {
  13: 'document-group', 15: 'document-type', 17: 'inquiry-type', 19: 'dd-check-type', 21: 'valuation-type', 25: 'decision-type',
  27: 'guarantee-type', 29: 'insurance-type', 31: 'risk-level', 33: 'payment-status', 35: 'cheque-status', 39: 'unit-type'
}

export const mtgRoutes: RouteRecordRaw[] = [
  ...appPages.filter((p) => lookups[p.page]).map((p) => ({
    path: `mortgage/p${p.page}`, name: `mtg-${p.page}`, redirect: { name: 'adm-lookup', params: { lookupName: lookups[p.page] } }
  }) as RouteRecordRaw),
  // the old developer form (102): developers are made from CRM (31 Dec 2026); it opens the developer page, or the list
  {
    path: 'mortgage/p102', name: 'mtg-102',
    redirect: (to) => to.query.p102_developer_id ? { name: 'mtg-developer', params: { developerId: String(to.query.p102_developer_id) } } : { name: 'mtg-developers' }
  },
  ...appPages.filter((p) => !lookups[p.page] && p.page !== 102).map((p) => ({
    path: p.page === 1 ? 'mortgage' : `mortgage/p${p.page}`,
    name: `mtg-${p.page}`,
    component: rebuilt[p.page] ?? (() => import('./apex/MtgPage.vue')),
    props: rebuilt[p.page] ? {} : { page: p.page },
    meta: { moduleName: 'MORTGAGE', functionName: p.title }
  }) as RouteRecordRaw),
  // the Mortgage Workspace (31 Dec 2026): the Mortgage card of Home opens it
  { path: 'mortgage/workspace', name: 'mtg-workspace', component: () => import('./pages/MtgWorkspacePage.vue'), meta: { moduleName: 'MORTGAGE', functionName: 'Mortgage Workspace' } },
  { path: 'mortgage/developers', name: 'mtg-developers', component: () => import('./pages/MtgDevelopersPage.vue'), meta: { moduleName: 'MORTGAGE', functionName: 'Real Estate Developers' } },
  {
    path: 'mortgage/developers/:developerId(\\d+)', name: 'mtg-developer', component: () => import('./pages/MtgDeveloperPage.vue'),
    props: (r) => ({ developerId: Number(r.params.developerId) }), meta: { moduleName: 'MORTGAGE', functionName: 'Real Estate Developers' }
  }
]
