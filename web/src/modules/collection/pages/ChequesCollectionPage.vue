<template>
  <!-- Cheques Collection (agreed with Ahmed, 12 Dec 2026, chq-proposed): the factoring cheques deposited into one of our accounts and
       not collected yet. The statement date and reference are entered once for all; each cheque gets Collected, Bounced or Rejected
       (a reason for the last two). Apply Bank Results posts the collected ones and raises the account's and the customers' balances. -->
  <div class="fx fc">
    <div class="fx-head">
      <div class="fc-title">
        <span class="fc-title-ic" aria-hidden="true">
          <svg viewBox="0 0 24 24" width="22" height="22" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round">
            <rect x="2" y="5" width="20" height="14" rx="2" /><line x1="6" y1="9" x2="16" y2="9" /><line x1="6" y1="13" x2="14" y2="13" /><path d="M16 14l2 2 4-4" />
          </svg>
        </span>
        <div><h1>{{ tr('Cheques Collection') }}</h1></div>
      </div>
      <RouterLink class="fx-btn" :to="{ name: 'collection-batches' }">
        <span class="fa fa-list" aria-hidden="true"></span>{{ tr('Cheque Collection History') }}
      </RouterLink>
    </div>

    <section class="fx-card">
      <div class="cc-bar">
        <label class="cc-f cc-acc">
          <small>{{ tr('Deposited into') }} <b>*</b></small>
          <select v-model="filter.depositBankAccountId" class="fx-select" @change="load">
            <option value="">{{ tr('- Select -') }}</option>
            <option v-for="a in accounts" :key="a.value" :value="a.value">{{ a.label }}</option>
          </select>
        </label>
        <label class="cc-f"><small>{{ tr('Due from') }}</small><input v-model="filter.dueFrom" class="fx-search" type="date"></label>
        <label class="cc-f"><small>{{ tr('To') }}</small><input v-model="filter.dueTo" class="fx-search" type="date"></label>
        <button type="button" class="fx-btn" :disabled="loading || !filter.depositBankAccountId" @click="load"><span class="fa fa-refresh" aria-hidden="true"></span>{{ tr('Refresh') }}</button>
        <span class="cc-sep" aria-hidden="true"></span>
        <label class="cc-f"><small>{{ tr('Statement date (all)') }}</small><input v-model="statementDate" class="fx-search" type="date" :disabled="!canEdit"></label>
        <label class="cc-f cc-ref"><small>{{ tr('Statement reference (all)') }}</small><input v-model="statementRef" class="fx-search" type="text" maxlength="100" :disabled="!canEdit"></label>
        <button v-if="canEdit" type="button" class="fx-btn cc-all" :disabled="!rows.length" @click="markAll"><span class="fa fa-check" aria-hidden="true"></span>{{ tr('Mark all collected') }}</button>
      </div>

      <div class="fx-table-wrap">
        <table class="fx-table cc-table">
          <thead>
            <tr>
              <th>{{ tr('Cheque') }}</th><th>{{ tr('Customer') }}</th><th>{{ tr('Drawer') }}</th><th>{{ tr('Due date') }}</th>
              <th class="fx-r">{{ tr('Amount') }}</th><th class="cc-res">{{ tr('Bank result') }}</th><th class="cc-why">{{ tr('Reason') }}</th><th></th>
            </tr>
          </thead>
          <tbody>
            <template v-for="row in rows" :key="row.chequeId">
              <tr>
                <td><b>{{ row.chequeNo }}</b><div class="cc-sub">{{ row.issuerBankName }}</div></td>
                <td>{{ row.clientName }}</td>
                <td>{{ row.drawerNameEn }}</td>
                <td class="cc-nw">{{ formatDate(row.dueDate) }}</td>
                <td class="fx-r cc-nw">{{ formatAmount(row.chequeAmount) }}</td>
                <td>
                  <span class="cc-seg" :class="{ 'cc-missing': missing && !row.edit.newStatusCode }" role="radiogroup" :aria-label="tr('Bank result') + ' ' + row.chequeNo">
                    <button v-for="o in BANK_RESULTS" :key="o.value" type="button" role="radio" :aria-checked="row.edit.newStatusCode === o.value"
                      :class="row.edit.newStatusCode === o.value ? 'on-' + o.value.toLowerCase() : ''" :disabled="!canEdit" @click="pick(row, o.value)">{{ tr(o.label) }}</button>
                  </span>
                </td>
                <td>
                  <select v-if="row.edit.newStatusCode === 'BOUNCED' || row.edit.newStatusCode === 'REJECTED'" v-model="row.edit.reasonCode" class="fx-select cc-reason"
                    :class="{ 'cc-missing-r': missing && !row.edit.reasonCode }" :aria-label="tr('Reason') + ' ' + row.chequeNo" :disabled="!canEdit">
                    <option value="">{{ tr('- Select -') }}</option>
                    <option v-for="r in reasons" :key="r.value" :value="r.value">{{ tr(r.label) }}</option>
                  </select>
                  <span v-else class="cc-sub">—</span>
                </td>
                <td class="fx-r">
                  <button type="button" class="cc-note" :class="{ 'cc-note-on': !!row.edit.notes }" :title="tr('Notes')" :aria-label="tr('Notes') + ' ' + row.chequeNo"
                    @click="row.open = !row.open"><span class="fa fa-pencil" aria-hidden="true"></span></button>
                </td>
              </tr>
              <tr v-if="row.open" class="cc-noterow">
                <td colspan="8"><textarea v-model="row.edit.notes" class="fx-search" rows="2" maxlength="2000" :placeholder="tr('Notes')" :disabled="!canEdit"></textarea></td>
              </tr>
            </template>
          </tbody>
        </table>
      </div>
      <div v-if="loading" class="fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading...') }}</div>
      <div v-else-if="!filter.depositBankAccountId" class="fx-empty"><span class="fa fa-university" aria-hidden="true"></span>{{ tr('Choose the account the cheques were deposited into.') }}</div>
      <div v-else-if="!rows.length" class="fx-empty"><span class="fa fa-inbox" aria-hidden="true"></span>{{ tr('No data found') }}</div>

      <div v-if="rows.length" class="cc-foot">
        <span><i class="cc-dot cc-ok"></i>{{ tr('Collected') }} <b>{{ count('COLLECTED') }} · {{ formatAmount(sum('COLLECTED')) }}</b></span>
        <span><i class="cc-dot cc-bo"></i>{{ tr('Bounced') }} <b>{{ count('BOUNCED') }}<template v-if="count('BOUNCED')"> · {{ formatAmount(sum('BOUNCED')) }}</template></b></span>
        <span><i class="cc-dot cc-rj"></i>{{ tr('Rejected') }} <b>{{ count('REJECTED') }}<template v-if="count('REJECTED')"> · {{ formatAmount(sum('REJECTED')) }}</template></b></span>
        <span v-if="count('')" class="cc-left">{{ count('') }} {{ tr('without a result') }}</span>
        <button v-if="canEdit" type="button" class="fx-btn fx-btn--primary cc-go" :disabled="applying" @click="apply">
          <span class="fa" :class="applying ? 'fa-spinner fa-spin' : 'fa-check-square-o'" aria-hidden="true"></span>{{ tr('Apply bank results') }}
        </button>
      </div>
    </section>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import './collection.css'
