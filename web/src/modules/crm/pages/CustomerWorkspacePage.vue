<template>
  <!-- Customer 360 (Ahmed, 4 Nov 2026): one page for everything we know about a customer, whatever role it plays. The header shows the
       three answers that matter first (is compliance clear, is there a bank account we can pay, can we pay today); the tabs hold the
       business-line workspaces, the profile, compliance, bank accounts, and roles and programs. -->
  <div class="fx fc c3-root">
    <div class="fx-head">
      <div>
        <nav class="fc-crumbs" :aria-label="tr('Breadcrumb')">
          <RouterLink to="/">{{ tr('Home') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink :to="{ name: 'crm-customers' }">{{ tr('Customers') }}</RouterLink><span aria-hidden="true">›</span>
          <b>{{ tr('Customer 360') }}</b>
        </nav>
        <h1>{{ tr('Customer 360') }}</h1>
      </div>
      <div class="fx-actions">
        <RouterLink :to="{ name: 'crm-customers' }" class="fx-btn"><span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Back to Customers') }}</RouterLink>
      </div>
    </div>

    <!-- one compact row (Ahmed, 25 Nov 2026): who the customer is on the left, the three answers on the right -->
    <section class="fx-card c3-head">
      <div class="c3-who">
        <span class="c3-ic" aria-hidden="true"><span class="fa fa-building-o"></span></span>
        <div class="c3-who-txt">
          <div class="c3-line">
            <span class="c3-no" dir="ltr">{{ p?.clientNumber || '—' }}</span>
            <b class="c3-name">{{ p?.clientName || (loading ? tr('Loading...') : '—') }}</b>
            <span v-if="p?.clientNameAr" class="c3-ar" dir="auto">{{ p.clientNameAr }}</span>
          </div>
          <div class="c3-line c3-sub">
            <span v-if="p?.taxNumber">{{ tr('Tax No.') }} <b>{{ p.taxNumber }}</b></span>
            <span v-if="p?.registrationNumber">{{ tr('Reg. No.') }} <b>{{ p.registrationNumber }}</b></span>
            <span v-if="p?.countryName">{{ p.countryName }}</span>
            <span v-for="r in data?.roles ?? []" :key="r.clientRoleId" class="c3-role" :title="tr(label(r.statusCode))">
              <span class="c3-dot" :class="`c3-dot--${roleTone(r.statusCode)}`" aria-hidden="true"></span>{{ tr(r.roleLabel) }}
            </span>
            <span v-if="data && !data.roles.length" class="c3-muted">{{ tr('No roles yet') }}</span>
          </div>
        </div>
      </div>
      <div class="c3-badges">
        <!-- the customer's account with us (Collection; 11 Dec 2026) -->
        <button v-if="money" type="button" class="c3-badge c3-badge--acc" @click="tab = 'account'">
          <span class="c3-badge-k"><span class="fa fa-money" aria-hidden="true"></span>{{ tr('Customer account') }}</span>
          <b class="c3-acc-bal">{{ formatAmount(money.balance) }} {{ money.currencyCode }}</b>
          <small v-if="money.lastMovementDate">{{ tr('Last movement') }} {{ formatDate(money.lastMovementDate) }}</small>
        </button>
        <button v-for="b in badges" :key="b.key" type="button" class="c3-badge" :class="`c3-badge--${tone(b.badge.code)}`"
                :title="b.badge.reasons.map((r) => tr(r)).join('\n')" @click="tab = b.tab">
          <span class="c3-badge-k"><span class="fa" :class="b.icon" aria-hidden="true"></span>{{ tr(b.title) }}</span>
          <b>{{ tr(b.badge.label) }}</b>
          <small v-if="b.badge.reasons.length">{{ tr(b.badge.reasons[0] ?? '') }}<template v-if="b.badge.reasons.length > 1"> (+{{ b.badge.reasons.length - 1 }})</template></small>
        </button>
      </div>
    </section>

    <section class="fx-card">
      <div class="fc-tabs" role="tablist">
        <button v-for="t in tabs" :key="t.key" type="button" role="tab" class="fc-tab" :aria-selected="tab === t.key" @click="tab = t.key">
          <span class="fa" :class="t.icon" aria-hidden="true"></span>{{ tr(t.label) }}<em v-if="t.count !== undefined">{{ t.count }}</em>
        </button>
      </div>

      <div class="c3-body">
        <div v-if="loading && !data" class="fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading customer...') }}</div>

        <template v-else-if="data">
          <Crm360Overview v-if="tab === 'overview'" :client-id="clientId" :version="version" @open-tab="tab = $event" />

          <div v-else-if="tab === 'profile'" class="c3-tab">
            <section class="c3-panel">
              <header class="c3-panel-head">
                <h3><span class="fa fa-id-card-o" aria-hidden="true"></span>{{ tr('Profile') }}</h3>
                <span class="fx-chip" :class="data.profile.isActive ? 'fx-chip--info' : 'fx-chip--bad'">{{ tr(data.profile.isActive ? 'Active' : 'Inactive') }}</span>
                <div class="c3-actions">
                  <button v-if="canEdit" type="button" class="fx-btn" @click="editing = true"><span class="fa fa-pencil" aria-hidden="true"></span>{{ tr('Edit') }}</button>
                </div>
              </header>
              <dl class="c3-facts">
                <div v-for="f in profileFacts" :key="f.k"><dt>{{ tr(f.k) }}</dt><dd :dir="f.rtl ? 'rtl' : undefined">{{ f.v || '—' }}</dd></div>
              </dl>
            </section>
          </div>

          <Crm360Compliance v-else-if="tab === 'compliance'" :client-id="clientId" :state="data.compliance" :badge="data.complianceBadge"
                            :history="data.complianceHistory" :parties="data.parties" :maker-checker="data.complianceMakerChecker" :can-edit="canEdit" :can-verify="canVerify" :individual="individual" @changed="load" />

          <Crm360BankAccounts v-else-if="tab === 'bank'" :client-id="clientId" :accounts="data.bankAccounts" :history="data.bankAccountHistory"
                              :badge="data.bankBadge" :currencies="currencies" :default-currency-id="baseCurrencyId" :holder-name="data.profile.clientName"
                              :waiting-days="data.bankAccountWaitingDays" :maker-checker="data.bankAccountMakerChecker" :can-edit="canEdit" :can-verify="canVerify" @changed="load" />

          <Crm360Roles v-else-if="tab === 'roles'" :client-id="clientId" :roles="data.roles" :programs="data.programs" :can-edit="canEdit" @changed="load"
                       @open-tab="(t) => (tab = t)" />

          <Crm360Collection v-else-if="money && (tab === 'sources' || tab === 'payments' || tab === 'account')" :data="money" :view="tab" />

          <Crm360Consents v-else-if="tab === 'consents'" :client-id="clientId" :can-edit="canEdit" />

          <!-- the customer's iScore inquiries, for every module (27 Dec 2026) -->
          <div v-else-if="tab === 'iscore'" class="c3-tab"><IscorePanel :client-id="clientId" /></div>
          <Crm360Complaints v-else-if="tab === 'complaints'" :client-id="clientId" :can-edit="canEdit" />

          <DeveloperPanel v-else-if="tab === 'developer'" :client-id="clientId" />
          <CfSupplierPanel v-else-if="tab === 'cf-supplier'" :client-id="clientId" :inbox-id="inboxId" @changed="load" @open-tab="tab = $event" />
        </template>
      </div>
    </section>

    <CrmClientDialog v-model:visible="editing" :client-id="clientId" @saved="load" />
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import '@/shared/styles/grid-style.css'
import { computed, onMounted, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { hasPermission } from '@/shared/auth/session'
import { showError } from '@/shared/feedback/feedback'
import { tr } from '@/shared/layout/language'
import { crm360Api, crmApi, type CrmBadge, type CrmClientForm, type CrmCustomer360, type CrmCustomerCollection, type CrmOption } from '../api/crm.api'
import Crm360BankAccounts from '../components/Crm360BankAccounts.vue'
import Crm360Compliance from '../components/Crm360Compliance.vue'
import Crm360Consents from '../components/Crm360Consents.vue'
import IscorePanel from '../components/IscorePanel.vue'
import Crm360Complaints from '../components/Crm360Complaints.vue'
import Crm360Overview from '../components/Crm360Overview.vue'
import Crm360Roles from '../components/Crm360Roles.vue'
import CfSupplierPanel from '../components/CfSupplierPanel.vue'
import DeveloperPanel from '@/modules/mtg/components/DeveloperPanel.vue'
import CrmClientDialog from '../components/CrmClientDialog.vue'
import Crm360Collection from '../components/Crm360Collection.vue'
import { formatDate } from '@/shared/format/datetime'
import { formatAmount } from '@/shared/format/money'
import { label } from '../components/crm360'

const props = defineProps<{ clientId: number }>()

const data = ref<CrmCustomer360 | null>(null)
// Collection: the customer's account with us, payment sources and payments (display only)
const money = ref<CrmCustomerCollection | null>(null)
const currencies = ref<CrmOption[]>([])
const baseCurrencyId = ref(0)
const loading = ref(false)
const editing = ref(false)
// changes after every load, so the Overview reads its data again
const version = ref(0)
const route = useRoute()
// ?tab= opens a tab (cf-supplier from the supplier list or a workflow task); ?inboxId= is the user's task on the supplier application
const tab = ref(typeof route.query.tab === 'string' ? route.query.tab : 'overview')
// an individual (consumer finance, microfinance; Ahmed, 28 Nov 2026): Overview, Profile and Compliance only; no bank accounts or roles
const individual = computed(() => data.value?.profile.clientType === 'INDIVIDUAL')
const inboxId = computed(() => Number(route.query.inboxId) || null)
const canEdit = hasPermission('CRM.EDIT')
const canVerify = hasPermission('CRM.VERIFY')
const p = computed(() => data.value?.profile)

// the role's status as a small dot: Active navy, Onboarding amber, Suspended red (no green, 25 Dec 2026)
const roleTone = (code: string) => ({ ACTIVE: 'ok', ONBOARDING: 'warn', SUSPENDED: 'bad' } as Record<string, string>)[code] ?? 'none'
const tone = (code: string) => ({ CLEAR: 'ok', VERIFIED: 'ok', YES: 'ok', DUE: 'warn', PENDING: 'warn', EDD: 'warn', WAITING: 'warn' } as Record<string, string>)[code] ?? 'bad'
const badges = computed(() => data.value ? [
  { key: 'c', title: 'Compliance', icon: 'fa-shield', badge: data.value.complianceBadge, tab: 'compliance' },
  { key: 'b', title: 'Bank Account', icon: 'fa-university', badge: data.value.bankBadge, tab: 'bank' },
  { key: 'r', title: 'Ready to Pay', icon: 'fa-money', badge: data.value.readyToPay, tab: 'overview' }
].filter((b) => !individual.value || b.key === 'c') as { key: string; title: string; icon: string; badge: CrmBadge; tab: string }[] : [])

const borrower = computed(() => !!data.value?.roles.some((r) => r.roleCode === 'CLIENT' && (r.statusCode === 'ACTIVE' || r.statusCode === 'ONBOARDING')))
const hasMoney = computed(() => !!money.value && (money.value.sources.length > 0 || money.value.payments.length > 0 || money.value.balance !== 0))
const collectionTabs = computed(() => [
  { key: 'sources', label: 'Payment Sources', icon: 'fa-inbox', count: money.value?.sources.length },
  { key: 'payments', label: 'Payments', icon: 'fa-credit-card', count: money.value?.payments.length },
  { key: 'account', label: 'Account history', icon: 'fa-list', count: undefined }
])
const tabs = computed(() => individual.value ? [
  { key: 'overview', label: 'Overview', icon: 'fa-th-large', count: undefined },
  { key: 'profile', label: 'Profile', icon: 'fa-id-card-o', count: undefined },
  { key: 'compliance', label: 'Compliance', icon: 'fa-shield', count: undefined },
  // the customer's consents (26 Dec 2026, RFP 4.B.2)
  { key: 'consents', label: 'Consents', icon: 'fa-check-square-o', count: undefined },
  { key: 'iscore', label: 'iScore', icon: 'fa-search', count: undefined },
  { key: 'complaints', label: 'Complaints', icon: 'fa-comments-o', count: undefined },
  ...collectionTabs.value
] : [
  // a corporate (Ahmed, 29 Dec 2026): no consents or complaints (an individual's); iScore only for a factoring client (a borrower) active or
  // onboarding; the money tabs only once it has money with us
  { key: 'overview', label: 'Overview', icon: 'fa-th-large', count: undefined },
  { key: 'profile', label: 'Profile', icon: 'fa-id-card-o', count: undefined },
  { key: 'compliance', label: 'Compliance', icon: 'fa-shield', count: undefined },
  ...(borrower.value ? [{ key: 'iscore', label: 'iScore', icon: 'fa-search', count: undefined }] : []),
  { key: 'bank', label: 'Bank Accounts', icon: 'fa-university', count: data.value?.bankAccounts.length },
  { key: 'roles', label: 'Roles and Programs', icon: 'fa-tags', count: data.value?.roles.length },
  ...(hasMoney.value ? collectionTabs.value : []),
  // a Consumer Finance Supplier: its application, terms and approval workflow
  ...(data.value?.roles.some((r) => r.byWorkflow) || tab.value === 'cf-supplier'
    ? [{ key: 'cf-supplier', label: 'Consumer Finance Supplier', icon: 'fa-handshake-o', count: undefined }] : []),
  // a Real Estate Developer (1 Jan 2027): its limit, projects, portfolios and signatories
  ...(data.value?.roles.some((r) => r.roleCode === 'REAL_ESTATE_DEVELOPER') || tab.value === 'developer'
    ? [{ key: 'developer', label: 'Real Estate Developer', icon: 'fa-building-o', count: undefined }] : [])
])

// a tab an individual does not have (an old link, the overview's shortcuts) opens the Overview
watch([individual, tab], () => {
  if (individual.value && !['overview', 'profile', 'compliance', 'consents', 'iscore', 'complaints', 'sources', 'payments', 'account'].includes(tab.value)) tab.value = 'overview'
  if (data.value && !individual.value && (['consents', 'complaints'].includes(tab.value) || (tab.value === 'iscore' && !borrower.value))) tab.value = 'overview'
})

const clientForm = ref<CrmClientForm | null>(null)
const CODE: Record<string, string> = { MALE: 'Male', FEMALE: 'Female', MUSLIM: 'Muslim', CHRISTIAN: 'Christian', OTHER: 'Other', SINGLE: 'Single',
  MARRIED: 'Married', DIVORCED: 'Divorced', WIDOWED: 'Widowed' }
const code = (v: string | null | undefined) => (v ? tr(CODE[v] ?? v) : null)
const profileFacts = computed(() => {
  const x = data.value?.profile
  if (!x) return []
  const f = clientForm.value
  // an individual shows a person's details, a company its own (9 Dec 2026)
  if (individual.value) return [
    { k: 'Client Number', v: x.clientNumber }, { k: 'Full name (English)', v: x.clientName }, { k: 'Full name (Arabic)', v: x.clientNameAr, rtl: true },
    { k: 'National ID', v: x.nationalId }, { k: 'ID expiry date', v: f?.idExpiryDate ?? null }, { k: 'Nationality', v: f?.nationality ?? null },
    { k: 'Gender', v: code(f?.gender) }, { k: 'Religion', v: code(f?.religion) }, { k: 'Marital status', v: code(f?.maritalStatus) },
    { k: 'Occupation', v: f?.occupation ?? null, rtl: true }, { k: 'Home address', v: f?.addressLine ?? null, rtl: true }, { k: 'Governorate', v: f?.governorate ?? null },
    { k: 'Mobile', v: x.mobileNumber }, { k: 'Phone', v: x.phoneNumber }, { k: 'Email', v: x.email },
    { k: 'Country', v: x.countryName }, { k: 'Base Currency', v: x.currencyCode }, { k: 'Status', v: x.statusName }
  ]
  return [
    { k: 'Client Number', v: x.clientNumber }, { k: 'Client Name', v: x.clientName }, { k: 'Arabic Client Name', v: x.clientNameAr, rtl: true },
    { k: 'Short Name', v: x.shortName }, { k: 'Client Type', v: x.clientType }, { k: 'Legal Structure', v: x.legalStructure },
    { k: 'Tax Number', v: x.taxNumber }, { k: 'Commercial Registration', v: x.registrationNumber }, { k: 'VAT Number', v: x.vatNumber },
    { k: 'National ID', v: x.nationalId }, { k: 'Country', v: x.countryName }, { k: 'Base Currency', v: x.currencyCode },
    { k: 'Status', v: x.statusName }, { k: 'Group', v: x.groupName }, { k: 'Related Party', v: tr(x.isRelatedParty ? 'Yes' : 'No') },
    { k: 'Business activity', v: f?.businessActivity ?? null }, { k: 'Established', v: f?.establishedDate ?? null },
    { k: 'Registered address', v: f?.addressLine ?? null }, { k: 'Governorate', v: f?.governorate ?? null },
    { k: 'Email', v: x.email }, { k: 'Phone', v: x.phoneNumber }, { k: 'Mobile', v: x.mobileNumber }, { k: 'Website', v: x.website }
  ]
})

async function load() {
  loading.value = true
  try {
    const [d, opts, client] = await Promise.all([
      crm360Api.get(props.clientId),
      currencies.value.length ? Promise.resolve(null) : crmApi.options(),
      crmApi.client(props.clientId)
    ])
    data.value = d
    version.value++
    // the Collection tabs: a failure here never stops the page
    crm360Api.collection(props.clientId).then((m) => { money.value = m }).catch(() => undefined)
    if (opts) currencies.value = opts.currencies
    baseCurrencyId.value = client.baseCurrencyId
    clientForm.value = client
  } catch (e) {
    showError(e instanceof Error ? e.message : String(e))
  } finally {
    loading.value = false
  }
}

onMounted(() => {
  void load()
  // for "Recently opened" on the Customers page; a failure here never stops the page
  crmApi.opened(props.clientId).catch(() => undefined)
})
</script>

<style scoped>
@import '../components/crm360.css';
.c3-head { display: flex; align-items: center; gap: 16px; padding: 12px 16px; }
.c3-who { flex: 1; min-width: 0; display: flex; align-items: center; gap: 12px; }
.c3-ic { flex: none; display: grid; place-items: center; width: 40px; height: 40px; border-radius: 10px; background: #fdf1e6; color: #c46a1c; font-size: 18px; }
.c3-who-txt { min-width: 0; }
.c3-line { display: flex; flex-wrap: wrap; align-items: baseline; gap: 4px 12px; }
.c3-no { font-size: 12px; font-weight: 600; color: var(--fin-orange-700, #b5651d); }
.c3-name { font-size: 18px; color: var(--fin-ink); }
.c3-ar { font-size: 13px; color: var(--fin-muted); }
.c3-sub { align-items: center; margin-block-start: 3px; font-size: 12.5px; color: var(--fin-muted); }
.c3-sub b { color: var(--fin-ink); }
.c3-role { display: inline-flex; align-items: center; gap: 5px; padding: 2px 9px; border-radius: 999px; background: #f2f4f6; color: #34495a; font-size: 11.5px; font-weight: 600; }
.c3-dot { width: 6px; height: 6px; border-radius: 50%; background: #8a98a3; }
.c3-dot--ok { background: #2b4c7e; } .c3-dot--warn { background: #d39b2a; } .c3-dot--bad { background: #c0392b; }
.c3-badges { flex: none; display: flex; gap: 8px; }
.c3-badge { appearance: none; display: flex; flex-direction: column; gap: 1px; min-width: 150px; max-width: 210px; text-align: start; font: inherit; padding: 7px 12px;
  cursor: pointer; border: 1px solid var(--fin-line); border-inline-start: 3px solid var(--c3-c); border-radius: 10px; background: #fff; }
.c3-badge:hover { box-shadow: var(--fin-shadow); }
.c3-badge-k { display: flex; align-items: center; gap: 5px; font-size: 11.5px; font-weight: 600; color: var(--fin-muted); }
.c3-badge b { font-size: 13.5px; color: var(--c3-c); }
.c3-badge small { overflow: hidden; white-space: nowrap; text-overflow: ellipsis; color: var(--fin-muted); font-size: 11px; }
.c3-badge--ok { --c3-c: #2b4c7e; }
.c3-badge--warn { --c3-c: var(--fin-warn); }
.c3-badge--bad { --c3-c: var(--fin-bad); }
.c3-badge--acc { --c3-c: var(--fin-teal-600, #0f6e6e); }
.c3-badge b.c3-acc-bal { font-size: 16px; }
.c3-body { padding: 16px; }
@media (max-width: 1100px) { .c3-head { flex-wrap: wrap; } .c3-badges { width: 100%; } .c3-badge { flex: 1; max-width: none; } }
@media (max-width: 640px) { .c3-badges { flex-direction: column; } }
</style>
