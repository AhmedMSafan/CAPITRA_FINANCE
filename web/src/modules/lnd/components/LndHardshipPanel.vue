<template>
  <!-- A customer in hardship (22 Dec 2026): asked for here, opened once approved in the Inbox. While it is open, its Stop late fees switch keeps
       End of Day from charging new late fees, and Collections pauses the reminders and the next legal steps. Every change is approved too. -->
  <section v-if="page && (page.current || page.past.length)" class="fx-card">
    <header class="c3-panel-head hs-head">
      <h3><span class="fa fa-life-ring" aria-hidden="true"></span>{{ tr('Hardship') }}</h3>
    </header>
    <div v-if="page.current" class="hs-now">
      <div class="hs-grid">
        <div><span>{{ tr('Status') }}</span><b class="hs-badge">{{ tr(STATUS[page.current.statusCode]) }}</b></div>
        <div><span>{{ tr('Reason') }}</span><b>{{ tr(HARDSHIP_REASONS[page.current.reasonCode] ?? page.current.reasonCode) }}</b></div>
        <div><span>{{ tr('From') }}</span><b>{{ formatDate(page.current.fromDate) }}</b></div>
        <div><span>{{ tr('To') }}</span><b>{{ formatDate(page.current.toDate) }}</b></div>
        <div><span>{{ tr('Stop late fees') }}</span><b>{{ tr(page.current.isLateFeeStopped ? 'On' : 'Off') }}</b></div>
        <div><span>{{ tr('Asked by') }}</span><b>{{ page.current.requestedBy }}</b></div>
        <div v-if="page.current.decidedBy"><span>{{ tr('Approved by') }}</span><b>{{ page.current.decidedBy }}</b></div>
        <div v-if="page.current.notes" class="hs-wide"><span>{{ tr('Notes') }}</span><b>{{ page.current.notes }}</b></div>
      </div>
      <p v-if="page.current.statusCode === 'PENDING'" class="hs-wait"><span class="fa fa-inbox" aria-hidden="true"></span>{{ tr('Hardship') }}: {{ tr(page.current.waiting ?? '') }}</p>
      <p v-else-if="page.current.changeCode" class="hs-wait"><span class="fa fa-inbox" aria-hidden="true"></span>{{ tr(CHANGES[page.current.changeCode]) }}: {{ tr(page.current.waiting ?? '') }}</p>
      <div v-else-if="canEdit && page.current.statusCode === 'OPEN'" class="hs-acts">
        <button type="button" class="fx-btn fx-btn--sm" :disabled="busy" @click="openChange(page.current.isLateFeeStopped ? 'STOP_OFF' : 'STOP_ON')">
          <span class="fa" :class="page.current.isLateFeeStopped ? 'fa-play' : 'fa-pause'" aria-hidden="true"></span>{{ tr(page.current.isLateFeeStopped ? 'Resume late fees' : 'Stop late fees') }}</button>
        <button type="button" class="fx-btn fx-btn--sm" :disabled="busy" @click="openChange('END')"><span class="fa fa-flag-checkered" aria-hidden="true"></span>{{ tr('End hardship') }}</button>
      </div>
    </div>
    <div v-if="page.past.length" class="fx-table-wrap">
      <table class="fx-table">
        <thead><tr><th>{{ tr('From') }}</th><th>{{ tr('To') }}</th><th>{{ tr('Reason') }}</th><th>{{ tr('Status') }}</th><th>{{ tr('Asked by') }}</th><th>{{ tr('Ended') }}</th></tr></thead>
        <tbody>
          <tr v-for="c in page.past" :key="c.caseId">
            <td>{{ formatDate(c.fromDate) }}</td><td>{{ formatDate(c.toDate) }}</td>
            <td>{{ tr(HARDSHIP_REASONS[c.reasonCode] ?? c.reasonCode) }}</td>
            <td>{{ tr(STATUS[c.statusCode]) }}<template v-if="c.rejectReason"><br><small class="c3-muted">{{ c.rejectReason }}</small></template></td>
            <td>{{ c.requestedBy }}<br><small class="c3-muted">{{ formatDateTime(c.requestedAt) }}</small></td>
            <td><template v-if="c.endedDate">{{ formatDate(c.endedDate) }} · {{ c.endedBy }}<br><small class="c3-muted">{{ c.endReason }}</small></template></td>
          </tr>
        </tbody>
      </table>
    </div>

    <Crm360Dialog v-model:visible="changing" :title="tr(CHANGES[changeCode])" :subtitle="loanNumber" icon="fa-life-ring" :busy="busy" :width="520">
      <div class="hs-dlg">
        <p class="hs-help">{{ tr(CHANGE_HELP[changeCode]) }}</p>
        <label class="fc-field" :class="{ 'c3-bad': !!errors.reason }"><span>{{ tr('Why') }}<b> *</b></span><input v-model="changeReason" class="fx-search" maxlength="500"></label>
        <ApproverPick v-model="changeApprover" type-code="LND_HARDSHIP_CHANGE" />
      </div>
      <template #footer>
        <button type="button" class="fx-btn" :disabled="busy" @click="changing = false">{{ tr('Cancel') }}</button>
        <button type="button" class="fx-btn fx-btn--primary" :disabled="busy" @click="sendChange"><span class="fa fa-paper-plane" aria-hidden="true"></span>{{ tr('Send for approval') }}</button>
      </template>
    </Crm360Dialog>
  </section>

  <Crm360Dialog v-model:visible="asking" :title="tr('Hardship')" :subtitle="loanNumber" icon="fa-life-ring" :busy="busy" :width="620">
    <div v-if="page" class="hs-dlg">
      <div class="hs-two">
        <label class="fc-field" :class="{ 'c3-bad': !!errors.reasonCode }"><span>{{ tr('Reason') }}<b> *</b></span>
          <select v-model="form.reasonCode" class="fx-select"><option v-for="(l, k) in HARDSHIP_REASONS" :key="k" :value="k">{{ tr(l) }}</option></select></label>
        <div class="fc-field"><span id="hs-stop">{{ tr('Stop late fees') }}</span>
          <button type="button" class="hs-tg" role="switch" :aria-checked="form.stopLateFees" aria-labelledby="hs-stop" @click="form.stopLateFees = !form.stopLateFees">
            <span class="hs-sw" :class="{ on: form.stopLateFees }" aria-hidden="true"><span></span></span>{{ tr(form.stopLateFees ? 'On' : 'Off') }}</button></div>
        <label class="fc-field" :class="{ 'c3-bad': !!errors.fromDate }"><span>{{ tr('From') }}<b> *</b></span><input v-model="form.fromDate" type="date" class="fx-search" :min="page.today"></label>
        <label class="fc-field" :class="{ 'c3-bad': !!errors.toDate }"><span>{{ tr('To') }}<b> *</b></span><input v-model="form.toDate" type="date" class="fx-search" :min="form.fromDate"></label>
      </div>
      <p class="hs-help">{{ tr('At most') }} {{ page.maxDays }} {{ tr('days') }}.</p>
      <label class="fc-field" :class="{ 'c3-bad': !!errors.notes }"><span>{{ tr('Notes') }}<b v-if="form.reasonCode === 'OTHER'"> *</b></span><input v-model="form.notes" class="fx-search" maxlength="1000"></label>
      <div class="fc-field"><span>{{ tr('Document') }}</span><FileDrop v-model="file" :disabled="busy" /></div>
      <ApproverPick v-model="openApprover" type-code="LND_HARDSHIP_OPEN" />
    </div>
    <template #footer>
      <button type="button" class="fx-btn" :disabled="busy" @click="asking = false">{{ tr('Cancel') }}</button>
      <button type="button" class="fx-btn fx-btn--primary" :disabled="busy" @click="sendOpen"><span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-paper-plane'" aria-hidden="true"></span>{{ tr('Send for approval') }}</button>
    </template>
  </Crm360Dialog>