import { onMounted, reactive, ref } from 'vue'
import { tr } from '@/shared/layout/language'
import { hasPermission } from '@/shared/auth/session'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { formatDate, todayInCairo } from '@/shared/format/datetime'
import { formatAmount } from '@/shared/format/money'
import { eodApi } from '@/modules/eod/api/eod.api'
import { collectionApi, type ChequeResult, type DueCheque, type Option } from '../api/collection.api'
import { messageOf } from './collection'

// the page's static Bank Result list
const BANK_RESULTS = [
  { value: 'COLLECTED', label: 'Collected' },
  { value: 'BOUNCED', label: 'Bounced' },
  { value: 'REJECTED', label: 'Rejected' }
]

type Edit = { newStatusCode: string; reasonCode: string; notes: string }
type Row = DueCheque & { edit: Edit; open: boolean }

const canEdit = hasPermission('COLLECTION.EDIT')
const accounts = ref<Option[]>([])
const reasons = ref<Option[]>([])
// each due cheque with what the user fills: its result, a reason when bounced or rejected, notes
const rows = ref<Row[]>([])
// entered once for all the cheques of the statement
const statementDate = ref('')
const statementRef = ref('')
const loading = ref(false)
const applying = ref(false)
const missing = ref(false)

// Due from defaults to a week ago, To to today
const today = todayInCairo()
const weekAgo = (() => {
  const d = new Date(`${today}T00:00:00Z`)
  d.setUTCDate(d.getUTCDate() - 7)
  return d.toISOString().slice(0, 10)
})()
const filter = reactive({ depositBankAccountId: '', dueFrom: weekAgo, dueTo: today })

async function load() {
  missing.value = false
  if (!filter.depositBankAccountId) {
    rows.value = []
    return
  }
  loading.value = true
  try {
    rows.value = (await collectionApi.dueCheques(filter))
      .map((c) => ({ ...c, edit: { newStatusCode: '', reasonCode: '', notes: '' }, open: false }))
  } catch (err) {
    showError(messageOf(err))
  } finally {
    loading.value = false
  }
}

const blank = (v: string) => (v.trim() === '' ? null : v.trim())

function pick(row: Row, value: string) {
  row.edit.newStatusCode = row.edit.newStatusCode === value ? '' : value
  if (value === 'COLLECTED') row.edit.reasonCode = ''
}
function markAll() {
  for (const r of rows.value) {
    r.edit.newStatusCode = 'COLLECTED'
    r.edit.reasonCode = ''
  }
}
const count = (code: string) => rows.value.filter((r) => r.edit.newStatusCode === code).length
const sum = (code: string) => rows.value.filter((r) => r.edit.newStatusCode === code).reduce((t, r) => t + r.chequeAmount, 0)

