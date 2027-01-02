// The pages of App 105 (Mortgage): /mortgage is page 1, /mortgage/p<page> every other page, named mtg-<page>
// (the workflow tasks open their step pages by that name).
import type { RouteRecordRaw } from 'vue-router'
import { appPages } from './apex/pages'

// pages rebuilt in CAPITRA's own screens (Ahmed, 31 Dec 2026: one code standard, as in consumer finance); the APEX page's link opens them
const rebuilt: Record<number, RouteRecordRaw['component']> = {
  // the Disbursement step: pay the developer from a bank limit or our own funds (31 Dec 2026)
  217: () => import('./pages/MtgDisbursementPage.vue'),
  // the Portfolio screen and Load portfolio data (1 Jan 2027): the portfolio's figures and where its workflow stands; the seller workbook
  203: () => import('./pages/MtgPortfolioPage.vue'),
  208: () => import('./pages/MtgPortfolioImportPage.vue'),
  // the AML Review step: screen the developer and the investors, include or exclude contracts, accept or reject (1 Jan 2027)
  209: () => import('./pages/MtgAmlReviewPage.vue'),
  // the Portfolio Inquiry step: record the inquiries and their results, exclude contracts, approve or reject (2 Jan 2027)
  210: () => import('./pages/MtgInquiryPage.vue'),
  // the Legal Review step: the six legal checks, the sign-off, include or exclude contracts, accept or reject (2 Jan 2027)
  211: () => import('./pages/MtgLegalReviewPage.vue'),
  // the Valuation step: record the valuations and their reports, check the values, complete (2 Jan 2027)
  401: () => import('./pages/MtgValuationPage.vue')
}

// the reference lists now in the standard lookup screen (Ahmed, 31 Dec 2026): the old list page opens it
const lookups: Record<number, string> = {
  13: 'document-group', 15: 'document-type', 17: 'inquiry-type', 19: 'dd-check-type', 21: 'valuation-type', 25: 'decision-type',
  27: 'guarantee-type', 29: 'insurance-type', 31: 'risk-level', 33: 'payment-status', 35: 'cheque-status', 39: 'unit-type'
}

// the old APEX pages removed from CAPITRA (Ahmed, 1 Jan 2027: old home, dashboards, lists and reports nothing opens); an old link opens the
// Mortgage Workspace, a reference list its lookup screen, the developer form the developer (105, 106 Projects: 1 Jan 2027, the Project page)
const removed = [1, 105, 106, 202,2,3,4,5,6,7,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,37,38,39,40,46,101,102,103,104,206,207,301,303,305,306,403,407,501,503,505,606,607,702,704,705,712,714,715,722,733,735,737,738,739,741,742,743,744,745,746,747,749]

export const mtgRoutes: RouteRecordRaw[] = [
  { path: 'mortgage', name: 'mtg-1', redirect: { name: 'mtg-workspace' } },
  {
    path: 'mortgage/p102', name: 'mtg-102',
    redirect: (to) => to.query.p102_developer_id ? { name: 'mtg-developer', params: { developerId: String(to.query.p102_developer_id) } } : { name: 'mtg-developers' }
  },
  // the old Portfolio Details (202): a new portfolio opens the developer's New Portfolio, a draft its page (1 Jan 2027)
  {
    path: 'mortgage/p202', name: 'mtg-202',
    redirect: (to) => {
      const q = Object.fromEntries(Object.entries(to.query).map(([k, v]) => [k.toLowerCase(), String(v ?? '')]))
      return q.p202_portfolio_id ? { name: 'mtg-portfolio-edit', params: { portfolioId: q.p202_portfolio_id } }
        : q.p202_developer_id ? { name: 'mtg-portfolio-new', params: { developerId: q.p202_developer_id } } : { name: 'mtg-workspace' }
    }
  },
  ...removed.filter((p) => p !== 1 && p !== 102 && p !== 202).map((p) => ({
    path: `mortgage/p${p}`, name: `mtg-${p}`,
    redirect: lookups[p] ? { name: 'adm-lookup', params: { lookupName: lookups[p] } } : { name: 'mtg-workspace' }
  }) as RouteRecordRaw),
  ...appPages.map((p) => ({
    path: `mortgage/p${p.page}`,
    name: `mtg-${p.page}`,
    component: rebuilt[p.page] ?? (() => import('./apex/MtgPage.vue')),
    props: rebuilt[p.page] ? {} : { page: p.page },
    meta: { moduleName: 'MORTGAGE', functionName: p.title }
  }) as RouteRecordRaw),
  // the Mortgage Workspace (31 Dec 2026): the Mortgage card of Home opens it
  { path: 'mortgage/workspace', name: 'mtg-workspace', component: () => import('./pages/MtgWorkspacePage.vue'), meta: { moduleName: 'MORTGAGE', functionName: 'Mortgage Workspace' } },
  // a developer's project (1 Jan 2027), in place of FINOVA's Projects Details (page 106)
  { path: 'mortgage/developers/:developerId/projects/new', name: 'mtg-project-new', component: () => import('./pages/MtgProjectPage.vue'), props: (r) => ({ developerId: Number(r.params.developerId) }), meta: { moduleName: 'MORTGAGE', functionName: 'Real Estate Developers' } },
  { path: 'mortgage/developers/:developerId/projects/:projectId', name: 'mtg-project', component: () => import('./pages/MtgProjectPage.vue'), props: (r) => ({ developerId: Number(r.params.developerId), projectId: Number(r.params.projectId) }), meta: { moduleName: 'MORTGAGE', functionName: 'Real Estate Developers' } },
  { path: 'mortgage/portfolios/:portfolioId/edit', name: 'mtg-portfolio-edit', component: () => import('./pages/MtgPortfolioFormPage.vue'), props: (r) => ({ portfolioId: Number(r.params.portfolioId) }), meta: { moduleName: 'MORTGAGE', functionName: 'Purchased Portfolios' } },
  { path: 'mortgage/developers/:developerId/portfolios/new', name: 'mtg-portfolio-new', component: () => import('./pages/MtgPortfolioFormPage.vue'), props: (r) => ({ developerId: Number(r.params.developerId) }), meta: { moduleName: 'MORTGAGE', functionName: 'Purchased Portfolios' } },
  { path: 'mortgage/developers', name: 'mtg-developers', component: () => import('./pages/MtgDevelopersPage.vue'), meta: { moduleName: 'MORTGAGE', functionName: 'Real Estate Developers' } },
  {
    path: 'mortgage/developers/:developerId(\\d+)', name: 'mtg-developer', component: () => import('./pages/MtgDeveloperPage.vue'),
    props: (r) => ({ developerId: Number(r.params.developerId) }), meta: { moduleName: 'MORTGAGE', functionName: 'Real Estate Developers' }
  }
]
