<template>
  <!-- Supplier payment's source of funds (Ahmed, 13 Dec 2026; bank limits 19 Dec 2026): a bank limit, paid from the limit's account and taken from
       its tranches (oldest first unless changed), checked against each tranche, the limit, the business line's share and the account balance;
       or our own funds, one of our current accounts with no limit checks. The default comes from Consumer Finance Settings. After payment: the
       source, the account that paid it, the tranches and the GL entry. In the CAPITRA form style (Preview 45). -->
  <section class="cfl-box cff fx fs2">
    <h3>{{ tr('Source of funds') }}
      <span v-if="!view" class="cff-head">{{ tr('Net to pay') }} <b>{{ money(net) }}</b></span>
    </h3>

    <!-- after payment: where the money came from -->
    <table v-if="view" class="fx-table cff-table">
      <thead><tr><th>{{ tr('Source') }}</th><th class="fx-r">{{ tr('Amount') }}</th><th>{{ tr('Paid from') }}</th><th>{{ tr('GL Tran Set ID') }}</th></tr></thead>
      <tbody>
        <tr v-for="(l, i) in funding.lines" :key="i">
          <td>{{ tr(l.sourceTypeCode === 'BANK' ? 'Bank limit' : 'Our own funds') }}<template v-if="l.facilityRef"> · {{ l.facilityRef }}</template>
            <span v-if="l.splits?.length" class="cff-sub">{{ l.splits.map((s) => `${s.trancheName} ${money(s.amount)}`).join(' · ') }}</span></td>
          <td class="fx-r">{{ money(l.amount) }}</td>
          <td>{{ l.bankName ?? '' }}{{ l.accountNo ? ` · ${l.accountNo}` : '—' }}<span v-if="l.purpose" class="cff-sub">{{ l.purpose }}</span></td>
          <td><span v-if="l.glTranSetId" class="fc-ref">{{ l.glTranSetId }}</span><template v-else>—</template></td>
        </tr>
        <tr v-if="!funding.lines.length"><td colspan="4">{{ tr('Paid before sources of funds were recorded: our own funds.') }}</td></tr>
      </tbody>
    </table>

    <template v-else>
      <div class="cff-modes" role="radiogroup" :aria-label="tr('How the supplier is paid')">
        <button v-for="m in MODES" :key="m.key" type="button" role="radio" class="cff-mode" :class="{ on: mode === m.key }" :aria-checked="mode === m.key"
                @click="mode = m.key">
          <span class="cff-radio" aria-hidden="true"></span>
          <span><span class="cff-mt">{{ tr(m.label) }}</span><small>{{ tr(m.hint) }}</small></span>
        </button>
      </div>

      <!-- a bank limit -->
      <div v-if="mode === 'BANK'" class="cff-pad">
        <div v-if="saved?.approvalStatus === 'PENDING'" class="cff-bar warn">
          {{ tr('Going above the rule is waiting for approval') }}<template v-if="saved.approvalWith"> · {{ tr('with') }} {{ saved.approvalWith }}</template>.
          {{ tr('Accept again once it is approved.') }}</div>
        <div v-else-if="saved?.approvalStatus === 'APPROVED'" class="cff-bar plain">{{ tr('Going above the rule is approved. Accept to pay the supplier.') }}</div>

        <label class="fc-field"><span>{{ tr('Bank limit') }}<b> *</b></span>
          <select v-model="facilityId" class="fx-select" @change="propose">
            <option :value="null">{{ tr('- Select -') }}</option>
            <option v-for="l in funding.limits" :key="l.facilityId" :value="l.facilityId" :disabled="!!l.unavailable">
              {{ l.facilityRef }} · {{ l.bankName }} · {{ money(l.available) }} {{ tr('left') }}{{ l.unavailable ? ` — ${tr(l.unavailable)}` : '' }}</option>
          </select>
          <small v-if="!funding.limits.length">{{ tr('No bank limit in this currency. Add one in Treasury › Banks.') }}</small></label>

        <template v-if="limit">
          <dl class="cff-facts">
            <div><dt>{{ tr('Paid from account') }}</dt><dd>{{ limit.accountNo ? `No. ${limit.accountNo}` : '—' }}<span v-if="limit.accountName">{{ limit.accountName }}</span></dd></div>
            <div><dt>{{ tr('Account balance') }}</dt><dd :class="{ bad: limit.accountBalance + 0.005 < net }">{{ money(limit.accountBalance) }}</dd></div>
            <div><dt>{{ tr('Business line share') }}</dt><dd>{{ limit.lineText ?? tr('Open to every product') }}</dd></div>
            <div><dt>{{ tr('Payment above the share') }}</dt><dd>{{ limit.lineBreachCode ? tr(limit.lineBreachCode === 'OVERRIDE' ? 'Allowed with approval' : 'Not allowed') : '—' }}</dd></div>
          </dl>

          <div class="fs-group cff-gt">{{ tr('From each tranche') }}</div>
          <table class="cff-tr">
            <thead><tr><th>{{ tr('Tranche') }}</th><th>{{ tr('Received') }}</th><th class="r">{{ tr('Left') }}</th><th class="r">{{ tr('From this tranche') }}</th></tr></thead>
            <tbody>
              <tr v-for="t in limit.tranches" :key="t.trancheId">
                <td>{{ t.trancheName }}</td><td>{{ t.receivedDate ? day(t.receivedDate) : '—' }}</td><td class="r">{{ money(t.available) }}</td>
                <td class="r"><input v-model.number="split[t.trancheId]" type="number" min="0" step="0.01" class="fx-search cff-amt" :class="{ bad: (split[t.trancheId] ?? 0) > t.available + 0.005 }"
                  :disabled="t.available <= 0 && !split[t.trancheId]"></td>
              </tr>
            </tbody>
            <tfoot><tr><td colspan="3">
              <button type="button" class="fx-btn fx-btn--sm" @click="propose"><span class="fa fa-sort-amount-asc" aria-hidden="true"></span>{{ tr('Oldest first') }}</button>
              <small>{{ tr('Proposed oldest tranche first; you can change the amounts.') }}</small></td>
              <td class="r" :class="{ bad: Math.abs(splitTotal - net) > 0.005 }">{{ money(splitTotal) }}</td></tr></tfoot>
          </table>
          <p v-if="Math.abs(splitTotal - net) > 0.005" class="cff-msg bad">{{ tr('The tranches must add up to the net to pay.') }} {{ money(net) }}</p>
          <p v-else-if="aboveShare && limit.lineBreachCode === 'OVERRIDE' && saved?.approvalStatus !== 'APPROVED' && saved?.approvalStatus !== 'PENDING'" class="cff-msg warn">
            {{ tr('This payment goes above the business line share.') }} {{ money(limit.lineAvailable ?? 0) }} {{ tr('left') }}. {{ tr('Accept sends it for approval; the approver attaches the approval document.') }}</p>
          <p v-else-if="aboveShare && limit.lineBreachCode === 'BLOCK'" class="cff-msg bad">
            {{ tr('This payment goes above the business line share.') }} {{ money(limit.lineAvailable ?? 0) }} {{ tr('left') }}. {{ tr('The rule blocks it.') }}</p>
          <p class="cff-gl">{{ tr('GL') }}: {{ tr('Dr') }} {{ tr('supplier payable') }} · {{ tr('Cr') }} {{ limit.accountGlCode ?? '—' }} — {{ tr("one entry; the account's balance goes down.") }}</p>
        </template>
      </div>

      <!-- our own funds -->
      <div v-else class="cff-pad">
        <div class="c3-grid cff-two">
          <label class="fc-field"><span>{{ tr('Bank') }}<b> *</b></span>
            <select v-model="bankId" class="fx-select" @change="accountId = null">
              <option :value="null">{{ tr('- Select -') }}</option>
              <option v-for="b in banks" :key="b.id" :value="b.id">{{ b.name }}</option>
            </select></label>
          <label class="fc-field"><span>{{ tr('Current account') }}<b> *</b></span>
            <select v-model="accountId" class="fx-select" :disabled="bankId == null">
              <option :value="null">{{ tr('- Select -') }}</option>
              <option v-for="a in bankAccounts" :key="a.accountId" :value="a.accountId" :title="a.purpose ?? undefined">
                {{ a.accountNo }}{{ a.purpose ? ` · ${a.purpose}` : '' }}</option>
            </select></label>
        </div>
        <dl v-if="account" class="cff-facts">
          <div><dt>{{ tr('Account') }}</dt><dd>{{ account.bankName }} · {{ account.accountNo }}<span v-if="account.purpose">{{ account.purpose }}</span></dd></div>
          <div><dt>{{ tr('Balance now') }}</dt><dd>{{ money(account.balance) }}</dd></div>
          <div><dt>{{ tr('Paid now') }}</dt><dd>{{ money(net) }}</dd></div>
          <div><dt>{{ tr('Balance after') }}</dt><dd :class="{ bad: short }">{{ money(account.balance - net) }}</dd></div>
        </dl>
        <p v-if="account" class="cff-gl">{{ tr('GL') }}: {{ tr('Dr') }} {{ tr('supplier payable') }} · {{ tr('Cr') }} {{ account.glCode ?? '—' }} {{ account.glName ?? '' }}
          — {{ tr("one entry; the account's balance goes down.") }}</p>
      </div>
      <p v-if="error" class="cff-msg bad cff-padx">{{ tr(error) }}</p>
    </template>
  </section>
