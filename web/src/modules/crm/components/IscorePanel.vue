<template>
  <!-- iScore credit inquiry (27 Dec 2026, RFP 7.A.1), the customer's, for every module: in Customer 360 (clientId) or on a consumer finance
       (loanId), asked by the iScore service (Test or Live) or recorded by hand from the iScore portal with its report. On a finance in approval
       the newest inquiry's other lenders' instalments go into its DBR, and Credit waits for one within the valid days (Consumer finance Settings).
       Needs the customer's iScore consent. -->
  <section v-if="page" :class="loanId ? 'fx-card' : 'c3-panel'">
    <header class="c3-panel-head is-head">
      <!-- on a finance it starts closed, its result in the title bar (28 Dec 2026); in Customer 360 it is the tab's content, always open -->
      <h3 v-if="loanId"><button type="button" class="is-tg" :aria-expanded="open" @click="open = !open">
        <span class="fa" :class="open ? 'fa-chevron-down' : 'fa-chevron-right'" aria-hidden="true"></span><span class="fa fa-search" aria-hidden="true"></span>{{ tr('iScore inquiry') }}</button>
        <small v-if="!open && latest" class="is-sum">{{ tr('Score') }} {{ latest.score ?? tr('No record') }} · {{ tr(latest.hasNegativeRecord ? 'Negative record' : 'No negative record') }}</small></h3>
      <h3 v-else><span class="fa fa-search" aria-hidden="true"></span>{{ tr('iScore inquiry') }}</h3>
      <span class="fx-chip" :class="page.hasValid ? 'is-ok' : 'fx-chip--warn'">{{ page.hasValid ? tr('Valid inquiry') : tr('No valid inquiry') }}</span>
    </header>
    <template v-if="open">
    <p class="is-note"><span class="fa fa-info-circle" aria-hidden="true"></span>{{ tr('An inquiry counts for') }} {{ page.validDays }} {{ tr('days') }}.
      <template v-if="page.requiredBeforeCredit"> {{ tr('Credit waits for one.') }}</template>
      <template v-if="page.mode === 'TEST'"> <b class="is-test">{{ tr('Test simulator: not a real iScore report.') }}</b></template></p>
    <p v-if="!page.consentGiven" class="is-warn"><span class="fa fa-exclamation-triangle" aria-hidden="true"></span>{{ tr('The customer\'s iScore consent is missing or on an old version: record it in Customer 360, Consents, first.') }}</p>

    <div v-if="canAsk" class="is-acts">
      <button v-if="page.mode !== 'MANUAL'" type="button" class="fx-btn fx-btn--primary" :disabled="busy || !page.consentGiven" @click="ask">
        <span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-search'" aria-hidden="true"></span>{{ tr('Ask iScore') }}</button>
      <button type="button" class="fx-btn" :disabled="busy || !page.consentGiven" @click="openManual">
        <span class="fa fa-cloud-upload" aria-hidden="true"></span>{{ tr('Record from the iScore portal') }}</button>
    </div>

    <div v-if="latest" class="is-grid">
      <div><span>{{ tr('Score') }}</span><b class="fs-val">{{ latest.score ?? tr('No record') }}<small v-if="latest.riskGrade"> · {{ latest.riskGrade }}</small></b></div>
      <div><span>{{ tr('Negative record') }}</span><b class="fs-val" :class="{ 'is-bad': latest.hasNegativeRecord }">{{ tr(latest.hasNegativeRecord ? 'Yes' : 'No') }}</b></div>
      <div><span>{{ tr('Written-off finances') }}</span><b class="fs-val" :class="{ 'is-bad': latest.writtenOffFinances > 0 }">{{ latest.writtenOffFinances }}</b></div>
      <div><span>{{ tr('Other lenders\' monthly instalments') }}</span><b class="fs-val">{{ formatAmount(latest.otherLendersInstalmentsAmount) }}</b></div>
      <div><span>{{ tr('Inquiry') }}</span><b class="fs-val">{{ formatDate(latest.inquiryDate) }}<small>{{ latest.inquiryRef }}<template v-if="latest.referenceText"> · {{ latest.referenceText }}</template></small></b></div>
      <div><span>{{ tr('Report') }}</span>
        <button v-if="latest.fileName" type="button" class="fx-btn fx-btn--sm" @click="viewing = latest"><span class="fa fa-file-pdf-o" aria-hidden="true"></span>{{ tr('Open') }}</button>
        <b v-else class="fs-val">—</b></div>
    </div>

    <div v-if="latest?.otherLenders.length" class="fx-table-wrap">
      <table class="fx-table gs">
        <thead><tr><th>{{ tr('Other lender') }}</th><th>{{ tr('Type') }}</th><th class="fx-r">{{ tr('Balance') }}</th><th class="fx-r">{{ tr('Monthly instalment') }}</th><th class="fx-r">{{ tr('Days late') }}</th><th>{{ tr('Status') }}</th></tr></thead>
        <tbody>
          <tr v-for="(o, i) in latest.otherLenders" :key="i">
            <td>{{ o.lender }}</td><td>{{ o.facilityType }}</td><td class="fx-r">{{ formatAmount(o.balance) }}</td><td class="fx-r">{{ formatAmount(o.monthlyInstalment) }}</td>
            <td class="fx-r"><span :class="{ 'is-bad': o.daysLate > 0 }">{{ o.daysLate }}</span></td><td>{{ o.status }}</td>
          </tr>
        </tbody>
      </table>
    </div>

    <div v-if="page.inquiries.length > 1" class="fx-table-wrap">
      <table class="fx-table gs">
        <thead><tr><th>{{ tr('Inquiry') }}</th><th>{{ tr('How') }}</th><th class="fx-r">{{ tr('Score') }}</th><th>{{ tr('Negative record') }}</th><th>{{ tr('By') }}</th><th>{{ tr('Report') }}</th></tr></thead>
        <tbody>
          <tr v-for="q in page.inquiries.slice(1)" :key="q.inquiryId">
            <td>{{ formatDate(q.inquiryDate) }}<div class="is-muted">{{ q.inquiryRef }}<template v-if="q.referenceText"> · {{ q.referenceText }}</template><template v-if="!q.isValid"> · {{ tr('expired') }}</template></div></td>
            <td>{{ tr(SOURCE[q.sourceCode] ?? q.sourceCode) }}</td><td class="fx-r">{{ q.score ?? '—' }}</td><td>{{ tr(q.hasNegativeRecord ? 'Yes' : 'No') }}</td>
            <td>{{ q.createdBy }}<div class="is-muted">{{ formatDateTime(q.createdAt) }}</div></td>
            <td><button v-if="q.fileName" type="button" class="fx-btn fx-btn--sm" @click="viewing = q"><span class="fa fa-file-pdf-o" aria-hidden="true"></span>{{ tr('Open') }}</button></td>
          </tr>
        </tbody>
      </table>
    </div>

    <Crm360Dialog v-model:visible="manual" :title="tr('Record from the iScore portal')" icon="fa-search" :busy="busy" :width="720">
      <div class="fs-group">{{ tr('The report') }}</div>
      <div class="is-form">
        <label class="fc-field" :class="bad('inquiryDate')"><span>{{ tr('Inquiry date') }}<b> *</b></span><input v-model="form.inquiryDate" type="date" class="fx-search" :max="today"></label>
        <label class="fc-field"><span>{{ tr('Report number') }}</span><input v-model="form.inquiryRef" class="fx-search" maxlength="60"></label>
        <label class="fc-field" :class="bad('score')"><span>{{ tr('Score') }}</span><input v-model.number="form.score" type="number" min="0" max="1000" class="fx-search"></label>
        <label class="fc-field"><span>{{ tr('Grade') }}</span><input v-model="form.riskGrade" class="fx-search" maxlength="20"></label>
        <label class="fc-field"><span>{{ tr('Negative record') }}</span>
          <select v-model="form.hasNegativeRecord" class="fx-select"><option :value="false">{{ tr('No') }}</option><option :value="true">{{ tr('Yes') }}</option></select></label>
        <label class="fc-field" :class="bad('writtenOffFinances')"><span>{{ tr('Written-off finances') }}</span><input v-model.number="form.writtenOffFinances" type="number" min="0" class="fx-search"></label>
        <label class="fc-field is-wide" :class="bad('otherLendersInstalmentsAmount')"><span>{{ tr('Other lenders\' monthly instalments') }}<b> *</b></span>
          <input v-model.number="form.otherLendersInstalmentsAmount" type="number" min="0" step="0.01" class="fx-search"></label>
        <div class="fc-field is-wide" :class="bad('file')"><span>{{ tr('iScore report') }}<b> *</b></span><FileDrop v-model="file" :disabled="busy" accept=".pdf,.png,.jpg,.jpeg,.tif,.tiff" /></div>
        <label class="fc-field is-wide"><span>{{ tr('Notes') }}</span><input v-model="form.notes" class="fx-search" maxlength="500"></label>
      </div>
      <template #footer>
        <button type="button" class="fx-btn" :disabled="busy" @click="manual = false"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Cancel') }}</button>
        <button type="button" class="fx-btn fx-btn--primary" :disabled="busy" @click="saveManual"><span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-check'" aria-hidden="true"></span>{{ tr('Save') }}</button>
      </template>
    </Crm360Dialog>

    <ScrDocViewer v-if="viewing" :title="tr('iScore report')" :file-name="viewing.fileName ?? ''" :mime-type="viewing.mimeType ?? ''"
                  :subtitle="`${viewing.inquiryRef ?? ''} · ${formatDate(viewing.inquiryDate)}`" :load="() => iscoreApi.report(viewing!.inquiryId)" @close="viewing = null" />
    </template>
  </section>
