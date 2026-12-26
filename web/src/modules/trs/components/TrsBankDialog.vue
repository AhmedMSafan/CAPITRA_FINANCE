<template>
  <!-- New or Edit Bank (agreed with Ahmed, 10 Dec 2026): the bank, its default rate (a new facility uses it unless it overrides it), its three
       GL accounts, and the relationship and KYC. -->
  <Crm360Dialog v-model:visible="visible" :title="bank ? tr('Edit Bank') : tr('New Bank')" :subtitle="bank?.bankNameEn ?? ''" icon="fa-university"
                :busy="busy" :width="820">
    <h3 class="tb-h">{{ tr('Bank') }}</h3>
    <div class="c3-grid">
      <label class="fc-field"><span>{{ tr('Bank code') }}<b> *</b></span><input v-model="form.bankCode" class="fx-search" maxlength="30" placeholder="NBE"></label>
      <label class="fc-field"><span>{{ tr('Name') }}<b> *</b></span><input v-model="form.bankNameEn" class="fx-search" maxlength="240"></label>
      <label class="fc-field"><span>{{ tr('Name in Arabic') }}<b> *</b></span><input v-model="form.bankNameAr" class="fx-search" maxlength="240" dir="rtl"></label>
      <label class="fc-field"><span>{{ tr('CBE code') }}</span><input v-model="form.cbeCode" class="fx-search" maxlength="30"></label>
      <label class="fc-field"><span>{{ tr('SWIFT') }}</span><input v-model="form.swiftBic" class="fx-search" maxlength="20"></label>
      <label class="fc-field"><span>{{ tr('FRA registration no.') }}</span><input v-model="form.fraRegistrationNo" class="fx-search" maxlength="80"></label>
      <label class="tb-check"><input v-model="form.isActive" type="checkbox">{{ tr('Active') }}</label>
      <label class="tb-check"><input v-model="form.isWorkingWith" type="checkbox">{{ tr('We work with this bank') }}</label>
    </div>
    <!-- a bank we don't work with (25 Dec 2026) is only a name for cheques and refunds: no rate, GL or relationship -->
    <template v-if="form.isWorkingWith">

    <h3 class="tb-h">{{ tr('Default rate') }} <small>· {{ tr('new facilities start from it and can override it') }}</small></h3>
    <div class="c3-grid">
      <label class="fc-field"><span>{{ tr('Rate type') }}<b> *</b></span>
        <select v-model="form.rateTypeCode" class="fx-select"><option value="FLOATING">{{ tr('Floating') }}</option><option value="FIXED">{{ tr('Fixed') }}</option></select></label>
      <template v-if="form.rateTypeCode === 'FLOATING'">
        <label class="fc-field"><span>{{ tr('Base rate (Admin › Rate indexes)') }}<b> *</b></span>
          <select v-model.number="form.rateIndexId" class="fx-select"><option :value="null">—</option>
            <option v-for="o in options.rateIndexes" :key="o.rateIndexId" :value="o.rateIndexId">{{ rateIndexLabel(o, formatDate) }}</option></select></label>
        <label class="fc-field"><span>{{ tr('Margin %') }}</span><input v-model.number="form.marginPct" type="number" step="0.01" class="fx-search" placeholder="2.50 / -0.50"></label>
      </template>
      <label v-else class="fc-field"><span>{{ tr('Fixed rate %') }}<b> *</b></span><input v-model.number="form.fixedRatePct" type="number" step="0.01" class="fx-search"></label>
      <label class="fc-field"><span>{{ tr('Day basis') }}<b> *</b></span>
        <select v-model="form.interestDayBasisCode" class="fx-select"><option v-for="d in dayBases" :key="d.v" :value="d.v">{{ tr(d.l) }}</option></select></label>
      <label class="fc-field"><span>{{ tr('Interest paid') }}</span>
        <select v-model="form.interestPaymentCode" class="fx-select"><option :value="null">—</option>
          <option v-for="d in payments" :key="d.v" :value="d.v">{{ tr(d.l) }}</option></select></label>
      <div class="fc-field"><span>{{ tr('All-in rate today') }}</span><span class="fs-val">{{ allIn }}</span></div>
    </div>

    <h3 class="tb-h">{{ tr('GL accounts of this bank') }}</h3>
    <div class="c3-grid">
      <label class="fc-field"><span>{{ tr('Principal (liability)') }}</span>
        <select v-model="form.principalGlCode" class="fx-select"><option :value="null">—</option>
          <option v-for="g in glFor('2')" :key="g.code" :value="g.code">{{ g.code }} {{ g.name }}</option></select></label>
      <label class="fc-field"><span>{{ tr('Interest payable (liability)') }}</span>
        <select v-model="form.interestPayableGlCode" class="fx-select"><option :value="null">—</option>
          <option v-for="g in glFor('2')" :key="g.code" :value="g.code">{{ g.code }} {{ g.name }}</option></select></label>
      <label class="fc-field"><span>{{ tr('Interest expense (P&L)') }}</span>
        <select v-model="form.interestExpenseGlCode" class="fx-select"><option :value="null">—</option>
          <option v-for="g in glFor('5')" :key="g.code" :value="g.code">{{ g.code }} {{ g.name }}</option></select></label>
      <label class="fc-field"><span>{{ tr('Accrued facility fees payable (liability)') }}</span>
        <select v-model="form.feesPayableGlCode" class="fx-select"><option :value="null">—</option>
          <option v-for="g in glFor('2')" :key="g.code" :value="g.code">{{ g.code }} {{ g.name }}</option></select></label>
    </div>
    <p v-if="!bank" class="tb-hint">{{ tr('A new bank: leave these empty and use Create its GL accounts after saving.') }}</p>

    <h3 class="tb-h">{{ tr('Relationship and compliance') }}</h3>
    <div class="c3-grid">
      <label class="fc-field"><span>{{ tr('Relationship manager') }}</span><input v-model="form.relationshipManagerName" class="fx-search" maxlength="200"></label>
      <label class="fc-field"><span>{{ tr('Email') }}</span><input v-model="form.relationshipManagerEmail" type="email" class="fx-search" maxlength="320"></label>
      <label class="fc-field"><span>{{ tr('Phone') }}</span><input v-model="form.relationshipManagerPhone" class="fx-search" maxlength="50"></label>
      <label class="fc-field"><span>{{ tr('KYC status') }}<b> *</b></span>
        <select v-model="form.kycStatus" class="fx-select"><option v-for="k in kyc" :key="k.v" :value="k.v">{{ tr(k.l) }}</option></select></label>
      <label class="fc-field"><span>{{ tr('KYC reviewed') }}</span><input v-model="form.kycReviewDate" type="date" class="fx-search"></label>
      <label class="fc-field"><span>{{ tr('KYC expires') }}</span><input v-model="form.kycExpiryDate" type="date" class="fx-search"></label>
    </div>
    </template>
    <template #footer>
      <button type="button" class="fx-btn" :disabled="busy" @click="visible = false"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Cancel') }}</button>
      <button type="button" class="fx-btn fx-btn--teal" :disabled="busy" @click="submit"><span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-check'" aria-hidden="true"></span>{{ tr('Save') }}</button>
    </template>
  </Crm360Dialog>
