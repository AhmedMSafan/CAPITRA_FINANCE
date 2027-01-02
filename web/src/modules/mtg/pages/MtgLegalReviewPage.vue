<template>
  <!-- Purchased Portfolio › Legal review (Ahmed, 2 Jan 2027), CAPITRA's own screen in place of FINOVA's page 211, the legal officer's step:
       verify the six legal conditions, save the findings and the sign-off, include or exclude contracts, then accept or reject the review.
       Done, it opens the portfolio. -->
  <div class="fx fc">
    <div class="fx-head">
      <div>
        <nav class="fc-crumbs" :aria-label="tr('Breadcrumb')">
          <RouterLink to="/">{{ tr('Home') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink :to="{ name: 'mtg-workspace' }">{{ tr('Mortgage Workspace') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink v-if="sc" :to="{ name: 'mtg-developer', params: { developerId: sc.developerId }, query: { tab: 'portfolios' } }">{{ tr('Developer Workspace') }}</RouterLink>
          <span v-if="sc" aria-hidden="true">›</span>
          <b>{{ tr('Legal review') }}</b>
        </nav>
        <h1>{{ tr('Legal review') }}</h1>
      </div>
      <div class="fx-actions">
        <RouterLink v-if="sc" :to="portfolioLink" class="fx-btn"><span class="fa fa-folder-open-o" aria-hidden="true"></span>{{ tr('Open the portfolio') }}</RouterLink>
        <RouterLink :to="{ name: 'workflow-inbox' }" class="fx-btn"><span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Back to inbox') }}</RouterLink>
      </div>
    </div>

    <div v-if="loading" class="fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading...') }}</div>

    <template v-else-if="sc">
      <section class="fx-card lg-card">
        <div class="lg-who">
          <span class="lg-ic" aria-hidden="true"><span class="fa fa-gavel"></span></span>
          <span class="lg-no" dir="ltr">{{ sc.portfolioNo }}</span>
          <b class="lg-name">{{ sc.project }}</b>
          <span class="lg-chip">{{ tr(sc.statusName) }}</span>
          <span class="lg-facts"><span>{{ tr('Developer') }} <b>{{ sc.developer }}</b></span></span>
        </div>
      </section>

      <div v-if="!editable" class="lg-msg">{{ tr(view ? 'View only: decisions are made from the workflow task.' : 'The Legal Review step of this portfolio is not open.') }}</div>

      <div class="lg-grid">
        <div class="lg-main">
          <!-- the six legal checks -->
          <section class="fx-card lg-box">
            <h3 class="lg-h"><span class="fa fa-check-square-o" aria-hidden="true"></span>{{ tr('Legal checklist') }}
              <span class="lg-state">{{ ticked }} / 6 {{ tr('verified') }}</span></h3>
            <div class="lg-checks">
              <button v-for="c in CHECKS" :key="c.key" type="button" class="lg-check" :class="{ on: form[c.key] }" :aria-pressed="form[c.key]" :disabled="!editable"
                      @click="form[c.key] = !form[c.key]">
                <span class="lg-check-ic" aria-hidden="true"><span class="fa" :class="c.icon"></span></span>
                <span class="lg-check-t"><b>{{ tr(c.label) }}</b><small>{{ tr(c.help) }}</small>
                  <em><span class="fa" :class="form[c.key] ? 'fa-check-circle' : 'fa-circle-o'" aria-hidden="true"></span>{{ tr(form[c.key] ? 'Verified' : 'Not verified') }}</em></span>
              </button>
            </div>
          </section>

          <!-- findings and sign-off -->
          <section class="fx-card lg-box">
            <h3 class="lg-h"><span class="fa fa-pencil" aria-hidden="true"></span>{{ tr('Findings and sign-off') }}</h3>
            <div class="lg-form">
              <label class="lg-f"><span>{{ tr('Legal findings') }}</span><textarea v-model="form.findings" rows="3" maxlength="4000" :disabled="!editable"></textarea></label>
              <label class="lg-f"><span>{{ tr('Recommendation') }}</span><textarea v-model="form.recommendation" rows="3" maxlength="4000" :disabled="!editable"></textarea></label>
              <label class="lg-f"><span>{{ tr('Reviewed by') }}</span><input v-model="form.reviewedBy" maxlength="255" :disabled="!editable"></label>
              <label class="lg-f"><span>{{ tr('Review date') }} <b>*</b></span><input v-model="form.reviewDate" type="date" :disabled="!editable"></label>
              <label class="lg-f"><span>{{ tr('Approved by') }}</span><input v-model="form.approvedBy" maxlength="255" :placeholder="tr('Legal manager')" :disabled="!editable"></label>
              <label class="lg-f"><span>{{ tr('Approval date') }} <b>*</b></span><input v-model="form.approvedDate" type="date" :disabled="!editable"></label>
            </div>
            <div v-if="editable" class="lg-save-row">
              <span v-if="dirty" class="lg-dirty">{{ tr('Unsaved changes') }}</span>
              <button type="button" class="lg-save" :disabled="busy || !dirty" @click="save"><span class="fa fa-save" aria-hidden="true"></span>{{ tr('Save legal review') }}</button>
            </div>
          </section>

          <!-- the contracts -->
          <section class="fx-card">
            <div class="lg-tools">
              <h3 class="lg-h"><span class="fa fa-users" aria-hidden="true"></span>{{ tr('Investors and contracts') }}</h3>
              <label class="lg-search lg-end"><span class="fa fa-search" aria-hidden="true"></span><input v-model="search" type="search" :placeholder="tr('Search')" :aria-label="tr('Search')"></label>
            </div>
            <div class="fx-table-wrap">
              <table v-if="rows.length" class="fx-table gs">
                <thead><tr><th>{{ tr('Investor') }}</th><th>{{ tr('Contract') }}</th><th>{{ tr('Unit') }}</th><th class="fx-r">{{ tr('Outstanding') }}</th><th>{{ tr('Deal decision') }}</th></tr></thead>
                <tbody>
                  <tr v-for="r in rows" :key="r.accountId">
                    <td>{{ r.investor }}<small class="lg-sub">{{ r.investorCode }}<template v-if="r.investorAr"> · {{ r.investorAr }}</template></small></td>
                    <td>{{ r.contractNo ?? '—' }}</td><td>{{ r.unitCode ?? '—' }}</td>
                    <td class="fx-r">{{ money(r.outstanding) }}<small class="lg-sub">{{ tr('of') }} {{ money(r.contractValue) }}</small></td>
                    <td>
                      <div v-if="editable" class="lg-tg" role="group" :aria-label="tr('Deal decision')">
                        <button type="button" :aria-pressed="r.decision === 'SELECTED'" :disabled="busy" @click="decide(r.accountId, 'SELECTED')">{{ tr('Include') }}</button>
                        <button type="button" class="out" :aria-pressed="r.decision === 'EXCLUDED'" :disabled="busy" @click="decide(r.accountId, 'EXCLUDED')">{{ tr('Exclude') }}</button>
                      </div>
                      <span v-else :class="{ 'lg-bad': r.decision === 'EXCLUDED' }">{{ tr(r.decision === 'EXCLUDED' ? 'Excluded' : r.decision === 'SELECTED' ? 'Included' : 'No decision') }}</span>
                    </td>
                  </tr>
                </tbody>
              </table>
              <div v-else class="fx-empty">{{ tr(sc.rows.length ? 'No contracts match this filter.' : 'This portfolio has no contracts yet.') }}</div>
            </div>
          </section>
        </div>

        <aside class="lg-rail">
          <section class="fx-card lg-box">
            <h3 class="lg-h"><span class="fa fa-check-square-o" aria-hidden="true"></span>{{ tr('Ready to accept?') }}</h3>
            <ProgressRing :done="ready.filter((x) => x.ok).length" :total="ready.length" :label="tr('checks')">
              {{ allReady ? tr('Ready to accept.') : tr('Finish the checklist to accept.') }}
            </ProgressRing>
            <ul class="lg-list">
              <li v-for="x in ready" :key="x.t" :class="{ ok: x.ok }">
                <span class="fa" :class="x.ok ? 'fa-check-circle' : 'fa-circle-o'" aria-hidden="true"></span>
                <span><b>{{ tr(x.t) }}</b><small>{{ x.d }}</small></span>
              </li>
            </ul>
          </section>

          <section class="fx-card lg-box">
            <h3 class="lg-h"><span class="fa fa-line-chart" aria-hidden="true"></span>{{ tr('Deal impact') }}</h3>
            <dl class="lg-kv">
              <dt>{{ tr('Contracts kept') }}</dt><dd>{{ kept.n }} / {{ sc.rows.length }}</dd>
              <dt>{{ tr('Face value kept') }}</dt><dd>{{ money(kept.face) }}</dd>
              <dt>{{ tr('Outstanding kept') }}</dt><dd>{{ money(kept.out) }}</dd>
              <dt>{{ tr('Excluded outstanding') }}</dt><dd :class="{ 'lg-bad': totalOut - kept.out > 0 }">{{ money(totalOut - kept.out) }}</dd>
            </dl>
            <div class="lg-bar"><i :style="{ width: share(kept.out, totalOut) }"></i></div>
          </section>

          <section v-if="editable" class="fx-card lg-box">
            <h3 class="lg-h"><span class="fa fa-gavel" aria-hidden="true"></span>{{ tr('Decision') }}</h3>
            <label class="lg-f"><span>{{ tr('Comment') }}</span><textarea v-model="comment" rows="3" maxlength="1000"></textarea></label>
            <p v-if="!sc.canAccept && !sc.canReject" class="lg-note lg-bad">{{ tr('The Legal Review task is not in your inbox.') }}</p>
            <div class="lg-dacts">
              <button v-if="sc.canReject" type="button" class="fx-btn" :disabled="busy" @click="complete('REJECT')"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Reject review') }}</button>
              <button type="button" class="lg-save" :disabled="busy || !sc.canAccept || !allReady" @click="complete('ACCEPT')">
                <span class="fa fa-check" aria-hidden="true"></span>{{ tr('Accept and continue') }}
              </button>
            </div>
          </section>
        </aside>
      </div>
    </template>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import '@/shared/styles/grid-style.css'
import { computed, onMounted, reactive, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { askConfirm, showError, showSuccess } from '@/shared/feedback/feedback'
import { tr } from '@/shared/layout/language'
import ProgressRing from '../components/ProgressRing.vue'
import { legalApi, type MtgLegalReview, type MtgLegalScreen } from '../api/developers.api'

const route = useRoute()
const router = useRouter()
// the workflow task opens the page with p211_portfolio_id in the query; request=VIEW opens it view only
const portfolioId = Number(route.query.p211_portfolio_id ?? route.query.P211_PORTFOLIO_ID ?? 0) || 0
const view = String(route.query.request ?? '').toUpperCase() === 'VIEW'
const portfolioLink = { name: 'mtg-203', query: { P203_PORTFOLIO_ID: String(portfolioId) } }
const sc = ref<MtgLegalScreen | null>(null)
const loading = ref(true)
const busy = ref(false)
const search = ref('')
const comment = ref('')

type CheckKey = 'ownership' | 'buildingLicense' | 'registration' | 'mortgage' | 'encumbranceFree' | 'titleDeed'
const CHECKS: { key: CheckKey; icon: string; label: string; help: string }[] = [
  { key: 'ownership', icon: 'fa-home', label: 'Ownership verified', help: 'The developer holds clear title to the land and units.' },
  { key: 'buildingLicense', icon: 'fa-building', label: 'Building license verified', help: 'Valid building permits cover the sold units.' },
  { key: 'registration', icon: 'fa-pencil-square-o', label: 'Registration possible', help: 'Units can be registered in the buyers\' names.' },
  { key: 'mortgage', icon: 'fa-university', label: 'Mortgage possible', help: 'A mortgage can be registered over the units.' },
  { key: 'encumbranceFree', icon: 'fa-unlock-alt', label: 'Free of encumbrances', help: 'No liens, seizures or third-party claims.' },
  { key: 'titleDeed', icon: 'fa-file-text-o', label: 'Title deed verified', help: 'The title deed was checked against the registry.' }
]
const today = () => new Date().toISOString().slice(0, 10)
const blank = (): MtgLegalReview => ({ ownership: false, buildingLicense: false, registration: false, mortgage: false, encumbranceFree: false, titleDeed: false,
  findings: '', recommendation: '', reviewedBy: '', reviewDate: today(), approvedBy: '', approvedDate: null })
const form = reactive<MtgLegalReview>(blank())
const savedJson = ref('')
const norm = (r: MtgLegalReview) => JSON.stringify({ ...r, findings: r.findings || null, recommendation: r.recommendation || null, reviewedBy: r.reviewedBy || null,
  approvedBy: r.approvedBy || null, reviewDate: r.reviewDate || null, approvedDate: r.approvedDate || null })
const dirty = computed(() => norm(form) !== savedJson.value)
const saved = computed<MtgLegalReview | null>(() => sc.value?.review ?? null)

const egp = new Intl.NumberFormat('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
const money = (n: number) => egp.format(n)
const share = (n: number, of: number) => `${of > 0 ? Math.round((n / of) * 100) : 0}%`

const editable = computed(() => !view && !!sc.value?.taskId)
const ticked = computed(() => CHECKS.filter((c) => form[c.key]).length)
const rows = computed(() => {
  const q = search.value.trim().toLowerCase()
  return (sc.value?.rows ?? []).filter((r) => !q || [r.investor, r.investorAr, r.investorCode, r.contractNo, r.unitCode].some((x) => (x ?? '').toLowerCase().includes(q)))
})
const totalOut = computed(() => sc.value?.rows.reduce((a, r) => a + r.outstanding, 0) ?? 0)
const kept = computed(() => {
  const k = sc.value?.rows.filter((r) => r.decision !== 'EXCLUDED') ?? []
  return { n: k.length, face: k.reduce((a, r) => a + r.contractValue, 0), out: k.reduce((a, r) => a + r.outstanding, 0) }
})
// FINOVA's three conditions, on what is saved
const ready = computed(() => {
  const s = saved.value
  const six = s ? CHECKS.filter((c) => s[c.key]).length : 0
  const undecided = sc.value?.rows.filter((r) => r.decision !== 'SELECTED' && r.decision !== 'EXCLUDED').length ?? 0
  return [
    { ok: six === 6, t: 'All six legal checks verified', d: `${six}/6 ${tr('saved as verified')}` },
    { ok: !!s?.reviewDate && !!s?.approvedDate, t: 'Review and approval dates saved', d: tr(s?.reviewDate && s?.approvedDate ? 'Both dates saved' : 'Save the review date and the approval date') },
    { ok: undecided === 0, t: 'Every contract included or excluded', d: undecided ? `${undecided} ${tr('contract(s) without a decision')}` : tr('All contracts decided') }
  ]
})
const allReady = computed(() => ready.value.every((x) => x.ok) && !dirty.value)

async function load() {
  try {
    if (portfolioId) {
      sc.value = await legalApi.get(portfolioId)
      Object.assign(form, sc.value.review ?? { ...blank(), reviewedBy: sc.value.userName ?? '' })
      savedJson.value = sc.value.review ? norm(form) : ''
    }
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  } finally {
    loading.value = false
  }
}

async function save() {
  busy.value = true
  try {
    await legalApi.save(portfolioId, { ...form, findings: form.findings || null, recommendation: form.recommendation || null, reviewedBy: form.reviewedBy || null,
      approvedBy: form.approvedBy || null, reviewDate: form.reviewDate || null, approvedDate: form.approvedDate || null })
    showSuccess(tr('The legal review was saved.'))
    await load()
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  } finally {
    busy.value = false
  }
}

async function decide(accountId: number, decision: 'SELECTED' | 'EXCLUDED') {
  busy.value = true
  try {
    await legalApi.decide(portfolioId, accountId, decision)
    const row = sc.value?.rows.find((r) => r.accountId === accountId)
    if (row) row.decision = decision
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  } finally {
    busy.value = false
  }
}

async function complete(action: 'ACCEPT' | 'REJECT') {
  if (!await askConfirm(tr(action === 'ACCEPT' ? 'Accept the legal review?' : 'Reject the legal review?'), { danger: action === 'REJECT' })) return
  busy.value = true
  try {
    await legalApi.complete(portfolioId, action, comment.value.trim() || null)
    showSuccess(tr(action === 'ACCEPT' ? 'The legal review was accepted.' : 'The legal review was rejected.'))
    // done: the portfolio shows where its workflow stands now
    await router.push(portfolioLink)
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  } finally {
    busy.value = false
  }
}

onMounted(load)
</script>

<style scoped>
.lg-card { padding: 0; margin-bottom: 14px; }
.lg-who { display: flex; flex-wrap: wrap; align-items: center; gap: 6px 12px; padding: 12px 16px; }
.lg-ic { display: grid; place-items: center; width: 36px; height: 36px; border-radius: 10px; background: #fdf1e6; color: #c46a1c; }
.lg-no { font-size: 12px; font-weight: 600; color: var(--fin-orange-700, #b5651d); }
.lg-name { font-size: 18px; }
.lg-chip { padding: 3px 9px; border-radius: 999px; background: #f2f4f6; color: #5b6b78; font-size: 11px; font-weight: 600; }
.lg-facts { display: flex; flex-wrap: wrap; gap: 4px 18px; margin-inline-start: auto; font-size: 12.5px; color: var(--fin-muted); }
.lg-facts b { color: var(--fin-ink); font-weight: 600; }
.lg-msg { margin-bottom: 14px; padding: 10px 14px; border-radius: 8px; background: #fff1e6; border: 1px solid #f6c79f; color: #b4560c; font-size: 14px; }
.lg-grid { display: grid; grid-template-columns: minmax(0, 1fr) 360px; gap: 14px; align-items: start; }
.lg-main, .lg-rail { display: grid; gap: 14px; }
.lg-box { padding: 14px 18px; }
.lg-h { display: flex; align-items: center; gap: 8px; margin: 0 0 12px; font-size: 15px; font-weight: 600; color: var(--fin-ink); }
.lg-state { margin-inline-start: auto; padding: 2px 9px; border-radius: 999px; background: #f2f4f6; color: #5b6b78; font-size: 11.5px; font-weight: 600; }
.lg-checks { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 12px; }
.lg-check { display: flex; gap: 12px; padding: 12px; border: 1px solid #c9d3dc; border-radius: 10px; background: #fff; text-align: start; font: inherit; cursor: pointer; }
.lg-check:disabled { cursor: default; }
.lg-check.on { border-color: #2b4c7e; background: #eef3f9; }
.lg-check-ic { display: grid; place-items: center; flex: 0 0 34px; height: 34px; border-radius: 8px; background: #f2f4f6; color: #5b6b7b; }
.lg-check.on .lg-check-ic { background: #2b4c7e; color: #fff; }
.lg-check-t { display: flex; flex-direction: column; gap: 3px; }
.lg-check-t b { font-weight: 600; font-size: 14px; color: #10223a; }
.lg-check-t small { color: #5b6b7b; font-size: 12.5px; line-height: 1.4; }
.lg-check-t em { display: flex; align-items: center; gap: 6px; margin-top: 4px; font-style: normal; font-size: 13px; color: #6b7b88; }
.lg-check.on .lg-check-t em { color: #2b4c7e; font-weight: 600; }
.lg-form { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 12px 18px; }
.lg-f { display: grid; gap: 6px; }
.lg-f > span { font-size: 13px; color: #5b6b7b; }
.lg-f > span b { color: #c0392b; }
.lg-f input, .lg-f textarea { font-size: 15px; color: #10223a; background: #f7f9fb; border: 1px solid #9fb0c3; border-radius: 6px; padding: 8px 12px; min-height: 40px; font-family: inherit; }
.lg-save-row { display: flex; justify-content: flex-end; align-items: center; gap: 12px; margin-top: 14px; }
.lg-dirty { color: #9a5b13; font-size: 13px; }
.lg-save { display: inline-flex; align-items: center; gap: 8px; white-space: nowrap; background: #E87722; color: #fff; border: 0; border-radius: 6px; padding: 10px 20px; font-size: 14px; font-weight: 600; cursor: pointer; }
.lg-save:disabled { opacity: .6; cursor: default; }
.lg-tools { display: flex; flex-wrap: wrap; align-items: center; gap: 10px; padding: 14px 18px 10px; }
.lg-tools .lg-h { margin: 0; }
.lg-end { margin-inline-start: auto; }
.lg-search { display: flex; align-items: center; gap: 6px; padding: 0 10px; height: 32px; border: 1px solid #9fb0c3; border-radius: 6px; background: #f7f9fb; color: #5b6b7b; }
.lg-search input { border: 0; outline: 0; background: transparent; font: inherit; font-size: 13px; width: 180px; }
.lg-sub { display: block; color: var(--fin-muted); font-size: 12px; }
.lg-tg { display: inline-flex; border: 1px solid #9fb0c3; border-radius: 6px; overflow: hidden; }
.lg-tg button { border: 0; background: #fff; padding: 5px 12px; font: inherit; font-size: 13px; color: #34495e; cursor: pointer; }
.lg-tg button + button { border-inline-start: 1px solid #9fb0c3; }
.lg-tg button[aria-pressed='true'] { background: #2b4c7e; color: #fff; }
.lg-tg button.out[aria-pressed='true'] { background: #c0392b; }
.lg-list { margin: 0; padding: 0; list-style: none; display: grid; gap: 10px; }
.lg-list li { display: flex; gap: 10px; color: #6b7b88; }
.lg-list li.ok { color: #2b4c7e; }
.lg-list li > span:last-child { display: flex; flex-direction: column; gap: 2px; }
.lg-list b { font-weight: 600; color: #10223a; font-size: 13.5px; }
.lg-list small { font-size: 12.5px; color: #5b6b7b; }
.lg-kv { display: grid; grid-template-columns: auto 1fr; gap: 7px 14px; margin: 0 0 10px; font-size: 13.5px; }
.lg-kv dt { color: #5b6b7b; }
.lg-kv dd { margin: 0; text-align: end; color: #10223a; }
.lg-bar { height: 6px; border-radius: 3px; background: #edf1f4; overflow: hidden; }
.lg-bar i { display: block; height: 100%; background: #2b4c7e; }
.lg-dacts { display: flex; justify-content: flex-end; gap: 8px; margin-top: 12px; }
.lg-note { margin: 8px 0 0; font-size: 13px; color: #5b6b7b; }
.lg-bad { color: #c0392b; }
@media (max-width: 1250px) { .lg-checks { grid-template-columns: repeat(2, minmax(0, 1fr)); } }
@media (max-width: 1100px) { .lg-grid { grid-template-columns: 1fr; } }
</style>
