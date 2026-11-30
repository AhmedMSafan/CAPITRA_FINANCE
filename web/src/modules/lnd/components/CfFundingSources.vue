<template>
  <!-- Supplier payment's source of funds (Ahmed, 30 Nov 2026), factoring's Treasury Disburse on the step: own capital and every bank
       sublimit with what is available and why it can or cannot be used; the bank rules for this finance (Block refuses, Override needs
       a reason and a second user, Warn only warns); after payment, where each part came from and the account that paid it. -->
  <section class="cfl-box cff">
    <h3>{{ tr('Source of funds') }}
      <small v-if="!view">{{ tr('Net to pay') }} <b>{{ money(net) }}</b> · {{ tr('Remaining') }} <b :class="{ 'cff-bad': Math.abs(remaining) > 0.005 }">{{ money(remaining) }}</b></small>
      <button v-if="!view" type="button" class="fx-btn fx-btn--sm" @click="clearAll"><span class="fa fa-eraser" aria-hidden="true"></span>{{ tr('Clear') }}</button>
      <button v-if="!view" type="button" class="fx-btn fx-btn--sm fx-btn--teal" @click="suggest"><span class="fa fa-magic" aria-hidden="true"></span>{{ tr('Suggest') }}</button>
    </h3>

    <!-- after payment: where the money came from -->
    <table v-if="view" class="fx-table cff-table">
      <thead><tr><th>{{ tr('Source') }}</th><th class="fx-r">{{ tr('Amount') }}</th><th>{{ tr('Paid from') }}</th><th>{{ tr('GL Tran Set ID') }}</th></tr></thead>
      <tbody>
        <tr v-for="l in funding.lines" :key="l.sourceKey">
          <td><b>{{ l.sourceTypeCode === 'BANK' ? l.sublimitName : tr('Own capital') }}</b>
            <small v-if="l.sourceTypeCode === 'BANK'" class="cff-sub">{{ l.bankName }} › {{ l.facilityRef }} › {{ l.trancheName }}</small></td>
          <td class="fx-r"><b>{{ money(l.amount) }}</b></td>
          <td>{{ l.accountBankName ?? '' }} {{ l.accountRef ?? '—' }}</td>
          <td><b v-if="l.glTranSetId" class="fc-ref">{{ l.glTranSetId }}</b><template v-else>—</template></td>
        </tr>
        <tr v-if="!funding.lines.length"><td colspan="4" class="cff-sub">{{ tr('Paid before sources of funds were recorded: own capital.') }}</td></tr>
      </tbody>
    </table>

    <template v-else>
      <table class="fx-table cff-table">
        <thead><tr><th>{{ tr('Source') }}</th><th class="fx-r">{{ tr('Available') }}</th><th>{{ tr('Bank rules') }}</th><th class="fx-r cff-amt-h">{{ tr('Amount') }}</th></tr></thead>
        <tbody>
          <tr v-for="s in funding.sources" :key="s.sourceKey" :class="{ 'cff-off': !!s.unavailable && !amounts[s.sourceKey] }">
            <td>
              <b>{{ s.sublimitId ? s.sublimitName : tr('Own capital') }}</b>
              <small v-if="s.sublimitId" class="cff-sub">{{ s.bankName }} › {{ s.facilityRef }} › {{ s.trancheName }}</small>
              <small v-else class="cff-sub">{{ tr('Our own money; no bank rules apply') }}</small>
              <small v-if="s.unavailable" class="cff-why cff-why--no"><span class="fa fa-ban" aria-hidden="true"></span>{{ tr('Cannot be used') }}: {{ tr(s.unavailable) }}</small>
              <small v-else-if="s.fit" class="cff-why"><span class="fa fa-check" aria-hidden="true"></span>{{ tr(s.fit) }}</small>
            </td>
            <td class="fx-r">{{ s.available === null ? '—' : money(s.available) }}</td>
            <td>
              <span v-if="rulesOf(s).length" class="fx-chip" :class="chip(worst(s))">{{ tr(badge(worst(s))) }}</span>
              <span v-else-if="s.sublimitId" class="cff-sub">{{ tr('No rules') }}</span>
            </td>
            <td class="fx-r">
              <span v-if="!s.unavailable || amounts[s.sourceKey]" class="cff-amt">
                <input v-model.number="amounts[s.sourceKey]" type="number" min="0" step="0.01" class="fx-search" :aria-label="tr('Amount')">
                <button v-if="!s.unavailable" type="button" class="fx-btn fx-btn--sm" :title="tr('Fill with the most this line allows')" @click="fillMax(s)">{{ tr('Max') }}</button>
              </span>
            </td>
          </tr>
        </tbody>
      </table>
      <small v-if="error" class="cfl-err cff-pad">{{ tr(error) }}</small>

      <div v-if="funding.rules.length" class="cff-rules">
        <div v-for="r in funding.rules" :key="r.ruleId" class="cff-rule" :class="'cff-rule--' + level(r)">
          <span class="fx-chip" :class="chip(level(r))">{{ tr(badge(level(r))) }}</span>
          <span><b>{{ r.bankName }}</b> · {{ r.label }}<small class="cff-sub">{{ r.detail }}<template v-if="r.limitAbove !== null"> · {{ tr('this finance may take up to') }} {{ money(r.limitAbove) }}, {{ tr('chosen') }} {{ money(covered(r)) }}</template></small></span>
        </div>
      </div>

      <label v-if="needsOverride" class="cff-override">
        <span>{{ tr('Why the bank rule is overridden') }} *</span>
        <input v-model="reason" class="fx-search" maxlength="500" :placeholder="tr('A second user approves it before the supplier is paid')">
      </label>
    </template>

    <p v-if="funding.status === 'RESERVED' && funding.overrideRequestedBy && !funding.overrideApprovedBy" class="cff-wait">
      <span class="fa fa-hourglass-half" aria-hidden="true"></span>
      {{ tr('Override waiting for a second user') }}: {{ funding.overrideReason }} ({{ funding.overrideRequestedBy }})
      <button v-if="funding.canApproveOverride" type="button" class="fx-btn fx-btn--sm fx-btn--teal" :disabled="busy" @click="approve">{{ tr('Approve override') }}</button>
      <small v-else-if="funding.approveBlockedReason">{{ tr(funding.approveBlockedReason) }}</small>
    </p>
    <p v-else-if="funding.overrideApprovedBy && funding.status !== 'EXECUTED'" class="cfl-note"><span class="fa fa-check" aria-hidden="true"></span>{{ tr('Override approved by') }} {{ funding.overrideApprovedBy }}.</p>
  </section>