</template>

<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { formatDate } from '@/shared/format/datetime'
import { tr } from '@/shared/layout/language'
import Crm360Dialog from '@/modules/crm/components/Crm360Dialog.vue'
import { rateIndexLabel, trsBanksApi, type TrsBankDetail, type TrsBankForm, type TrsBanksOptions } from '../api/trsBanks.api'
import { num, save } from './trs'

const props = defineProps<{ bank: TrsBankDetail | null; options: TrsBanksOptions }>()
const emit = defineEmits<{ saved: [bankId: number] }>()
const visible = defineModel<boolean>('visible', { required: true })
const busy = ref(false)

type Choice = { v: string; l: string }
const dayBases: Choice[] = [{ v: 'ACTUAL_365', l: 'Actual / 365' }, { v: 'ACTUAL_360', l: 'Actual / 360' }, { v: 'THIRTY_360', l: '30 / 360' }]
const payments: Choice[] = [{ v: 'MONTHLY', l: 'Monthly' }, { v: 'QUARTERLY', l: 'Quarterly' }, { v: 'SEMI_ANNUAL', l: 'Every six months' }, { v: 'AT_MATURITY', l: 'At maturity' }]
const kyc: Choice[] = [{ v: 'CURRENT', l: 'Valid' }, { v: 'EXPIRING', l: 'Expiring' }, { v: 'EXPIRED', l: 'Expired' }, { v: 'PENDING', l: 'Pending' }]

