<template>
  <!-- Supplier payment's source of funds (Ahmed, 30 Nov 2026), factoring's Treasury limits on the step. First choose how to pay: own
       capital (no bank rules), one bank line (only the lines that can be used, most available first) or a split; only the lines in use
       and the bank rules over them are shown. After payment: where each part came from and the account that paid it. -->
  <section class="cfl-box cff">
    <h3>{{ tr('Source of funds') }}
      <span v-if="!view" class="cff-head">{{ tr('Net to pay') }} <b>{{ money(net) }}</b>
        <span class="cff-rem" :class="{ 'cff-rem--bad': Math.abs(remaining) > 0.005 }">{{ tr('Remaining') }} {{ money(remaining) }}</span></span>
    </h3>

    <!-- after payment: where the money came from -->
    <table v-if="view" class="fx-table cff-table">
      <thead><tr><th>{{ tr('Source') }}</th><th class="fx-r">{{ tr('Amount') }}</th><th>{{ tr('Paid from') }}</th><th>{{ tr('GL Tran Set ID') }}</th></tr></thead>
      <tbody>
        <tr v-for="l in funding.lines" :key="l.sourceKey">
          <td><b>{{ l.sourceTypeCode === 'BANK' ? `${l.bankName} › ${l.facilityRef}` : tr('Own capital') }}</b>
            <span v-if="l.sourceTypeCode === 'BANK'" class="cff-sub">{{ l.trancheName }} · {{ l.sublimitName }}</span></td>
          <td class="fx-r"><b>{{ money(l.amount) }}</b></td>
          <td>{{ l.accountBankName ?? '' }} {{ l.accountRef ?? '—' }}</td>
          <td><b v-if="l.glTranSetId" class="fc-ref">{{ l.glTranSetId }}</b><template v-else>—</template></td>
        </tr>
        <tr v-if="!funding.lines.length"><td colspan="4">{{ tr('Paid before sources of funds were recorded: own capital.') }}</td></tr>
      </tbody>
    </table>

    <template v-else>
      <div class="cff-modes" role="radiogroup" :aria-label="tr('How the supplier is paid')">
        <button v-for="m in MODES" :key="m.key" type="button" role="radio" class="cff-mode" :class="{ on: mode === m.key }" :aria-checked="mode === m.key"
                :disabled="m.key !== 'OWN' && !usable.length" @click="setMode(m.key)">
          <span class="cff-radio" aria-hidden="true"></span>
          <span><b>{{ tr(m.label) }}</b><small>{{ m.key === 'BANK' ? `${usable.length} ${tr(usable.length === 1 ? 'line can be used' : 'lines can be used')}` : tr(m.hint) }}</small></span>
        </button>
      </div>

      <!-- one bank line -->
      <div v-if="mode === 'BANK'" class="cff-pad">
        <label class="cff-lbl" for="cff-line">{{ tr('Bank line') }} <small>({{ tr('only the lines that can be used; most available first') }})</small></label>
        <select id="cff-line" v-model="lineKey" class="fx-select cff-select">
          <option v-for="s in usable" :key="s.sourceKey" :value="s.sourceKey">{{ s.bankName }} › {{ s.facilityRef }} › {{ s.trancheName }} › {{ s.sublimitName }} — {{ tr('available') }} {{ money(s.available ?? 0) }}</option>
        </select>
        <div v-if="line" class="cff-card">
          <div><small>{{ tr('Bank') }} › {{ tr('facility') }}</small><b>{{ line.bankName }} › {{ line.facilityRef }}</b><span>{{ line.trancheName }} · {{ line.sublimitName }}</span></div>
          <div><small>{{ tr('Limit') }}</small><b>{{ money(line.limitAmount ?? 0) }}</b><span>{{ tr('Used') }} {{ money(line.usedAmount ?? 0) }}</span></div>
          <div><small>{{ tr('Available') }}</small><b>{{ money(line.available ?? 0) }}</b><span :class="(line.available ?? 0) + 0.005 < net ? 'cff-no' : 'cff-yes'">
            {{ (line.available ?? 0) + 0.005 < net ? tr('Not enough for this payment: use Split') : tr(line.fit ?? '') }}</span></div>
          <div><small>{{ tr('Drawn now') }}</small><b>{{ money(net) }}</b><span>{{ tr('Available after') }} {{ money((line.available ?? 0) - net) }}</span></div>
        </div>
      </div>

      <!-- split -->
      <template v-if="mode === 'SPLIT'">
        <div class="cff-tools">
          <button type="button" class="fx-btn fx-btn--sm" @click="clearAll"><span class="fa fa-eraser" aria-hidden="true"></span>{{ tr('Clear') }}</button>
          <button type="button" class="fx-btn fx-btn--sm fx-btn--teal" @click="suggest"><span class="fa fa-magic" aria-hidden="true"></span>{{ tr('Suggest') }}</button>
        </div>
        <table class="fx-table cff-table">
          <thead><tr><th>{{ tr('Source') }}</th><th class="fx-r">{{ tr('Available') }}</th><th>{{ tr('Bank rules') }}</th><th class="fx-r cff-amt-h">{{ tr('Amount') }}</th></tr></thead>
          <tbody>
            <tr v-for="s in splitRows" :key="s.sourceKey" :class="{ 'cff-sel': amt(s.sourceKey) > 0 }">
              <td><b>{{ s.sublimitId ? `${s.bankName} › ${s.facilityRef}` : tr('Own capital') }}</b>
                <span class="cff-sub">{{ s.sublimitId ? `${s.trancheName} · ${s.sublimitName}` : tr('Our money; no bank rules') }}</span></td>
              <td class="fx-r">{{ s.available === null ? '—' : money(s.available) }}</td>
              <td><span v-if="s.sublimitId" class="fx-chip" :class="chip(worst(s))">{{ tr(rulesOf(s).length ? badge(worst(s)) : 'No rules') }}</span></td>
              <td class="fx-r"><span class="cff-amt">
                <input v-model.number="amounts[s.sourceKey]" type="number" min="0" step="0.01" class="fx-search" :aria-label="tr('Amount')">
                <button type="button" class="fx-btn fx-btn--sm" :title="tr('Fill with the most this line allows')" @click="fillMax(s)">{{ tr('Max') }}</button>
              </span></td>
            </tr>
          </tbody>
        </table>
        <button v-if="hiddenUsable > 0" type="button" class="cff-more" @click="allLines = !allLines">
          {{ allLines ? tr('Show fewer lines') : `${tr('Show')} ${hiddenUsable} ${tr(hiddenUsable === 1 ? 'more line that can be used' : 'more lines that can be used')}` }} ›</button>
        <div class="cff-sum">
          <span>{{ tr('Own capital') }} <b>{{ money(ownTotal) }}</b></span><span>{{ tr('Bank lines') }} <b>{{ money(bankTotal) }}</b></span>
          <span>{{ tr('Total') }} <b>{{ money(total) }}</b></span>
        </div>
      </template>

      <!-- the lines that cannot be used, and why -->
      <template v-if="mode !== 'OWN' && unusable.length">
        <button type="button" class="cff-more cff-more--plain" @click="showUnusable = !showUnusable">
          {{ showUnusable ? tr('Hide the lines that cannot be used') : `${tr('Show')} ${unusable.length} ${tr(unusable.length === 1 ? 'line that cannot be used (and why)' : 'lines that cannot be used (and why)')}` }} ›</button>
        <ul v-if="showUnusable" class="cff-off">
          <li v-for="s in unusable" :key="s.sourceKey"><b>{{ s.bankName }} › {{ s.facilityRef }} › {{ s.sublimitName }}</b> — {{ tr(s.unavailable ?? '') }}</li>
        </ul>
      </template>

      <!-- the bank rules over the lines in use -->
      <div v-if="rulesInUse.length" class="cff-rules">
        <div v-for="r in rulesInUse" :key="r.ruleId" class="cff-rule">
          <span class="fx-chip" :class="chip(level(r))">{{ tr(badge(level(r))) }}</span>
          <span><b>{{ r.bankName }}</b>: {{ r.label }}.<template v-if="r.limitAbove !== null"> {{ tr('This finance may take up to') }} {{ money(r.limitAbove) }}; {{ tr('chosen') }} {{ money(covered(r)) }}.</template>
            <span class="cff-sub">{{ r.detail }}</span></span>
        </div>
      </div>
      <p v-else-if="mode === 'OWN'" class="cff-note"><span class="fa fa-info-circle" aria-hidden="true"></span>{{ tr('Paid from our operating account. No bank rules and no drawdown: only journal 1 posts.') }}</p>

      <label v-if="needsOverride" class="cff-override">
        <span>{{ tr('Why the bank rule is overridden') }} *</span>
        <input v-model="reason" class="fx-search" maxlength="500" :placeholder="tr('A second user approves it before the supplier is paid')">
      </label>
      <p v-if="error" class="cfl-err cff-pad">{{ tr(error) }}</p>
    </template>

    <p v-if="funding.status === 'RESERVED' && funding.overrideRequestedBy && !funding.overrideApprovedBy" class="cff-wait">
      <span class="fa fa-hourglass-half" aria-hidden="true"></span>
      {{ tr('Override waiting for a second user') }}: {{ funding.overrideReason }} ({{ funding.overrideRequestedBy }})
      <button v-if="funding.canApproveOverride" type="button" class="fx-btn fx-btn--sm fx-btn--teal" :disabled="busy" @click="approve">{{ tr('Approve override') }}</button>
      <span v-else-if="funding.approveBlockedReason">{{ tr(funding.approveBlockedReason) }}</span>
    </p>
    <p v-else-if="funding.overrideApprovedBy && funding.status !== 'EXECUTED'" class="cff-note"><span class="fa fa-check" aria-hidden="true"></span>{{ tr('Override approved by') }} {{ funding.overrideApprovedBy }}.</p>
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
const emit = defineEmits<{ changed: []; split: [own: number, bank: number] }>()