</template>

<script setup lang="ts">
import { computed, reactive, ref, watch } from 'vue'
import { showError } from '@/shared/feedback/feedback'
import { formatAmount } from '@/shared/format/money'
import { tr } from '@/shared/layout/language'
import type { TrsDisburseRule, TrsDisburseSource } from '@/modules/trs/api/trsDisburse.api'
import { loansApi, type CfFunding } from '../api/loans.api'

const props = defineProps<{ loanId: number; funding: CfFunding; net: number; view?: boolean; error?: string | null }>()
const emit = defineEmits<{ changed: [] }>()

const amounts = reactive<Record<string, number | string>>({})
const reason = ref('')
const busy = ref(false)
watch(() => props.funding, (f) => {
  for (const k of Object.keys(amounts)) delete amounts[k]
  for (const s of f.sources) amounts[s.sourceKey] = s.amount || 0
  reason.value = f.overrideReason ?? ''
}, { immediate: true })

const money = (n: number) => formatAmount(Math.round(n * 100) / 100)
const amt = (key: string) => { const v = Number(amounts[key]); return Number.isFinite(v) && v > 0 ? Math.round(v * 100) / 100 : 0 }
const total = computed(() => props.funding.sources.reduce((a, s) => a + amt(s.sourceKey), 0))
const remaining = computed(() => Math.round((props.net - total.value) * 100) / 100)

