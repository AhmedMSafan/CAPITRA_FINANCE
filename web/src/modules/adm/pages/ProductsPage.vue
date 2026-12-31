<script setup lang="ts">
// The products of one business line (ADM_PRODUCTS; Products by Business Line, 14 Dec 2026, preview screen 2): only that line's products,
// core modules left out; Add fills in the line; a product never used can be deleted, a used one only deactivated.
import { computed, onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import CrudPage from '@/shared/crud/CrudPage.vue'
import type { CrudApi, CrudColumn, CrudField, FieldOption, FormValues } from '@/shared/crud/types'
import { hasPermission } from '@/shared/auth/session'
import { tr } from '@/shared/layout/language'
import { todayInCairo } from '@/shared/format/datetime'
import { getLookupValues, type LookupValue } from '../api/lookups.api'
import { showError, showSuccess, askConfirm } from '@/shared/feedback/feedback'
import { lineHub } from '../moduleSetup'
import { getCurrencies } from '../api/currencies.api'
import { productsApi, type Product } from '../api/products.api'

type ProductRow = Product & { recourseLabel: string }

const RECOURSE: FieldOption[] = [
  { value: 'Y', label: 'With recourse' },
  { value: 'N', label: 'Without recourse' }
]

// products of these business lines are retail lending products: their terms open from their row
const LENDING = ['CONSUMER_FINANCE']
const props = defineProps<{ line: string }>()
const router = useRouter()
const lineInfo = ref<LookupValue | null>(null)
// the line's own rules (Factoring, Consumer Finance), its Line parameters
const params = computed(() => lineHub(props.line))
const lineName = computed(() => tr(lineInfo.value?.nameEn ?? props.line))
const currencies = ref<FieldOption[]>([])

const columns: CrudColumn<ProductRow>[] = [
  { field: 'productCode', label: 'Code', type: 'code' },
  { field: 'productNameEn', label: 'Name' },
  { field: 'glTranSetCode', label: 'Tran Set Code', type: 'code' },
  { field: 'defaultCurrencyCode', label: 'Currency', type: 'code' },
  { field: 'effectiveFromDate', label: 'Effective From', type: 'date' }
]

const fields = ref<CrudField[]>([])
const buildFields = () => {
  fields.value = [
    { name: 'productCode', label: 'Product Code', type: 'text', required: true, maxLength: 50, uppercase: true },
    { name: 'productNameEn', label: 'Name (EN)', type: 'text', required: true, maxLength: 200 },
    { name: 'productNameAr', label: 'Name (AR)', type: 'text', maxLength: 200, rtl: true },
    { name: 'productTypeCode', label: 'Product Type Code', type: 'text', required: true, maxLength: 30, uppercase: true },
    { name: 'defaultCurrencyCode', label: 'Default Currency', type: 'select', options: currencies.value },
    { name: 'factoringModeCode', label: 'Factoring Mode Code', type: 'text', maxLength: 20, uppercase: true },
    { name: 'recourse', label: 'Recourse', type: 'select', options: RECOURSE },
    { name: 'glTranSetCode', label: 'GL Tran Set Code', type: 'text', required: true, maxLength: 3, uppercase: true, lockedOnEdit: true },
    { name: 'effectiveFromDate', label: 'Effective From', type: 'date', required: true },
    { name: 'effectiveToDate', label: 'Effective To', type: 'date' }
  ]
}
buildFields()

const toRow = (p: Product): ProductRow => ({ ...p, recourseLabel: p.isRecourse == null ? '' : p.isRecourse ? 'Y' : 'N' })

const toBody = (v: FormValues, rowVersion: number | null) => {
  // the GL Tran Set Code is given once, with the new product; the server creates its counter and never changes it
  const { recourse, ...rest } = v
  return { ...rest, businessLineCode: props.line, isRecourse: recourse === 'Y' ? true : recourse === 'N' ? false : null, rowVersion }
}

// a new api object reloads the list (after Deactivate or Delete)
const reloads = ref(0)
const api = computed<CrudApi<ProductRow>>(() => (void reloads.value, {
  list: async () => (await productsApi.list()).filter(p => p.businessLineCode === props.line && !p.isCoreModule).map(toRow),
  create: async v => toRow(await productsApi.create(toBody(v, null))),
  update: async (row, v) => toRow(await productsApi.update(row.productId, toBody(v, row.rowVersion))),
  remove: row => productsApi.remove(row.productId, row.rowVersion)
}))

const message = (e: unknown) => (e instanceof Error ? e.message : tr('Something went wrong.'))
async function deactivate(row: ProductRow) {
  if (!(await askConfirm(`${tr('Deactivate')} ${row.productCode}?`, { ok: tr('Deactivate'), cancel: tr('Keep it') }))) return
  try {
    await productsApi.update(row.productId, toBody({ ...row, recourse: row.recourseLabel, isActive: false } as unknown as FormValues, row.rowVersion))
    showSuccess(tr('Product deactivated.'))
    reloads.value++
  } catch (e) { showError(message(e)) }
}
async function removeProduct(row: ProductRow) {
  if (!(await askConfirm(`${tr('Delete')} ${row.productCode}?`, { ok: tr('Delete'), cancel: tr('Keep it'), danger: true }))) return
  try {
    await productsApi.remove(row.productId, row.rowVersion)
    showSuccess(tr('Product deleted.'))
    reloads.value++
  } catch (e) { showError(message(e)) }
}

onMounted(async () => {
  const [lines, curr] = await Promise.all([getLookupValues('business-line', true), getCurrencies()])
  lineInfo.value = lines.find(l => l.code === props.line) ?? null
  currencies.value = curr.filter(c => c.isActive).map(c => ({ value: c.currencyCode, label: `${c.currencyCode} - ${c.currencyNameEn}` }))
  buildFields()
})
</script>

<template>
  <CrudPage
    :title="`${lineName} ${tr('products')}`"
    :description="tr('The products of this business line.')"
    icon="pi pi-box"
    apex-pages="FINOVA_FINANCEING"
    entity-label="Product"
    :columns="columns"
    :fields="fields"
    :api="api"
    :row-key="row => row.productId"
    :new-values="() => ({ isActive: true, effectiveFromDate: todayInCairo() })"
    :to-values="row => ({ ...row, recourse: row.recourseLabel })"
    :can-edit="hasPermission('ADM.PRODUCT.EDIT')"
  >
    <template #actions>
      <RouterLink v-if="params" :to="line === 'CONSUMER_FINANCE' ? { name: 'adm-cf-line-parameters' }
        : line === 'MORTGAGE' ? { name: 'adm-module-settings-one', params: { code: 'mpp' } } : { name: 'adm-module', params: { code: params.code.toLowerCase() } }" class="fx-btn"><i class="pi pi-sliders-h"></i><span>{{ tr('Line parameters') }}</span></RouterLink>
      <RouterLink v-if="line === 'CONSUMER_FINANCE'" to="/admin/reference-data/goods-category" class="fx-btn"><i class="pi pi-shopping-cart"></i><span>{{ tr('Goods Categories') }}</span></RouterLink>
      <RouterLink :to="{ name: 'adm-products' }" class="fx-btn fx-btn--ghost"><i class="pi pi-arrow-left"></i><span>{{ tr('Back') }}</span></RouterLink>
    </template>
    <template #row-actions="{ row }">
      <button v-if="LENDING.includes(row.businessLineCode)" type="button" class="fx-btn fx-btn--sm pc-actions" :title="tr('Amounts, terms, interest, late fee, payment order and paying early, by version')"
              @click="router.push(`/admin/products/${row.productId}/lending-terms`)">
        <i class="pi pi-calculator"></i>{{ tr('Consumer Finance Terms') }}
      </button>
      <button v-if="row.productCode === 'MTG_PORTFOLIO_PURCHASING'" type="button" class="fx-btn fx-btn--sm pc-actions" :title="tr('Rates and charges of the product')"
              @click="router.push({ name: 'adm-mpp-terms' })">
        <i class="pi pi-calculator"></i>{{ tr('Portfolio Purchasing Terms') }}
      </button>
      <button type="button" class="fx-btn fx-btn--sm pc-actions" :title="tr('The rules of the product and their GL entries')"
              @click="router.push({ path: '/admin/product-event-rules', query: { productId: String(row.productId) } })">
        <i class="pi pi-sitemap"></i>{{ tr('Accounting rules') }}
      </button>
      <button type="button" class="fx-btn fx-btn--sm pc-actions" :title="tr('Actions of the product outside the workflow and the rule each one posts')"
              @click="router.push(`/admin/products/${row.productId}/actions`)">
        <i class="pi pi-bolt"></i>{{ tr('Actions') }}
      </button>
      <template v-if="hasPermission('ADM.PRODUCT.EDIT')">
        <button v-if="row.canDelete" type="button" class="fx-btn fx-btn--sm pc-actions pc-del" @click="removeProduct(row)">
          <i class="pi pi-trash"></i>{{ tr('Delete') }}
        </button>
        <button v-else-if="row.isActive" type="button" class="fx-btn fx-btn--sm pc-actions" @click="deactivate(row)">
          <i class="pi pi-ban"></i>{{ tr('Deactivate') }}
        </button>
      </template>
    </template>
  </CrudPage>
</template>

<style scoped>
.pc-actions { margin-inline-end: 6px; }
.pc-del { color: #b42318; }
</style>
