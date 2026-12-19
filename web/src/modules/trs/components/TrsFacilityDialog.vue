<template>
  <!-- New or Edit Facility: the bank's approved limit, its pricing and its dates. Tranches and sublimits are added from the tree. -->
  <Crm360Dialog v-model:visible="visible" :title="facility ? tr('Edit Facility') : tr('New Facility')" :subtitle="facility?.facilityRef ?? ''"
                icon="fa-university" :busy="busy" :width="760">
    <div class="c3-grid">
      <label class="fc-field"><span>{{ tr('Bank') }}<b> *</b></span>
        <select v-model.number="form.bankId" class="fx-select"><option v-for="b in banks" :key="b.bankId" :value="b.bankId">{{ b.bankName }}</option></select></label>
      <label class="fc-field"><span>{{ tr('Facility Reference') }}<b> *</b></span><input v-model="form.facilityRef" class="fx-search" maxlength="60"></label>
      <label class="fc-field"><span>{{ tr('Facility Type') }}<b> *</b></span>
        <select v-model="form.facilityTypeCode" class="fx-select"><option v-for="o in types" :key="o.value" :value="o.value">{{ tr(o.label) }}</option></select></label>
      <label class="fc-field"><span>{{ tr('Approved Limit') }}<b> *</b></span><input v-model.number="form.approvedLimit" type="number" min="0" step="1000" class="fx-search"></label>
      <label class="fc-field"><span>{{ tr('Currency') }}<b> *</b></span><input v-model="form.currencyCode" class="fx-search" maxlength="3"></label>
      <label class="fc-field"><span>{{ tr('Status') }}<b> *</b></span>
        <select v-model="form.facilityStatus" class="fx-select"><option v-for="s in statuses" :key="s" :value="s">{{ tr(label(s)) }}</option></select></label>
      <!-- the rate (agreed with Ahmed, 10 Dec 2026): the bank's default, or the facility's own base rate + margin % (or fixed rate) -->
      <label class="trs-check c3-wide"><input v-model="form.isBankRateUsed" type="checkbox">{{ tr("Use the bank's default rate") }}
        <small v-if="form.isBankRateUsed && bankRate" class="trs-muted">· {{ bankRate }}</small></label>
      <template v-if="!form.isBankRateUsed">
        <label class="fc-field"><span>{{ tr('Rate Type') }}<b> *</b></span>
          <select v-model="form.interestRateType" class="fx-select"><option value="FLOATING">{{ tr('Floating') }}</option><option value="FIXED">{{ tr('Fixed') }}</option></select></label>
        <template v-if="form.interestRateType === 'FLOATING'">
          <label class="fc-field"><span>{{ tr('Base rate') }}<b> *</b></span>
            <select v-model.number="form.rateIndexId" class="fx-select"><option :value="null">—</option>
              <option v-for="o in rateIndexes" :key="o.rateIndexId" :value="o.rateIndexId">{{ indexLabel(o) }}</option></select></label>
          <label class="fc-field"><span>{{ tr('Margin %') }}</span><input v-model.number="form.marginPct" type="number" step="0.01" class="fx-search" placeholder="2.50 / -0.50"></label>
          <label class="fc-field"><span>{{ tr('All-in rate today') }}</span><input :value="allIn" class="fx-search" readonly></label>
        </template>
        <label v-else class="fc-field"><span>{{ tr('Fixed rate %') }}<b> *</b></span><input v-model.number="form.allInRatePct" type="number" step="0.01" class="fx-search"></label>
      </template>
      <label class="fc-field"><span>{{ tr('Start Date') }}<b> *</b></span><input v-model="form.startDate" type="date" class="fx-search"></label>
      <label class="fc-field"><span>{{ tr('Maturity Date') }}<b> *</b></span><input v-model="form.maturityDate" type="date" class="fx-search"></label>
      <!-- the limit fee (Ahmed, 11 Dec 2026): a yearly %, accrued every day by the night batch on the whole limit or its unused part -->
      <label class="fc-field"><span>{{ tr('Limit fee % a year') }}</span><input v-model.number="form.limitFeePct" type="number" step="0.01" min="0" class="fx-search" placeholder="0.50"></label>
      <label class="fc-field"><span>{{ tr('Limit fee worked on') }}<b v-if="num(form.limitFeePct)"> *</b></span>
        <select v-model="form.limitFeeBaseCode" class="fx-select" :disabled="!num(form.limitFeePct)"><option :value="null">—</option>
          <option value="TOTAL_LIMIT">{{ tr('Total limit') }}</option><option value="UNUSED">{{ tr('Unused part of the limit') }}</option></select></label>
      <label class="trs-check c3-wide"><input v-model="form.isRevolving" type="checkbox">{{ tr('Revolving: what we repay can be drawn again') }}</label>
      <!-- the limit's account (Ahmed, 19 Dec 2026): every payment from the limit goes out of it, and its tranches are received into it -->
      <label class="fc-field c3-wide"><span>{{ tr('Paid from account') }}<b> *</b></span>
        <select v-model.number="form.paymentAccountId" class="fx-select" :disabled="locked"><option :value="null">—</option>
          <option v-for="a in accounts" :key="a.accountId" :value="a.accountId">{{ a.accountNo }}{{ a.name ? ' · ' + a.name : '' }}</option></select>
        <small class="trs-hint">{{ tr("This bank's accounts in the limit's currency. Every payment from this limit goes out of this account.") }}</small></label>
    </div>

    <!-- the business lines' shares of the limit (Ahmed, 19 Dec 2026): a percent of the approved limit, checked at every payment from it -->
    <div class="trs-lines">
      <h4>{{ tr('Business-line rules') }}</h4>
      <div v-if="form.lineRules.length" class="trs-lrow trs-lhead"><span>{{ tr('Business line') }}</span><span class="r">{{ tr('% of the limit') }}</span>
        <span class="r">{{ tr('Amount') }}</span><span>{{ tr('Payment above the limit') }}</span><span></span></div>
      <div v-for="(r, i) in form.lineRules" :key="i" class="trs-lrow">
        <select v-model="r.businessLineCode" class="fx-select" :disabled="locked"><option value="">—</option>
          <option v-for="o in lineOptions" :key="o.value" :value="o.value" :disabled="taken(o.value, i)">{{ tr(o.label) }}</option></select>
        <input v-model.number="r.pct" type="number" min="0" max="100" step="0.01" class="fx-search r" :disabled="locked">
        <input :value="formatAmount(share(r.pct))" class="fx-search r" readonly>
        <select v-model="r.breachActionCode" class="fx-select" :disabled="locked">
          <option v-for="o in actions" :key="o.value" :value="o.value">{{ tr(o.label) }}</option></select>
        <button v-if="!locked" type="button" class="fx-btn fx-btn--sm" :aria-label="tr('Remove')" @click="form.lineRules.splice(i, 1)"><span class="fa fa-times" aria-hidden="true"></span></button>
        <span v-else></span>
      </div>
      <div class="trs-lfoot">
        <button v-if="!locked" type="button" class="fx-btn fx-btn--sm" @click="addLine"><span class="fa fa-plus" aria-hidden="true"></span>{{ tr('Business line') }}</button>
        <span class="trs-hint">{{ tr('Total') }} {{ totalPct }}%. {{ tr("Lines without a rule may use what's left of the limit. A new or changed rule is checked once another user verifies it.") }}</span>
      </div>
      <p class="trs-lock"><span class="fa fa-lock" aria-hidden="true"></span>{{ locked ? tr('The limit is already used: its account, amount and business-line rules can no longer change.')
        : tr('The account and these rules cannot change after the first payment from this limit.') }}</p>
      <ApproverPick v-model="approver" type-code="TRS_LIMIT" />
    </div>
    <template #footer>
      <button type="button" class="fx-btn" :disabled="busy" @click="visible = false"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Cancel') }}</button>
      <button type="button" class="fx-btn fx-btn--teal" :disabled="busy" @click="submit"><span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-check'" aria-hidden="true"></span>{{ tr('Save') }}</button>
    </template>
  </Crm360Dialog>
