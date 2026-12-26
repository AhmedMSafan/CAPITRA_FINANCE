<script setup lang="ts">
// Consent types (26 Dec 2026, RFP 4.B.2, Law 151/2020): the consents a customer gives, with their wording in English and Arabic.
// Changing the wording makes a new version, in force from today; customers who gave the old version show Old version in Customer 360,
// and Credit of a consumer finance waits until a consent marked Required for a finance is given on its current version.
import CrudPage from '@/shared/crud/CrudPage.vue'
import type { CrudApi, CrudColumn, CrudField, FormValues } from '@/shared/crud/types'
import { hasPermission } from '@/shared/auth/session'
import { tr } from '@/shared/layout/language'
import { crmConsentsApi, type CrmConsentType, type CrmConsentTypeForm } from '@/modules/crm/api/crm.api'

const canEdit = hasPermission('ADM.SETTINGS.EDIT')

const columns: CrudColumn<CrmConsentType>[] = [
  { field: 'consentCode', label: 'Code', type: 'code' },
  { field: 'nameEn', label: 'Name' },
  { field: 'nameAr', label: 'Arabic Name', rtl: true },
  { field: 'isRequiredForFinance', label: 'Required for a finance', type: 'bool' },
  { field: 'versionNo', label: 'Version', type: 'number' },
  { field: 'effectiveDate', label: 'In force from', type: 'date' },
  { field: 'customersOnOldVersion', label: 'Customers on an old version', type: 'number' }
]

const fields: CrudField[] = [
  { name: 'consentCode', label: 'Code', type: 'text', required: true, maxLength: 30, uppercase: true, lockedOnEdit: true },
  { name: 'sortOrder', label: 'Order', type: 'number', min: 0, max: 999 },
  { name: 'nameEn', label: 'Name', type: 'text', required: true, maxLength: 200 },
  { name: 'nameAr', label: 'Arabic Name', type: 'text', required: true, maxLength: 200, rtl: true },
  { name: 'wordingEn', label: 'Wording', type: 'textarea', required: true, maxLength: 4000, wide: true },
  { name: 'wordingAr', label: 'Arabic Wording', type: 'textarea', required: true, maxLength: 4000, wide: true, rtl: true },
  { name: 'isRequiredForFinance', label: 'Required for a finance', type: 'bool' },
  { name: 'versionNo', label: 'Version (a new wording makes the next one)', type: 'number', readOnly: true }
]

const toBody = (v: FormValues): CrmConsentTypeForm => ({
  consentCode: String(v.consentCode ?? ''),
  nameEn: String(v.nameEn ?? ''),
  nameAr: String(v.nameAr ?? ''),
  wordingEn: String(v.wordingEn ?? ''),
  wordingAr: String(v.wordingAr ?? ''),
  isRequiredForFinance: Boolean(v.isRequiredForFinance),
  isActive: Boolean(v.isActive),
  sortOrder: Number(v.sortOrder ?? 0) || 0
})

const find = async (pick: (t: CrmConsentType) => boolean) => {
  const t = (await crmConsentsApi.types()).find(pick)
  if (!t) throw new Error(tr('The consent type was not found.'))
  return t
}

const api: CrudApi<CrmConsentType> = {
  list: () => crmConsentsApi.types(),
  create: async (v) => {
    const body = toBody(v)
    await crmConsentsApi.addType(body)
    return find((t) => t.consentCode === (body.consentCode ?? '').trim().toUpperCase().replace(/ /g, '_'))
  },
  update: async (row, v) => {
    await crmConsentsApi.saveType(row.consentTypeId, toBody(v))
    return find((t) => t.consentTypeId === row.consentTypeId)
  },
  remove: () => Promise.reject(new Error(tr('A consent type cannot be deleted: set it inactive.')))
}
</script>

<template>
  <CrudPage
    title="Consent types"
    description="The consents a customer gives, with their wording. A new wording makes a new version."
    icon="pi pi-check-square"
    apex-pages="Capitra"
    entity-label="Consent type"
    :columns="columns"
    :fields="fields"
    :api="api"
    :row-key="(row) => row.consentTypeId"
    :new-values="() => ({ isActive: true, isRequiredForFinance: false, sortOrder: 10, versionNo: 1 })"
    :to-values="(row) => ({ ...row })"
    :can-edit="canEdit"
  />
</template>
