<template>
  <!-- Cheques Collection (agreed with Ahmed, 12 Dec 2026, chq-proposed): the factoring cheques deposited into one of our accounts and
       not collected yet. The statement date and reference are entered once for all; each cheque gets Collected, Bounced or Rejected
       (a reason for the last two). Apply Bank Results posts the collected ones and raises the account's and the customers' balances. -->
  <div class="fx fc std">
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
          <small>{{ tr('Deposited into') }}</small>
          <select v-model="filter.depositBankAccountId" class="fx-select" @change="load">
            <option value="">{{ tr('All accounts') }}</option>
            <option v-for="a in accounts" :key="a.value" :value="a.value">{{ a.label }}</option>
          </select>
        </label>
        <label class="cc-f"><small>{{ tr('Due from') }}</small><input v-model="filter.dueFrom" class="fx-search" type="date"></label>
        <label class="cc-f"><small>{{ tr('To') }}</small><input v-model="filter.dueTo" class="fx-search" type="date"></label>
        <label class="cc-f"><small>{{ tr('Show') }}</small>
          <select v-model="show" class="fx-select"><option value="ALL">{{ tr('All') }}</option><option value="IN">{{ tr('Deposited') }}</option><option value="OUT">{{ tr('Not deposited') }}</option></select></label>
        <button type="button" class="fx-btn" :disabled="loading" @click="load"><span class="fa fa-refresh" aria-hidden="true"></span>{{ tr('Refresh') }}</button>
        <span class="cc-sep" aria-hidden="true"></span>
        <label class="cc-f"><small>{{ tr('Statement date (all)') }}</small><input v-model="statementDate" class="fx-search" type="date" :disabled="!canEdit"></label>
        <label class="cc-f cc-ref"><small>{{ tr('Statement reference (all)') }}</small><input v-model="statementRef" class="fx-search" type="text" maxlength="100" :disabled="!canEdit"></label>
        <!-- read the bank statement (13 Dec 2026): results filled from it, checked and applied as before -->
        <label v-if="canEdit" class="fx-btn cc-stmt cc-all" :class="{ 'is-off': !rows.length || reading }">
          <span class="fa" :class="reading ? 'fa-spinner fa-spin' : 'fa-upload'" aria-hidden="true"></span>{{ tr('Read bank statement') }}
          <input type="file" accept=".xlsx,.csv,.pdf,text/csv,application/pdf" :disabled="!rows.length || reading" @change="readStatement">
        </label>
        <button v-if="canEdit" type="button" class="fx-btn" :disabled="!rows.length" @click="markAll"><span class="fa fa-check" aria-hidden="true"></span>{{ tr('Mark all collected') }}</button>
      </div>
      <!-- the statement opens on the screen while it is read, a green line scanning it (13 Dec 2026), at least 3.5 seconds -->
      <Teleport to="body">
        <div v-if="scan" class="cc-scan-back" role="dialog" aria-modal="true" :aria-label="tr('Reading the bank statement')">
          <div class="cc-scan">
            <div class="cc-scan-hd"><span class="fa fa-file-text-o" aria-hidden="true"></span><b>{{ scan.fileName }}</b>
              <span class="cc-scan-st"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span> {{ tr('Reading the bank statement...') }}</span></div>
            <div class="cc-scan-doc">
              <img v-if="scan.picture" :src="scan.picture" alt="">
              <table v-else-if="scan.rows.length" class="cc-scan-t"><tbody>
                <tr v-for="(r, i) in scan.rows" :key="i"><td v-for="(c, j) in r" :key="j">{{ c }}</td></tr>
              </tbody></table>
              <div v-else class="cc-scan-wait"><span class="fa fa-file-text-o" aria-hidden="true"></span></div>
              <span class="cc-beam" aria-hidden="true"></span>
            </div>
          </div>
        </div>
      </Teleport>
      <div v-if="stmt" class="cc-stmt-note" :class="{ bad: !stmt.accountOk }">
        <span><span class="fa fa-file-text-o" aria-hidden="true"></span> <b>{{ stmt.fileName }}</b> ·
          {{ stmt.accountOk ? tr('account matches') : `${tr('the statement is not for account')} ${accountNo}` }} · {{ stmt.lines }} {{ tr('lines read') }}</span>
        <template v-if="stmt.accountOk">
          <span class="cc-n-ok">● {{ stmt.collected }} {{ tr('collected') }}</span><span class="cc-n-bo">● {{ stmt.returned }} {{ tr('returned') }}</span>
          <span class="cc-n-nf">● {{ stmt.notFound }} {{ tr('not on the statement') }}</span>
          <span class="cc-sub">{{ tr('results filled below; check, then Apply') }}</span>
        </template>
        <button type="button" class="fx-btn fx-btn--sm cc-clear" @click="clearStatement"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Clear') }}</button>
      </div>

      <!-- the due cheques at a glance (15 Dec 2026) -->
      <div v-if="rows.length" class="cc-counts">
        <span class="cc-c all"><span class="fa fa-list-alt" aria-hidden="true"></span><b>{{ rows.length }}</b> {{ tr('due') }}</span>
        <span class="cc-c in"><span class="fa fa-university" aria-hidden="true"></span><b>{{ deposited }}</b> {{ tr('deposited') }}</span>
        <span class="cc-c out"><span class="fa fa-exclamation-triangle" aria-hidden="true"></span><b>{{ rows.length - deposited }}</b> {{ tr('not deposited') }}</span>
      </div>
      <div class="fx-table-wrap">
        <table class="fx-table cc-table">
          <thead>
            <tr>
              <th>{{ tr('Cheque') }}</th><th>{{ tr('Customer') }}</th><th>{{ tr('Business line') }}</th><th>{{ tr('Drawer') }}</th><th>{{ tr('Deposited into') }}</th><th>{{ tr('Due date') }}</th>
              <th class="fx-r">{{ tr('Amount') }}</th><th class="cc-res">{{ tr('Bank result') }}</th><th class="cc-why">{{ tr('Reason') }}</th><th></th>
            </tr>
          </thead>
          <tbody>
            <template v-for="row in shown" :key="row.chequeId">
              <tr>
                <td><b>{{ row.chequeNo }}</b><div class="cc-sub">{{ row.issuerBankName }}</div></td>
                <td>{{ row.clientName }}</td>
                <td><span class="cc-line">{{ tr(row.businessLine ?? '—') }}</span></td>
                <td>{{ row.drawerNameEn }}</td>
                <!-- deposited (teal, the bank and account) or not deposited yet (amber), 15 Dec 2026 -->
                <td>
                  <span v-if="row.depositAccountNo || row.bankNameEn" class="cc-dep in"><span class="fa fa-university" aria-hidden="true"></span>{{ row.bankNameEn }}</span>
                  <div v-if="row.depositAccountNo" class="cc-sub">{{ tr('No.') }} {{ row.depositAccountNo }}</div>
                  <span v-if="!row.depositAccountNo && !row.bankNameEn" class="cc-dep out"><span class="fa fa-exclamation-triangle" aria-hidden="true"></span>{{ tr('Not deposited') }}</span>
                </td>
                <td class="cc-nw">{{ formatDate(row.dueDate) }}</td>
                <td class="fx-r cc-nw">{{ formatAmount(row.chequeAmount) }}</td>
                <td>
                  <span class="cc-seg" :class="{ 'cc-missing': missing && !row.edit.newStatusCode }" role="radiogroup" :aria-label="tr('Bank result') + ' ' + row.chequeNo">
                    <button v-for="o in BANK_RESULTS" :key="o.value" type="button" role="radio" :aria-checked="row.edit.newStatusCode === o.value"
                      :class="row.edit.newStatusCode === o.value ? 'on-' + o.value.toLowerCase() : ''" :disabled="!canEdit" @click="pick(row, o.value)">{{ tr(o.label) }}</button>
                  </span>
                  <div v-if="row.stmt"><span class="cc-tag" :class="{ warn: row.stmt.warn }">{{ row.stmt.text }}</span></div>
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
                <td colspan="10"><textarea v-model="row.edit.notes" class="fx-search" rows="2" maxlength="2000" :placeholder="tr('Notes')" :disabled="!canEdit"></textarea></td>
              </tr>
            </template>
          </tbody>
        </table>
      </div>
      <div v-if="loading" class="fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading...') }}</div>
      <div v-else-if="!shown.length" class="fx-empty"><span class="fa fa-inbox" aria-hidden="true"></span>{{ tr('No data found') }}</div>

      <div v-if="shown.length" class="cc-foot">
        <span><i class="cc-dot cc-ok"></i>{{ tr('Collected') }} <b>{{ count('COLLECTED') }} · {{ formatAmount(sum('COLLECTED')) }}</b></span>
        <span><i class="cc-dot cc-bo"></i>{{ tr('Bounced') }} <b>{{ count('BOUNCED') }}<template v-if="count('BOUNCED')"> · {{ formatAmount(sum('BOUNCED')) }}</template></b></span>
        <span><i class="cc-dot cc-rj"></i>{{ tr('Rejected') }} <b>{{ count('REJECTED') }}<template v-if="count('REJECTED')"> · {{ formatAmount(sum('REJECTED')) }}</template></b></span>
        <span v-if="count('')" class="cc-left">{{ count('') }} {{ tr('without a result') }}</span>
        <ApproverPick v-if="canEdit" v-model="approver" type-code="COL_CHEQUE_RESULTS" />
        <button v-if="canEdit" type="button" class="fx-btn fx-btn--primary cc-go" :disabled="applying" @click="apply">
          <span class="fa" :class="applying ? 'fa-spinner fa-spin' : 'fa-check-square-o'" aria-hidden="true"></span>{{ tr('Apply bank results') }}
        </button>
      </div>
    </section>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/grid-style.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import './collection.css'