</template>

<script setup lang="ts">
import { todayIso as localToday } from '@/shared/format/datetime'
import { computed, ref, watch } from 'vue'
import { tr } from '@/shared/layout/language'
import Crm360Dialog from '@/modules/crm/components/Crm360Dialog.vue'
import { trsLimitsApi, type TrsBankNode, type TrsFacilityForm, type TrsFacilityNode, type TrsLimitsOptions, type TrsOption } from '../api/trsLimits.api'
import { formatAmount } from '@/shared/format/money'
import ApproverPick from '@/modules/wfe/components/ApproverPick.vue'
import { trsBanksApi, rateIndexLabel, type TrsRateIndexOption } from '../api/trsBanks.api'
import { formatDate } from '@/shared/format/datetime'
import { label, num, save } from './trs'

const props = defineProps<{
  facility: TrsFacilityNode | null; bankId: number | null; banks: Pick<TrsBankNode, 'bankId' | 'bankName'>[]; types: TrsOption[]; bankRates?: Record<number, string>
  options?: TrsLimitsOptions | null
}>()
const emit = defineEmits<{ saved: [] }>()
const visible = defineModel<boolean>('visible', { required: true })
const statuses = ['TERM_SHEET', 'ACTIVE', 'SUSPENDED', 'UNDER_RENEWAL', 'EXPIRED', 'CLOSED']
const busy = ref(false)
const form = ref<TrsFacilityForm>(blank())

function blank(): TrsFacilityForm {
  const today = localToday()
  return { bankId: props.bankId ?? props.banks[0]?.bankId ?? 0, facilityRef: '', facilityTypeCode: 'RCF', currencyCode: 'EGP', approvedLimit: 0,
    interestRateType: 'FLOATING', baseRateCode: null, marginBps: null, allInRatePct: null, startDate: today, maturityDate: today, isRevolving: true,
    facilityStatus: 'ACTIVE', isBankRateUsed: true, rateIndexId: null, marginPct: null, limitFeePct: null, limitFeeBaseCode: null, paymentAccountId: null, lineRules: [] }
}