// applyBankResults(): every cheque on the grid needs a result; customer and amount must be present
async function apply() {
  const results: ChequeResult[] = []
  for (const row of rows.value) {
    const e = row.edit
    if (!e.newStatusCode) {
      missing.value = true
      showError(tr('Please select a bank result for every cheque.'))
      return
    }
    if ((e.newStatusCode === 'BOUNCED' || e.newStatusCode === 'REJECTED') && !e.reasonCode) {
      missing.value = true
      showError(tr('Choose the reason of every bounced or rejected cheque.'))
      return
    }
    if (!row.customerId?.trim()) {
      showError(`${tr('Customer ID is missing for cheque ID')} ${row.chequeNo}`)
      return
    }
    results.push({
      chequeId: row.chequeId,
      customerId: row.customerId.trim(),
      chequeAmount: row.chequeAmount,
      newStatusCode: e.newStatusCode,
      statusDate: statementDate.value || null,
      bankStatementReference: blank(statementRef.value),
      reasonCode: e.newStatusCode === 'COLLECTED' ? null : blank(e.reasonCode),
      notes: blank(e.notes)
    })
  }
  missing.value = false
  applying.value = true
  try {
    const done = await collectionApi.applyResults(results)
    showSuccess(`${tr('Cheque bank results were applied successfully.')}\n${tr('Collection Batch')}: ${done.batchNo}\n${tr('GL Tran Set ID')}: ${done.glTranSetId || tr('Not posted')}`)
    await load()
  } catch (err) {
    showError(messageOf(err))
  } finally {
    applying.value = false
  }
}

onMounted(async () => {
  try {
    const [a, r, d] = await Promise.all([collectionApi.depositAccounts(), collectionApi.rejectionReasons(), eodApi.businessDate()])
    // due up to the business date, not the computer's (12 Dec 2026)
    if (filter.dueTo === today) filter.dueTo = d.businessDate
    accounts.value = a
    reasons.value = r
    // one account only: it is the one
    if (accounts.value.length === 1) filter.depositBankAccountId = accounts.value[0]!.value
  } catch (err) {
    showError(messageOf(err))
  }
  await load()
})
</script>

<style scoped>
.cc-bar { display: flex; flex-wrap: wrap; align-items: flex-end; gap: 10px 12px; padding: 12px 16px; border-bottom: 1px solid var(--fin-line, #e3e8ec); }
.cc-f { display: flex; flex-direction: column; gap: 3px; }
.cc-f small { font-size: 12px; font-weight: 600; color: #2b3d4f; }
.cc-f small b { color: #b4231a; }
.cc-f .fx-search, .cc-f .fx-select { height: 36px; flex: none; width: 100%; min-width: 0; }
.cc-acc { width: 240px; }
.cc-ref { width: 170px; }
.cc-f:has(input[type='date']) { width: 155px; }
.cc-sep { width: 1px; align-self: stretch; background: var(--fin-line, #e3e8ec); }
.cc-all { margin-inline-start: auto; }
.cc-table td { vertical-align: middle; }
.cc-nw { white-space: nowrap; }
.cc-sub { color: #2b3d4f; font-size: 12.5px; }
.cc-res { width: 270px; }
.cc-why { width: 220px; }
.cc-seg { display: inline-flex; border: 1px solid var(--fin-line, #e3e8ec); border-radius: 8px; overflow: hidden; }
.cc-seg.cc-missing { border-color: #b4231a; }
.cc-seg button { border: 0; border-inline-end: 1px solid var(--fin-line, #e3e8ec); background: #fff; color: #2b3d4f; font: inherit; font-size: 13px; font-weight: 600; padding: 6px 10px; cursor: pointer; }
.cc-seg button:last-child { border-inline-end: 0; }
.cc-seg button.on-collected { background: #146b43; color: #fff; }
.cc-seg button.on-bounced { background: #b4570e; color: #fff; }
.cc-seg button.on-rejected { background: #b4231a; color: #fff; }
.cc-reason { height: 32px; width: 100%; border-color: #e6b3ae; }
.cc-missing-r { border-color: #b4231a; box-shadow: 0 0 0 1px #b4231a; }
.cc-note { border: 0; background: none; color: #0f6e6e; font-size: 16px; cursor: pointer; padding: 4px 6px; }
.cc-note-on { color: #e8772e; }
.cc-noterow td { background: #fafbfc; }
.cc-noterow textarea { width: 100%; resize: vertical; }
.cc-foot { display: flex; flex-wrap: wrap; align-items: center; gap: 10px 18px; padding: 12px 16px; background: #fafbfc; border-top: 1px solid var(--fin-line, #e3e8ec); border-radius: 0 0 12px 12px; }
.cc-foot b { font-size: 15px; color: #10223a; }
.cc-dot { display: inline-block; width: 9px; height: 9px; border-radius: 50%; margin-inline-end: 6px; }
.cc-ok { background: #146b43; } .cc-bo { background: #b4570e; } .cc-rj { background: #b4231a; }
.cc-left { color: #b4231a; font-weight: 700; }
.cc-go { margin-inline-start: auto; }
</style>