import { computed, onMounted, reactive, ref } from 'vue'
import { tr } from '@/shared/layout/language'
import { hasPermission } from '@/shared/auth/session'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { formatDate, todayInCairo } from '@/shared/format/datetime'
import { formatAmount } from '@/shared/format/money'
import { eodApi } from '@/modules/eod/api/eod.api'
import { collectionApi, type ChequeResult, type DueCheque, type Option } from '../api/collection.api'
import { messageOf } from './collection'
import { hasAccount, matchCheque, statementRows } from './statementReader'
import { proofPicture } from './proofReader'
import ApproverPick from '@/modules/wfe/components/ApproverPick.vue'

// the approver, when cheque results need approval and the maker picks (20 Dec 2026)
const approver = ref<string | null>(null)

// the page's static Bank Result list
const BANK_RESULTS = [
  { value: 'COLLECTED', label: 'Collected' },
  { value: 'BOUNCED', label: 'Bounced' },
  { value: 'REJECTED', label: 'Rejected' }
]

type Edit = { newStatusCode: string; reasonCode: string; notes: string }
type Row = DueCheque & { edit: Edit; open: boolean; stmt?: { text: string; warn: boolean } | null }

const canEdit = hasPermission('COLLECTION.EDIT')
const accounts = ref<Option[]>([])
const reasons = ref<Option[]>([])
// each due cheque with what the user fills: its result, a reason when bounced or rejected, notes
const rows = ref<Row[]>([])
// All / Deposited / Not deposited (15 Dec 2026); the results and Apply cover the cheques shown
const show = ref<'ALL' | 'IN' | 'OUT'>('ALL')
const isIn = (r: Row) => !!(r.depositAccountNo || r.bankNameEn)
const shown = computed(() => rows.value.filter((r) => show.value === 'ALL' || (show.value === 'IN') === isIn(r)))
const deposited = computed(() => rows.value.filter(isIn).length)
// entered once for all the cheques of the statement
const statementDate = ref('')
const statementRef = ref('')
const loading = ref(false)
const applying = ref(false)
const missing = ref(false)
// what the bank statement said (13 Dec 2026)
const reading = ref(false)
const scan = ref<{ fileName: string; picture: string | null; rows: string[][] } | null>(null)
const stmt = ref<{ fileName: string; accountOk: boolean; lines: number; collected: number; returned: number; notFound: number } | null>(null)
const noOf = (label: string | undefined) => label?.match(/No\.\s*([\d-]+)/)?.[1] ?? ''
const accountNo = computed(() => noOf(accounts.value.find((a) => a.value === filter.depositBankAccountId)?.label))
const dayMonth = (iso: string) => formatDate(iso).replace(/\s\d{4}$/, '')