type Mode = 'OWN' | 'BANK' | 'SPLIT'
const MODES: { key: Mode; label: string; hint: string }[] = [
  { key: 'OWN', label: 'Own capital', hint: 'Our money. No bank rules.' },
  { key: 'BANK', label: 'One bank line', hint: '' },
  { key: 'SPLIT', label: 'Split', hint: 'Own capital and bank lines' }
]
const SHOWN = 3

const mode = ref<Mode>('OWN')
const lineKey = ref<string | null>(null)
const amounts = reactive<Record<string, number | string>>({})
const reason = ref('')
const busy = ref(false)
const allLines = ref(false)
const showUnusable = ref(false)

const own = computed(() => props.funding.sources.find((s) => !s.sublimitId)!)
const usable = computed(() => props.funding.sources.filter((s) => s.sublimitId && !s.unavailable).sort((a, b) => (b.available ?? 0) - (a.available ?? 0)))
const unusable = computed(() => props.funding.sources.filter((s) => s.sublimitId && s.unavailable))
const line = computed(() => usable.value.find((s) => s.sourceKey === lineKey.value) ?? null)

// what was saved decides the starting choice; with nothing saved, the Treasury suggest order (own first, or the best bank line)
watch(() => props.funding, (f) => {
  for (const k of Object.keys(amounts)) delete amounts[k]
  for (const s of f.sources) amounts[s.sourceKey] = s.amount || 0
  reason.value = f.overrideReason ?? ''
  const chosen = f.sources.filter((s) => s.amount > 0)
  lineKey.value = chosen.find((s) => s.sublimitId)?.sourceKey ?? usable.value[0]?.sourceKey ?? null
  mode.value = chosen.length > 1 ? 'SPLIT' : chosen.length === 1 ? (chosen[0]!.sublimitId ? 'BANK' : 'OWN')
    : f.suggestOrder === 'OWN_FIRST' || !usable.value.length ? 'OWN' : 'BANK'
}, { immediate: true })

