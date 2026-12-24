<template>
  <!-- Ask for a write-off: a transaction of Pay Customer Dues (Ahmed, 24 Dec 2026: every financial transaction from one place). Another user approves
       it in the Inbox; approving tops the provision up, posts LND_WRITE_OFF and makes the finance WRITTEN_OFF. -->
  <div class="wf">
    <div class="wf-fig">
      <div><span>{{ tr('Principal') }}</span><b>{{ money(page.figures.principalAmount) }}</b></div>
      <div><span>{{ tr('Interest') }}</span><b>{{ money(page.figures.interestAmount + page.figures.interestSuspenseAmount) }}</b></div>
      <div><span>{{ tr('Late fees') }}</span><b>{{ money(page.figures.lateFeeAmount + page.figures.lateFeeSuspenseAmount) }}</b></div>
      <div><span>{{ tr('Charges and insurance') }}</span><b>{{ money(page.figures.chargesAmount + page.figures.insuranceAmount) }}</b></div>
      <div class="wf-tot"><span>{{ tr('Written off today') }} · {{ page.figures.daysLate }} {{ tr('days late') }}</span><b>{{ money(page.figures.totalAmount) }}</b></div>
    </div>
    <div v-if="page.conditions" class="wf-prov">
      <span>{{ tr('Provision booked') }}</span>
      <span class="fs-val">{{ money(page.conditions.provisionBooked) }} <small>{{ tr('of') }} {{ money(page.conditions.provisionNeeded) }}</small></span>
      <small v-if="provisionShort" class="wf-short"><span class="fa fa-exclamation-circle" aria-hidden="true"></span>{{ tr('A full provision is needed first (Provisions › Run now, or the month-end run).') }}</small>
    </div>
    <p v-if="!page.canRequest" class="wf-wait"><span class="fa fa-inbox" aria-hidden="true"></span>{{ tr(page.requestBlockedReason ?? 'A write-off is already waiting for approval.') }}</p>
    <template v-else>
      <label class="wf-f" :class="{ bad: !!errors.reason }"><span>{{ tr('Reason') }}<b> *</b></span>
        <textarea v-model="reason" class="fx-search wf-area" rows="3" maxlength="1000" :disabled="busy"></textarea></label>
      <div class="wf-two">
        <label class="wf-f" :class="{ bad: !!errors.boardResolutionNo }"><span>{{ tr('Board resolution no.') }}<b v-if="page.conditions?.boardRequired"> *</b></span>
          <input v-model="board.no" class="fx-search" maxlength="100" :disabled="busy"></label>
        <label class="wf-f" :class="{ bad: !!errors.boardResolutionDate }"><span>{{ tr('Resolution date') }}<b v-if="page.conditions?.boardRequired"> *</b></span>
          <input v-model="board.date" type="date" class="fx-search" :max="page.today" :disabled="busy"></label>
      </div>
      <div class="wf-f" :class="{ bad: !!errors.boardDocumentId }"><span>{{ tr('Signed resolution') }}<b v-if="page.conditions?.boardRequired"> *</b></span>
        <FileDrop v-model="boardFile" :disabled="busy" /></div>
      <label class="wf-f" :class="{ bad: !!errors.creditMemo }"><span>{{ tr('Credit department memo') }}<b v-if="page.conditions?.memoRequired"> *</b></span>
        <textarea v-model="memo" class="fx-search wf-area wf-memo" rows="9" maxlength="4000" :disabled="busy"></textarea></label>
      <ApproverPick v-model="approver" type-code="LND_WRITE_OFF" />
      <div class="wf-go">
        <button type="button" class="fx-btn fx-btn--primary" :disabled="busy" @click="ask">
          <span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-paper-plane'" aria-hidden="true"></span>{{ tr('Send for approval') }} {{ money(page.figures.totalAmount) }}</button>
      </div>
    </template>
  </div>
</template>

<script setup lang="ts">
import { computed, reactive, ref, watch } from 'vue'
import { ApiError } from '@/shared/api/http'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { tr } from '@/shared/layout/language'
import ApproverPick from '@/modules/wfe/components/ApproverPick.vue'
import FileDrop from '@/shared/components/FileDrop.vue'
import { writeOffsApi, type WriteOffsPage } from '../api/writeOffs.api'
import { loansApi } from '../api/loans.api'

const props = defineProps<{ loanId: number; page: WriteOffsPage }>()
const emit = defineEmits<{ sent: [page: WriteOffsPage] }>()