const blank = (): TrsBankForm => ({
  bankCode: '', bankNameEn: '', bankNameAr: '', cbeCode: null, swiftBic: null, fraRegistrationNo: null, relationshipManagerName: null,
  relationshipManagerEmail: null, relationshipManagerPhone: null, kycStatus: 'CURRENT', kycReviewDate: null, kycExpiryDate: null, isActive: true,
  rateTypeCode: 'FLOATING', rateIndexId: null, marginPct: null, fixedRatePct: null, interestDayBasisCode: 'ACTUAL_365', interestPaymentCode: 'MONTHLY',
  principalGlCode: null, interestPayableGlCode: null, interestExpenseGlCode: null, feesPayableGlCode: null, isWorkingWith: true
})
const form = ref<TrsBankForm>(blank())

watch(visible, (v) => {
  if (!v) return
  const b = props.bank
  form.value = b
    ? { bankCode: b.bankCode, bankNameEn: b.bankNameEn, bankNameAr: b.bankNameAr, cbeCode: b.cbeCode, swiftBic: b.swiftBic, fraRegistrationNo: b.fraRegistrationNo,
        relationshipManagerName: b.relationshipManagerName, relationshipManagerEmail: b.relationshipManagerEmail, relationshipManagerPhone: b.relationshipManagerPhone,
        kycStatus: b.kycStatus, kycReviewDate: b.kycReviewDate, kycExpiryDate: b.kycExpiryDate, isActive: b.isActive, rateTypeCode: b.rateTypeCode,
        rateIndexId: b.rateIndexId, marginPct: b.marginPct, fixedRatePct: b.fixedRatePct, interestDayBasisCode: b.interestDayBasisCode,
        interestPaymentCode: b.interestPaymentCode, principalGlCode: b.principal.code, interestPayableGlCode: b.interestPayable.code,
        interestExpenseGlCode: b.interestExpenseYtd.code, feesPayableGlCode: b.feesPayable.code, isWorkingWith: b.isWorkingWith }
    : blank()
})

const glFor = (first: string) => props.options.glAccounts.filter((g) => g.code.startsWith(first))
const allIn = computed(() => {
  if (form.value.rateTypeCode === 'FIXED') return form.value.fixedRatePct ? `${Number(form.value.fixedRatePct).toFixed(2)}%` : '—'
  const ix = props.options.rateIndexes.find((o) => o.rateIndexId === form.value.rateIndexId)
  return !ix || ix.todayPct === null ? '—' : `${(ix.todayPct + (num(form.value.marginPct) ?? 0)).toFixed(2)}%`
})

async function submit() {
  busy.value = true
  const f = form.value
  const body: TrsBankForm = { ...f, marginPct: num(f.marginPct), fixedRatePct: num(f.fixedRatePct), cbeCode: f.cbeCode || null, swiftBic: f.swiftBic || null,
    fraRegistrationNo: f.fraRegistrationNo || null, kycReviewDate: f.kycReviewDate || null, kycExpiryDate: f.kycExpiryDate || null }
  let id = props.bank?.bankId ?? 0
  await save(async () => { id = await trsBanksApi.save(props.bank?.bankId ?? null, body) }, 'Bank saved.', () => {
    visible.value = false
    emit('saved', id)
  })
  busy.value = false
}
</script>

<style scoped>
@import '@/modules/crm/components/crm360.css';
.tb-h { margin: 16px 0 10px; font-size: 15px; color: #10223a; }
.tb-h:first-child { margin-top: 0; }
.tb-h small { font-weight: 500; color: #2b3d4f; }
.tb-check { display: flex; align-items: center; gap: 8px; font-size: var(--fs-sm); color: #10223a; }
.tb-calc { background: #f4f7f9; font-weight: 700; }
.tb-hint { margin: 8px 0 0; font-size: 12.5px; color: #2b3d4f; }
</style>