</template>

<script setup lang="ts">
import { provide, reactive, ref, watch } from 'vue'
import { ApiError } from '@/shared/api/http'
import { hasPermission } from '@/shared/auth/session'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { formatDate, formatDateTime } from '@/shared/format/datetime'
import { tr } from '@/shared/layout/language'
import Crm360Dialog from '@/modules/crm/components/Crm360Dialog.vue'
import ApproverPick from '@/modules/wfe/components/ApproverPick.vue'
import FileDrop from '@/shared/components/FileDrop.vue'
import { HARDSHIP_REASONS, loansApi, type Hardship, type HardshipCase } from '../api/loans.api'

const props = defineProps<{ loanId: number; loanNumber: string; statusCode: string }>()
const emit = defineEmits<{ state: [current: HardshipCase | null, canOpen: boolean, cannotOpenReason: string | null]; changed: [] }>()

const STATUS: Record<string, string> = { PENDING: 'Waiting for approval', OPEN: 'Open', ENDED: 'Ended', REJECTED: 'Rejected' }
const CHANGES: Record<string, string> = { STOP_ON: 'Stop late fees', STOP_OFF: 'Resume late fees', END: 'End hardship' }
const CHANGE_HELP: Record<string, string> = {
  STOP_ON: 'Once approved, End of Day charges no new late fees on this finance while the case is open.',
  STOP_OFF: 'Once approved, late fees are charged again from that day; nothing is charged back for the days they were stopped.',
  END: 'Once approved, the case ends that day: late fees and collections resume; nothing is charged back.',
}
const canEdit = hasPermission('LND.LOAN.EDIT')
provide('formStyle2', true) // the CAPITRA form style for the dialogs (Preview 45)
const page = ref<Hardship | null>(null)
const busy = ref(false)
const errors = ref<Record<string, string[]>>({})

async function load() {
  try {
    page.value = await loansApi.hardship(props.loanId)
    emit('state', page.value.current, page.value.canOpen && canEdit, page.value.cannotOpenReason)
  } catch { page.value = null }
}
watch(() => [props.loanId, props.statusCode], load, { immediate: true })