// the reason of a returned cheque from the statement's words, when one of ours says the same
function reasonFor(text: string): string {
  const words: [RegExp, RegExp][] = [[/insufficient|fund|رصيد/i, /insufficient|fund/i], [/signature|توقيع/i, /signature/i], [/stop|إيقاف/i, /stop/i],
    [/closed|مغلق/i, /closed/i], [/date|stale|post.?dated|تاريخ/i, /date/i], [/amount|words|figures|مبلغ/i, /amount|words/i]]
  for (const [inText, inReason] of words)
    if (inText.test(text)) return reasons.value.find((r) => inReason.test(r.label))?.value ?? ''
  return ''
}

async function readStatement(e: Event) {
  const input = e.target as HTMLInputElement
  const file = input.files?.[0]
  input.value = ''
  if (!file) return
  reading.value = true
  scan.value = { fileName: file.name, picture: null, rows: [] }
  try {
    // the statement on the screen: a PDF's first page, else its first lines as a table
    if (/\.pdf$/i.test(file.name)) void proofPicture(file).then((url) => { if (scan.value) scan.value.picture = url }).catch(() => undefined)
    const read = statementRows(file)
    void read.then((l) => { if (scan.value && !/\.pdf$/i.test(file.name)) scan.value.rows = l.slice(0, 18).map((x) => x.cells) }).catch(() => undefined)
    const [lines] = await Promise.all([read, new Promise((r) => setTimeout(r, 3500))])
    // all accounts shown: the statement says which account it is; its cheques are the ones checked (15 Dec 2026)
    if (!filter.depositBankAccountId) {
      const found = accounts.value.find((a) => noOf(a.label) && hasAccount(lines, noOf(a.label)))
      if (!found) {
        showError(tr('The statement is not for any of our deposit accounts.'))
        return
      }
      filter.depositBankAccountId = found.value
      await load()
    }
    const accountOk = hasAccount(lines, accountNo.value)
    let collected = 0
    let returned = 0
    let notFound = 0
    for (const r of rows.value) {
      r.stmt = null
      if (!accountOk) continue
      const m = matchCheque(lines, r.chequeNo, r.chequeAmount)
      if (!m) {
        notFound++
        r.stmt = { text: tr('Not on the statement: check with the bank'), warn: true }
        continue
      }
      const when = m.date ? `${tr('statement')} ${dayMonth(m.date)} · ` : `${tr('statement')} · `
      if (m.status === 'COLLECTED') {
        collected++
        r.edit.newStatusCode = 'COLLECTED'
        r.edit.reasonCode = ''
        r.stmt = { text: `${when}${tr('credit')} ${formatAmount(m.amount ?? 0)}`, warn: false }
      } else if (m.status === 'BOUNCED') {
        returned++
        r.edit.newStatusCode = 'BOUNCED'
        r.edit.reasonCode = reasonFor(m.reasonText ?? '')
        r.stmt = { text: `${when}${tr('returned')}`, warn: false }
      } else {
        notFound++
        r.stmt = { text: `${tr('statement amount')} ${formatAmount(m.amount ?? 0)} ≠ ${formatAmount(r.chequeAmount)}`, warn: true }
      }
    }
    // the statement's date and period, when not entered yet
    const dates = lines.map((l) => l.date).filter((d): d is string => !!d).sort()
    if (accountOk && dates.length) {
      if (!statementDate.value) statementDate.value = dates[dates.length - 1]!
      if (!statementRef.value.trim()) statementRef.value = `${tr('Statement')} ${dayMonth(dates[0]!)} – ${formatDate(dates[dates.length - 1]!)}`
    }
    stmt.value = { fileName: file.name, accountOk, lines: lines.length, collected, returned, notFound }
    if (!accountOk) showError(`${tr('The statement is not for account')} ${accountNo.value}.`)
  } catch (err) {
    showError(`${tr('The statement could not be read')}: ${messageOf(err)}`)
  } finally {
    reading.value = false
    scan.value = null
  }
}
function clearStatement() {
  stmt.value = null
  for (const r of rows.value) r.stmt = null
}