</template>

<script setup lang="ts">
import '@/shared/styles/grid-style.css'
import { computed, onMounted, reactive, ref, watch } from 'vue'
import { ApiError } from '@/shared/api/http'
import { hasPermission } from '@/shared/auth/session'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { formatAmount } from '@/shared/format/money'
import { formatDate, formatDateTime, todayInCairo } from '@/shared/format/datetime'
import { tr } from '@/shared/layout/language'
import FileDrop from '@/shared/components/FileDrop.vue'
import Crm360Dialog from '@/modules/crm/components/Crm360Dialog.vue'
import ScrDocViewer from '@/modules/scr/components/ScrDocViewer.vue'
import { iscoreApi, type LndIscore, type LndIscoreInquiry } from '../api/iscore.api'

/** clientId: Customer 360; loanId and statusCode: a consumer finance (asking only while it is in approval) */
const props = defineProps<{ clientId?: number; loanId?: number; statusCode?: string }>()
const where = computed(() => ({ clientId: props.clientId, loanId: props.loanId }))
const emit = defineEmits<{ changed: [] }>()
const SOURCE: Record<string, string> = { MANUAL: 'By hand', TEST: 'Test simulator', LIVE: 'iScore service' }
const page = ref<LndIscore | null>(null)
const busy = ref(false)
const manual = ref(false)
const viewing = ref<LndIscoreInquiry | null>(null)
const file = ref<File | null>(null)
const errors = ref<Record<string, string[]>>({})
const today = todayInCairo()
const form = reactive({ inquiryDate: today, inquiryRef: '', score: null as number | null, riskGrade: '', hasNegativeRecord: false, writtenOffFinances: 0,
  otherLendersInstalmentsAmount: 0, notes: '' })