// asking for a case
const asking = ref(false)
const openApprover = ref<string | null>(null)
const file = ref<File | null>(null)
const form = reactive({ reasonCode: 'JOB_LOSS', fromDate: '', toDate: '', notes: '', stopLateFees: true })
function openAsk() {
  if (!page.value) return
  Object.assign(form, { reasonCode: 'JOB_LOSS', fromDate: page.value.today, toDate: '', notes: '', stopLateFees: page.value.defaultStopLateFees })
  file.value = null
  errors.value = {}
  asking.value = true
}
defineExpose({ openAsk })

async function run(action: () => Promise<Hardship>, done: string) {
  busy.value = true
  errors.value = {}
  try {
    page.value = await action()
    emit('state', page.value.current, page.value.canOpen && canEdit, page.value.cannotOpenReason)
    emit('changed')
    showSuccess(tr(done))
    return true
  } catch (err) {
    if (err instanceof ApiError && err.problem?.errors) errors.value = err.problem.errors
    showError(err instanceof Error ? err.message : String(err))
    return false
  } finally {
    busy.value = false
  }
}

async function sendOpen() {
  let documentId: number | null = null
  if (file.value) {
    try {
      busy.value = true
      documentId = (await loansApi.addDocument(props.loanId, file.value, tr('Hardship'), 'HARDSHIP')).documentId
    } catch (err) {
      busy.value = false
      showError(err instanceof Error ? err.message : String(err))
      return
    }
  }
  const ok = await run(() => loansApi.openHardship(props.loanId, {
    reasonCode: form.reasonCode, fromDate: form.fromDate, toDate: form.toDate, notes: form.notes.trim() || null, documentId,
    stopLateFees: form.stopLateFees, pickedApprover: openApprover.value,
  }), 'Hardship sent for approval.')
  if (ok) asking.value = false
}

// changing the open case
const changing = ref(false)
const changeCode = ref<'STOP_ON' | 'STOP_OFF' | 'END'>('END')
const changeReason = ref('')
const changeApprover = ref<string | null>(null)
function openChange(code: 'STOP_ON' | 'STOP_OFF' | 'END') {
  changeCode.value = code
  changeReason.value = ''
  errors.value = {}
  changing.value = true
}
async function sendChange() {
  const ok = await run(() => loansApi.changeHardship(props.loanId, changeCode.value, changeReason.value.trim(), changeApprover.value), 'Change sent for approval.')
  if (ok) changing.value = false
}
</script>

<style scoped>
@import '@/modules/crm/components/crm360.css';
.hs-head { display: flex; align-items: center; justify-content: space-between; gap: 8px; }
.hs-now { padding: 12px 18px; display: grid; gap: 10px; }
.hs-grid { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 10px 16px; }
.hs-grid > div { display: grid; gap: 3px; }
.hs-grid span { color: #5b6b7b; font-size: 13px; }
.hs-grid b { font-weight: 500; font-size: 15px; color: #10223a; }
.hs-wide { grid-column: 1 / -1; }
.hs-badge { justify-self: start; padding: 1px 10px; border-radius: 12px; background: #fff1e6; border: 1px solid #f6c79f; color: #b4560c !important; font-size: 13px !important; }
.hs-wait { display: inline-flex; gap: 6px; align-items: center; justify-self: start; margin: 0; padding: 6px 10px; border: 1px solid #f6c79f; border-radius: 8px; background: #fff1e6; color: #b4560c; font-size: 13px; }
.hs-acts { display: flex; gap: 8px; }
.hs-dlg { display: grid; gap: 10px; padding: 14px 18px; }
.hs-two { display: grid; grid-template-columns: 1fr 1fr; gap: 10px 14px; }
.hs-help { margin: 0; color: #5b6b7b; font-size: 13px; }
/* clear field boxes (Ahmed, 22 Dec 2026) */
.hs-dlg .fc-field .fx-search, .hs-dlg .fc-field .fx-select { border-color: #9fb0c3; }
.hs-dlg .fc-field > span { font-size: 13px; color: #5b6b7b; }
.hs-tg { display: flex; align-items: center; gap: 10px; min-height: 40px; box-sizing: border-box; padding: 0 12px; border: 1px solid #9fb0c3; border-radius: 8px;
  background: #f7f9fb; font: inherit; font-size: 15px; color: #10223a; cursor: pointer; text-align: start; }
.hs-tg:focus-visible { outline: none; border-color: #2b4c7e; box-shadow: 0 0 0 3px rgba(43, 76, 126, 0.12); }
.hs-sw { position: relative; width: 36px; height: 20px; border-radius: 10px; background: #c3ccd6; transition: background .15s; }
.hs-sw span { position: absolute; top: 2px; left: 2px; width: 16px; height: 16px; border-radius: 50%; background: #fff; transition: left .15s; }
.hs-sw.on { background: #e87722; }
.hs-sw.on span { left: 18px; }
</style>
