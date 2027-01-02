<template>
  <!-- Consent types (26 Dec 2026, RFP 4.B.2, Law 151/2020): the consents a customer gives, with their wording in English and Arabic.
       A new wording makes the next version, in force from today; customers who gave an old version show Old version in Customer 360, and
       Credit of a consumer finance waits until a consent marked Required for a finance is given on its current version. -->
  <div class="fx fc std">
    <div class="fx-head">
      <div class="fc-title">
        <span class="fc-title-ic" aria-hidden="true"><span class="fa fa-check-square-o"></span></span>
        <div><h1>{{ tr('Consent types') }}</h1><p class="ct-sub">{{ tr('The consents a customer gives, with their wording. A new wording makes a new version.') }}</p></div>
      </div>
      <div class="fx-actions">
        <button v-if="canEdit" type="button" class="fx-btn fx-btn--primary" @click="open(null)"><span class="fa fa-plus" aria-hidden="true"></span>{{ tr('Add consent type') }}</button>
      </div>
    </div>

    <section class="fx-card gs-card">
      <div class="fx-table-wrap">
        <table class="fx-table gs">
          <thead>
            <tr>
              <th>{{ tr('Consent') }}</th><th>{{ tr('Code') }}</th><th>{{ tr('Required for a finance') }}</th><th class="fx-r">{{ tr('Version') }}</th>
              <th>{{ tr('In force from') }}</th><th class="fx-r">{{ tr('Customers on an old version') }}</th><th>{{ tr('Status') }}</th><th></th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="t in types" :key="t.consentTypeId">
              <td><b>{{ t.nameEn }}</b><div class="ct-muted" dir="rtl">{{ t.nameAr }}</div></td>
              <td>{{ t.consentCode }}</td>
              <td>{{ t.isRequiredForFinance ? tr('Yes') : tr('No') }}</td>
              <td class="fx-r">{{ t.versionNo }}</td>
              <td>{{ formatDate(t.effectiveDate) }}</td>
              <td class="fx-r"><span :class="{ 'ct-old': t.customersOnOldVersion > 0 }">{{ t.customersOnOldVersion }}</span></td>
              <td><span class="fx-chip" :class="t.isActive ? 'ct-on' : ''">{{ tr(t.isActive ? 'Active' : 'Inactive') }}</span></td>
              <td><button v-if="canEdit" type="button" class="fx-btn fx-btn--sm" @click="open(t)"><span class="fa fa-pencil" aria-hidden="true"></span>{{ tr('Edit') }}</button></td>
            </tr>
          </tbody>
        </table>
        <div v-if="!types.length && !loading" class="fx-empty"><span class="fa fa-check-square-o" aria-hidden="true"></span>{{ tr('No consent types are set up.') }}</div>
      </div>
    </section>

    <Crm360Dialog v-model:visible="editing" :title="tr(editId ? 'Edit consent type' : 'Add consent type')" icon="fa-check-square-o" :busy="busy" :width="760">
      <div class="fs-group">{{ tr('Consent') }}</div>
      <div class="ct-grid">
        <label class="fc-field" :class="bad('consentCode')"><span>{{ tr('Code') }}<b v-if="!editId"> *</b></span>
          <span v-if="editId" class="fs-val">{{ form.consentCode }}</span>
          <input v-else v-model="form.consentCode" class="fx-search" maxlength="30"></label>
        <label class="fc-field"><span>{{ tr('Version') }}</span>
          <span class="fs-val">{{ editId ? current?.versionNo : 1 }}<small v-if="editId">{{ tr('a new wording makes the next one') }}</small></span></label>
        <label class="fc-field" :class="bad('nameEn')"><span>{{ tr('Name') }}<b> *</b></span><input v-model="form.nameEn" class="fx-search" maxlength="200"></label>
        <label class="fc-field" :class="bad('nameAr')"><span>{{ tr('Arabic Name') }}<b> *</b></span><input v-model="form.nameAr" class="fx-search" dir="rtl" maxlength="200"></label>
      </div>
      <div class="fs-group">{{ tr('Wording') }}</div>
      <div class="ct-grid">
        <label class="fc-field ct-wide" :class="bad('wordingAr')"><span>{{ tr('Arabic Wording') }}<b> *</b></span><textarea v-model="form.wordingAr" class="fx-search" dir="rtl" rows="4" maxlength="4000"></textarea></label>
        <label class="fc-field ct-wide" :class="bad('wordingEn')"><span>{{ tr('Wording') }}<b> *</b></span><textarea v-model="form.wordingEn" class="fx-search" rows="4" maxlength="4000"></textarea></label>
      </div>
      <div class="fs-group">{{ tr('Rules') }}</div>
      <div class="ct-grid">
        <label class="fc-field"><span>{{ tr('Required for a finance') }}</span>
          <select v-model="form.isRequiredForFinance" class="fx-select"><option :value="true">{{ tr('Yes') }}</option><option :value="false">{{ tr('No') }}</option></select></label>
        <label class="fc-field"><span>{{ tr('Status') }}</span>
          <select v-model="form.isActive" class="fx-select"><option :value="true">{{ tr('Active') }}</option><option :value="false">{{ tr('Inactive') }}</option></select></label>
        <label class="fc-field"><span>{{ tr('Order') }}</span><input v-model.number="form.sortOrder" type="number" min="0" max="999" class="fx-search"></label>
      </div>
      <template #footer>
        <button type="button" class="fx-btn" :disabled="busy" @click="editing = false"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Cancel') }}</button>
        <button type="button" class="fx-btn fx-btn--primary" :disabled="busy" @click="save"><span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-check'" aria-hidden="true"></span>{{ tr('Save') }}</button>
      </template>
    </Crm360Dialog>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import '@/shared/styles/grid-style.css'