const latest = computed(() => page.value?.inquiries[0] ?? null)
const open = ref(!props.loanId)
const canAsk = computed(() => props.loanId ? hasPermission('LND.LOAN.EDIT') && props.statusCode === 'IN_APPROVAL' : hasPermission('CRM.EDIT'))
const bad = (f: string) => ({ 'c3-bad': !!errors.value[f] })

async function load() {
  try {
    page.value = await iscoreApi.get(where.value)
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  }
}
function fail(err: unknown) {
  if (err instanceof ApiError && err.problem?.errors) {
    errors.value = err.problem.errors
    showError(Object.values(err.problem.errors).flat().map((m) => tr(m)).join('\n'))
  } else showError(err instanceof Error ? err.message : String(err))
}
async function ask() {
  busy.value = true
  try {
    await iscoreApi.ask(where.value)
    showSuccess(tr('iScore answered.'))
    await load()
    emit('changed')
  } catch (err) {
    fail(err)
  } finally {
    busy.value = false
  }
}
function openManual() {
  errors.value = {}
  file.value = null
  Object.assign(form, { inquiryDate: today, inquiryRef: '', score: null, riskGrade: '', hasNegativeRecord: false, writtenOffFinances: 0, otherLendersInstalmentsAmount: 0, notes: '' })
  manual.value = true
}
async function saveManual() {
  busy.value = true
  try {
    await iscoreApi.manual(where.value, { ...form }, file.value)
    manual.value = false
    showSuccess(tr('iScore inquiry recorded.'))
    await load()
    emit('changed')
  } catch (err) {
    fail(err)
  } finally {
    busy.value = false
  }
}
onMounted(load)
watch(where, load)
</script>

<style scoped>
.is-tg { display: inline-flex; align-items: center; gap: 8px; border: 0; background: none; padding: 0; font: inherit; color: inherit; cursor: pointer; }
.is-tg .fa-chevron-down, .is-tg .fa-chevron-right { width: 12px; font-size: 12px; color: #34495a; }
.is-sum { margin-inline-start: 14px; font-size: 13px; font-weight: 400; color: #5b6b7b; }
@import '@/modules/crm/components/crm360.css';
.is-head { display: flex; align-items: center; justify-content: space-between; }
.is-note { margin: 4px 0 12px; color: #5b6b7b; font-size: 14px; }
.is-note .fa { margin-inline-end: 6px; }
.is-test { color: #b4560c; font-weight: 600; }
.is-warn { margin: 0 0 12px; padding: 10px 12px; border: 1px solid #f6c79f; border-radius: 8px; background: #fff1e6; color: #b4560c; font-size: 14px; }
.is-warn .fa { margin-inline-end: 6px; }
.is-acts { display: flex; gap: 10px; margin-bottom: 14px; }
.is-grid { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 14px 18px; margin-bottom: 14px; }
.is-grid > div { display: flex; flex-direction: column; gap: 6px; }
.is-grid span { color: #5b6b7b; font-size: 13px; }
.is-grid .fs-val small { margin-inline-start: 6px; }
.is-bad { color: #b4231a; }
.is-ok { background: #e6edf7; color: #2b4c7e; }
.is-muted { color: #5b6b7b; font-size: 13px; }
.is-form { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 14px 18px; margin: 10px 0 16px; }
.is-wide { grid-column: 1 / -1; }
.fx-table-wrap + .fx-table-wrap { margin-top: 14px; }
</style>
