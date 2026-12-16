<template>
  <!-- Products by Business Line (Ahmed, 14 Dec 2026, Products by business line preview, screen 1): one card per business line with its
       active products; a card opens the line's products. Core modules (Cheques Wallet, Treasury Funding) are no products and not counted. -->
  <div class="fx pl">
    <div class="fx-head">
      <div>
        <nav class="pl-crumbs" :aria-label="tr('Breadcrumb')">
          <RouterLink to="/">{{ tr('Home') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink to="/admin">{{ tr('Administration') }}</RouterLink><span aria-hidden="true">›</span>
          <b>{{ tr('Business Lines') }}</b>
        </nav>
        <h1>{{ tr('Business Lines') }}</h1>
      </div>
      <div class="fx-actions">
        <RouterLink to="/admin" class="fx-btn"><span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Admin Setup') }}</RouterLink>
      </div>
    </div>

    <div v-if="loading" class="fx-empty"><i class="pi pi-spin pi-spinner"></i> {{ tr('Loading...') }}</div>
    <div v-else class="pl-lines">
      <RouterLink v-for="l in lines" :key="l.code" class="pl-line" :class="{ off: !l.isActive }" :to="{ name: 'adm-products-line', params: { line: l.code } }">
        <i class="pl-ic fa" :class="ICON[l.code] ?? 'fa-cube'" aria-hidden="true"></i>
        <span class="pl-t"><b>{{ isAr ? l.nameAr || l.nameEn : tr(l.nameEn) }}</b><small>{{ l.isActive ? tr(TEXT[l.code] ?? l.description ?? '') : tr('Inactive') }}</small></span>
        <span class="pl-n"><b>{{ l.count }}</b><small>{{ tr(l.count === 1 ? 'active product' : 'active products') }}</small></span>
      </RouterLink>
    </div>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import { computed, onMounted, ref } from 'vue'
import { tr, language } from '@/shared/layout/language'
import { getLookupValues, type LookupValue } from '../api/lookups.api'
import { productsApi, type Product } from '../api/products.api'

const ICON: Record<string, string> = {
  FACTORING: 'fa-file-text-o', CONSUMER_FINANCE: 'fa-shopping-cart', MICROFINANCE: 'fa-users', MORTGAGE: 'fa-home', SCREENING: 'fa-shield', LEASING: 'fa-car'
}
const TEXT: Record<string, string> = {
  FACTORING: 'Classic and reverse factoring', CONSUMER_FINANCE: 'Goods bought on finance', MICROFINANCE: 'Small business loans',
  MORTGAGE: 'Portfolio purchasing', SCREENING: 'Screening, AML and fraud detection'
}
const isAr = computed(() => language.value === 'AR')
const loading = ref(true)
const values = ref<LookupValue[]>([])
const products = ref<Product[]>([])
// the core services' own lines (Treasury, Collection, Cheques Wallet) are kept in the database only: not business lines (16 Dec 2026)
const coreLines = computed(() => new Set(products.value.filter((p) => p.isCoreModule).map((p) => p.businessLineCode)))
const lines = computed(() => values.value
  .filter((l) => !coreLines.value.has(l.code))
  .map((l) => ({ ...l, count: products.value.filter((p) => p.businessLineCode === l.code && p.isActive && !p.isCoreModule).length }))
  .sort((a, b) => Number(b.isActive) - Number(a.isActive) || a.displayOrder - b.displayOrder))

onMounted(async () => {
  try {
    const [v, p] = await Promise.all([getLookupValues('business-line', true), productsApi.list()])
    values.value = v
    products.value = p
  } finally {
    loading.value = false
  }
})
</script>

<style scoped>
.pl-crumbs { display: flex; gap: 6px; align-items: center; font-size: 13px; color: #2b3d4f; }
.pl-crumbs a { color: #0f6e6e; text-decoration: none; }
.pl-lines { display: grid; grid-template-columns: repeat(auto-fill, minmax(300px, 1fr)); gap: 14px; }
.pl-line { display: flex; gap: 14px; align-items: center; background: #fff; border: 1px solid #e3e8ec; border-top: 4px solid #0f6e6e; border-radius: 12px; padding: 16px; color: #10223a; text-decoration: none; }
.pl-line:hover { box-shadow: 0 4px 14px rgb(16 34 58 / 10%); }
.pl-line.off { border-top-color: #9aa6b2; }
.pl-line.off .pl-ic { background: #eef1f4; color: #2b3d4f; }
.pl-ic { width: 46px; height: 46px; border-radius: 12px; background: #e6f3f3; color: #0f6e6e; display: grid; place-items: center; font-size: 20px; flex: none; }
.pl-t { display: flex; flex-direction: column; min-width: 0; }
.pl-t b { font-size: 17px; }
.pl-t small { color: #2b3d4f; font-size: 13px; }
.pl-n { margin-inline-start: auto; text-align: end; }
.pl-n b { display: block; font-size: 22px; }
.pl-n small { font-size: 12px; color: #2b3d4f; }
</style>