// every cheque due up to the business date, from all accounts, shows first (Ahmed, 15 Dec 2026); the statement then gives their results
const today = todayInCairo()
const filter = reactive({ depositBankAccountId: '', dueFrom: '', dueTo: today })

async function load() {
  missing.value = false
  loading.value = true
  try {
    stmt.value = null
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
  for (const r of shown.value) {
    r.edit.newStatusCode = 'COLLECTED'
    r.edit.reasonCode = ''
  }
}
const count = (code: string) => shown.value.filter((r) => r.edit.newStatusCode === code).length
const sum = (code: string) => shown.value.filter((r) => r.edit.newStatusCode === code).reduce((t, r) => t + r.chequeAmount, 0)

// applyBankResults(): every cheque on the grid needs a result; customer and amount must be present
async function apply() {
  const results: ChequeResult[] = []
  for (const row of shown.value) {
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
      notes: blank(e.notes),
      depositBankAccountId: filter.depositBankAccountId ? Number(filter.depositBankAccountId) : null
    })
  }
  missing.value = false
  applying.value = true
  try {
    const done = await collectionApi.applyResults(results, approver.value)
    // waiting for approval in the Inbox (20 Dec 2026): no batch yet
    if (!done.collectionBatchId) showSuccess(done.message)
    else showSuccess(`${tr('Cheque bank results were applied successfully.')}\n${tr('Collection Batch')}: ${done.batchNo}\n${tr('GL Tran Set ID')}: ${done.glTranSetId || tr('Not posted')}`)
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
.cc-seg button.on-collected { background: #0f6e6e; color: #fff; }
.cc-seg button.on-bounced { background: #b4570e; color: #fff; }
.cc-seg button.on-rejected { background: #b4231a; color: #fff; }
.cc-reason { height: 32px; width: 100%; border-color: #e6b3ae; }
.cc-missing-r { border-color: #b4231a; box-shadow: 0 0 0 1px #b4231a; }
.cc-note { border: 0; background: none; color: #0f6e6e; font-size: 16px; cursor: pointer; padding: 4px 6px; }
.cc-note-on { color: #e8772e; }
.cc-noterow td { background: #fafbfc; }
.cc-noterow textarea { width: 100%; resize: vertical; }
.cc-counts { display: flex; flex-wrap: wrap; gap: 8px; padding: 10px 16px 0; }
.cc-c { display: inline-flex; align-items: center; gap: 6px; padding: 5px 12px; border-radius: 999px; font-size: 13px; border: 1px solid; }
.cc-c b { font-size: 14px; }
.cc-c.all { background: #eef2f8; border-color: #cdd8ea; color: #2b4c7e; }
.cc-c.in { background: #e1f0f0; border-color: #9ccaca; color: #0f6e6e; }
.cc-c.out { background: #fdf6ea; border-color: #efdcb7; color: #8a520f; }
.cc-dep { display: inline-flex; align-items: center; gap: 6px; padding: 3px 10px; border-radius: 999px; font-size: 12.5px; font-weight: 600; white-space: nowrap; }
.cc-dep.in { background: #e1f0f0; color: #0f6e6e; }
.cc-dep.out { background: #fdf6ea; color: #8a520f; }
.cc-line { display: inline-block; padding: 2px 9px; border-radius: 6px; background: #eef2f8; color: #2b4c7e; font-size: 12.5px; font-weight: 600; white-space: nowrap; }
.cc-foot { display: flex; flex-wrap: wrap; align-items: center; gap: 10px 18px; padding: 12px 16px; background: #fafbfc; border-top: 1px solid var(--fin-line, #e3e8ec); border-radius: 0 0 12px 12px; }
.cc-foot b { font-size: 15px; color: #10223a; }
.cc-dot { display: inline-block; width: 9px; height: 9px; border-radius: 50%; margin-inline-end: 6px; }
.cc-ok { background: #0f6e6e; } .cc-bo { background: #b4570e; } .cc-rj { background: #b4231a; }
.cc-left { color: #b4231a; font-weight: 600; }
.cc-go { margin-inline-start: auto; }
.cc-stmt { position: relative; overflow: hidden; cursor: pointer; border: 2px solid #0f6e6e; color: #0f6e6e; background: #E6F3F4; }
.cc-stmt.is-off { opacity: .55; cursor: not-allowed; }
.cc-stmt input { position: absolute; inset: 0; opacity: 0; cursor: pointer; }
.cc-stmt-note { display: flex; flex-wrap: wrap; align-items: center; gap: 8px 16px; margin: 12px 16px; padding: 10px 14px; border-radius: 10px; background: #eef7f6; border: 1px solid #cfe7e2; }
.cc-stmt-note.bad { background: #fdeceb; border-color: #f1c4bf; color: #8c1d13; }
.cc-n-ok { color: #0f6e6e; font-weight: 600; } .cc-n-bo { color: #b4570e; font-weight: 600; } .cc-n-nf { color: #b42318; font-weight: 600; }
.cc-clear { margin-inline-start: auto; }
.cc-tag { display: inline-block; margin-top: 3px; font-size: 11.5px; font-weight: 600; border-radius: 6px; padding: 1px 7px; background: #e6f3f3; color: #0f6e6e; }
.cc-scan-back { position: fixed; inset: 0; z-index: 3000; background: rgba(10, 18, 30, .62); display: grid; place-items: center; padding: 20px; }
.cc-scan { width: min(980px, 100%); background: #fff; border-radius: 14px; overflow: hidden; box-shadow: 0 20px 60px rgba(0, 0, 0, .4); }
.cc-scan-hd { display: flex; align-items: center; gap: 10px; padding: 12px 16px; background: #06404a; color: #fff; font-size: 15px; }
.cc-scan-st { margin-inline-start: auto; font-size: 13.5px; color: #c9f0e3; }
.cc-scan-doc { position: relative; height: min(520px, 70vh); background: #fff; overflow: hidden; }
.cc-scan-doc img { width: 100%; height: 100%; object-fit: contain; object-position: top; display: block; }
.cc-scan-t { width: 100%; border-collapse: collapse; font-size: 12.5px; color: #10223a; }
.cc-scan-t td { border: 1px solid #e3e8ec; padding: 5px 8px; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; max-width: 380px; }
.cc-scan-t tr:nth-child(-n + 9) td { color: #2b3d4f; }
.cc-scan-wait { height: 100%; display: grid; place-items: center; font-size: 60px; color: #c9d6dd; }
.cc-beam { position: absolute; left: 0; right: 0; top: 0; height: 4px; background: #0f9d6e; box-shadow: 0 0 18px 5px rgba(15, 157, 110, .6);
  animation: cc-scan 1.6s ease-in-out infinite alternate; }
@keyframes cc-scan { from { top: 0; } to { top: calc(100% - 4px); } }
@media (prefers-reduced-motion: reduce) { .cc-beam { animation: none; top: 50%; } }
.cc-tag.warn { background: #fdeceb; color: #b42318; }
</style>