const money = (n: number) => formatAmount(Math.round(n * 100) / 100)
const r2 = (n: number) => Math.round(n * 100) / 100
const amt = (key: string) => { const v = Number(amounts[key]); return Number.isFinite(v) && v > 0 ? r2(v) : 0 }

/** The amount of each source as the choice stands: all on own capital, all on one line, or what Split has. */
const chosenAmount = (s: TrsDisburseSource) => mode.value === 'OWN' ? (s.sublimitId ? 0 : r2(props.net))
  : mode.value === 'BANK' ? (s.sourceKey === lineKey.value ? r2(props.net) : 0) : amt(s.sourceKey)
const total = computed(() => r2(props.funding.sources.reduce((a, s) => a + chosenAmount(s), 0)))
const ownTotal = computed(() => chosenAmount(own.value))
const bankTotal = computed(() => r2(total.value - ownTotal.value))
const remaining = computed(() => r2(props.net - total.value))
watch([ownTotal, bankTotal], ([o, b]) => emit('split', o, b), { immediate: true })

const splitRows = computed(() => {
  const first = usable.value.slice(0, SHOWN)
  const more = usable.value.filter((s) => !first.includes(s) && (allLines.value || amt(s.sourceKey) > 0))
  return [own.value, ...first, ...more]
})
const hiddenUsable = computed(() => Math.max(0, usable.value.length - SHOWN))