const rulesOf = (s: TrsDisburseSource) => props.funding.rules.filter((r) => s.ruleIds.includes(r.ruleId))
const covered = (r: TrsDisburseRule) => props.funding.sources.filter((s) => s.ruleIds.includes(r.ruleId)).reduce((a, s) => a + amt(s.sourceKey), 0)
type Level = 'ok' | 'warn' | 'override' | 'block'
function level(r: TrsDisburseRule): Level {
  const c = covered(r)
  if (r.limitAbove !== null && c > r.limitAbove + 0.005) return r.breachActionCode === 'BLOCK' ? 'block' : r.breachActionCode === 'OVERRIDE' ? 'override' : 'warn'
  if (r.warnAbove !== null && c > r.warnAbove + 0.005) return 'warn'
  return 'ok'
}
const ORDER: Level[] = ['ok', 'warn', 'override', 'block']
const worst = (s: TrsDisburseSource): Level => rulesOf(s).map(level).reduce((a, b) => (ORDER.indexOf(b) > ORDER.indexOf(a) ? b : a), 'ok' as Level)
const chip = (l: Level) => (l === 'block' ? 'fx-chip--bad' : l === 'override' || l === 'warn' ? 'fx-chip--warn' : 'fx-chip--ok')
const badge = (l: Level) => (l === 'block' ? 'Blocked' : l === 'override' ? 'Needs override' : l === 'warn' ? 'Warning' : 'Within rules')
const needsOverride = computed(() => props.funding.rules.some((r) => level(r) === 'override'))

/** The most a line may take: what it has left, what is still to pay, and every blocking rule over it. */
function maxFor(s: TrsDisburseSource) {
  let m = remaining.value + amt(s.sourceKey)
  if (s.available !== null) m = Math.min(m, s.available)
  for (const r of rulesOf(s)) if (r.breachActionCode === 'BLOCK' && r.limitAbove !== null) m = Math.min(m, r.limitAbove - covered(r) + amt(s.sourceKey))
  return Math.max(0, Math.floor(m * 100 + 1e-6) / 100)
}
function fillMax(s: TrsDisburseSource) { amounts[s.sourceKey] = maxFor(s) }
function clearAll() { for (const s of props.funding.sources) amounts[s.sourceKey] = 0 }
/** As factoring (setting TRS.SUGGEST_ORDER): bank lines first, most available first, own capital with the rest; or own capital for all of it. */
function suggest() {
  clearAll()
  const own = props.funding.sources.find((s) => !s.sublimitId)
  const fillOwn = () => { if (own && remaining.value > 0.005) amounts[own.sourceKey] = remaining.value }
  if (props.funding.suggestOrder === 'OWN_FIRST') fillOwn()
  const banks = props.funding.sources.filter((s) => s.sublimitId && !s.unavailable).sort((a, b) => (b.available ?? 0) - (a.available ?? 0))
  for (const s of banks) if (remaining.value > 0.005) amounts[s.sourceKey] = maxFor(s)
  fillOwn()
}

async function approve() {
  busy.value = true
  try {
    await loansApi.approveCfFundingOverride(props.loanId)
    emit('changed')
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  } finally {
    busy.value = false
  }
}

/** What the step sends when the supplier is paid. */
defineExpose({
  lines: () => props.funding.sources.filter((s) => amt(s.sourceKey) > 0).map((s) => ({ sublimitId: s.sublimitId, amount: amt(s.sourceKey) })),
  reason: () => (reason.value.trim() || null)
})
</script>

<style scoped>
.cff { margin-top: 16px; }
.cff > h3 small b { color: #1d2b36; }
.cff-bad { color: var(--fin-danger, #b42318) !important; }
.cff-table { margin: 0; }
.cff-table td { vertical-align: middle; }
.cff-sub { display: block; font-size: 12.5px; color: #34495a; font-weight: 400; }
.cff-why { display: inline-flex; align-items: center; gap: 5px; margin-top: 3px; font-size: 12.5px; color: #14734F; }
.cff-why--no { color: var(--fin-danger, #b42318); }
.cff-off td { background: #f6f8fa; }
.cff-amt-h { width: 230px; }
.cff-amt { display: inline-flex; gap: 6px; align-items: center; }
.cff-amt .fx-search { width: 150px; height: 32px; text-align: end; }
.cff-pad { padding: 0 14px 10px; }
.cff-rules { display: grid; gap: 6px; padding: 10px 14px; border-top: 1px solid var(--fin-line, #e3e8ec); }
.cff-rule { display: flex; gap: 10px; align-items: flex-start; font-size: 13.5px; color: #1d2b36; }
.cff-override { display: grid; gap: 6px; padding: 10px 14px; border-top: 1px solid var(--fin-line, #e3e8ec); font-size: 13.5px; font-weight: 600; color: #7a4b00; background: #fff8e6; }
.cff-wait { display: flex; flex-wrap: wrap; align-items: center; gap: 10px; margin: 0; padding: 10px 14px; background: #fff8e6; border-top: 1px solid #f0c36d; color: #5a3a00; font-size: 13.5px; }
</style>
