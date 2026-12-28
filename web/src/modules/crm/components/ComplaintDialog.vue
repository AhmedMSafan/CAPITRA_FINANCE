<template>
  <!-- One complaint (28 Dec 2026, RFP 4.I.2): where it stands and its deadline, the complaint and the reply, its history; the steps open a small
       form under the buttons. Nothing is edited or deleted: each step is a line in the history. No money moves here. -->
  <Crm360Dialog v-model:visible="visible" :title="c ? `${tr('Complaint')} ${c.row.complaintNumber}` : tr('Complaint')"
                :subtitle="c ? `${c.row.clientName} · ${c.row.clientNumber}` : ''" icon="fa-comments-o" :busy="busy" :width="900">
    <template v-if="c">
      <dl class="c3-facts cp-facts">
        <div><dt>{{ tr('Status') }}</dt><dd><span class="gs-st" :class="statusTone(c.row)">{{ tr(STATUSES[c.row.statusCode] ?? c.row.statusCode) }}</span></dd></div>
        <div><dt>{{ tr('To be decided by') }}</dt><dd><DueText :row="c.row" /></dd></div>
        <div><dt>{{ tr('Handled by') }}</dt><dd>{{ c.row.assignedTo || '—' }}</dd></div>
        <div><dt>{{ tr('FRA') }}</dt><dd>{{ c.row.isEscalatedToFra ? `${tr('Escalated')} · ${c.fraReference ?? ''}` : tr('No') }}</dd></div>
      </dl>

      <div class="fc-tabs cp-tabs" role="tablist">
        <button v-for="t in TABS" :key="t.key" type="button" role="tab" class="fc-tab" :aria-selected="tab === t.key" @click="tab = t.key">
          <span class="fa" :class="t.icon" aria-hidden="true"></span>{{ tr(t.label) }}<em v-if="t.key === 'history'">{{ c.events.length }}</em>
        </button>
      </div>

      <div v-if="tab === 'complaint'" class="cp-pane">
        <dl class="c3-facts">
          <div><dt>{{ tr('Received') }}</dt><dd>{{ formatDate(c.row.receivedDate) }}</dd></div>
          <div><dt>{{ tr('How it came') }}</dt><dd>{{ tr(CHANNELS[c.row.channelCode] ?? c.row.channelCode) }}</dd></div>
          <div><dt>{{ tr('About') }}</dt><dd>{{ tr(CATEGORIES[c.row.categoryCode] ?? c.row.categoryCode) }}</dd></div>
          <div><dt>{{ tr('Finance') }}</dt><dd>{{ c.row.loanNumber || '—' }}</dd></div>
          <div class="c3-wide"><dt>{{ tr('What the customer complains about') }}</dt><dd class="cp-text">{{ c.row.description }}</dd></div>
        </dl>
      </div>

      <div v-else-if="tab === 'reply'" class="cp-pane">
        <dl v-if="c.row.resultCode" class="c3-facts">
          <div><dt>{{ tr('Result') }}</dt><dd>{{ tr(RESULTS[c.row.resultCode] ?? c.row.resultCode) }}</dd></div>
          <div><dt>{{ tr('Sent by') }}</dt><dd>{{ tr(REPLY_CHANNELS[c.replyChannelCode ?? ''] ?? c.replyChannelCode ?? '') }}</dd></div>
          <div><dt>{{ tr('Sent on') }}</dt><dd>{{ formatDate(c.row.replyDate) }}<span v-if="c.row.isLate" class="cp-late"> · {{ tr('after the deadline') }}</span></dd></div>
          <div><dt>{{ tr('Closed on') }}</dt><dd>{{ c.row.closedDate ? formatDate(c.row.closedDate) : '—' }}</dd></div>
          <div class="c3-wide"><dt>{{ tr('Reply sent to the customer') }}</dt><dd class="cp-text">{{ c.replyText }}</dd></div>
        </dl>
        <div v-else class="fx-empty"><span class="fa fa-reply" aria-hidden="true"></span>{{ tr('Not answered yet.') }}</div>
      </div>

      <div v-else class="cp-pane">
        <div class="fx-table-wrap">
          <table class="fx-table gs">
            <thead><tr><th>{{ tr('When') }}</th><th>{{ tr('Step') }}</th><th>{{ tr('Notes') }}</th><th>{{ tr('By') }}</th><th>{{ tr('Document') }}</th></tr></thead>
            <tbody>
              <tr v-for="e in c.events" :key="e.complaintEventId">
                <td class="cp-nowrap">{{ formatDateTime(e.createdAt) }}</td><td class="cp-nowrap">{{ tr(EVENTS[e.eventCode] ?? e.eventCode) }}</td>
                <td class="cp-notes">{{ e.notes || '' }}</td><td>{{ e.createdBy }}</td>
                <td><button v-if="e.fileName" type="button" class="fx-btn fx-btn--sm" @click="viewing = e"><span class="fa fa-file-pdf-o" aria-hidden="true"></span>{{ tr('Open') }}</button></td>
              </tr>
            </tbody>
          </table>
        </div>
      </div>

      <!-- the steps: a button opens its form; Save posts it -->
      <template v-if="canEdit && c.row.statusCode !== 'CLOSED'">
        <div class="fs-group cp-steps-h">{{ tr('Next step') }}</div>
        <div class="cp-steps">
          <button v-for="s in steps" :key="s.code" type="button" class="fx-btn fx-btn--sm" :class="{ 'cp-on': action === s.code }" @click="pick(s.code)">
            <span class="fa" :class="s.icon" aria-hidden="true"></span>{{ tr(s.label) }}
          </button>
        </div>
        <div v-if="action" class="cp-form">
          <div v-if="action === 'DOCS_COMPLETE'" class="cp-grid">
            <label class="fc-field" :class="bad('documentsCompleteDate')"><span>{{ tr('Documents complete on') }}<b> *</b></span>
              <input v-model="f.documentsCompleteDate" type="date" class="fx-search" :min="c.row.receivedDate" :max="today"></label>
            <div class="fc-field"><span>{{ tr('To be decided by') }}</span><span class="fs-val">{{ f.documentsCompleteDate ? formatDate(addDays(f.documentsCompleteDate, decideDays)) : '—' }}</span></div>
          </div>
          <div v-if="action === 'FRA'" class="cp-grid">
            <label class="fc-field" :class="bad('fraReference')"><span>{{ tr('FRA reference') }}<b> *</b></span><input v-model="f.fraReference" class="fx-search" maxlength="100"></label>
          </div>
          <div v-if="action === 'ANSWER'" class="cp-grid">
            <label class="fc-field" :class="bad('resultCode')"><span>{{ tr('Result') }}<b> *</b></span>
              <select v-model="f.resultCode" class="fx-select"><option value="">{{ tr('Choose') }}</option><option v-for="(l, k) in RESULTS" :key="k" :value="k">{{ tr(l) }}</option></select></label>
            <label class="fc-field" :class="bad('replyChannelCode')"><span>{{ tr('Sent by') }}<b> *</b></span>
              <select v-model="f.replyChannelCode" class="fx-select"><option value="">{{ tr('Choose') }}</option><option v-for="(l, k) in REPLY_CHANNELS" :key="k" :value="k">{{ tr(l) }}</option></select></label>
            <label class="fc-field" :class="bad('replyDate')"><span>{{ tr('Sent on') }}<b> *</b></span><input v-model="f.replyDate" type="date" class="fx-search" :min="c.row.receivedDate" :max="today"></label>
            <label class="fc-field c3-wide" :class="bad('replyText')"><span>{{ tr('Reply sent to the customer') }}<b> *</b></span>
              <textarea v-model="f.replyText" class="fx-search cp-area" maxlength="4000" rows="4"></textarea></label>
          </div>
          <div class="cp-grid">
            <label class="fc-field c3-wide" :class="bad('notes')"><span>{{ tr(action === 'NOTE' ? 'Note' : 'Notes') }}</span>
              <textarea v-model="f.notes" class="fx-search cp-area" maxlength="4000" rows="2"></textarea></label>
            <div v-if="action === 'NOTE' || action === 'ANSWER'" class="fc-field c3-wide" :class="bad('file')"><span>{{ tr(action === 'ANSWER' ? 'Copy of the reply' : 'Document') }}</span>
              <FileDrop v-model="file" :disabled="busy" /></div>
          </div>
        </div>
      </template>
    </template>
    <div v-else class="fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading...') }}</div>

    <template #footer>
      <button type="button" class="fx-btn" :disabled="busy" @click="visible = false"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Close') }}</button>
      <button v-if="action" type="button" class="fx-btn fx-btn--primary" :disabled="busy" @click="save"><span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-check'" aria-hidden="true"></span>{{ tr('Save') }}</button>
    </template>
  </Crm360Dialog>

  <ScrDocViewer v-if="viewing" :title="tr('Document')" :file-name="viewing.fileName ?? ''" :mime-type="viewing.mimeType ?? ''"
                :subtitle="`${viewing.createdBy} · ${formatDateTime(viewing.createdAt)}`" :load="() => complaintsApi.file(viewing!.complaintEventId)" @close="viewing = null" />
