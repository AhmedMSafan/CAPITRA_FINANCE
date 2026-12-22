<template>
  <!-- Write-off of a retail loan: one user asks with a reason, another approves or rejects it in the Inbox (22 Dec 2026). Approving posts
       the product's rule LND_WRITE_OFF and makes the loan WRITTEN_OFF. -->
  <section v-if="page && (page.loanStatusCode === 'ACTIVE' || page.requests.length)" class="fx-card">
    <header class="c3-panel-head wo-head">
      <h3><span class="fa fa-ban" aria-hidden="true"></span>{{ tr('Write-off') }}</h3>
      <button v-if="page.canRequest" type="button" class="fx-btn fx-btn--sm" @click="openAsk"><span class="fa fa-paper-plane" aria-hidden="true"></span>{{ tr('Ask for write-off') }}</button>
    </header>
    <p v-if="page.loanStatusCode === 'ACTIVE'" class="c3-note">
      <span class="fa fa-info-circle" aria-hidden="true"></span>
      <template v-if="page.isWriteOffProposed">{{ tr('End of day proposed this finance for write-off.') }} </template>
      {{ tr('Written off today:') }} <b>{{ money(page.figures.totalAmount) }}</b>
      ({{ tr('principal') }} {{ money(page.figures.principalAmount) }}, {{ tr('interest') }} {{ money(page.figures.interestAmount + page.figures.interestSuspenseAmount) }},
      {{ tr('late fees') }} {{ money(page.figures.lateFeeAmount + page.figures.lateFeeSuspenseAmount) }}, {{ tr('charges and insurance') }}
      {{ money(page.figures.chargesAmount + page.figures.insuranceAmount) }}) · {{ page.figures.daysLate }} {{ tr('days late') }}
    </p>
    <div v-if="page.requests.length" class="fx-table-wrap">
      <table class="fx-table">
        <thead>
          <tr>
            <th>{{ tr('Asked') }}</th><th>{{ tr('Reason') }}</th><th class="wo-num">{{ tr('Amount') }}</th><th>{{ tr('Status') }}</th><th>{{ tr('Decision') }}</th><th>{{ tr('GL') }}</th><th></th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="w in page.requests" :key="w.writeOffId">
            <td>{{ w.requestedBy }}<br><small>{{ formatDateTime(w.requestedAt) }}</small></td>
            <td>{{ w.reason }}<br v-if="w.boardResolutionNo"><small v-if="w.boardResolutionNo">{{ tr('Board resolution') }} {{ w.boardResolutionNo }}</small></td>
            <td class="wo-num">{{ money(w.figures.totalAmount) }}</td>
            <td><span class="fx-chip" :class="CHIP[w.statusCode]">{{ tr(STATUS[w.statusCode] ?? w.statusCode) }}</span></td>
            <td><template v-if="w.decidedBy">{{ w.decidedBy }}<br><small>{{ w.decidedAt ? formatDateTime(w.decidedAt) : '' }}{{ w.decisionNotes ? ' · ' + w.decisionNotes : '' }}</small></template></td>
            <td>{{ w.glTranSetId ?? '' }}</td>
            <td class="wo-actions">
              <small v-if="w.statusCode === 'PENDING' && w.approveBlockedReason" class="c3-muted"><span class="fa fa-inbox" aria-hidden="true"></span> {{ tr(w.approveBlockedReason) }}</small>
              <button v-if="w.creditMemo" type="button" class="fx-btn fx-btn--sm" @click="memoOf = w"><span class="fa fa-file-text-o" aria-hidden="true"></span>{{ tr('Memo') }}</button>
            </td>
          </tr>
        </tbody>
      </table>
    </div>

    <Crm360Dialog v-model:visible="asking" :title="tr('Ask for Write-off')" icon="fa-ban" :busy="busy" :width="720">
      <div class="wo-dlg">
        <p class="c3-note"><span class="fa fa-info-circle" aria-hidden="true"></span>{{ tr('Another user approves it. Approving posts the GL and the finance becomes written off; the amounts are worked out again on that day.') }}</p>
        <!-- FRA Decree 137/2025 (22 Dec 2026): a full provision, the board's resolution and the credit department's memo, each with its switch -->
        <div v-if="page?.conditions" class="wo-prov">
          <span>{{ tr('Provision booked') }}</span>
          <span class="fs-val">{{ money(page.conditions.provisionBooked) }} <small>{{ tr('of') }} {{ money(page.conditions.provisionNeeded) }}</small></span>
          <small v-if="provisionShort" class="wo-short"><span class="fa fa-exclamation-circle" aria-hidden="true"></span>{{ tr('A full provision is needed first (Provisions › Run now, or the month-end run).') }}</small>
        </div>
        <label class="fc-field" :class="{ 'c3-bad': !!errors.reason }"><span>{{ tr('Reason') }}<b> *</b></span><textarea v-model="reason" class="fx-search" rows="2" maxlength="1000"></textarea></label>
        <div class="wo-two">
          <label class="fc-field" :class="{ 'c3-bad': !!errors.boardResolutionNo }"><span>{{ tr('Board resolution no.') }}<b v-if="page?.conditions?.boardRequired"> *</b></span>
            <input v-model="board.no" class="fx-search" maxlength="100"></label>
          <label class="fc-field" :class="{ 'c3-bad': !!errors.boardResolutionDate }"><span>{{ tr('Resolution date') }}<b v-if="page?.conditions?.boardRequired"> *</b></span>
            <input v-model="board.date" type="date" class="fx-search" :max="page?.today"></label>
        </div>
        <div class="fc-field" :class="{ 'c3-bad': !!errors.boardDocumentId }"><span>{{ tr('Signed resolution') }}<b v-if="page?.conditions?.boardRequired"> *</b></span>
          <FileDrop v-model="boardFile" :disabled="busy" /></div>
        <label class="fc-field" :class="{ 'c3-bad': !!errors.creditMemo }"><span>{{ tr('Credit department memo') }}<b v-if="page?.conditions?.memoRequired"> *</b></span>
          <textarea v-model="memo" class="fx-search wo-memo" rows="8" maxlength="4000"></textarea></label>
        <ApproverPick v-model="approver" type-code="LND_WRITE_OFF" />
      </div>
      <template #footer>
        <button type="button" class="fx-btn" :disabled="busy" @click="asking = false"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Close') }}</button>
        <button type="button" class="fx-btn fx-btn--teal" :disabled="busy" @click="ask"><span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-paper-plane'" aria-hidden="true"></span>{{ tr('Send') }}</button>
      </template>
    </Crm360Dialog>

    <Crm360Dialog :visible="!!memoOf" :title="tr('Credit department memo')" icon="fa-file-text-o" :width="680" @update:visible="(v: boolean) => { if (!v) memoOf = null }">
      <div v-if="memoOf" class="wo-dlg">
        <p class="wo-board" v-if="memoOf.boardResolutionNo">{{ tr('Board resolution') }} {{ memoOf.boardResolutionNo }}<template v-if="memoOf.boardResolutionDate"> · {{ formatDate(memoOf.boardResolutionDate) }}</template></p>
        <pre class="wo-pre">{{ memoOf.creditMemo }}</pre>
      </div>
      <template #footer>
        <button type="button" class="fx-btn" @click="memoOf = null">{{ tr('Close') }}</button>
        <button type="button" class="fx-btn fx-btn--teal" @click="printMemo"><span class="fa fa-print" aria-hidden="true"></span>{{ tr('Print') }}</button>
      </template>
    </Crm360Dialog>
  </section>
