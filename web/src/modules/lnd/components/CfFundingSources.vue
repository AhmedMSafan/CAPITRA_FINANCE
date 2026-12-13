<template>
  <!-- Supplier payment's source of funds (agreed with Ahmed, 13 Dec 2026, sof-preview): own capital or from banks, both paid from one of our
       current accounts, where the money already is (tranches are received into current accounts in Treasury). The whole net is paid from
       the account, within its balance. After payment: the source, the account that paid it and the GL entry. -->
  <section class="cfl-box cff">
    <h3>{{ tr('Source of funds') }}
      <span v-if="!view" class="cff-head">{{ tr('Net to pay') }} <b>{{ money(net) }}</b>
        <span v-if="account" class="cff-rem" :class="{ 'cff-rem--bad': short }">{{ tr(short ? 'Not enough balance' : 'Enough balance') }}</span></span>
    </h3>

    <!-- after payment: where the money came from -->
    <table v-if="view" class="fx-table cff-table">
      <thead><tr><th>{{ tr('Source') }}</th><th class="fx-r">{{ tr('Amount') }}</th><th>{{ tr('Paid from') }}</th><th>{{ tr('GL Tran Set ID') }}</th></tr></thead>
      <tbody>
        <tr v-for="(l, i) in funding.lines" :key="i">
          <td><b>{{ tr(l.sourceTypeCode === 'BANK' ? 'From banks' : 'Own capital') }}</b></td>
          <td class="fx-r"><b>{{ money(l.amount) }}</b></td>
          <td>{{ l.bankName ?? '' }}{{ l.accountNo ? ` · ${l.accountNo}` : '—' }}<span v-if="l.purpose" class="cff-sub">{{ l.purpose }}</span></td>
          <td><b v-if="l.glTranSetId" class="fc-ref">{{ l.glTranSetId }}</b><template v-else>—</template></td>
        </tr>
        <tr v-if="!funding.lines.length"><td colspan="4">{{ tr('Paid before sources of funds were recorded: own capital.') }}</td></tr>
      </tbody>
    </table>

    <template v-else>
      <div class="cff-modes" role="radiogroup" :aria-label="tr('How the supplier is paid')">
        <button v-for="m in MODES" :key="m.key" type="button" role="radio" class="cff-mode" :class="{ on: mode === m.key }" :aria-checked="mode === m.key"
                @click="mode = m.key">
          <span class="cff-radio" aria-hidden="true"></span>
          <span><b>{{ tr(m.label) }}</b><small>{{ tr(m.hint) }}</small></span>
        </button>
      </div>

      <div class="cff-pad">
        <div class="cff-two">
          <label class="cff-f"><span class="cff-lbl">{{ tr('Bank') }} <b class="cff-req">*</b></span>
            <select v-model="bankId" class="fx-select cff-select" @change="accountId = null">
              <option :value="null">{{ tr('- Select -') }}</option>
              <option v-for="b in banks" :key="b.id" :value="b.id">{{ b.name }}</option>
            </select></label>
          <label class="cff-f"><span class="cff-lbl">{{ tr('Current account') }} <b class="cff-req">*</b></span>
            <select v-model="accountId" class="fx-select cff-select" :disabled="bankId == null">
              <option :value="null">{{ tr('- Select -') }}</option>
              <option v-for="a in bankAccounts" :key="a.accountId" :value="a.accountId" :title="a.purpose ?? undefined">
                {{ a.accountNo }}{{ a.purpose ? ` · ${a.purpose}` : '' }}</option>
            </select></label>
        </div>
        <div v-if="account" class="cff-card">
          <div><small>{{ tr('Account') }}</small><b>{{ account.bankName }} · {{ account.accountNo }}</b><span v-if="account.purpose">{{ account.purpose }}</span></div>
          <div><small>{{ tr('Balance now') }}</small><b>{{ money(account.balance) }}</b></div>
          <div><small>{{ tr('Paid now') }}</small><b>{{ money(net) }}</b></div>
          <div><small>{{ tr('Balance after') }}</small><b :class="{ 'cff-no': short }">{{ money(account.balance - net) }}</b></div>
        </div>
        <p v-if="account" class="cff-gl"><b>{{ tr('GL') }}:</b> <b>{{ tr('Dr') }}</b> {{ tr('supplier payable') }} · <b>{{ tr('Cr') }} {{ account.glCode ?? '—' }}</b>
          {{ account.glName ?? '' }} — {{ tr("one entry; the account's balance goes down.") }}</p>
      </div>
      <p v-if="error" class="cfl-err cff-pad">{{ tr(error) }}</p>
    </template>
  </section>
</template>

<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { formatAmount } from '@/shared/format/money'
import { tr } from '@/shared/layout/language'
import type { CfFunding } from '../api/loans.api'