const rulesOf = (s: TrsDisburseSource) => props.funding.rules.filter((r) => s.ruleIds.includes(r.ruleId))
const covered = (r: TrsDisburseRule) => props.funding.sources.filter((s) => s.ruleIds.includes(r.ruleId)).reduce((a, s) => a + chosenAmount(s), 0)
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
const rulesInUse = computed(() => mode.value === 'OWN' ? []
  : props.funding.rules.filter((r) => props.funding.sources.some((s) => s.ruleIds.includes(r.ruleId) && chosenAmount(s) > 0)))
const needsOverride = computed(() => rulesInUse.value.some((r) => level(r) === 'override'))

function setMode(m: Mode) {
  if (m === 'SPLIT' && mode.value !== 'SPLIT') {
    // Split starts from the current choice
    clearAll()
    if (mode.value === 'OWN') amounts[own.value.sourceKey] = r2(props.net)
    else if (lineKey.value) amounts[lineKey.value] = r2(props.net)
  }
  mode.value = m
}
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
  const fillOwn = () => { if (remaining.value > 0.005) amounts[own.value.sourceKey] = remaining.value }
  if (props.funding.suggestOrder === 'OWN_FIRST') fillOwn()
  for (const s of usable.value) if (remaining.value > 0.005) amounts[s.sourceKey] = maxFor(s)
  fillOwn()
  allLines.value = usable.value.slice(SHOWN).some((s) => amt(s.sourceKey) > 0)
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
  lines: () => props.funding.sources.map((s) => ({ sublimitId: s.sublimitId, amount: chosenAmount(s) })).filter((x) => x.amount > 0),
  reason: () => (needsOverride.value ? reason.value.trim() || null : null)
})
</script>