</template>

<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import '@/shared/styles/form-style.css'
import { formatAmount } from '@/shared/format/money'
import { tr } from '@/shared/layout/language'
import type { CfFunding } from '../api/loans.api'

const props = defineProps<{ loanId: number; funding: CfFunding; net: number; view?: boolean; error?: string | null }>()

type Mode = 'BANK' | 'OWN_FUNDS'
const MODES: { key: Mode; label: string; hint: string }[] = [
  { key: 'BANK', label: 'Bank limit', hint: "Paid from the limit's account, taken from its tranches; checked against the limit's rules" },
  { key: 'OWN_FUNDS', label: 'Our own funds', hint: 'One of our current accounts; no limit checks' },
]
const mode = ref<Mode>('OWN_FUNDS')
const bankId = ref<number | null>(null)
const accountId = ref<number | null>(null)
const facilityId = ref<number | null>(null)
const split = ref<Record<number, number>>({})

const saved = computed(() => props.funding.lines.find((l) => l.statusCode === 'RESERVED') ?? null)
const banks = computed(() => {
  const seen = new Map<number, string>()
  for (const a of props.funding.accounts) seen.set(a.bankId, a.bankName)
  return [...seen].map(([id, name]) => ({ id, name }))
})
const bankAccounts = computed(() => props.funding.accounts.filter((a) => a.bankId === bankId.value))
const account = computed(() => props.funding.accounts.find((a) => a.accountId === accountId.value) ?? null)
const short = computed(() => !!account.value && account.value.balance + 0.005 < props.net)
const limit = computed(() => props.funding.limits.find((l) => l.facilityId === facilityId.value) ?? null)
const splitTotal = computed(() => Object.values(split.value).reduce((s, v) => s + (Number(v) || 0), 0))
const aboveShare = computed(() => !!limit.value && limit.value.lineAvailable != null && props.net > limit.value.lineAvailable + 0.005)

