<template>
  <!-- Write-off of a finance, shown here only (24 Dec 2026): it is asked for in Pay Customer Dues › Write off, like every financial transaction,
       and another user approves it in the Inbox. Approving posts the product's rule LND_WRITE_OFF and makes the finance WRITTEN_OFF. -->
  <section v-if="page && (page.loanStatusCode === 'ACTIVE' || page.requests.length)" class="fx-card">
    <header class="c3-panel-head wo-head">
      <h3><span class="fa fa-ban" aria-hidden="true"></span>{{ tr('Write-off') }}</h3>
      <RouterLink v-if="page.canRequest && canAsk && clientId != null" class="fx-btn fx-btn--sm"
        :to="{ name: 'collection-customer-payments', query: { clientId, finLoanId: loanId, tx: 'WRITEOFF' } }">
        <span class="fa fa-external-link" aria-hidden="true"></span>{{ tr('Ask in Pay Customer Dues') }}</RouterLink>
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

    <Crm360Dialog :visible="!!memoOf" :title="tr('Credit department memo')" icon="fa-file-text-o" :width="680" @update:visible="(v: boolean) => { if (!v) memoOf = null }">
      <div v-if="memoOf" class="wo-memo-v">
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
import { onMounted, ref } from 'vue'
import { hasPermission } from '@/shared/auth/session'
import { showError } from '@/shared/feedback/feedback'
import { formatDate, formatDateTime } from '@/shared/format/datetime'
import { tr } from '@/shared/layout/language'
import Crm360Dialog from '@/modules/crm/components/Crm360Dialog.vue'
import { writeOffsApi, type WriteOff, type WriteOffsPage } from '../api/writeOffs.api'

const props = defineProps<{ loanId: number; clientId?: number | null }>()

const STATUS: Record<string, string> = { PENDING: 'Waiting', APPROVED: 'Written off', REJECTED: 'Rejected', WITHDRAWN: 'Withdrawn' }
const CHIP: Record<string, string> = { PENDING: 'fx-chip--warn', APPROVED: 'fx-chip--bad', REJECTED: 'fx-chip--teal', WITHDRAWN: 'fx-chip--teal' }
const egp = new Intl.NumberFormat('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
const money = (n: number) => egp.format(n)

const page = ref<WriteOffsPage | null>(null)
const canAsk = hasPermission('LND.WRITE_OFF.REQUEST')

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
.wo-pre { margin: 0; padding: 12px 14px; border: 1px solid #9fb0c3; border-radius: 8px; background: #f7f9fb; white-space: pre-wrap; font: 15px/1.6 inherit; color: #10223a; }
.wo-memo-v { display: grid; gap: 12px; }
.wo-board { margin: 0; color: #5b6b7b; font-size: 13px; }
</style>