</template>

<script setup lang="ts">
import { computed, reactive, ref, watch } from 'vue'
import { ApiError } from '@/shared/api/http'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { formatDate, formatDateTime, todayInCairo } from '@/shared/format/datetime'
import { tr } from '@/shared/layout/language'
import { CATEGORIES, CHANNELS, EVENTS, REPLY_CHANNELS, RESULTS, STATUSES, complaintsApi, type Complaint, type ComplaintEvent, type ComplaintRow } from '../api/complaints.api'
import Crm360Dialog from './Crm360Dialog.vue'
import DueText from './ComplaintDue.vue'
import ScrDocViewer from '@/modules/scr/components/ScrDocViewer.vue'
import FileDrop from '@/shared/components/FileDrop.vue'

const props = defineProps<{ complaintId: number | null; canEdit: boolean; decideDays: number }>()
const emit = defineEmits<{ changed: [] }>()
const visible = defineModel<boolean>('visible', { required: true })
const TABS = [{ key: 'complaint', label: 'Complaint', icon: 'fa-comment-o' }, { key: 'reply', label: 'Reply', icon: 'fa-reply' }, { key: 'history', label: 'History', icon: 'fa-history' }]
const today = todayInCairo()
const c = ref<Complaint | null>(null)
const tab = ref('complaint')
const busy = ref(false)
const action = ref('')
const file = ref<File | null>(null)
const viewing = ref<ComplaintEvent | null>(null)
const errors = ref<Record<string, string[]>>({})
const f = reactive({ notes: '', documentsCompleteDate: today, fraReference: '', resultCode: '', replyText: '', replyChannelCode: '', replyDate: today })
const bad = (k: string) => ({ 'c3-bad': !!errors.value[k] })