const egp = new Intl.NumberFormat('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
const money = (n: number) => egp.format(n)

const busy = ref(false)
const reason = ref('')
const approver = ref<string | null>(null)
const errors = ref<Record<string, string[]>>({})
const board = reactive({ no: '', date: '' })
const boardFile = ref<File | null>(null)
const memo = ref('')
const provisionShort = computed(() => {
  const c = props.page.conditions
  return !!c && c.fullProvisionRequired && c.provisionBooked + 0.005 < c.provisionNeeded
})

function reset() {
  reason.value = ''
  approver.value = null
  errors.value = {}
  Object.assign(board, { no: '', date: '' })
  boardFile.value = null
  memo.value = props.page.conditions?.memoDraft ?? ''
}
watch(() => props.loanId, reset, { immediate: true })

async function ask() {
  busy.value = true
  errors.value = {}
  try {
    const boardDocumentId = boardFile.value
      ? (await loansApi.addDocument(props.loanId, boardFile.value, tr('Board resolution'), 'BOARD_RESOLUTION')).documentId : null
    const page = await writeOffsApi.request(props.loanId, {
      reason: reason.value, pickedApprover: approver.value, boardResolutionNo: board.no.trim() || null, boardResolutionDate: board.date || null,
      boardDocumentId, creditMemo: memo.value.trim() || null,
    })
    showSuccess(tr('Write-off sent to the Inbox for approval.'))
    emit('sent', page)
  } catch (err) {
    if (err instanceof ApiError && err.problem?.errors) {
      errors.value = err.problem.errors
      showError(Object.values(err.problem.errors).flat().map((m) => tr(m)).join('\n'))
    } else showError(err instanceof Error ? err.message : String(err))
  } finally {
    busy.value = false
  }
}
</script>

<style scoped>
/* the CAPITRA form style (Preview 45): clear boxes, grey labels, orange Send */
.wf { display: grid; gap: 14px; }
.wf-fig { display: grid; grid-template-columns: repeat(4, 1fr); gap: 10px; }
.wf-fig > div { display: flex; flex-direction: column; gap: 4px; padding: 10px 12px; border: 1px solid #d6dee6; border-radius: 8px; background: #fff; }
.wf-fig span { font-size: 13px; font-weight: 400; color: #5b6b7b; }
.wf-fig b { font-size: 15px; font-weight: 600; color: #10223a; }
.wf-fig .wf-tot { grid-column: 1 / -1; flex-direction: row; justify-content: space-between; align-items: center; background: #fff1e6; border-color: #f6c79f; }
.wf-fig .wf-tot b { color: #b4560c; font-size: 17px; }
.wf-prov { display: flex; align-items: center; gap: 10px; flex-wrap: wrap; font-size: 13px; font-weight: 400; color: #5b6b7b; }
.wf-short { display: inline-flex; gap: 6px; align-items: center; color: #b4560c; font-size: 13px; }
.wf-wait { display: flex; gap: 8px; align-items: center; margin: 0; padding: 10px 12px; border-radius: 8px; background: #fff1e6; color: #b4560c; font-size: 14px; }
.wf-f { display: flex; flex-direction: column; gap: 6px; }
.wf-f > span { font-size: 13px; font-weight: 400; color: #5b6b7b; }
.wf-f > span b { color: #b4560c; font-weight: 500; }
.wf-f .fx-search { height: 40px; min-height: 40px; flex: none; box-sizing: border-box; padding: 0 12px; border: 1px solid #9fb0c3; border-radius: 8px; background: #f7f9fb; color: #10223a; font-size: 15px; }
.wf-f .fx-search:focus { background: #fff; border-color: #2b4c7e; outline: none; box-shadow: 0 0 0 3px rgba(43, 76, 126, .12); }
.wf-f textarea.wf-area { height: auto; min-height: 84px; padding: 9px 12px; line-height: 1.5; resize: vertical; }
.wf-f textarea.wf-memo { min-height: 220px; }
.wf-f.bad .fx-search { border-color: #c0392b; }
.wf-two { display: grid; grid-template-columns: 1fr 1fr; gap: 12px 14px; }
.wf-go { display: flex; justify-content: flex-end; }
@media (max-width: 760px) { .wf-fig { grid-template-columns: 1fr 1fr; } .wf-two { grid-template-columns: 1fr; } }
</style>
