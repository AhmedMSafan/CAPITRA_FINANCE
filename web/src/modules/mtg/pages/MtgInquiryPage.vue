<template>
  <!-- Purchased Portfolio › Portfolio inquiries (Ahmed, 2 Jan 2027), CAPITRA's own screen in place of FINOVA's page 210, the investigation officer's
       step: record every inquiry and its result, exclude contracts (final), then approve or reject the step. Done, it opens the portfolio. -->
  <div class="fx fc">
    <div class="fx-head">
      <div>
        <nav class="fc-crumbs" :aria-label="tr('Breadcrumb')">
          <RouterLink to="/">{{ tr('Home') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink :to="{ name: 'mtg-workspace' }">{{ tr('Mortgage Workspace') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink v-if="sc" :to="{ name: 'mtg-developer', params: { developerId: sc.developerId }, query: { tab: 'portfolios' } }">{{ tr('Developer Workspace') }}</RouterLink>
          <span v-if="sc" aria-hidden="true">›</span>
          <b>{{ tr('Portfolio inquiries') }}</b>
        </nav>
        <h1>{{ tr('Portfolio inquiries') }}</h1>
      </div>
      <div class="fx-actions">
        <RouterLink v-if="sc" :to="portfolioLink" class="fx-btn"><span class="fa fa-folder-open-o" aria-hidden="true"></span>{{ tr('Open the portfolio') }}</RouterLink>
        <RouterLink :to="{ name: 'workflow-inbox' }" class="fx-btn"><span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Back to inbox') }}</RouterLink>
      </div>
    </div>

    <div v-if="loading" class="fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading...') }}</div>

    <template v-else-if="sc">
      <section class="fx-card iq-card">
        <div class="iq-who">
          <span class="iq-ic" aria-hidden="true"><span class="fa fa-comments-o"></span></span>
          <span class="iq-no" dir="ltr">{{ sc.portfolioNo }}</span>
          <b class="iq-name">{{ sc.project }}</b>
          <span class="iq-chip">{{ tr(sc.statusName) }}</span>
          <span class="iq-facts"><span>{{ tr('Developer') }} <b>{{ sc.developer }}</b></span></span>
        </div>
      </section>

      <div v-if="!editable" class="iq-msg">{{ tr(view ? 'View only: decisions are made from the workflow task.' : 'The Portfolio Inquiry step of this portfolio is not open.') }}</div>

      <div class="iq-grid">
        <div class="iq-main">
          <!-- inquiries -->
          <section class="fx-card">
            <div class="iq-tools">
              <h3 class="iq-h"><span class="fa fa-comments" aria-hidden="true"></span>{{ tr('Inquiries') }} <em class="iq-count">{{ sc.inquiries.length }}</em></h3>
              <button v-if="editable" type="button" class="fx-btn fx-btn--teal iq-end" @click="openInquiry(null)"><span class="fa fa-plus" aria-hidden="true"></span>{{ tr('Add inquiry') }}</button>
            </div>
            <div class="fx-table-wrap">
              <table v-if="sc.inquiries.length" class="fx-table gs">
                <thead><tr><th>{{ tr('Inquiry') }}</th><th>{{ tr('Subject') }}</th><th>{{ tr('Date') }}</th><th>{{ tr('Result') }}</th><th>{{ tr('Risk') }}</th><th v-if="editable"></th></tr></thead>
                <tbody>
                  <tr v-for="i in sc.inquiries" :key="i.inquiryId">
                    <td>{{ tr(i.inquiryType) }}<small v-if="i.referenceNo" class="iq-sub">{{ i.referenceNo }}</small></td>
                    <td>{{ tr(nice(i.subjectType)) }}<small v-if="i.subjectName" class="iq-sub">{{ i.subjectName }}</small></td>
                    <td class="iq-num">{{ i.inquiryDate ? formatDate(i.inquiryDate) : '—' }}</td>
                    <td>
                      <template v-if="i.result">{{ i.result }}<small v-if="i.details" class="iq-sub">{{ i.details }}</small></template>
                      <span v-else class="iq-wait">{{ tr('Awaiting result') }}</span>
                    </td>
                    <td :class="{ 'iq-bad': isHigh(i.risk) }">{{ i.risk ? tr(nice(i.risk)) : '—' }}</td>
                    <td v-if="editable" class="iq-acts">
                      <button type="button" class="fx-btn fx-btn--sm" @click="openInquiry(i)">{{ tr('Edit') }}</button>
                      <button type="button" class="fx-btn fx-btn--sm" :disabled="busy" @click="remove(i)">{{ tr('Delete') }}</button>
                    </td>
                  </tr>
                </tbody>
              </table>
              <div v-else class="fx-empty"><span class="fa fa-comments-o" aria-hidden="true"></span>{{ tr('No inquiries recorded yet. Start with Add inquiry.') }}</div>
            </div>
          </section>

          <!-- the contracts -->
          <section class="fx-card">
            <div class="iq-tools">
              <h3 class="iq-h"><span class="fa fa-users" aria-hidden="true"></span>{{ tr('Investors and contracts') }}</h3>
              <label class="iq-search iq-end"><span class="fa fa-search" aria-hidden="true"></span><input v-model="search" type="search" :placeholder="tr('Search')" :aria-label="tr('Search')"></label>
            </div>
            <div class="fx-table-wrap">
              <table v-if="rows.length" class="fx-table gs">
                <thead><tr><th>{{ tr('Investor') }}</th><th>{{ tr('Contract') }}</th><th>{{ tr('Unit') }}</th><th class="fx-r">{{ tr('Outstanding') }}</th>
                  <th class="fx-r">{{ tr('Inquiries') }}</th><th>{{ tr('Last risk') }}</th><th>{{ tr('Deal decision') }}</th></tr></thead>
                <tbody>
                  <tr v-for="r in rows" :key="r.accountId">
                    <td>{{ r.investor }}<small class="iq-sub">{{ r.investorCode }}<template v-if="r.investorAr"> · {{ r.investorAr }}</template></small></td>
                    <td>{{ r.contractNo ?? '—' }}</td><td>{{ r.unitCode ?? '—' }}</td>
                    <td class="fx-r">{{ money(r.outstanding) }}<small class="iq-sub">{{ tr('of') }} {{ money(r.contractValue) }}</small></td>
                    <td class="fx-r">{{ r.inquiries }}</td>
                    <td :class="{ 'iq-bad': isHigh(r.lastRisk) }">{{ r.lastRisk ? tr(nice(r.lastRisk)) : '—' }}</td>
                    <td>
                      <span v-if="r.decision === 'EXCLUDED'" class="iq-bad">{{ tr('Excluded') }}</span>
                      <template v-else>
                        <span>{{ tr('Included') }}</span>
                        <button v-if="editable" type="button" class="fx-btn fx-btn--sm iq-ex" :disabled="busy" @click="exclude(r)">{{ tr('Exclude') }}</button>
                      </template>
                    </td>
                  </tr>
                </tbody>
              </table>
              <div v-else class="fx-empty">{{ tr(sc.rows.length ? 'No contracts match this filter.' : 'This portfolio has no contracts yet.') }}</div>
            </div>
          </section>
        </div>

        <aside class="iq-rail">
          <section class="fx-card iq-box">
            <h3 class="iq-h"><span class="fa fa-tasks" aria-hidden="true"></span>{{ tr('Progress') }}
              <span class="iq-state">{{ progress.filter((x) => x.ok).length }} / {{ progress.length }}</span></h3>
            <ul class="iq-checks">
              <li v-for="x in progress" :key="x.t" :class="{ ok: x.ok }">
                <span class="fa" :class="x.ok ? 'fa-check-circle' : 'fa-circle-o'" aria-hidden="true"></span>
                <span><b>{{ tr(x.t) }}</b><small>{{ x.d }}</small></span>
              </li>
            </ul>
            <p v-if="highRisk" class="iq-note iq-bad">{{ highRisk }} {{ tr('inquiries with high or critical risk.') }}</p>
            <p class="iq-note">{{ tr(progress.every((x) => x.ok) ? 'Ready to complete.' : 'You can still complete the step, but these items are open.') }}</p>
          </section>

          <section class="fx-card iq-box">
            <h3 class="iq-h"><span class="fa fa-line-chart" aria-hidden="true"></span>{{ tr('Deal impact') }}</h3>
            <dl class="iq-kv">
              <dt>{{ tr('Contracts kept') }}</dt><dd>{{ kept.n }} / {{ sc.rows.length }}</dd>
              <dt>{{ tr('Face value kept') }}</dt><dd>{{ money(kept.face) }}</dd>
              <dt>{{ tr('Outstanding kept') }}</dt><dd>{{ money(kept.out) }}</dd>
              <dt>{{ tr('Excluded outstanding') }}</dt><dd :class="{ 'iq-bad': totalOut - kept.out > 0 }">{{ money(totalOut - kept.out) }}</dd>
            </dl>
            <div class="iq-bar"><i :style="{ width: share(kept.out, totalOut) }"></i></div>
          </section>

          <section v-if="editable" class="fx-card iq-box">
            <h3 class="iq-h"><span class="fa fa-gavel" aria-hidden="true"></span>{{ tr('Decision') }}</h3>
            <label class="iq-f"><span>{{ tr('Comment') }}</span><textarea v-model="comment" rows="3" maxlength="1000"></textarea></label>
            <p v-if="!sc.canApprove && !sc.canReject" class="iq-note iq-bad">{{ tr('The Portfolio Inquiry task is not in your inbox.') }}</p>
            <div class="iq-dacts">
              <button v-if="sc.canReject" type="button" class="fx-btn" :disabled="busy" @click="complete('REJECT')"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Reject step') }}</button>
              <button type="button" class="iq-save" :disabled="busy || !sc.canApprove" @click="complete('APPROVE')">
                <span class="fa fa-check" aria-hidden="true"></span>{{ tr('Approve inquiry step') }}
              </button>
            </div>
          </section>
        </aside>
      </div>
    </template>

    <!-- add or change an inquiry -->
    <Crm360Dialog v-model:visible="formOpen" :title="tr(editing ? 'Edit inquiry' : 'Add inquiry')" :subtitle="sc?.portfolioNo ?? ''" icon="fa-comments" :busy="busy" :width="720">
      <div class="iq-form">
        <div class="iq-f iq-wide"><span>{{ tr('Inquiry type') }} <b>*</b></span>
          <div class="iq-chips"><button v-for="t in sc?.types ?? []" :key="t.code" type="button" :aria-pressed="form.inquiryTypeCode === t.code" @click="form.inquiryTypeCode = t.code">{{ tr(t.name) }}</button></div>
          <small v-if="errors.inquiryTypeCode" class="iq-bad">{{ tr(errors.inquiryTypeCode) }}</small></div>
        <div class="iq-f iq-wide"><span>{{ tr('Subject') }} <b>*</b></span>
          <div class="iq-chips"><button v-for="s in SUBJECTS" :key="s" type="button" :aria-pressed="form.subjectType === s" @click="form.subjectType = s">{{ tr(nice(s)) }}</button></div>
          <small v-if="errors.subjectType" class="iq-bad">{{ tr(errors.subjectType) }}</small></div>
        <label v-if="form.subjectType === 'INVESTOR'" class="iq-f iq-wide"><span>{{ tr('Choose the investor') }} <b>*</b></span>
          <select v-model="form.subjectId"><option :value="null">—</option><option v-for="i in investors" :key="i.id" :value="i.id">{{ i.code }} · {{ i.name }}</option></select>
          <small v-if="errors.subjectId" class="iq-bad">{{ tr(errors.subjectId) }}</small></label>
        <label class="iq-f"><span>{{ tr('Inquiry date') }}</span><input v-model="form.inquiryDate" type="date"></label>
        <label class="iq-f"><span>{{ tr('Reference no.') }}</span><input v-model="form.referenceNo" maxlength="100"></label>
        <label class="iq-f iq-wide"><span>{{ tr('Result') }}</span><input v-model="form.result" maxlength="100" :placeholder="tr('e.g. No adverse record')"></label>
        <div class="iq-f iq-wide"><span>{{ tr('Risk level') }}</span>
          <div class="iq-chips"><button v-for="r in RISKS" :key="r" type="button" :aria-pressed="form.risk === (r || null)" @click="form.risk = r || null">{{ tr(r ? nice(r) : 'Not set') }}</button></div></div>
        <label class="iq-f iq-wide"><span>{{ tr('Result details') }}</span><textarea v-model="form.details" rows="3" maxlength="4000"></textarea></label>
      </div>
      <template #footer>
        <button type="button" class="fx-btn" :disabled="busy" @click="formOpen = false">{{ tr('Cancel') }}</button>
        <button type="button" class="iq-save" :disabled="busy" @click="save"><span class="fa fa-check" aria-hidden="true"></span>{{ tr('Save inquiry') }}</button>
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
import { askConfirm, showError, showSuccess } from '@/shared/feedback/feedback'
import { formatDate } from '@/shared/format/datetime'
import { tr } from '@/shared/layout/language'
import Crm360Dialog from '@/modules/crm/components/Crm360Dialog.vue'
import { inquiryApi, type MtgInquiry, type MtgInquiryRow, type MtgInquiryScreen } from '../api/developers.api'

const route = useRoute()
const router = useRouter()
// the workflow task opens the page with p210_portfolio_id in the query; request=VIEW opens it view only
const portfolioId = Number(route.query.p210_portfolio_id ?? route.query.P210_PORTFOLIO_ID ?? 0) || 0
const view = String(route.query.request ?? '').toUpperCase() === 'VIEW'
const portfolioLink = { name: 'mtg-203', query: { P203_PORTFOLIO_ID: String(portfolioId) } }
const sc = ref<MtgInquiryScreen | null>(null)
const loading = ref(true)
const busy = ref(false)
const search = ref('')
const comment = ref('')

const SUBJECTS = ['PORTFOLIO', 'DEVELOPER', 'PROJECT', 'INVESTOR', 'SIGNATORY', 'GUARANTEE']
const RISKS = ['', 'LOW', 'MEDIUM', 'HIGH', 'CRITICAL']
const egp = new Intl.NumberFormat('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
const money = (n: number) => egp.format(n)
const share = (n: number, of: number) => `${of > 0 ? Math.round((n / of) * 100) : 0}%`
const nice = (code: string) => code.toLowerCase().replace(/_/g, ' ').replace(/^\w/, (c) => c.toUpperCase())
// red only for a high or critical risk
const isHigh = (risk: string | null) => risk === 'HIGH' || risk === 'CRITICAL'

const editable = computed(() => !view && !!sc.value?.taskId)
const rows = computed(() => {
  const q = search.value.trim().toLowerCase()
  return (sc.value?.rows ?? []).filter((r) => !q || [r.investor, r.investorAr, r.investorCode, r.contractNo, r.unitCode].some((x) => (x ?? '').toLowerCase().includes(q)))
})
// only investors still in the deal are checked (2 Jan 2027); an inquiry being edited keeps its investor
const investors = computed(() => {
  const m = new Map<number, { id: number; code: string; name: string }>()
  for (const r of sc.value?.rows ?? [])
    if (r.decision !== 'EXCLUDED' || (editing.value && r.investorId === form.subjectId)) m.set(r.investorId, { id: r.investorId, code: r.investorCode, name: r.investor })
  return [...m.values()]
})
const totalOut = computed(() => sc.value?.rows.reduce((a, r) => a + r.outstanding, 0) ?? 0)
const kept = computed(() => {
  const k = sc.value?.rows.filter((r) => r.decision !== 'EXCLUDED') ?? []
  return { n: k.length, face: k.reduce((a, r) => a + r.contractValue, 0), out: k.reduce((a, r) => a + r.outstanding, 0) }
})
// FINOVA's two progress items: warnings only, the step can still be completed
const progress = computed(() => {
  const list = sc.value?.inquiries ?? []
  const open = list.filter((i) => !i.result).length
  return [
    { ok: list.length > 0, t: 'At least one inquiry recorded', d: list.length ? `${list.length} ${tr('recorded')}` : tr('Add the inquiries you ran for this portfolio') },
    { ok: list.length > 0 && open === 0, t: 'Every inquiry has a result', d: !list.length ? tr('Nothing to check yet') : open ? `${open} ${tr('awaiting a result')}` : tr('All inquiries have a result') }
  ]
})
const highRisk = computed(() => sc.value?.inquiries.filter((i) => isHigh(i.risk)).length ?? 0)

// the inquiry window
const formOpen = ref(false)
const editing = ref<number | null>(null)
const today = () => new Date().toISOString().slice(0, 10)
const blank = () => ({ inquiryTypeCode: '', subjectType: 'PORTFOLIO', subjectId: null as number | null, inquiryDate: today() as string | null, referenceNo: '', result: '', risk: null as string | null, details: '' })
const form = reactive(blank())
const errors = reactive<Record<string, string>>({})
function openInquiry(i: MtgInquiry | null) {
  editing.value = i?.inquiryId ?? null
  Object.assign(form, i
    ? { inquiryTypeCode: i.inquiryTypeCode, subjectType: i.subjectType, subjectId: i.subjectType === 'INVESTOR' ? i.subjectId : null, inquiryDate: i.inquiryDate,
        referenceNo: i.referenceNo ?? '', result: i.result ?? '', risk: i.risk, details: i.details ?? '' }
    : blank())
  Object.keys(errors).forEach((k) => delete errors[k])
  formOpen.value = true
}

async function load() {
  try {
    if (portfolioId) sc.value = await inquiryApi.get(portfolioId)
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

async function save() {
  Object.keys(errors).forEach((k) => delete errors[k])
  busy.value = true
  try {
    await inquiryApi.save(portfolioId, editing.value, {
      inquiryTypeCode: form.inquiryTypeCode, subjectType: form.subjectType, subjectId: form.subjectType === 'INVESTOR' ? form.subjectId : null,
      inquiryDate: form.inquiryDate || null, referenceNo: form.referenceNo || null, result: form.result || null, risk: form.risk, details: form.details || null
    })
    formOpen.value = false
    showSuccess(tr(editing.value ? 'Inquiry updated.' : 'Inquiry added.'))
    await load()
  } catch (err) {
    fail(err, errors)
  } finally {
    busy.value = false
  }
}

async function run(action: () => Promise<unknown>, done: string) {
  busy.value = true
  try {
    await action()
    showSuccess(tr(done))
    await load()
  } catch (err) {
    fail(err)
  } finally {
    busy.value = false
  }
}
async function remove(i: MtgInquiry) {
  if (await askConfirm(tr('Delete this inquiry?'), { danger: true })) await run(() => inquiryApi.remove(portfolioId, i.inquiryId), 'Inquiry deleted.')
}
async function exclude(r: MtgInquiryRow) {
  if (await askConfirm(`${tr('Exclude this contract?')} ${r.contractNo ?? ''} · ${r.investor}. ${tr('An exclusion is final.')}`, { danger: true }))
    await run(() => inquiryApi.exclude(portfolioId, r.accountId), 'The contract was excluded.')
}

async function complete(action: 'APPROVE' | 'REJECT') {
  if (!await askConfirm(tr(action === 'APPROVE' ? 'Approve the inquiry step?' : 'Reject the inquiry step?'), { danger: action === 'REJECT' })) return
  busy.value = true
  try {
    await inquiryApi.complete(portfolioId, action, comment.value.trim() || null)
    showSuccess(tr(action === 'APPROVE' ? 'Inquiry step approved' : 'Inquiry step rejected'))
    // done: the portfolio shows where its workflow stands now
    await router.push(portfolioLink)
  } catch (err) {
    fail(err)
  } finally {
    busy.value = false
  }
}

onMounted(load)
</script>

<style scoped>
.iq-card { padding: 0; margin-bottom: 14px; }
.iq-who { display: flex; flex-wrap: wrap; align-items: center; gap: 6px 12px; padding: 12px 16px; }
.iq-ic { display: grid; place-items: center; width: 36px; height: 36px; border-radius: 10px; background: #fdf1e6; color: #c46a1c; }
.iq-no { font-size: 12px; font-weight: 600; color: var(--fin-orange-700, #b5651d); }
.iq-name { font-size: 18px; }
.iq-chip { padding: 3px 9px; border-radius: 999px; background: #f2f4f6; color: #5b6b78; font-size: 11px; font-weight: 600; }
.iq-facts { display: flex; flex-wrap: wrap; gap: 4px 18px; margin-inline-start: auto; font-size: 12.5px; color: var(--fin-muted); }
.iq-facts b { color: var(--fin-ink); font-weight: 600; }
.iq-msg { margin-bottom: 14px; padding: 10px 14px; border-radius: 8px; background: #fff1e6; border: 1px solid #f6c79f; color: #b4560c; font-size: 14px; }
.iq-grid { display: grid; grid-template-columns: minmax(0, 1fr) 360px; gap: 14px; align-items: start; }
.iq-main, .iq-rail { display: grid; gap: 14px; }
.iq-box { padding: 14px 18px; }
.iq-h { display: flex; align-items: center; gap: 8px; margin: 0 0 12px; font-size: 15px; font-weight: 600; color: var(--fin-ink); }
.iq-tools { display: flex; flex-wrap: wrap; align-items: center; gap: 10px; padding: 14px 18px 10px; }
.iq-tools .iq-h { margin: 0; }
.iq-end { margin-inline-start: auto; }
.iq-count { font-style: normal; padding: 0 8px; border-radius: 999px; background: #f2f4f6; color: #5b6b78; font-size: 12px; }
.iq-search { display: flex; align-items: center; gap: 6px; padding: 0 10px; height: 32px; border: 1px solid #9fb0c3; border-radius: 6px; background: #f7f9fb; color: #5b6b7b; }
.iq-search input { border: 0; outline: 0; background: transparent; font: inherit; font-size: 13px; width: 180px; }
.iq-sub { display: block; color: var(--fin-muted); font-size: 12px; }
.iq-num { white-space: nowrap; }
.iq-wait { color: #9a5b13; font-size: 13px; }
.iq-acts { white-space: nowrap; }
.iq-acts > * + * { margin-inline-start: 6px; }
.iq-ex { margin-inline-start: 10px; }
.iq-state { margin-inline-start: auto; padding: 2px 9px; border-radius: 999px; background: #f2f4f6; color: #5b6b78; font-size: 11.5px; font-weight: 600; }
.iq-checks { margin: 0 0 10px; padding: 0; list-style: none; display: grid; gap: 10px; }
.iq-checks li { display: flex; gap: 10px; color: #6b7b88; }
.iq-checks li.ok { color: #2b4c7e; }
.iq-checks li > span:last-child { display: flex; flex-direction: column; gap: 2px; }
.iq-checks b { font-weight: 600; color: #10223a; font-size: 13.5px; }
.iq-checks small { font-size: 12.5px; color: #5b6b7b; }
.iq-kv { display: grid; grid-template-columns: auto 1fr; gap: 7px 14px; margin: 0 0 10px; font-size: 13.5px; }
.iq-kv dt { color: #5b6b7b; }
.iq-kv dd { margin: 0; text-align: end; color: #10223a; }
.iq-bar { height: 6px; border-radius: 3px; background: #edf1f4; overflow: hidden; }
.iq-bar i { display: block; height: 100%; background: #2b4c7e; }
.iq-f { display: grid; gap: 6px; }
.iq-f > span { font-size: 13px; color: #5b6b7b; }
.iq-f > span b { color: #c0392b; }
.iq-f input, .iq-f select, .iq-f textarea { font-size: 15px; color: #10223a; background: #f7f9fb; border: 1px solid #9fb0c3; border-radius: 6px; padding: 8px 12px; min-height: 40px; font-family: inherit; }
.iq-dacts { display: flex; justify-content: flex-end; gap: 8px; margin: 12px 0 0; }
.iq-save { display: inline-flex; align-items: center; gap: 8px; white-space: nowrap; background: #E87722; color: #fff; border: 0; border-radius: 6px; padding: 10px 20px; font-size: 14px; font-weight: 600; cursor: pointer; }
.iq-save:disabled { opacity: .6; cursor: default; }
.iq-note { display: block; margin: 0 0 6px; color: #5b6b7b; font-size: 13px; }
.iq-bad { color: #c0392b; }
.iq-form { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 14px 18px; padding: 16px 20px; }
.iq-wide { grid-column: 1 / -1; }
.iq-chips { display: flex; flex-wrap: wrap; gap: 8px; }
.iq-chips button { border: 1px solid #9fb0c3; border-radius: 999px; background: #fff; padding: 6px 14px; font: inherit; font-size: 13px; color: #34495e; cursor: pointer; }
.iq-chips button[aria-pressed='true'] { background: #2b4c7e; border-color: #2b4c7e; color: #fff; }
@media (max-width: 1100px) { .iq-grid { grid-template-columns: 1fr; } }
</style>
