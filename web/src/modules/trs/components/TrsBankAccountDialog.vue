<template>
  <!-- New or Edit current account: our account at the bank and the GL account its money posts to (e.g. 110102 Current Account at NBE - EGP). -->
  <Crm360Dialog v-model:visible="visible" :title="account ? tr('Edit current account') : tr('New current account')" :subtitle="bankName" icon="fa-university"
                :busy="busy" :width="760">
    <div class="c3-grid">
      <label class="fc-field"><span>{{ tr('Account number') }}<b> *</b></span><input v-model="form.accountNo" class="fx-search" maxlength="80"></label>
      <label class="fc-field"><span>IBAN</span><input v-model="form.iban" class="fx-search" maxlength="40"></label>
      <label class="fc-field"><span>{{ tr('Currency') }}<b> *</b></span><input v-model="form.currencyCode" class="fx-search" maxlength="3"></label>
      <label class="fc-field"><span>{{ tr('Account type') }}<b> *</b></span>
        <select v-model="form.accountTypeCode" class="fx-select"><option v-for="t in options.accountTypes" :key="t" :value="t">{{ tr(label(t)) }}</option></select></label>
      <label class="fc-field c3-wide"><span>{{ tr('GL account') }}<b> *</b></span>
        <select v-model="form.erpAccountCode" class="fx-select"><option :value="null">—</option>
          <option v-for="g in glAccounts" :key="g.code" :value="g.code">{{ g.code }} {{ g.name }}</option></select></label>
      <label class="fc-field c3-wide"><span>{{ tr('Purpose') }}</span><input v-model="form.purposeEn" class="fx-search" maxlength="240"></label>
      <label class="fc-field"><span>{{ tr('Opened on') }}</span><input v-model="form.openingDate" type="date" class="fx-search"></label>
      <label class="ta-check"><input v-model="form.isActive" type="checkbox">{{ tr('Active') }}</label>
    </div>
    <template #footer>
      <button type="button" class="fx-btn" :disabled="busy" @click="visible = false"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Cancel') }}</button>
      <button type="button" class="fx-btn fx-btn--teal" :disabled="busy" @click="submit"><span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-check'" aria-hidden="true"></span>{{ tr('Save') }}</button>
    </template>
  </Crm360Dialog>
</template>

<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { tr } from '@/shared/layout/language'
import Crm360Dialog from '@/modules/crm/components/Crm360Dialog.vue'
import { trsBanksApi, type TrsBankAccountForm, type TrsBankCurrentAccount, type TrsBanksOptions } from '../api/trsBanks.api'
import { label, save } from './trs'

const props = defineProps<{ bankId: number; bankName: string; account: TrsBankCurrentAccount | null; options: TrsBanksOptions }>()
const emit = defineEmits<{ saved: [] }>()
const visible = defineModel<boolean>('visible', { required: true })
const busy = ref(false)
const blank = (): TrsBankAccountForm =>
  ({ accountNo: '', iban: null, currencyCode: 'EGP', accountTypeCode: 'CURRENT', erpAccountCode: null, purposeEn: null, openingDate: null, isActive: true })
const form = ref<TrsBankAccountForm>(blank())

watch(visible, (v) => {
  if (!v) return
  const a = props.account
  form.value = a
    ? { accountNo: a.accountNo, iban: a.iban, currencyCode: a.currencyCode, accountTypeCode: a.accountTypeCode, erpAccountCode: a.glCode,
        purposeEn: a.purposeEn, openingDate: a.openingDate, isActive: a.isActive }
    : blank()
})

// our money at banks: the cash and bank asset accounts (11...)
const glAccounts = computed(() => props.options.glAccounts.filter((g) => g.code.startsWith('11')))

async function submit() {
  busy.value = true
  const f = form.value
  const body: TrsBankAccountForm = { ...f, iban: f.iban || null, purposeEn: f.purposeEn || null, openingDate: f.openingDate || null }
  await save(() => trsBanksApi.saveAccount(props.bankId, props.account?.accountId ?? null, body), 'Current account saved.', () => {
    visible.value = false
    emit('saved')
  })
  busy.value = false
}
</script>

<style scoped>
@import '@/modules/crm/components/crm360.css';
.ta-check { display: flex; align-items: center; gap: 8px; font-size: var(--fs-sm); color: #10223a; align-self: end; padding-bottom: 8px; }
</style>