</template>

<script setup lang="ts">
import { computed, onMounted, provide, reactive, ref } from 'vue'
import { ApiError } from '@/shared/api/http'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { formatDate, formatDateTime } from '@/shared/format/datetime'
import { tr } from '@/shared/layout/language'
import Crm360Dialog from '@/modules/crm/components/Crm360Dialog.vue'
import ApproverPick from '@/modules/wfe/components/ApproverPick.vue'
import FileDrop from '@/shared/components/FileDrop.vue'
import { writeOffsApi, type WriteOff, type WriteOffsPage } from '../api/writeOffs.api'
import { loansApi } from '../api/loans.api'

const props = defineProps<{ loanId: number }>()
const emit = defineEmits<{ changed: [] }>()

const STATUS: Record<string, string> = { PENDING: 'Waiting', APPROVED: 'Written off', REJECTED: 'Rejected', WITHDRAWN: 'Withdrawn' }
const CHIP: Record<string, string> = { PENDING: 'fx-chip--warn', APPROVED: 'fx-chip--bad', REJECTED: 'fx-chip--teal', WITHDRAWN: 'fx-chip--teal' }
const egp = new Intl.NumberFormat('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
const money = (n: number) => egp.format(n)

const page = ref<WriteOffsPage | null>(null)
const busy = ref(false)
const asking = ref(false)
const reason = ref('')
const approver = ref<string | null>(null)
const errors = ref<Record<string, string[]>>({})
provide('formStyle2', true) // the CAPITRA form style for the dialogs (Preview 45)
const board = reactive({ no: '', date: '' })
const boardFile = ref<File | null>(null)
const memo = ref('')
const provisionShort = computed(() => {
  const c = page.value?.conditions
  return !!c && c.fullProvisionRequired && c.provisionBooked + 0.005 < c.provisionNeeded
})

function openAsk() {
  reason.value = ''
  approver.value = null
  errors.value = {}
  Object.assign(board, { no: '', date: '' })
  boardFile.value = null
  memo.value = page.value?.conditions?.memoDraft ?? ''
  asking.value = true
}

async function call(action: () => Promise<WriteOffsPage>, done: string, close?: () => void) {
  busy.value = true
  errors.value = {}
  try {
    page.value = await action()
    close?.()
    showSuccess(tr(done))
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
async function ask() {
  let boardDocumentId: number | null = null
  if (boardFile.value) {
    busy.value = true
    try {
      boardDocumentId = (await loansApi.addDocument(props.loanId, boardFile.value, tr('Board resolution'), 'BOARD_RESOLUTION')).documentId
    } catch (err) {
      busy.value = false
      showError(err instanceof Error ? err.message : String(err))
      return
    }
  }
  await call(() => writeOffsApi.request(props.loanId, {
    reason: reason.value, pickedApprover: approver.value, boardResolutionNo: board.no.trim() || null, boardResolutionDate: board.date || null,
    boardDocumentId, creditMemo: memo.value.trim() || null,
  }), 'Write-off sent to the Inbox for approval.', () => (asking.value = false))
}

// the credit department memo of a request, printable
const memoOf = ref<WriteOff | null>(null)
function printMemo() {
  const w = memoOf.value
  if (!w) return
  const win = window.open('', '_blank', 'width=800,height=900')
  if (!win) return
  const esc = (s: string) => s.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;')
  win.document.write(`<html><head><title>${esc(tr('Credit department memo'))}</title><style>body{font-family:Arial,sans-serif;padding:32px;color:#10223a}
    h2{margin:0 0 6px}p{color:#5b6b7b}pre{white-space:pre-wrap;font:15px/1.6 Arial,sans-serif}</style></head><body><h2>${esc(tr('Credit department memo'))}</h2>
    <p>${w.boardResolutionNo ? esc(`${tr('Board resolution')} ${w.boardResolutionNo}${w.boardResolutionDate ? ' · ' + formatDate(w.boardResolutionDate) : ''}`) : ''}</p>
    <pre>${esc(w.creditMemo ?? '')}</pre><p>${esc(tr('Asked by'))} ${esc(w.requestedBy)} · ${esc(formatDateTime(w.requestedAt))}</p></body></html>`)
  win.document.close()
  win.focus()
  win.print()
}

async function load() {
  try {
    page.value = await writeOffsApi.get(props.loanId)
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  }
}
onMounted(load)
defineExpose({ load })
</script>

<style scoped>
@import '@/modules/crm/components/crm360.css';
.wo-head { display: flex; align-items: center; justify-content: space-between; gap: 8px; }
.wo-num { text-align: end; white-space: nowrap; }
.wo-actions { display: flex; gap: 6px; flex-wrap: wrap; align-items: center; }
.wo-dlg { display: grid; gap: 12px; }
.wo-two { display: grid; grid-template-columns: 1fr 1fr; gap: 12px 14px; }
.wo-prov { display: flex; align-items: center; gap: 10px; flex-wrap: wrap; font-size: 13px; color: #5b6b7b; }
.wo-short { display: inline-flex; gap: 6px; align-items: center; color: #b4560c; font-size: 13px; }
.wo-memo { min-height: 160px; padding: 9px 12px; line-height: 1.5; }
.wo-dlg .fc-field .fx-search { border-color: #9fb0c3; }
.wo-pre { margin: 0; padding: 12px 14px; border: 1px solid #9fb0c3; border-radius: 8px; background: #f7f9fb; white-space: pre-wrap; font: 15px/1.6 inherit; color: #10223a; }
.wo-board { margin: 0; color: #5b6b7b; font-size: 13px; }
</style>