/** the screen's proposal: the oldest tranche first, then the next, until the net is covered */
function propose() {
  const out: Record<number, number> = {}
  let left = Math.round(props.net * 100) / 100
  for (const t of limit.value?.tranches ?? []) {
    const take = Math.max(0, Math.min(t.available, left))
    out[t.trancheId] = Math.round(take * 100) / 100
    left -= take
  }
  split.value = out
}

// what was chosen before (the step saved again), else the default of Consumer Finance Settings
watch(() => props.funding, (f) => {
  const chosen = f.lines.find((l) => l.statusCode === 'RESERVED')
  mode.value = chosen ? chosen.sourceTypeCode : f.defaultSource ?? 'OWN_FUNDS'
  accountId.value = chosen?.sourceTypeCode === 'OWN_FUNDS' ? chosen.accountId : null
  bankId.value = f.accounts.find((a) => a.accountId === accountId.value)?.bankId ?? null
  facilityId.value = chosen?.sourceTypeCode === 'BANK' ? chosen.facilityId : f.limits.filter((l) => !l.unavailable).length === 1 ? f.limits.find((l) => !l.unavailable)!.facilityId : null
  if (chosen?.splits?.length) {
    const out: Record<number, number> = {}
    for (const t of limit.value?.tranches ?? []) out[t.trancheId] = 0
    for (const s of chosen.splits) out[s.trancheId] = s.amount
    split.value = out
  } else propose()
}, { immediate: true })
// the net changes with the commission: the proposal follows it
watch(() => props.net, () => { if (mode.value === 'BANK') propose() })

const money = (n: number) => formatAmount(Math.round(n * 100) / 100)
const day = (d: string) => new Date(d + 'T00:00:00').toLocaleDateString('en-GB', { day: '2-digit', month: 'short', year: 'numeric' })