import { onMounted, reactive, ref } from 'vue'
import { ApiError } from '@/shared/api/http'
import { hasPermission } from '@/shared/auth/session'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { formatDate } from '@/shared/format/datetime'
import { tr } from '@/shared/layout/language'
import { crmConsentsApi, type CrmConsentType, type CrmConsentTypeForm } from '@/modules/crm/api/crm.api'
import Crm360Dialog from '@/modules/crm/components/Crm360Dialog.vue'

const canEdit = hasPermission('ADM.SETTINGS.EDIT')
const types = ref<CrmConsentType[]>([])
const loading = ref(false)
const busy = ref(false)
const editing = ref(false)
const editId = ref<number | null>(null)
const current = ref<CrmConsentType | null>(null)
const errors = ref<Record<string, string[]>>({})
const bad = (f: string) => ({ 'c3-bad': !!errors.value[f] })
const empty = (): CrmConsentTypeForm => ({ consentCode: '', nameEn: '', nameAr: '', wordingEn: '', wordingAr: '', isRequiredForFinance: false, isActive: true, sortOrder: 10 })
const form = reactive<CrmConsentTypeForm>(empty())

async function load() {
  loading.value = true
  try {
    types.value = await crmConsentsApi.types()
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  } finally {
    loading.value = false
  }
}
function open(t: CrmConsentType | null) {
  errors.value = {}
  current.value = t
  editId.value = t?.consentTypeId ?? null
  Object.assign(form, t ? { consentCode: t.consentCode, nameEn: t.nameEn, nameAr: t.nameAr, wordingEn: t.wordingEn, wordingAr: t.wordingAr,
    isRequiredForFinance: t.isRequiredForFinance, isActive: t.isActive, sortOrder: t.sortOrder } : empty())
  editing.value = true
}
async function save() {
  busy.value = true
  try {
    if (editId.value) await crmConsentsApi.saveType(editId.value, { ...form })
    else await crmConsentsApi.addType({ ...form })
    editing.value = false
    showSuccess(tr('Consent type saved.'))
    await load()
  } catch (err) {
    if (err instanceof ApiError && err.problem?.errors) {
      errors.value = err.problem.errors
      showError(Object.values(err.problem.errors).flat().map((m) => tr(m)).join('\n'))
    } else showError(err instanceof Error ? err.message : String(err))
  } finally {
    busy.value = false
  }
}
onMounted(load)
</script>

<style scoped>
@import '@/modules/crm/components/crm360.css';
.ct-sub { margin: 2px 0 0; color: #5b6b7b; font-size: 14px; }
.ct-muted { color: #5b6b7b; font-size: 13px; }
.ct-old { color: #b4560c; font-weight: 600; }
.ct-on { background: #e6edf7; color: #2b4c7e; }
.ct-grid { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 14px 18px; margin: 10px 0 16px; }
.ct-grid:last-of-type { grid-template-columns: repeat(3, minmax(0, 1fr)); }
.ct-wide { grid-column: 1 / -1; }
</style>
