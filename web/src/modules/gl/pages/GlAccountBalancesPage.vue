<template>
  <!-- GL › Accounts Balance (agreed with Ahmed, 17 Dec 2026, Preview 16): every account's balance for the period, grouped by account type.
       Each type is shown in its normal direction: assets and expenses as debit balances, liabilities, equity and income as credit balances. -->
  <div class="fx gb">
    <div class="gb-head">
      <div class="gb-hi"><span class="fa fa-balance-scale" aria-hidden="true"></span></div>
      <div>
        <h1>{{ tr('Accounts Balance') }}</h1>
        <p>{{ tr('The balance of every GL account for the period, from all postings. Click an account to open its ledger.') }}</p>
      </div>
    </div>

    <div class="gb-card gb-filters">
      <label><small>{{ tr('Ledger') }}</small>
        <select v-model.number="ledgerId" class="gb-in" @change="pickLedger">
          <option v-for="l in data?.ledgers ?? []" :key="l.ledgerId" :value="l.ledgerId">{{ l.ledgerName }} · {{ l.currencyCode }}</option>
        </select>
      </label>
      <label><small>{{ tr('Period') }}</small>
        <select v-model.number="periodId" class="gb-in" @change="load(periodId)">
          <option v-for="p in periods" :key="p.ledgerPeriodId" :value="p.ledgerPeriodId">{{ p.periodName }}</option>
        </select>
      </label>
      <label><small>{{ tr('Business line') }}</small>
        <select v-model="line" class="gb-in">
          <option value="">{{ tr('All') }}</option>
          <option v-for="b in lines" :key="b" :value="b">{{ b }}</option>
        </select>
      </label>
      <label class="gb-grow"><small>{{ tr('Account') }}</small>
        <span class="gb-search"><span class="fa fa-search" aria-hidden="true"></span><input v-model="q" class="gb-in" :placeholder="tr('Code or name')"></span>
      </label>
      <label class="gb-check"><input v-model="hideZero" type="checkbox"> {{ tr('Hide accounts with no balance') }}</label>
    </div>

    <div class="gb-tiles">
      <div v-for="g in GROUPS" :key="g.key" class="gb-tile" :class="g.cls">
        <div class="gb-ti"><span class="fa" :class="g.icon" aria-hidden="true"></span></div>
        <div><small>{{ tr(g.name) }}</small><b>{{ formatAmount(totalOf(g.key)) }}</b></div>
      </div>
      <div class="gb-tile" :class="balanced ? 'c-navy' : 'c-red'">
        <div class="gb-ti"><span class="fa" :class="balanced ? 'fa-check-circle' : 'fa-exclamation-triangle'" aria-hidden="true"></span></div>
        <div><small>{{ tr('Debits = Credits') }}</small><b>{{ tr(balanced ? 'Balanced' : 'Not balanced') }}</b>
          <em>{{ formatAmount(sumDebit) }} / {{ formatAmount(sumCredit) }}</em></div>
      </div>
    </div>

    <div class="gb-card">
      <div v-if="loading" class="gb-empty">{{ tr('Loading...') }}</div>
      <div v-else-if="!shown.length" class="gb-empty">{{ tr('No balances for this period yet') }}</div>
      <table v-else class="gb-t">
        <thead>
          <tr><th>{{ tr('Account') }}</th><th class="r">{{ tr('Opening') }}</th><th class="r">{{ tr('Debit') }}</th><th class="r">{{ tr('Credit') }}</th>
            <th class="r">{{ tr('Closing') }}</th><th></th></tr>
        </thead>
        <tbody>
          <template v-for="g in grouped" :key="g.key">
            <tr class="gb-g" :class="g.cls"><td colspan="6"><span class="fa" :class="g.icon" aria-hidden="true"></span>{{ tr(g.name) }}</td></tr>
            <tr v-for="r in g.rows" :key="r.accountCombinationId" class="gb-row" :title="r.combination" @click="ledger(r)">
              <td><b>{{ r.accountCode }}</b> · {{ r.accountName }}<div v-if="r.businessLineCode" class="gb-sub">{{ tr('Business line') }} {{ r.businessLineCode }}</div></td>
              <td class="r">{{ formatAmount(natural(r, r.opening)) }}</td>
              <td class="r">{{ formatAmount(r.debit) }}</td>
              <td class="r">{{ formatAmount(r.credit) }}</td>
              <td class="r"><b>{{ formatAmount(natural(r, r.closing)) }}</b></td>
              <td class="r gb-drill"><span class="fa fa-search-plus" :title="tr('Account ledger')"></span></td>
            </tr>
          </template>
          <tr class="gb-tot"><td>{{ tr('Total') }}</td><td></td><td class="r">{{ formatAmount(sumDebit) }}</td><td class="r">{{ formatAmount(sumCredit) }}</td><td></td><td></td></tr>
        </tbody>
      </table>
    </div>
    <div class="gb-note"><span class="fa fa-info-circle" aria-hidden="true"></span>
      {{ tr('Assets and expenses show debit balances, liabilities, equity and income credit balances; a minus sign is a balance the other way.') }}</div>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import { computed, onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import { useFeedback } from '@/shared/feedback/useFeedback'
import { tr } from '@/shared/layout/language'
import { formatAmount } from '@/shared/format/money'
import { glBalancesApi, type GlAccountBalances, type GlBalanceRow } from '../api/glBalances.api'

const router = useRouter()
const data = ref<GlAccountBalances | null>(null)
const loading = ref(false)
const error = ref('')
useFeedback({ errors: [error] })
const ledgerId = ref<number | null>(null)
const periodId = ref<number | null>(null)
const line = ref('')
const q = ref('')
const hideZero = ref(true)

/** the account types, in the order of the balance sheet then the income statement; INCOME and REVENUE are one group */
const GROUPS = [
  { key: 'ASSET', name: 'Assets', icon: 'fa-building-o', cls: 'c-navy' },
  { key: 'LIABILITY', name: 'Liabilities', icon: 'fa-credit-card', cls: 'c-amber' },
  { key: 'EQUITY', name: 'Equity', icon: 'fa-university', cls: 'c-brown' },
  { key: 'INCOME', name: 'Income', icon: 'fa-line-chart', cls: 'c-teal' },
  { key: 'EXPENSE', name: 'Expenses', icon: 'fa-pie-chart', cls: 'c-slate' }
]
const groupOf = (r: GlBalanceRow) => {
  const t = (r.accountType || '').toUpperCase()
  return t === 'REVENUE' ? 'INCOME' : GROUPS.some((g) => g.key === t) ? t : 'OTHER'
}
/** a balance in its account's normal direction: credit-normal accounts show Cr - Dr */
const natural = (r: GlBalanceRow, v: number) => ((r.normalBalance || '').toUpperCase() === 'CR' && v !== 0 ? -v : v)

const periods = computed(() => (data.value?.periods ?? []).filter((p) => p.ledgerId === ledgerId.value))
const lines = computed(() => [...new Set((data.value?.rows ?? []).map((r) => r.businessLineCode).filter((x): x is string => !!x))].sort())
const shown = computed(() => {
  const s = q.value.trim().toLowerCase()
  return (data.value?.rows ?? []).filter((r) => (!line.value || r.businessLineCode === line.value)
    && (!s || r.accountCode.toLowerCase().includes(s) || r.accountName.toLowerCase().includes(s))
    && (!hideZero.value || r.opening !== 0 || r.debit !== 0 || r.credit !== 0 || r.closing !== 0))
})
const grouped = computed(() => [...GROUPS, { key: 'OTHER', name: 'Other', icon: 'fa-folder-o', cls: 'c-slate' }]
  .map((g) => ({ ...g, rows: shown.value.filter((r) => groupOf(r) === g.key) })).filter((g) => g.rows.length))
const totalOf = (key: string) => Math.round(shown.value.filter((r) => groupOf(r) === key).reduce((t, r) => t + natural(r, r.closing), 0) * 100) / 100
const sumDebit = computed(() => Math.round(shown.value.reduce((t, r) => t + r.debit, 0) * 100) / 100)
const sumCredit = computed(() => Math.round(shown.value.reduce((t, r) => t + r.credit, 0) * 100) / 100)
const balanced = computed(() => Math.abs(sumDebit.value - sumCredit.value) < 0.005)

async function load(id?: number | null) {
  loading.value = true
  try {
    data.value = await glBalancesApi.get(id)
    periodId.value = data.value.ledgerPeriodId
    ledgerId.value = data.value.periods.find((p) => p.ledgerPeriodId === periodId.value)?.ledgerId ?? data.value.ledgers[0]?.ledgerId ?? null
  } catch (e) {
    error.value = e instanceof Error ? e.message : String(e)
  } finally {
    loading.value = false
  }
}

/** another ledger: its latest period */
function pickLedger() {
  const p = periods.value[0]
  if (p) void load(p.ledgerPeriodId)
}

/** the account's ledger, searched by its code */
function ledger(r: GlBalanceRow) {
  void router.push({ name: 'gl-account-ledger', query: { q: r.accountCode } })
}

onMounted(() => load())
</script>

<style scoped>
.gb { --navy: #2b4c7e; --ink: #10223a; --ink2: #5b6b7a; --line: #e3e9ef; padding: 22px 28px 40px; color: var(--ink); }
.gb-head { display: flex; gap: 14px; align-items: center; margin-bottom: 16px; }
.gb-head h1 { margin: 0; font-size: 26px; font-weight: 800; }
.gb-head p { margin: 2px 0 0; color: var(--ink2); }
.gb-hi { width: 50px; height: 50px; border-radius: 14px; background: #eef2f8; color: var(--navy); display: flex; align-items: center; justify-content: center; font-size: 21px; }
.gb-card { background: #fff; border: 1px solid var(--line); border-radius: 14px; overflow: hidden; }
.gb-filters { display: flex; gap: 14px; align-items: flex-end; padding: 14px 16px; margin-bottom: 14px; flex-wrap: wrap; overflow: visible; }
.gb-filters small { display: block; font-size: 12.5px; color: var(--ink2); font-weight: 600; margin-bottom: 4px; }
.gb-in { border: 1px solid #d9e1ea; border-radius: 10px; padding: 8px 11px; font: inherit; background: #fff; color: var(--ink); min-width: 170px; width: 100%; }
.gb-grow { flex: 1; min-width: 200px; }
.gb-search { position: relative; display: block; }
.gb-search .fa { position: absolute; left: 12px; top: 50%; transform: translateY(-50%); color: var(--ink2); }
.gb-search .gb-in { padding-left: 34px; }
.gb-check { display: flex; gap: 8px; align-items: center; padding-bottom: 9px; font-size: 13.5px; white-space: nowrap; }
.gb-tiles { display: grid; grid-template-columns: repeat(6, minmax(0, 1fr)); gap: 12px; margin-bottom: 14px; }
.gb-tile { background: #fff; border: 1px solid var(--line); border-radius: 14px; padding: 13px 14px; display: flex; gap: 12px; align-items: center; }
.gb-tile small { display: block; font-size: 13px; color: var(--ink2); }
.gb-tile b { display: block; font-size: 19px; font-weight: 800; }
.gb-tile em { display: block; font-style: normal; font-size: 12px; color: var(--ink2); }
.gb-ti { flex: none; width: 40px; height: 40px; border-radius: 11px; display: flex; align-items: center; justify-content: center; font-size: 16px; }
.c-navy .gb-ti, tr.gb-g.c-navy td { background: #eef2f8; color: #2b4c7e; }
.c-amber .gb-ti, tr.gb-g.c-amber td { background: #fdf3e1; color: #c27a12; }
.c-brown .gb-ti, tr.gb-g.c-brown td { background: #f6eee6; color: #9a5b13; }
.c-teal .gb-ti, tr.gb-g.c-teal td { background: #e3f1f1; color: #0f6e6e; }
.c-slate .gb-ti, tr.gb-g.c-slate td { background: #eef1f4; color: #5b6b7a; }
.c-red .gb-ti { background: #fbe9e7; color: #b4231a; }
.c-red b { color: #b4231a; }
.gb-t { width: 100%; border-collapse: collapse; font-size: 14px; }
.gb-t th { padding: 10px 14px; font-size: 11.5px; letter-spacing: .6px; color: var(--ink2); text-transform: uppercase; text-align: left; border-bottom: 1px solid #d9e1ea; }
.gb-t td { padding: 10px 14px; border-bottom: 1px solid #edf1f5; }
.gb-t .r { text-align: right; }
tr.gb-g td { font-weight: 800; font-size: 13.5px; padding: 9px 14px; }
tr.gb-g .fa { margin-inline-end: 8px; }
tr.gb-row { cursor: pointer; }
tr.gb-row:hover td { background: #f7f9fb; }
.gb-sub { font-size: 12px; color: var(--ink2); }
.gb-drill { color: var(--navy); }
tr.gb-tot td { font-weight: 800; border-bottom: 0; padding: 12px 14px; }
.gb-empty { padding: 34px; text-align: center; color: var(--ink2); }
.gb-note { margin-top: 12px; border: 1px dashed #d9e1ea; border-radius: 12px; padding: 10px 14px; font-size: 13px; color: var(--ink2); }
@media (max-width: 1100px) { .gb-tiles { grid-template-columns: repeat(3, minmax(0, 1fr)); } }
</style>