const props = defineProps<{ loanId: number; funding: CfFunding; net: number; view?: boolean; error?: string | null }>()

type Mode = 'OWN_FUNDS' | 'BANK'
const MODES: { key: Mode; label: string; hint: string }[] = [
  { key: 'OWN_FUNDS', label: 'Own capital', hint: 'Our own money in one of our current accounts' },
  { key: 'BANK', label: 'From banks', hint: 'Money already received from a bank tranche into our current account' },
]
const mode = ref<Mode>('OWN_FUNDS')
const bankId = ref<number | null>(null)
const accountId = ref<number | null>(null)

const banks = computed(() => {
  const seen = new Map<number, string>()
  for (const a of props.funding.accounts) seen.set(a.bankId, a.bankName)
  return [...seen].map(([id, name]) => ({ id, name }))
})
const bankAccounts = computed(() => props.funding.accounts.filter((a) => a.bankId === bankId.value))
const account = computed(() => props.funding.accounts.find((a) => a.accountId === accountId.value) ?? null)
const short = computed(() => !!account.value && account.value.balance + 0.005 < props.net)

// what was chosen before (the step saved again), else nothing chosen
watch(() => props.funding, (f) => {
  const chosen = f.lines.find((l) => l.statusCode === 'RESERVED' && l.accountId != null)
  mode.value = chosen?.sourceTypeCode === 'BANK' ? 'BANK' : 'OWN_FUNDS'
  accountId.value = chosen?.accountId ?? null
  bankId.value = f.accounts.find((a) => a.accountId === accountId.value)?.bankId ?? null
}, { immediate: true })

const money = (n: number) => formatAmount(Math.round(n * 100) / 100)

defineExpose({
  /** the source sent with Pay the supplier: own capital or from banks, the account and the whole net */
  lines: () => (accountId.value == null ? [] : [{ sourceTypeCode: mode.value, accountId: accountId.value, amount: Math.round(props.net * 100) / 100 }]),
})
</script>

<style scoped>
.cff { margin-top: 16px; font-size: 15px; color: #1d2b36; }
.cff-head { margin-inline-start: auto; display: inline-flex; align-items: center; gap: 12px; text-transform: none; letter-spacing: 0; font-size: 15px; font-weight: 600; }
.cff-head b { font-size: 16px; }
.cff-rem { padding: 3px 10px; border-radius: 999px; background: #E7F6EF; color: #14734F; font-size: 14px; font-weight: 700; }
.cff-rem--bad { background: #FDECEB; color: #b42318; }
.cff-modes { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 12px; padding: 14px 16px; }
.cff-mode { display: flex; gap: 12px; align-items: flex-start; padding: 14px; border: 2px solid #e3e8ec; border-radius: 12px; background: #fff; color: #1d2b36; text-align: start; font: inherit; cursor: pointer; }
.cff-mode b { display: block; font-size: 16px; }
.cff-mode small { display: block; margin-top: 3px; font-size: 14px; color: #34495a; }
.cff-mode.on { border-color: var(--fin-teal-600, #0f7c86); background: #E6F3F4; }
.cff-radio { flex: none; width: 20px; height: 20px; margin-top: 2px; border-radius: 50%; border: 2px solid #8796a2; }
.cff-mode.on .cff-radio { border: 6px solid var(--fin-teal-600, #0f7c86); }
.cff-pad { padding: 0 16px 14px; }
.cff-two { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 12px; }
@media (max-width: 800px) { .cff-two, .cff-modes { grid-template-columns: 1fr; } }
.cff-f { display: block; min-width: 0; }
.cff-lbl { display: block; margin-bottom: 6px; font-size: 14.5px; font-weight: 700; }
.cff-req { color: #b42318; }
.cff-select { width: 100%; height: 42px; font-size: 15px; }
.cff-card { display: grid; grid-template-columns: 2fr 1fr 1fr 1fr; gap: 14px; margin-top: 12px; padding: 14px 16px; border: 1px solid #d6ebe6; background: #f6faf9; border-radius: 12px; }
.cff-card small { display: block; font-size: 14px; font-weight: 600; color: #34495a; }
.cff-card b { display: block; font-size: 17px; margin-top: 2px; }
.cff-card span { display: block; margin-top: 2px; font-size: 14px; color: #34495a; }
.cff-card .cff-no { color: #b42318; }
.cff-gl { margin: 10px 0 0; font-size: 14px; color: #34495a; }
.cff-gl b { color: #1d2b36; }
.cff-table { margin: 0; font-size: 15px; }
.cff-table td { vertical-align: middle; }
.cff-sub { display: block; font-size: 13.5px; color: #34495a; }
</style>
