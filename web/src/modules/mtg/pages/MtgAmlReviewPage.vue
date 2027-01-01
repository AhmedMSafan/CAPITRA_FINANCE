<template>
  <!-- Purchased Portfolio › AML review (Ahmed, 1 Jan 2027), CAPITRA's own screen in place of FINOVA's page 209, the second workflow step: screen the
       investors, include or exclude each contract, then accept or reject the review. Done, it opens the portfolio. The developer is a CRM customer:
       its compliance there (Customer 360) is shown, not screened again, and must be Clear or Due for review (1 Jan 2027). -->
  <div class="fx fc">
    <div class="fx-head">
      <div>
        <nav class="fc-crumbs" :aria-label="tr('Breadcrumb')">
          <RouterLink to="/">{{ tr('Home') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink :to="{ name: 'mtg-workspace' }">{{ tr('Mortgage Workspace') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink v-if="sc" :to="{ name: 'mtg-developer', params: { developerId: sc.developerId }, query: { tab: 'portfolios' } }">{{ tr('Developer Workspace') }}</RouterLink>
          <span v-if="sc" aria-hidden="true">›</span>
          <b>{{ tr('AML review') }}</b>
        </nav>
        <h1>{{ tr('AML review') }}</h1>
      </div>
      <div class="fx-actions">
        <RouterLink v-if="sc" :to="portfolioLink" class="fx-btn"><span class="fa fa-folder-open-o" aria-hidden="true"></span>{{ tr('Open the portfolio') }}</RouterLink>
        <RouterLink :to="{ name: 'workflow-inbox' }" class="fx-btn"><span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Back to inbox') }}</RouterLink>
      </div>
    </div>

    <div v-if="loading" class="fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading...') }}</div>

    <template v-else-if="sc">
      <section class="fx-card am-card">
        <div class="am-who">
          <span class="am-ic" aria-hidden="true"><span class="fa fa-shield"></span></span>
          <span class="am-no" dir="ltr">{{ sc.portfolioNo }}</span>
          <b class="am-name">{{ sc.project }}</b>
          <span class="am-chip">{{ tr(sc.statusName) }}</span>
          <span class="am-facts"><span>{{ tr('Developer') }} <b>{{ sc.developer }}</b></span></span>
        </div>
      </section>

      <div v-if="!editable" class="am-msg">{{ tr(view ? 'View only: decisions are made from the workflow task.' : 'The AML Review step of this portfolio is not open.') }}</div>

      <div class="am-grid">
        <div class="am-main">
          <!-- who is screened -->
          <section class="fx-card">
            <div class="am-dev">
              <span class="am-ic" aria-hidden="true"><span class="fa fa-building-o"></span></span>
              <div class="am-dev-who"><b>{{ sc.developer }}</b><small>{{ tr('Developer') }} · {{ tr('compliance in CRM') }}</small></div>
              <span class="am-comp" :class="{ 'am-comp--ok': devOk, 'am-bad': !devOk }">{{ tr(sc.developerCompliance.label) }}</span>
              <RouterLink v-if="sc.developerClientId" :to="{ name: 'crm-customer-workspace', params: { clientId: sc.developerClientId } }" class="fx-btn">
                <span class="fa fa-external-link" aria-hidden="true"></span>{{ tr('Customer 360') }}
              </RouterLink>
            </div>
            <ul v-if="sc.developerCompliance.reasons.length" class="am-reasons" :class="{ 'am-bad': !devOk }">
              <li v-for="r in sc.developerCompliance.reasons" :key="r">{{ tr(r) }}</li>
            </ul>
            <div class="am-tools">
              <h3 class="am-h"><span class="fa fa-users" aria-hidden="true"></span>{{ tr('Investors and contracts') }}</h3>
              <div class="am-seg" role="group" :aria-label="tr('Filter')">
                <button v-for="f in FILTERS" :key="f.key" type="button" :aria-pressed="filter === f.key" @click="filter = f.key">{{ tr(f.label) }} <em>{{ count(f.key) }}</em></button>
              </div>
              <label class="am-search"><span class="fa fa-search" aria-hidden="true"></span><input v-model="search" type="search" :placeholder="tr('Search')" :aria-label="tr('Search')"></label>
            </div>
            <div v-if="editable && risky.length" class="am-bulk">
              <span><b>{{ risky.length }}</b> {{ tr('contract(s) belong to investors with a confirmed match but are not excluded.') }}</span>
              <button type="button" class="fx-btn" :disabled="busy" @click="decide(risky.map((r) => r.accountId), 'EXCLUDED')">{{ tr('Exclude them') }}</button>
            </div>
            <div class="fx-table-wrap">
              <table v-if="rows.length" class="fx-table gs">
                <thead><tr><th>{{ tr('Investor') }}</th><th>{{ tr('Contract') }}</th><th>{{ tr('Unit') }}</th><th class="fx-r">{{ tr('Outstanding') }}</th>
                  <th>{{ tr('AML result') }}</th><th v-if="editable"></th><th>{{ tr('Deal decision') }}</th></tr></thead>
                <tbody>
                  <tr v-for="r in rows" :key="r.accountId">
                    <td>{{ r.investor }}<small class="am-sub">{{ r.investorCode }}<template v-if="r.investorAr"> · {{ r.investorAr }}</template></small></td>
                    <td>{{ r.contractNo ?? '—' }}</td><td>{{ r.unitCode ?? '—' }}</td>
                    <td class="fx-r">{{ money(r.outstanding) }}<small class="am-sub">{{ tr('of') }} {{ money(r.contractValue) }}</small></td>
                    <td><span class="am-res" :class="resClass(r.aml)">{{ tr(RESULT[r.aml] ?? 'Not screened') }}</span></td>
                    <td v-if="editable"><button type="button" class="fx-btn fx-btn--sm" @click="openCheck(r.investorId, r.investor)">{{ tr(r.aml === 'NOT_SCREENED' ? 'Screen now' : 'Add check') }}</button></td>
                    <td>
                      <div v-if="editable" class="am-tg" role="group" :aria-label="tr('Deal decision')">
                        <button type="button" :aria-pressed="r.decision === 'SELECTED'" :disabled="busy" @click="decide([r.accountId], 'SELECTED')">{{ tr('Include') }}</button>
                        <button type="button" class="out" :aria-pressed="r.decision === 'EXCLUDED'" :disabled="busy" @click="decide([r.accountId], 'EXCLUDED')">{{ tr('Exclude') }}</button>
                      </div>
                      <span v-else :class="{ 'am-bad': r.decision === 'EXCLUDED' }">{{ tr(r.decision === 'EXCLUDED' ? 'Excluded' : r.decision === 'SELECTED' ? 'Included' : 'No decision') }}</span>
                    </td>
                  </tr>
                </tbody>
              </table>
              <div v-else class="fx-empty">{{ tr(sc.rows.length ? 'No contracts match this filter.' : 'This portfolio has no contracts yet.') }}</div>
            </div>
          </section>

          <!-- every screening -->
          <section class="fx-card">
            <div class="am-tools"><h3 class="am-h"><span class="fa fa-list" aria-hidden="true"></span>{{ tr('Screening log') }} <em class="am-count">{{ sc.checks.length }}</em></h3></div>
            <div class="fx-table-wrap">
              <table v-if="sc.checks.length" class="fx-table gs">
                <thead><tr><th>{{ tr('Subject') }}</th><th>{{ tr('Check') }}</th><th>{{ tr('Result') }}</th><th>{{ tr('Risk') }}</th><th class="fx-r">{{ tr('Match') }}</th>
                  <th>{{ tr('Date') }}</th><th>{{ tr('Reference') }}</th><th>{{ tr('Details') }}</th></tr></thead>
                <tbody>
                  <tr v-for="(c, n) in sc.checks" :key="n">
                    <td>{{ c.subjectName }}<small class="am-sub">{{ tr(c.subjectType === 'DEVELOPER' ? 'Developer' : 'Investor') }}</small></td>
                    <td>{{ tr(TYPES.find((t) => t.code === c.checkType)?.label ?? c.checkType) }}</td>
                    <td><span class="am-res" :class="resClass(c.result)">{{ tr(RESULT[c.result] ?? c.result) }}</span></td>
                    <td>{{ c.risk ? tr(nice(c.risk)) : '—' }}</td><td class="fx-r">{{ c.matchScore === null ? '—' : `${c.matchScore}%` }}</td>
                    <td class="am-num">{{ formatDate(c.screeningDate) }}</td><td>{{ c.referenceNo ?? '—' }}</td><td>{{ c.details ?? '' }}</td>
                  </tr>
                </tbody>
              </table>
              <div v-else class="fx-empty"><span class="fa fa-shield" aria-hidden="true"></span>{{ tr('No screenings yet.') }}</div>
            </div>
          </section>
        </div>

        <aside class="am-rail">
          <section class="fx-card am-box">
            <h3 class="am-h"><span class="fa fa-check-square-o" aria-hidden="true"></span>{{ tr('Ready to accept?') }}
              <span class="am-state">{{ ready.filter((x) => x.ok).length }} / {{ ready.length }}</span></h3>
            <ul class="am-checks">
              <li v-for="x in ready" :key="x.t" :class="{ ok: x.ok }">
                <span class="fa" :class="x.ok ? 'fa-check-circle' : 'fa-circle-o'" aria-hidden="true"></span>
                <span><b>{{ tr(x.t) }}</b><small>{{ x.d }}</small></span>
              </li>
            </ul>
          </section>

          <section class="fx-card am-box">
            <h3 class="am-h"><span class="fa fa-line-chart" aria-hidden="true"></span>{{ tr('Deal impact') }}</h3>
            <dl class="am-kv">
              <dt>{{ tr('Contracts kept') }}</dt><dd>{{ kept.n }} / {{ sc.rows.length }}</dd>
              <dt>{{ tr('Face value kept') }}</dt><dd>{{ money(kept.face) }}</dd>
              <dt>{{ tr('Outstanding kept') }}</dt><dd>{{ money(kept.out) }}</dd>
              <dt>{{ tr('Excluded outstanding') }}</dt><dd :class="{ 'am-bad': totalOut - kept.out > 0 }">{{ money(totalOut - kept.out) }}</dd>
            </dl>
            <div class="am-bar"><i :style="{ width: share(kept.out, totalOut) }"></i></div>
          </section>

          <section v-if="editable" class="fx-card am-box">
            <h3 class="am-h"><span class="fa fa-gavel" aria-hidden="true"></span>{{ tr('Decision') }}</h3>
            <label class="am-f"><span>{{ tr('Comment') }} <b>*</b></span><textarea v-model="comment" rows="3" maxlength="1000"></textarea>
              <small v-if="commentError" class="am-bad">{{ tr(commentError) }}</small></label>
            <p v-if="!sc.canAccept && !sc.canReject" class="am-note am-bad">{{ tr('The AML Review task is not in your inbox.') }}</p>
            <div class="am-acts">
              <button v-if="sc.canReject" type="button" class="fx-btn" :disabled="busy" @click="complete('REJECT')"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Reject review') }}</button>
              <button type="button" class="am-save" :disabled="busy || !sc.canAccept || !allReady" @click="complete('ACCEPT')">
                <span class="fa fa-check" aria-hidden="true"></span>{{ tr('Accept and continue') }}
              </button>
            </div>
            <small v-if="!allReady" class="am-note">{{ tr('Finish the checklist to accept.') }}</small>
          </section>
        </aside>
      </div>
    </template>

    <!-- a screening of the developer or an investor -->
    <Crm360Dialog v-model:visible="checkOpen" :title="`${tr('Screening')} · ${subject?.name ?? ''}`" :subtitle="tr('Investor')" icon="fa-shield" :busy="busy" :width="720">
      <div class="am-form">
        <div class="am-f am-wide"><span>{{ tr('Check type') }} <b>*</b></span>
          <div class="am-chips"><button v-for="t in TYPES" :key="t.code" type="button" :aria-pressed="form.checkType === t.code" @click="form.checkType = t.code">{{ tr(t.label) }}</button></div></div>
        <div class="am-f am-wide"><span>{{ tr('Result') }} <b>*</b></span>
          <div class="am-chips"><button v-for="(label, code) in RESULT" :key="code" type="button" :aria-pressed="form.result === code" @click="pickResult(code)">{{ tr(label) }}</button></div></div>
        <label class="am-f"><span>{{ tr('Risk level') }} <b>*</b></span>
          <select v-model="form.risk"><option v-for="r in RISKS" :key="r" :value="r">{{ tr(nice(r)) }}</option></select></label>
        <label class="am-f"><span>{{ tr('Screening date') }} <b>*</b></span><input v-model="form.screeningDate" type="date">
          <small v-if="errors.screeningDate" class="am-bad">{{ tr(errors.screeningDate) }}</small></label>
        <label class="am-f"><span>{{ tr('Match score') }} (%)</span><input v-model.number="form.matchScore" type="number" min="0" max="100">
          <small v-if="errors.matchScore" class="am-bad">{{ tr(errors.matchScore) }}</small></label>
        <label class="am-f"><span>{{ tr('Reference no.') }}</span><input v-model="form.referenceNo" maxlength="100"></label>
        <label class="am-f am-wide"><span>{{ tr('Result details') }}</span><textarea v-model="form.details" rows="3" maxlength="4000"></textarea></label>
        <div v-if="previous.length" class="am-wide">
          <span class="am-lbl">{{ tr('Previous checks') }}</span>
          <ul class="am-prev"><li v-for="(c, n) in previous" :key="n">{{ formatDate(c.screeningDate) }} · {{ tr(TYPES.find((t) => t.code === c.checkType)?.label ?? c.checkType) }} ·
            <span :class="resClass(c.result)">{{ tr(RESULT[c.result] ?? c.result) }}</span></li></ul>
        </div>
      </div>
      <template #footer>
        <button type="button" class="fx-btn" :disabled="busy" @click="checkOpen = false">{{ tr('Cancel') }}</button>
        <button type="button" class="am-save" :disabled="busy" @click="saveCheck"><span class="fa fa-check" aria-hidden="true"></span>{{ tr('Save screening') }}</button>
      </template>
    </Crm360Dialog>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import '@/shared/styles/grid-style.css'
import { computed, onMounted, reactive, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { formatDate } from '@/shared/format/datetime'
import { tr } from '@/shared/layout/language'
import Crm360Dialog from '@/modules/crm/components/Crm360Dialog.vue'
import { amlApi, type MtgAmlScreen } from '../api/developers.api'

const route = useRoute()
const router = useRouter()
// the workflow task opens the page with p209_portfolio_id in the query; request=VIEW opens it view only
const portfolioId = Number(route.query.p209_portfolio_id ?? route.query.P209_PORTFOLIO_ID ?? 0) || 0
const view = String(route.query.request ?? '').toUpperCase() === 'VIEW'
const portfolioLink = { name: 'mtg-203', query: { P203_PORTFOLIO_ID: String(portfolioId) } }
const sc = ref<MtgAmlScreen | null>(null)
const loading = ref(true)
const busy = ref(false)
const filter = ref<'ALL' | 'UNSCREENED' | 'FLAGGED' | 'EXCLUDED'>('ALL')
const search = ref('')
const comment = ref('')
const commentError = ref<string | null>(null)

const RESULT: Record<string, string> = { CLEAR: 'Clear', POTENTIAL_MATCH: 'Potential match', REVIEW_REQUIRED: 'Review required', CONFIRMED_MATCH: 'Confirmed match' }
// the risk and match score a result suggests, as FINOVA filled them in
const SUGGEST: Record<string, [string, number]> = { CLEAR: ['LOW', 0], POTENTIAL_MATCH: ['MEDIUM', 60], REVIEW_REQUIRED: ['MEDIUM', 45], CONFIRMED_MATCH: ['HIGH', 90] }
const TYPES = [{ code: 'AML_SCREENING', label: 'AML' }, { code: 'PEP_SCREENING', label: 'PEP' }, { code: 'SANCTIONS_SCREENING', label: 'Sanctions' }, { code: 'ADVERSE_MEDIA', label: 'Adverse media' }]
const RISKS = ['LOW', 'MEDIUM', 'HIGH', 'CRITICAL']
const FLAGGED = ['POTENTIAL_MATCH', 'REVIEW_REQUIRED', 'CONFIRMED_MATCH']
const FILTERS = [{ key: 'ALL', label: 'All' }, { key: 'UNSCREENED', label: 'Not screened' }, { key: 'FLAGGED', label: 'Flagged' }, { key: 'EXCLUDED', label: 'Excluded' }] as const

const egp = new Intl.NumberFormat('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
const money = (n: number) => egp.format(n)
const share = (n: number, of: number) => `${of > 0 ? Math.round((n / of) * 100) : 0}%`
const nice = (code: string) => code.toLowerCase().replace(/_/g, ' ').replace(/^\w/, (c) => c.toUpperCase())
// red only for a confirmed match
const resClass = (code: string) => code === 'CONFIRMED_MATCH' ? 'am-res--bad' : code === 'NOT_SCREENED' ? 'am-res--none' : ''

const editable = computed(() => !view && !!sc.value?.taskId)
// the review can be accepted while the developer's compliance in CRM is Clear or Due for review
const devOk = computed(() => ['CLEAR', 'DUE'].includes(sc.value?.developerCompliance.code ?? ''))
const match = (key: string, r: MtgAmlScreen['rows'][number]) =>
  key === 'ALL' || (key === 'UNSCREENED' && r.aml === 'NOT_SCREENED') || (key === 'FLAGGED' && FLAGGED.includes(r.aml)) || (key === 'EXCLUDED' && r.decision === 'EXCLUDED')
const count = (key: string) => sc.value?.rows.filter((r) => match(key, r)).length ?? 0
const rows = computed(() => {
  const q = search.value.trim().toLowerCase()
  return (sc.value?.rows ?? []).filter((r) => match(filter.value, r)
    && (!q || [r.investor, r.investorAr, r.investorCode, r.contractNo, r.unitCode].some((x) => (x ?? '').toLowerCase().includes(q))))
})
const risky = computed(() => sc.value?.rows.filter((r) => r.aml === 'CONFIRMED_MATCH' && r.decision !== 'EXCLUDED') ?? [])
const totalOut = computed(() => sc.value?.rows.reduce((a, r) => a + r.outstanding, 0) ?? 0)
const kept = computed(() => {
  const k = sc.value?.rows.filter((r) => r.decision !== 'EXCLUDED') ?? []
  return { n: k.length, face: k.reduce((a, r) => a + r.contractValue, 0), out: k.reduce((a, r) => a + r.outstanding, 0) }
})
// the three things FINOVA checked before the review could be accepted
const ready = computed(() => {
  const s = sc.value
  if (!s) return []
  const investors = [...new Set(s.rows.map((r) => r.investorId))]
  const unscreened = investors.filter((i) => s.rows.find((r) => r.investorId === i)?.aml === 'NOT_SCREENED').length
  const undecided = s.rows.filter((r) => r.decision !== 'SELECTED' && r.decision !== 'EXCLUDED').length
  return [
    { ok: devOk.value, t: 'Developer compliance clear in CRM', d: tr(s.developerCompliance.label) },
    { ok: unscreened === 0, t: 'Every investor screened', d: unscreened ? `${unscreened} ${tr('of')} ${investors.length} ${tr('still need a check')}` : tr('All investors have a result') },
    { ok: undecided === 0, t: 'Every contract included or excluded', d: undecided ? `${undecided} ${tr('contract(s) without a decision')}` : tr('All contracts decided') }
  ]
})
const allReady = computed(() => ready.value.every((x) => x.ok))

// the screening dialog
const checkOpen = ref(false)
const subject = ref<{ id: number; name: string } | null>(null)
const today = () => new Date().toISOString().slice(0, 10)
const form = reactive({ checkType: 'AML_SCREENING', result: 'CLEAR', risk: 'LOW', screeningDate: today(), matchScore: 0 as number | null, referenceNo: '', details: '' })
const errors = reactive<Record<string, string>>({})
const previous = computed(() => sc.value?.checks.filter((c) => c.subjectType === 'INVESTOR' && c.subjectId === subject.value?.id) ?? [])
function openCheck(id: number, name: string) {
  subject.value = { id, name }
  Object.assign(form, { checkType: 'AML_SCREENING', result: 'CLEAR', risk: 'LOW', screeningDate: today(), matchScore: 0, referenceNo: '', details: '' })
  Object.keys(errors).forEach((k) => delete errors[k])
  checkOpen.value = true
}
function pickResult(code: string) {
  form.result = code
  const s = SUGGEST[code]
  if (s) [form.risk, form.matchScore] = s
}

async function load() {
  try {
    if (portfolioId) sc.value = await amlApi.get(portfolioId)
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  } finally {
    loading.value = false
  }
}
function fail(err: unknown, into?: Record<string, string>) {
  const found = (err as { problem?: { errors?: Record<string, string[]> } } | null)?.problem?.errors
  if (into && found && Object.keys(found).length) for (const [k, v] of Object.entries(found)) into[k] = v[0] ?? ''
  else showError(err instanceof Error ? err.message : String(err))
}

async function saveCheck() {
  if (!subject.value) return
  Object.keys(errors).forEach((k) => delete errors[k])
  busy.value = true
  try {
    await amlApi.addCheck(portfolioId, {
      subjectId: subject.value.id, checkType: form.checkType, result: form.result, risk: form.risk,
      matchScore: form.matchScore === null || Number.isNaN(form.matchScore) ? null : form.matchScore, screeningDate: form.screeningDate,
      referenceNo: form.referenceNo || null, details: form.details || null
    })
    checkOpen.value = false
    showSuccess(`${tr('Screening saved for')} ${subject.value.name}`)
    await load()
  } catch (err) {
    fail(err, errors)
  } finally {
    busy.value = false
  }
}

async function decide(ids: number[], decision: 'SELECTED' | 'EXCLUDED') {
  busy.value = true
  try {
    await amlApi.decide(portfolioId, ids, decision)
    await load()
  } catch (err) {
    fail(err)
  } finally {
    busy.value = false
  }
}

async function complete(action: 'ACCEPT' | 'REJECT') {
  commentError.value = null
  if (!comment.value.trim()) {
    commentError.value = 'Enter a comment to accept or reject the review.'
    return
  }
  busy.value = true
  try {
    await amlApi.complete(portfolioId, action, comment.value)
    showSuccess(tr(action === 'ACCEPT' ? 'The AML review was accepted.' : 'The AML review was rejected.'))
    // done: the portfolio shows where its workflow stands now
    await router.push(portfolioLink)
  } catch (err) {
    const found = (err as { problem?: { errors?: Record<string, string[]> } } | null)?.problem?.errors
    if (found?.comment) commentError.value = found.comment[0] ?? null
    else fail(err)
  } finally {
    busy.value = false
  }
}

onMounted(load)
</script>

<style scoped>
.am-card { padding: 0; margin-bottom: 14px; }
.am-who { display: flex; flex-wrap: wrap; align-items: center; gap: 6px 12px; padding: 12px 16px; }
.am-ic { display: grid; place-items: center; width: 36px; height: 36px; border-radius: 10px; background: #fdf1e6; color: #c46a1c; }
.am-no { font-size: 12px; font-weight: 600; color: var(--fin-orange-700, #b5651d); }
.am-name { font-size: 18px; }
.am-chip { padding: 3px 9px; border-radius: 999px; background: #f2f4f6; color: #5b6b78; font-size: 11px; font-weight: 600; }
.am-facts { display: flex; flex-wrap: wrap; gap: 4px 18px; margin-inline-start: auto; font-size: 12.5px; color: var(--fin-muted); }
.am-facts b { color: var(--fin-ink); font-weight: 600; }
.am-msg { margin-bottom: 14px; padding: 10px 14px; border-radius: 8px; background: #fff1e6; border: 1px solid #f6c79f; color: #b4560c; font-size: 14px; }
.am-grid { display: grid; grid-template-columns: minmax(0, 1fr) 360px; gap: 14px; align-items: start; }
.am-main, .am-rail { display: grid; gap: 14px; }
.am-box { padding: 14px 18px; }
.am-h { display: flex; align-items: center; gap: 8px; margin: 0 0 12px; font-size: 15px; font-weight: 600; color: var(--fin-ink); }
.am-dev { display: flex; align-items: center; gap: 12px; padding: 14px 18px; border-bottom: 1px solid var(--fin-line); }
.am-dev-who { display: flex; flex-direction: column; margin-inline-end: auto; }
.am-dev-who small { color: var(--fin-muted); font-size: 12px; }
.am-tools { display: flex; flex-wrap: wrap; align-items: center; gap: 10px; padding: 14px 18px 10px; }
.am-tools .am-h { margin: 0; }
.am-count { font-style: normal; padding: 0 8px; border-radius: 999px; background: #f2f4f6; color: #5b6b78; font-size: 12px; }
.am-seg { display: inline-flex; margin-inline-start: auto; border: 1px solid #9fb0c3; border-radius: 6px; overflow: hidden; }
.am-seg button { border: 0; background: #fff; padding: 6px 12px; font: inherit; font-size: 13px; color: #34495e; cursor: pointer; }
.am-seg button + button { border-inline-start: 1px solid #9fb0c3; }
.am-seg button em { font-style: normal; color: #5b6b7b; }
.am-seg button[aria-pressed='true'] { background: #2b4c7e; color: #fff; }
.am-seg button[aria-pressed='true'] em { color: #fff; }
.am-search { display: flex; align-items: center; gap: 6px; padding: 0 10px; height: 32px; border: 1px solid #9fb0c3; border-radius: 6px; background: #f7f9fb; color: #5b6b7b; }
.am-search input { border: 0; outline: 0; background: transparent; font: inherit; font-size: 13px; width: 160px; }
.am-bulk { display: flex; align-items: center; justify-content: space-between; gap: 12px; margin: 0 18px 10px; padding: 8px 12px; border-radius: 8px; background: #fdecea; border: 1px solid #f2b8b0; color: #c0392b; font-size: 13.5px; }
.am-res { font-size: 13px; color: #10223a; }
.am-comp { font-size: 14px; font-weight: 600; }
.am-comp--ok { color: #2b4c7e; }
.am-reasons { margin: 0; padding: 8px 18px 12px 40px; border-bottom: 1px solid var(--fin-line); font-size: 13px; color: #34495e; display: grid; gap: 3px; }
.am-res--bad { color: #c0392b; font-weight: 600; }
.am-res--none { color: #6b7b88; }
.am-sub { display: block; color: var(--fin-muted); font-size: 12px; }
.am-num { white-space: nowrap; }
.am-tg { display: inline-flex; border: 1px solid #9fb0c3; border-radius: 6px; overflow: hidden; }
.am-tg button { border: 0; background: #fff; padding: 5px 12px; font: inherit; font-size: 13px; color: #34495e; cursor: pointer; }
.am-tg button + button { border-inline-start: 1px solid #9fb0c3; }
.am-tg button[aria-pressed='true'] { background: #2b4c7e; color: #fff; }
.am-tg button.out[aria-pressed='true'] { background: #c0392b; }
.am-state { margin-inline-start: auto; padding: 2px 9px; border-radius: 999px; background: #f2f4f6; color: #5b6b78; font-size: 11.5px; font-weight: 600; }
.am-checks { margin: 0; padding: 0; list-style: none; display: grid; gap: 10px; }
.am-checks li { display: flex; gap: 10px; color: #6b7b88; }
.am-checks li.ok { color: #2b4c7e; }
.am-checks li > span:last-child { display: flex; flex-direction: column; gap: 2px; }
.am-checks b { font-weight: 600; color: #10223a; font-size: 13.5px; }
.am-checks small { font-size: 12.5px; color: #5b6b7b; }
.am-kv { display: grid; grid-template-columns: auto 1fr; gap: 7px 14px; margin: 0 0 10px; font-size: 13.5px; }
.am-kv dt { color: #5b6b7b; }
.am-kv dd { margin: 0; text-align: end; color: #10223a; }
.am-bar { height: 6px; border-radius: 3px; background: #edf1f4; overflow: hidden; }
.am-bar i { display: block; height: 100%; background: #2b4c7e; }
.am-f { display: grid; gap: 6px; }
.am-f > span, .am-lbl { font-size: 13px; color: #5b6b7b; }
.am-f > span b { color: #c0392b; }
.am-f input, .am-f select, .am-f textarea { font-size: 15px; color: #10223a; background: #f7f9fb; border: 1px solid #9fb0c3; border-radius: 6px; padding: 8px 12px; min-height: 40px; font-family: inherit; }
.am-acts { display: flex; justify-content: flex-end; gap: 8px; margin: 12px 0 6px; }
.am-save { display: inline-flex; align-items: center; gap: 8px; white-space: nowrap; background: #E87722; color: #fff; border: 0; border-radius: 6px; padding: 10px 20px; font-size: 14px; font-weight: 600; cursor: pointer; }
.am-save:disabled { opacity: .6; cursor: default; }
.am-note { display: block; margin: 0; color: #5b6b7b; font-size: 13px; }
.am-bad { color: #c0392b; }
.am-form { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 14px 18px; padding: 16px 20px; }
.am-wide { grid-column: 1 / -1; }
.am-chips { display: flex; flex-wrap: wrap; gap: 8px; }
.am-chips button { border: 1px solid #9fb0c3; border-radius: 999px; background: #fff; padding: 6px 14px; font: inherit; font-size: 13px; color: #34495e; cursor: pointer; }
.am-chips button[aria-pressed='true'] { background: #2b4c7e; border-color: #2b4c7e; color: #fff; }
.am-prev { margin: 6px 0 0; padding-inline-start: 18px; font-size: 13px; color: #34495e; display: grid; gap: 4px; }
@media (max-width: 1100px) { .am-grid { grid-template-columns: 1fr; } }
</style>