const steps = computed(() => {
  const r = c.value?.row
  if (!r) return []
  const open = r.statusCode === 'OPEN' || r.statusCode === 'IN_PROGRESS'
  return [
    open ? { code: 'TAKE', label: r.assignedTo ? 'Take it over' : 'Take it', icon: 'fa-hand-paper-o' } : null,
    { code: 'NOTE', label: 'Add a note or document', icon: 'fa-paperclip' },
    open && !r.documentsCompleteDate ? { code: 'DOCS_COMPLETE', label: 'Documents complete', icon: 'fa-check-square-o' } : null,
    !r.isEscalatedToFra ? { code: 'FRA', label: 'Escalated to the FRA', icon: 'fa-university' } : null,
    open ? { code: 'ANSWER', label: 'Answer', icon: 'fa-reply' } : null,
    r.statusCode === 'ANSWERED' ? { code: 'CLOSE', label: 'Close', icon: 'fa-lock' } : null,
  ].filter((s): s is { code: string; label: string; icon: string } => !!s)
})

function statusTone(r: ComplaintRow) {
  if (r.statusCode === 'CLOSED') return 'grey'
  if (r.statusCode === 'ANSWERED') return 'teal'
  return r.dueState === 'OVERDUE' ? 'red' : r.dueState === 'DUE_SOON' ? 'amber' : 'navy'
}
function addDays(d: string, n: number) {
  const x = new Date(`${d}T00:00:00Z`)
  x.setUTCDate(x.getUTCDate() + n)
  return x.toISOString().slice(0, 10)
}
function pick(code: string) {
  action.value = action.value === code ? '' : code
  errors.value = {}
  file.value = null
  Object.assign(f, { notes: '', documentsCompleteDate: today, fraReference: '', resultCode: '', replyText: '', replyChannelCode: '', replyDate: today })
}
async function load() {
  if (!props.complaintId) return
  try {
    c.value = await complaintsApi.get(props.complaintId)
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  }
}
async function save() {
  if (!c.value) return
  busy.value = true
  errors.value = {}
  try {
    const a = action.value
    await complaintsApi.act(c.value.row.complaintId, {
      action: a, notes: f.notes, documentsCompleteDate: a === 'DOCS_COMPLETE' ? f.documentsCompleteDate : undefined,
      fraReference: a === 'FRA' ? f.fraReference : undefined,
      ...(a === 'ANSWER' ? { resultCode: f.resultCode, replyText: f.replyText, replyChannelCode: f.replyChannelCode, replyDate: f.replyDate } : {}),
    }, file.value)
    showSuccess(tr('Saved.'))
    pick('')
    await load()
    if (a === 'ANSWER') tab.value = 'reply'
    emit('changed')
  } catch (err) {
    if (err instanceof ApiError && err.problem?.errors) {
      errors.value = err.problem.errors
      showError(Object.values(err.problem.errors).flat().map((m) => tr(m)).join('\n'))
    } else showError(err instanceof Error ? err.message : String(err))
  } finally {
    busy.value = false
  }
}

watch([visible, () => props.complaintId], ([v]) => {
  if (!v) return
  c.value = null
  tab.value = 'complaint'
  pick('')
  void load()
}, { immediate: true })
</script>

<style scoped>
@import './crm360.css';
.cp-facts { margin-block-end: 14px; }
.cp-tabs { padding-inline: 0; margin-block-end: 14px; }
.cp-pane { min-height: 150px; }
.cp-text { white-space: pre-line; min-height: 64px !important; }
.cp-late { color: #c0392b; }
.cp-nowrap { white-space: nowrap; }
.cp-notes { white-space: pre-line; }
.cp-steps-h { margin-block-start: 18px; }
.cp-steps { display: flex; flex-wrap: wrap; gap: 8px; }
.cp-steps .cp-on { border-color: #2b4c7e; background: #e6edf7; color: #2b4c7e; }
.cp-form { margin-block-start: 12px; display: grid; gap: 12px; }
.cp-grid { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 12px 14px; }
.cp-grid .fc-field { flex: none; }
.cp-area { resize: vertical; min-height: 44px; font: inherit; }
@media (max-width: 700px) { .cp-grid { grid-template-columns: 1fr; } }
</style>