defineExpose({
  /** the source sent with Accept: a bank limit and its tranches, or our own funds and the account, for the whole net */
  lines: () => {
    const amount = Math.round(props.net * 100) / 100
    if (mode.value === 'BANK')
      return facilityId.value == null ? [] : [{ sourceTypeCode: 'BANK' as const, accountId: null, amount, facilityId: facilityId.value,
        splits: Object.entries(split.value).map(([id, v]) => ({ trancheId: Number(id), amount: Number(v) || 0 })).filter((s) => s.amount > 0) }]
    return accountId.value == null ? [] : [{ sourceTypeCode: 'OWN_FUNDS' as const, accountId: accountId.value, amount }]
  },
})
</script>

<style scoped>
.cff { margin-top: 16px; font-size: 15px; color: #10223a; }
.cff h3 { display: flex; align-items: center; gap: 12px; }
.cff-head { margin-inline-start: auto; display: inline-flex; align-items: center; gap: 8px; text-transform: none; letter-spacing: 0; font-size: 14px; font-weight: 400; color: #5b6b7b; }
.cff-head b { font-size: 16px; font-weight: 600; color: #10223a; }
.cff-modes { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 12px; padding: 14px 16px; }
.cff-mode { display: flex; gap: 12px; align-items: flex-start; padding: 12px 14px; border: 1px solid #cfd8e3; border-radius: 8px; background: #fff; color: #10223a; text-align: start; font: inherit; cursor: pointer; }
.cff-mt { display: block; font-size: 15px; font-weight: 500; }
.cff-mode small { display: block; margin-top: 3px; font-size: 13px; color: #5b6b7b; }
.cff-mode.on { border-color: #2b4c7e; background: #f4f7fb; box-shadow: 0 0 0 3px rgba(43, 76, 126, 0.12); }
.cff-radio { flex: none; width: 18px; height: 18px; margin-top: 2px; border-radius: 50%; border: 1px solid #8796a2; }
.cff-mode.on .cff-radio { border: 5px solid #2b4c7e; }
.cff-pad { padding: 0 16px 14px; display: grid; gap: 14px; }
.cff-padx { margin: 0 16px 14px; }
.cff-two { grid-template-columns: repeat(2, minmax(0, 1fr)); }
.cff-facts { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 12px 18px; margin: 0; }
.cff-facts dt { font-size: 13px; color: #5b6b7b; }
.cff-facts dd { margin: 3px 0 0; font-size: 15px; }
.cff-facts dd span { display: block; font-size: 13px; color: #5b6b7b; }
.cff-facts dd.bad { color: #c0392b; }
.cff-gt { margin: 2px 0 -6px; }
.cff-tr { width: 100%; border-collapse: collapse; font-size: 14.5px; }
.cff-tr th { text-align: start; font-weight: 400; font-size: 13px; color: #5b6b7b; padding: 6px 8px; border-bottom: 1px solid #eef1f4; }
.cff-tr td { padding: 6px 8px; border-bottom: 1px solid #f1f3f5; }
.cff-tr .r { text-align: end; }
.cff-tr tfoot td { border-bottom: 0; padding-top: 10px; }
.cff-tr tfoot small { margin-inline-start: 10px; color: #7a8794; font-size: 12.5px; }
.cff-tr td.bad { color: #c0392b; }
.cff-amt.cff-amt { width: 150px; min-width: 0; flex: none; text-align: end; }
.cff-amt.bad { border-color: #c0392b; }
.cff-bar { padding: 10px 14px; border-radius: 8px; font-size: 14px; }
.cff-bar.warn { background: #fff1e6; border: 1px solid #f6c79f; color: #b4560c; }
.cff-bar.plain { background: #f1f3f5; border: 1px solid #d5dde5; color: #34495e; }
.cff-msg { margin: 0; padding: 10px 14px; border-radius: 8px; font-size: 14px; }
.cff-msg.warn { background: #fff1e6; border: 1px solid #f6c79f; color: #b4560c; }
.cff-msg.bad { background: #fdecea; border: 1px solid #f2b8b0; color: #c0392b; }
.cff-gl { margin: 0; font-size: 13px; color: #5b6b7b; }
.cff-table { margin: 0; font-size: 15px; }
.cff-table td { vertical-align: middle; }
.cff-sub { display: block; font-size: 13px; color: #5b6b7b; }
@media (max-width: 800px) { .cff-two, .cff-modes, .cff-facts { grid-template-columns: 1fr; } }
</style>