watch(visible, (v) => {
  if (!v) return
  const f = props.facility
  form.value = f
    ? { bankId: f.bankId, facilityRef: f.facilityRef, facilityTypeCode: f.facilityTypeCode, currencyCode: f.currencyCode, approvedLimit: f.approvedLimit,
        interestRateType: f.interestRateType, baseRateCode: f.baseRateCode, marginBps: f.marginBps, allInRatePct: f.allInRatePct, startDate: f.startDate,
        maturityDate: f.maturityDate, isRevolving: f.isRevolving, facilityStatus: f.facilityStatus, isBankRateUsed: f.isBankRateUsed, limitFeePct: f.limitFeePct, limitFeeBaseCode: f.limitFeeBaseCode,
        rateIndexId: f.rateIndexId, marginPct: f.marginPct, paymentAccountId: f.paymentAccountId, lineRules: (f.lineRules ?? []).map((r) => ({ ...r })) }
    : blank()
  if (!rateIndexes.value.length) trsBanksApi.options().then((o) => { rateIndexes.value = o.rateIndexes }).catch(() => {})
})

const approver = ref<string | null>(null)
// the limit's account and business-line rules (Ahmed, 19 Dec 2026)
const locked = computed(() => !!props.facility?.isLocked)
const accounts = computed(() => (props.options?.accounts ?? []).filter((a) => a.bankId === form.value.bankId
  && a.currencyCode === (form.value.currencyCode || '').trim().toUpperCase()))
const lineOptions = computed(() => props.options?.businessLines ?? [])
const actions = computed(() => props.options?.breachActions ?? [{ value: 'BLOCK', label: 'Not allowed' }, { value: 'OVERRIDE', label: 'Allowed with approval' }])
const taken = (code: string, i: number) => form.value.lineRules.some((r, j) => j !== i && r.businessLineCode === code)
const share = (pct: number | null) => Math.round(((num(form.value.approvedLimit) ?? 0) * (num(pct) ?? 0)) / 100 * 100) / 100
const totalPct = computed(() => Math.round(form.value.lineRules.reduce((t, r) => t + (num(r.pct) ?? 0), 0) * 100) / 100)
function addLine() { form.value.lineRules.push({ businessLineCode: '', pct: 0, breachActionCode: 'BLOCK' }) }

// the base rates of Admin > Rate indexes, each with today's value
const rateIndexes = ref<TrsRateIndexOption[]>([])
const indexLabel = (o: TrsRateIndexOption) => rateIndexLabel(o, formatDate)
const bankRate = computed(() => props.bankRates?.[form.value.bankId] ?? '')
const allIn = computed(() => {
  const ix = rateIndexes.value.find((o) => o.rateIndexId === form.value.rateIndexId)
  return !ix || ix.todayPct === null ? '—' : `${(ix.todayPct + (num(form.value.marginPct) ?? 0)).toFixed(2)}%`
})

async function submit() {
  busy.value = true
  const body = { ...form.value, marginBps: null, baseRateCode: null, allInRatePct: num(form.value.allInRatePct), marginPct: num(form.value.marginPct),
    limitFeePct: num(form.value.limitFeePct), limitFeeBaseCode: num(form.value.limitFeePct) ? form.value.limitFeeBaseCode : null,
    lineRules: form.value.lineRules.map((r) => ({ ...r, pct: num(r.pct) ?? 0 })), pickedApprover: approver.value }
  await save(() => trsLimitsApi.saveFacility(props.facility?.facilityId ?? null, body), 'Facility saved. If approval is needed, it is in the Inbox for another user.', () => {
    visible.value = false
    emit('saved')
  })
  busy.value = false
}
</script>

<style scoped>
@import '@/modules/crm/components/crm360.css';
.trs-muted { color: #2b3d4f; }
.trs-check { display: flex; align-items: center; gap: 8px; font-size: var(--fs-sm); color: var(--fin-ink); }
.trs-hint { color: #5b6b7b; font-size: 12.5px; }
.trs-lines { margin-top: 16px; padding-top: 14px; border-top: 1px solid #eef1f4; }
.trs-lines h4 { margin: 0 0 10px; font-size: 15px; font-weight: 600; color: var(--fin-ink); }
.trs-lrow { display: grid; grid-template-columns: minmax(0, 1.6fr) minmax(0, .7fr) minmax(0, 1.1fr) minmax(0, 1.3fr) 34px; gap: 8px; align-items: center; margin-bottom: 8px; }
.trs-lrow > * { min-width: 0; width: 100%; box-sizing: border-box; }
.trs-lhead { color: #5b6b7b; font-size: 12.5px; margin-bottom: 4px; }
.trs-lrow .r { text-align: right; }
.trs-lfoot { display: flex; align-items: center; gap: 12px; flex-wrap: wrap; }
.trs-lock { margin: 12px 0 0; padding: 8px 12px; border: 1px solid #f6c79f; background: #fff1e6; color: #b4560c; border-radius: 8px; font-size: 13px; display: flex; gap: 8px; align-items: center; }
</style>