<style scoped>
.cff { margin-top: 16px; font-size: 15px; color: #1d2b36; }
.cff-head { margin-inline-start: auto; display: inline-flex; align-items: center; gap: 12px; text-transform: none; letter-spacing: 0; font-size: 15px; font-weight: 600; }
.cff-head b { font-size: 16px; }
.cff-rem { padding: 3px 10px; border-radius: 999px; background: #E7F6EF; color: #14734F; font-size: 14px; font-weight: 700; }
.cff-rem--bad { background: #FFF1E6; color: #9a4a08; }
.cff-modes { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 12px; padding: 14px 16px; }
.cff-mode { display: flex; gap: 12px; align-items: flex-start; padding: 14px; border: 2px solid #e3e8ec; border-radius: 12px; background: #fff; color: #1d2b36; text-align: start; font: inherit; cursor: pointer; }
.cff-mode b { display: block; font-size: 16px; }
.cff-mode small { display: block; margin-top: 3px; font-size: 14px; color: #34495a; }
.cff-mode.on { border-color: var(--fin-teal-600, #0f7c86); background: #E6F3F4; }
.cff-mode:disabled { opacity: .55; cursor: not-allowed; }
.cff-radio { flex: none; width: 20px; height: 20px; margin-top: 2px; border-radius: 50%; border: 2px solid #8796a2; }
.cff-mode.on .cff-radio { border: 6px solid var(--fin-teal-600, #0f7c86); }
.cff-pad { padding: 0 16px 14px; }
.cff-lbl { display: block; margin-bottom: 6px; font-size: 14.5px; font-weight: 700; }
.cff-lbl small { font-size: 14px; font-weight: 500; color: #34495a; }
.cff-select { width: 100%; height: 42px; font-size: 15px; }
.cff-card { display: grid; grid-template-columns: 1.4fr 1fr 1fr 1fr; gap: 14px; margin-top: 12px; padding: 14px 16px; border: 2px solid var(--fin-teal-600, #0f7c86); border-radius: 12px; }
.cff-card small { display: block; font-size: 14px; font-weight: 600; color: #34495a; }
.cff-card b { display: block; font-size: 17px; margin-top: 2px; }
.cff-card span { display: block; margin-top: 2px; font-size: 14px; color: #34495a; }
.cff-card .cff-yes { color: #14734F; font-weight: 600; }
.cff-card .cff-no { color: #b42318; font-weight: 700; }
.cff-tools { display: flex; justify-content: flex-end; gap: 8px; padding: 0 16px 10px; }
.cff-table { margin: 0; font-size: 15px; }
.cff-table td { vertical-align: middle; }
.cff-table tr.cff-sel td { background: #E6F3F4; }
.cff-table tr.cff-sel td:first-child { box-shadow: inset 4px 0 0 var(--fin-teal-600, #0f7c86); }
.cff-sub { display: block; font-size: 14px; color: #34495a; font-weight: 400; }
.cff-amt-h { width: 240px; }
.cff-amt { display: inline-flex; gap: 6px; align-items: center; }
.cff-amt .fx-search { width: 160px; height: 38px; font-size: 15px; text-align: end; }
.cff-more { display: block; padding: 10px 16px; border: 0; background: none; color: var(--fin-teal-700, #0b5c64); font: inherit; font-size: 14.5px; font-weight: 700; cursor: pointer; text-align: start; }
.cff-more--plain { color: #34495a; }
.cff-off { margin: 0; padding: 0 16px 12px 36px; font-size: 14.5px; color: #1d2b36; }
.cff-off li { margin: 4px 0; }
.cff-sum { display: flex; flex-wrap: wrap; justify-content: flex-end; gap: 24px; padding: 12px 16px; background: #f6f8fa; border-top: 1px solid #e3e8ec; }
.cff-sum b { font-size: 16px; }
.cff-rules { display: grid; gap: 8px; padding: 12px 16px; border-top: 1px solid #e3e8ec; }
.cff-rule { display: flex; gap: 10px; align-items: flex-start; font-size: 14.5px; }
.cff-note { margin: 0; padding: 0 16px 14px; font-size: 14.5px; color: #1d2b36; }
.cff-note .fa { margin-inline-end: 6px; color: var(--fin-teal-700, #0b5c64); }
.cff-override { display: grid; gap: 6px; padding: 12px 16px; border-top: 1px solid #f0c36d; background: #fff8e6; font-size: 14.5px; font-weight: 700; color: #5a3a00; }
.cff-override .fx-search { font-size: 15px; height: 40px; }
.cff-wait { display: flex; flex-wrap: wrap; align-items: center; gap: 10px; margin: 0; padding: 12px 16px; background: #fff8e6; border-top: 1px solid #f0c36d; color: #5a3a00; font-size: 14.5px; }
@media (max-width: 900px) { .cff-modes, .cff-card { grid-template-columns: minmax(0, 1fr); } }
</style>
