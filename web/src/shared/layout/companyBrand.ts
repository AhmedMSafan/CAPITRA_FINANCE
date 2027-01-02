// The company CAPITRA works for (21 Dec 2026): its name and logo beside CAPITRA in the top bar, read once and again after the
// Company profile page changes it.
import { computed, ref } from 'vue'
import { loginCompany, loginCompanyLogoUrl, type LoginCompany } from '@/modules/sec/api/auth.api'

const brand = ref<LoginCompany | null>(null)
let loaded = false

export async function refreshCompanyBrand(): Promise<void> {
  try {
    brand.value = await loginCompany()
  } catch {
    brand.value = null
  }
  loaded = true
}

export function useCompanyBrand() {
  if (!loaded) void refreshCompanyBrand()
  const name = (ar: boolean) => (brand.value ? (ar && brand.value.nameAr) || brand.value.shortName || brand.value.nameEn : '')
  const initials = computed(() =>
    (brand.value?.shortName || brand.value?.nameEn || '').split(/\s+/).filter((w) => /^[A-Za-z]/.test(w)).slice(0, 2).map((w) => w[0]!.toUpperCase()).join('')
  )
  const logoUrl = computed(() => (brand.value?.logoVersion ? loginCompanyLogoUrl(brand.value.logoVersion) : null))
  return { brand, name, initials, logoUrl }
}
