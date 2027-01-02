<template>
  <!-- Purchased Portfolio › a portfolio (Ahmed, 1 Jan 2027), CAPITRA's own screen in place of FINOVA's Portfolio Workspace (page 203), as the Developer
       Workspace: one compact card (the portfolio and its figures), where the workflow stands, then the terms and the Investors, Contracts and History tabs. -->
  <div class="fx fc">
    <div class="fx-head">
      <div>
        <nav class="fc-crumbs" :aria-label="tr('Breadcrumb')">
          <RouterLink to="/">{{ tr('Home') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink :to="{ name: 'mtg-workspace' }">{{ tr('Mortgage Workspace') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink v-if="pf" :to="{ name: 'mtg-developer', params: { developerId: pf.developerId }, query: { tab: 'portfolios' } }">{{ tr('Developer Workspace') }}</RouterLink>
          <span v-if="pf" aria-hidden="true">›</span>
          <b>{{ tr('Portfolio') }}</b>
        </nav>
        <h1>{{ tr('Portfolio') }} {{ pf?.portfolioNo ?? '' }}</h1>
      </div>
      <div class="fx-actions">
        <RouterLink v-if="pf && canEdit" :to="{ name: 'mtg-portfolio-edit', params: { portfolioId: pf.portfolioId } }" class="fx-btn">
          <span class="fa fa-pencil" aria-hidden="true"></span>{{ tr('Edit details') }}
        </RouterLink>
        <RouterLink v-if="pf" :to="{ name: 'mtg-developer', params: { developerId: pf.developerId }, query: { tab: 'portfolios' } }" class="fx-btn">
          <span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Back to Developer Workspace') }}
        </RouterLink>
      </div>
    </div>

    <div v-if="loading" class="fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading...') }}</div>

    <template v-else-if="pf">
      <section class="fx-card pw-card">
        <div class="pw-who">
          <span class="pw-ic" aria-hidden="true"><span class="fa fa-folder-open-o"></span></span>
          <span class="pw-no" dir="ltr">{{ pf.portfolioNo }}</span>
          <b class="pw-name">{{ pf.project }}</b>
          <span v-if="pf.projectAr" class="pw-ar" dir="auto">{{ pf.projectAr }}</span>
          <span class="pw-chip">{{ tr(pf.statusName) }}</span>
          <span class="pw-facts">
            <span>{{ tr('Developer') }} <b>{{ pf.developer }}</b></span>
            <span>{{ tr('Project code') }} <b>{{ pf.projectCode }}</b></span>
            <span>{{ tr('Requested') }} <b>{{ formatDate(pf.requestDate) }}</b></span>
            <span>{{ tr('Currency') }} <b>{{ pf.currencyCode }}</b></span>
          </span>
        </div>
        <div class="pw-kpis">
          <div class="pw-kpi"><small>{{ tr('Face value') }}</small><b>{{ money(pf.value.faceValue) }}</b><em>{{ pf.value.accounts }} {{ tr('contracts') }}</em></div>
          <div class="pw-kpi"><small>{{ tr('Outstanding') }}</small><b>{{ money(pf.value.outstanding) }}</b><em>{{ pct(pf.value.outstanding, pf.value.faceValue) }} {{ tr('of face value') }}</em></div>
          <div class="pw-kpi"><small>{{ tr('Proposed purchase') }}</small><b>{{ money(pf.value.proposedPurchase) }}</b><em>{{ pct(pf.value.proposedPurchase, pf.value.outstanding) }} {{ tr('of outstanding') }}</em></div>
          <div class="pw-kpi"><small>{{ tr('Expected return') }}</small><b>{{ money(pf.value.expectedReturn) }}</b>
            <em :class="{ 'pw-bad': pf.value.arrears > 0 }">{{ money(pf.value.arrears) }} {{ tr('in arrears') }}</em></div>
          <div class="pw-kpi"><small>{{ tr('Investors') }}</small><b>{{ pf.value.investors }}</b><em>{{ pf.value.excluded }} {{ tr('contracts excluded') }}</em></div>
        </div>
      </section>

      <PortfolioSteps :portfolio-id="pf.portfolioId" :steps="pf.steps" :started="pf.workflowStarted" />

      <div class="pw-grid">
        <section class="fx-card pw-box">
          <h3 class="pw-h"><span class="fa fa-check-circle" aria-hidden="true"></span>{{ tr('After exclusions') }}</h3>
          <dl class="pw-kv">
            <dt>{{ tr('Selected contracts') }}</dt><dd>{{ pf.value.selectedAccounts }} / {{ pf.value.accounts }}</dd>
            <dt>{{ tr('Selected face value') }}</dt><dd>{{ money(pf.value.selectedFaceValue) }}</dd>
            <dt>{{ tr('Selected outstanding') }}</dt><dd>{{ money(pf.value.selectedOutstanding) }}</dd>
            <dt>{{ tr('Selected paid') }}</dt><dd>{{ money(pf.value.selectedPaid) }}</dd>
            <dt>{{ tr('Face value kept') }}</dt><dd>{{ pct(pf.value.selectedFaceValue, pf.value.faceValue) }}</dd>
          </dl>
        </section>
        <!-- the developer's limit, as the Developer Workspace shows it (Ahmed, 2 Jan 2027) -->
        <section class="fx-card pw-box">
          <h3 class="pw-h"><span class="fa fa-tachometer" aria-hidden="true"></span>{{ tr('Developer limit') }}</h3>
          <dl class="pw-kv">
            <dt>{{ tr('Limit') }}</dt><dd>{{ pf.developerLimit.limit === null ? tr('Not set') : money(pf.developerLimit.limit) }}</dd>
            <dt>{{ tr('Used') }}</dt><dd>{{ money(pf.developerLimit.used) }}</dd>
            <dt>{{ tr('Available') }}</dt>
            <dd :class="{ 'pw-bad': (pf.developerLimit.left ?? 0) < 0 }">{{ pf.developerLimit.left === null ? '—' : money(pf.developerLimit.left) }}</dd>
          </dl>
          <p class="pw-note">{{ tr('Available balance calculation method') }}: <b>{{ tr(pf.developerLimit.basisName) }}</b></p>
        </section>
        <section class="fx-card pw-box">
          <h3 class="pw-h"><span class="fa fa-percent" aria-hidden="true"></span>{{ tr('Rates and fees') }}</h3>
          <dl class="pw-kv">
            <dt>{{ tr('Term') }}</dt><dd>{{ pf.terms.termMonths === null ? '—' : `${pf.terms.termMonths} ${tr('months')}` }}</dd>
            <dt>{{ tr('Coverage') }}</dt><dd>{{ rate(pf.terms.coveragePct) }}</dd>
            <dt>{{ tr('Margin') }}</dt><dd>{{ rate(pf.terms.marginPct) }}</dd>
            <dt>{{ tr('Present value rate') }}</dt><dd>{{ rate(pf.terms.pvRate) }}</dd>
            <dt>{{ tr('Reserved amount') }}</dt><dd>{{ rate(pf.terms.reservedPct) }}</dd>
            <dt>{{ tr('Late fee rate') }}</dt><dd>{{ rate(pf.terms.lateFeeRate) }}</dd>
            <dt>{{ tr('Admin expense') }}</dt><dd>{{ rate(pf.terms.adminExpensePct) }}</dd>
            <dt>{{ tr('Legal fee per unit') }}</dt><dd>{{ pf.terms.legalFeePerUnit === null ? '—' : money(pf.terms.legalFeePerUnit) }}</dd>
            <dt>{{ tr('Valuation fee per unit') }}</dt><dd>{{ pf.terms.valuationFeePerUnit === null ? '—' : money(pf.terms.valuationFeePerUnit) }}</dd>
          </dl>
        </section>
        <section class="fx-card pw-box">
          <h3 class="pw-h"><span class="fa fa-gavel" aria-hidden="true"></span>{{ tr('Decision and dates') }}</h3>
          <dl class="pw-kv">
            <dt>{{ tr('Board decision') }}</dt><dd>{{ pf.decision.boardDecision ? nice(pf.decision.boardDecision) : '—' }}</dd>
            <dt>{{ tr('Board decision no.') }}</dt><dd>{{ pf.decision.boardDecisionNo ?? '—' }}</dd>
            <dt>{{ tr('Board decision date') }}</dt><dd>{{ pf.decision.boardDecisionDate ? formatDate(pf.decision.boardDecisionDate) : '—' }}</dd>
            <dt>{{ tr('Submitted') }}</dt><dd>{{ pf.decision.submittedAt ? formatDate(pf.decision.submittedAt) : '—' }}</dd>
            <dt>{{ tr('Approved') }}</dt><dd>{{ pf.decision.approvedAt ? formatDate(pf.decision.approvedAt) : '—' }}</dd>
          </dl>
          <p v-if="pf.decision.rejectionReason" class="pw-note pw-bad"><b>{{ tr('Rejection reason') }}</b> {{ pf.decision.rejectionReason }}</p>
          <p v-if="pf.decision.comments" class="pw-note"><b>{{ tr('Comments') }}</b> {{ pf.decision.comments }}</p>
        </section>
      </div>

      <section class="fx-card">
        <div class="fc-tabs pw-tabs" role="tablist">
          <button v-for="t in tabs" :key="t.key" type="button" role="tab" class="fc-tab" :aria-selected="tab === t.key" @click="tab = t.key">
            <span class="fa" :class="t.icon" aria-hidden="true"></span>{{ tr(t.label) }}<em>{{ t.count }}</em>
          </button>
          <label class="pw-search"><span class="fa fa-search" aria-hidden="true"></span><input v-model="search" type="search" :placeholder="tr('Search')" :aria-label="tr('Search')"></label>
        </div>

        <div v-if="tab === 'investors'" class="fx-table-wrap">
          <table v-if="investors.length" class="fx-table gs">
            <thead><tr><th>{{ tr('Investor') }}</th><th>{{ tr('National ID') }}</th><th class="fx-r">{{ tr('Contracts') }}</th><th class="fx-r">{{ tr('Contract value') }}</th>
              <th class="fx-r">{{ tr('Paid') }}</th><th class="fx-r">{{ tr('Outstanding') }}</th><th>{{ tr('AML') }}</th><th>{{ tr('Decision') }}</th></tr></thead>
            <tbody>
              <tr v-for="i in investors" :key="i.code">
                <td>{{ i.name }}<small class="pw-sub">{{ i.code }}<template v-if="i.nameAr"> · {{ i.nameAr }}</template></small></td>
                <td>{{ i.nationalId ?? '—' }}</td><td class="fx-r">{{ i.contracts }}</td><td class="fx-r">{{ money(i.contractValue) }}</td>
                <td class="fx-r">{{ money(i.paid) }}</td><td class="fx-r">{{ money(i.outstanding) }}</td>
                <td :class="{ 'pw-bad': i.aml === 'CONFIRMED_MATCH' }">{{ tr(nice(i.aml)) }}</td>
                <td :class="{ 'pw-bad': i.decision === 'EXCLUDED' }">{{ tr(i.decision === 'MIXED' ? 'Partly excluded' : nice(i.decision)) }}</td>
              </tr>
            </tbody>
          </table>
          <div v-else class="fx-empty"><span class="fa fa-users" aria-hidden="true"></span>{{ tr('No investors yet: load the Excel accounts first.') }}</div>
        </div>

        <div v-else-if="tab === 'accounts'" class="fx-table-wrap">
          <table v-if="accounts.length" class="fx-table gs">
            <thead><tr><th>{{ tr('Investor') }}</th><th>{{ tr('Unit') }}</th><th>{{ tr('Contract') }}</th><th>{{ tr('Contract date') }}</th><th class="fx-r">{{ tr('Contract value') }}</th>
              <th class="fx-r">{{ tr('Paid') }}</th><th class="fx-r">{{ tr('Outstanding') }}</th><th class="fx-r">{{ tr('Installment') }}</th><th class="fx-r">{{ tr('Regular months') }}</th>
              <th class="fx-r">{{ tr('Arrears') }}</th><th>{{ tr('Status') }}</th><th>{{ tr('Decision') }}</th></tr></thead>
            <tbody>
              <tr v-for="(a, n) in accounts" :key="n">
                <td>{{ a.investor }}<small class="pw-sub">{{ a.investorCode }}</small></td>
                <td>{{ a.unitCode }}<small v-if="a.unitType" class="pw-sub">{{ tr(nice(a.unitType)) }}</small></td>
                <td>{{ a.contractNo ?? '—' }}</td><td class="pw-num">{{ a.contractDate ? formatDate(a.contractDate) : '—' }}</td>
                <td class="fx-r">{{ money(a.contractValue) }}</td><td class="fx-r">{{ money(a.paid) }}</td><td class="fx-r">{{ money(a.outstanding) }}</td>
                <td class="fx-r">{{ a.installment === null ? '—' : money(a.installment) }}</td><td class="fx-r">{{ a.regularMonths }}</td>
                <td class="fx-r" :class="{ 'pw-bad': a.arrears > 0 }">{{ money(a.arrears) }}</td>
                <td>{{ a.status ? tr(nice(a.status)) : '—' }}</td><td :class="{ 'pw-bad': a.decision === 'EXCLUDED' }">{{ tr(nice(a.decision)) }}</td>
              </tr>
            </tbody>
          </table>
          <div v-else class="fx-empty"><span class="fa fa-file-text-o" aria-hidden="true"></span>{{ tr('No contracts yet: load the Excel accounts first.') }}</div>
        </div>

        <div v-else class="fx-table-wrap">
          <table v-if="history.length" class="fx-table gs">
            <thead><tr><th>{{ tr('Date') }}</th><th>{{ tr('From') }}</th><th>{{ tr('To') }}</th><th>{{ tr('By') }}</th><th>{{ tr('Comments') }}</th></tr></thead>
            <tbody>
              <tr v-for="(h, n) in history" :key="n">
                <td class="pw-num">{{ formatDateTime(h.at) }}</td><td>{{ h.from ? tr(nice(h.from)) : '—' }}</td><td>{{ tr(nice(h.to)) }}</td><td>{{ h.by }}</td><td>{{ h.comments ?? '' }}</td>
              </tr>
            </tbody>
          </table>
          <div v-else class="fx-empty"><span class="fa fa-history" aria-hidden="true"></span>{{ tr('No status changes yet.') }}</div>
        </div>
      </section>
    </template>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import '@/shared/styles/grid-style.css'
import { computed, onMounted, ref } from 'vue'
import { useRoute } from 'vue-router'
import { hasPermission } from '@/shared/auth/session'
import { showError } from '@/shared/feedback/feedback'
import { formatDate, formatDateTime } from '@/shared/format/datetime'
import { tr } from '@/shared/layout/language'
import PortfolioSteps from '../components/PortfolioSteps.vue'
import { portfolioApi, type MtgPortfolioSummary } from '../api/developers.api'

const route = useRoute()
// the old links open the page with P203_PORTFOLIO_ID in the query
const portfolioId = Number(route.query.P203_PORTFOLIO_ID ?? route.query.p203_portfolio_id ?? 0) || 0
const canEdit = hasPermission('MTG.PORTFOLIO.EDIT')
const pf = ref<MtgPortfolioSummary | null>(null)
const loading = ref(true)
const tab = ref('investors')
const search = ref('')

const egp = new Intl.NumberFormat('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
const money = (n: number) => egp.format(n)
const pct = (part: number, whole: number) => whole > 0 ? `${Math.round((part / whole) * 1000) / 10}%` : '—'
const rate = (n: number | null) => n === null ? '—' : `${n.toFixed(2)}%`
const nice = (code: string) => code.toLowerCase().replace(/_/g, ' ').replace(/^\w/, (c) => c.toUpperCase()).replace('Aml', 'AML')

const q = computed(() => search.value.trim().toLowerCase())
const hit = (...v: (string | null)[]) => !q.value || v.some((x) => (x ?? '').toLowerCase().includes(q.value))
const investors = computed(() => pf.value?.investors.filter((i) => hit(i.code, i.name, i.nameAr, i.nationalId)) ?? [])
const accounts = computed(() => pf.value?.accounts.filter((a) => hit(a.investorCode, a.investor, a.unitCode, a.contractNo)) ?? [])
const history = computed(() => pf.value?.history.filter((h) => hit(h.from, h.to, h.by, h.comments)) ?? [])
const tabs = computed(() => [
  { key: 'investors', label: 'Investors', icon: 'fa-users', count: pf.value?.investors.length ?? 0 },
  { key: 'accounts', label: 'Contracts', icon: 'fa-file-text-o', count: pf.value?.accounts.length ?? 0 },
  { key: 'history', label: 'Status history', icon: 'fa-history', count: pf.value?.history.length ?? 0 }
])

onMounted(async () => {
  try {
    if (portfolioId) pf.value = await portfolioApi.summary(portfolioId)
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  } finally {
    loading.value = false
  }
})
</script>

<style scoped>
.pw-card { padding: 0; margin-bottom: 14px; }
.pw-who { display: flex; flex-wrap: wrap; align-items: center; gap: 6px 12px; padding: 12px 16px; border-bottom: 1px solid var(--fin-line); }
.pw-ic { display: grid; place-items: center; width: 36px; height: 36px; border-radius: 10px; background: #fdf1e6; color: #c46a1c; }
.pw-no { font-size: 12px; font-weight: 600; color: var(--fin-orange-700, #b5651d); }
.pw-name { font-size: 18px; }
.pw-ar { color: var(--fin-muted); font-size: 13px; }
.pw-chip { padding: 3px 9px; border-radius: 999px; background: #f2f4f6; color: #5b6b78; font-size: 11px; font-weight: 600; }
.pw-facts { display: flex; flex-wrap: wrap; gap: 4px 18px; margin-inline-start: auto; font-size: 12.5px; color: var(--fin-muted); }
.pw-facts b { color: var(--fin-ink); font-weight: 600; }
.pw-kpis { display: grid; grid-template-columns: repeat(5, minmax(0, 1fr)); }
.pw-kpi { display: flex; flex-direction: column; gap: 2px; padding: 10px 16px; border-inline-end: 1px solid var(--fin-line); }
.pw-kpi:last-child { border-inline-end: 0; }
.pw-kpi small { color: var(--fin-muted); font-size: 12px; }
.pw-kpi b { font-size: 17px; }
.pw-kpi em { font-style: normal; color: var(--fin-muted); font-size: 12px; }
.pw-grid { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 14px; margin-bottom: 14px; }
.pw-box { padding: 14px 18px; }
.pw-h { display: flex; align-items: center; gap: 8px; margin: 0 0 10px; font-size: 15px; font-weight: 600; color: var(--fin-ink); }
.pw-kv { display: grid; grid-template-columns: auto 1fr; gap: 7px 14px; margin: 0; font-size: 13.5px; }
.pw-kv dt { color: #5b6b7b; }
.pw-kv dd { margin: 0; text-align: end; color: #10223a; }
.pw-note { margin: 12px 0 0; font-size: 13px; color: #34495e; }
@media (max-width: 1300px) { .pw-grid { grid-template-columns: repeat(2, minmax(0, 1fr)); } }
.pw-tabs { display: flex; align-items: center; padding-inline-end: 12px; }
.pw-search { display: flex; align-items: center; gap: 6px; margin-inline-start: auto; padding: 0 10px; height: 34px; border: 1px solid #9fb0c3; border-radius: 6px; background: #f7f9fb; color: #5b6b7b; }
.pw-search input { border: 0; outline: 0; background: transparent; font: inherit; font-size: 13.5px; width: 200px; }
.pw-sub { display: block; color: var(--fin-muted); font-size: 12px; }
.pw-num { white-space: nowrap; }
.pw-bad { color: var(--fin-danger, #b42318); }
</style>
