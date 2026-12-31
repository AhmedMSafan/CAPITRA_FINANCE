<template>
  <!-- App 100 (FINOVA launcher) page 2 "Admin Setup Main", region "Admin Setup": the same markup and CSS,
       with the card opening this app's users and roles pages instead of APEX application 103. -->
  <div class="fm">
    <section class="fm-hero">
      <div class="fm-hero-l">
        <span class="fm-eyebrow"><i></i>{{ tr('CAPITRA · Admin Setup') }}</span>
        <h1>{{ tr('Admin Setup') }}</h1>
        <p>{{ tr('Platform administration for all CAPITRA applications. Choose a module to continue.') }}</p>
      </div>
      <div class="fm-kpis">
        <div><b>{{ activeUsers ?? '–' }}</b><span>{{ tr('Active users') }}</span></div>
        <div><b>{{ roles ?? '–' }}</b><span>{{ tr('Roles') }}</span></div>
        <div><b>{{ today }}</b><span>{{ tr('Today') }}</span></div>
      </div>
    </section>

    <!-- the setup areas of FINOVA_FINANCEING's AdminHomePage that have a page in this app -->
    <div class="fm-sec"><h2>{{ tr('Administration modules') }}</h2></div>
    <div class="fm-grid fm-grid--1">
      <article v-for="sec in sections" :key="sec.title" class="fm-card fm-card--t2 ad-sec" :class="{ 'is-off': !live(sec) }" :style="{ '--c': sec.color, '--cl': sec.tint }">
        <div class="fm-top">
          <span class="fm-ico"><i :class="sec.icon"></i></span>
          <span class="fm-pill" :class="live(sec) ? 'fm-pill--live' : 'fm-pill--soon'">{{ tr(live(sec) ? 'Live' : 'Coming soon') }}</span>
        </div>
        <div class="fm-body"><h3>{{ tr(sec.title) }}</h3><p>{{ tr(sec.description) }}</p></div>
        <div class="ad-links">
          <component :is="link(item) ? 'router-link' : 'div'" v-for="item in sec.items" :key="item.title" :to="link(item) ? item.route : undefined" class="ad-link"
                     :class="{ 'is-off': !link(item) }" :aria-disabled="link(item) ? undefined : 'true'">
            <i :class="item.icon" class="ad-li"></i>
            <span class="ad-lc"><b>{{ tr(item.title) }}</b><small>{{ tr(item.description) }}</small></span>
            <i v-if="link(item)" class="pi pi-chevron-right ad-arr"></i>
            <span v-else-if="item.route" class="ad-soon ad-noperm"><i class="pi pi-lock"></i> {{ tr('No permission') }}</span>
            <span v-else class="ad-soon">{{ tr('Coming soon') }}</span>
          </component>
        </div>
        <div v-if="sec.viewAll" class="fm-foot"><router-link :to="sec.viewAll" class="fm-go">{{ tr('View all lookups') }}<span v-html="icon(ARROW, 16)"></span></router-link></div>
      </article>
    </div>
    <router-link class="fm-back" to="/"><span v-html="icon(BACK, 16)"></span>{{ tr('All applications') }}</router-link>
  </div>
</template>

<script setup lang="ts">
import { language, tr } from '@/shared/layout/language'
import { hasPermission } from '@/shared/auth/session'
import { onMounted, ref } from 'vue'
import { getAdminUsers } from '@/modules/sec/services/adminUserService'
import { getAdminRoles } from '@/modules/sec/services/adminRoleService'

const ARROW = '<path d="M5 12h14M13 5l7 7-7 7"/>'
const BACK = '<path d="M19 12H5M11 19l-7-7 7-7"/>'
// the APEX page's svg() function
const icon = (paths: string, size = 24) =>
  `<svg width="${size}" height="${size}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${paths}</svg>`

const ar = language.value === 'AR'

type SetupItem = { title: string; description: string; icon: string; route?: string | { path: string; query?: Record<string, string> }; perm?: string }
type SetupSection = { title: string; description: string; icon: string; color: string; tint: string; items: SetupItem[]; viewAll?: string }

// FINOVA_FINANCEING AdminHomePage: its sections and items in its order. An item opens this app's page when it has one;
// the rest are marked Coming soon.
const sections: SetupSection[] = [
  {
    title: 'Product Setup', description: 'Configure products and their processing rules.', icon: 'pi pi-box', color: '#1D5BBF', tint: '#E8F1FF',
    items: [
      { title: 'Business Lines', description: 'Each business line: its parameters and its products, with their terms and accounting rules.', icon: 'pi pi-box', route: '/admin/products', perm: 'ADM.PRODUCT.VIEW' },
      { title: 'Core Services', description: 'Services every business line uses: CRM, Collection, Treasury, GL, Workflow, Cheques Wallet, End of Day.', icon: 'pi pi-cog', route: '/admin/core-services' },
    ]
  },
  {
    title: 'Charges and Rate Setup', description: 'Maintain charge definitions, types, pricing and rate indexes.', icon: 'pi pi-wallet', color: '#14734F', tint: '#E7F6EF',
    items: [
      { title: 'Charge Components', description: 'Maintain reusable charge components.', icon: 'pi pi-wallet', route: '/admin/charges', perm: 'ADM.PRODUCT.VIEW' },
      { title: 'Charge Component Types', description: 'Maintain charge component classifications.', icon: 'pi pi-tags', route: '/admin/reference-data/charge-type' },
      { title: 'Rate Maintenance', description: 'Maintain rate indexes and the rate of each period.', icon: 'pi pi-percentage', route: '/admin/rate-indexes', perm: 'ADM.PRODUCT.VIEW' },
      { title: 'Charge Parameters', description: 'Configure charge defaults and calculation settings.', icon: 'pi pi-sliders-h' }
    ]
  },
  {
    title: 'Customer Setup', description: 'Maintain customer classifications and configuration.', icon: 'pi pi-users', color: '#5B5BD6', tint: '#EEEEFC',
    items: [
      { title: 'Customer Types', description: 'Maintain customer types and classifications.', icon: 'pi pi-user' },
      { title: 'Customer Segments', description: 'Manage customer segments and criteria.', icon: 'pi pi-users' },
      { title: 'Customer Parameters', description: 'Configure customer-level defaults and rules.', icon: 'pi pi-sliders-h' }
    ]
  },
  {
    title: 'Operations Setup', description: 'Configure operational settings and workflow parameters.', icon: 'pi pi-cog', color: '#00636D', tint: '#E6F3F4',
    items: [
      { title: 'Locations', description: 'Maintain branches, locations and operational units.', icon: 'pi pi-map-marker' },
      { title: 'Transaction Rules', description: 'Configure transaction processing rules.', icon: 'pi pi-arrow-right-arrow-left' },
      { title: 'Operational Parameters', description: 'Maintain operational parameters and defaults.', icon: 'pi pi-sliders-h' }
    ]
  },
  {
    title: 'Reference Data / Lookups', description: 'Maintain common reference data used throughout CAPITRA.', icon: 'pi pi-list', color: '#0E7490', tint: '#E0F2F7',
    items: [
      { title: 'Currencies', description: 'Maintain supported currencies and currency information.', icon: 'pi pi-money-bill', route: '/admin/reference-data/currencies' },
      { title: 'Countries', description: 'Maintain country codes and country information.', icon: 'pi pi-globe', route: '/admin/reference-data/country' },
      // shared by Purchased Portfolio and Factoring (Ahmed, 31 Dec 2026)
      { title: 'Document Types', description: 'The documents asked for in Purchased Portfolio and Factoring.', icon: 'pi pi-file', route: '/admin/reference-data/document-type' },
      { title: 'Document Groups', description: 'How the document types are grouped.', icon: 'pi pi-folder', route: '/admin/reference-data/document-group' }
    ],
    viewAll: '/admin/reference-data'
  },
  {
    title: 'System Setup', description: 'Manage system configuration and application parameters.', icon: 'pi pi-desktop', color: '#014B55', tint: '#E6F0F1',
    items: [
      { title: 'Company profile', description: 'The company CAPITRA works for: names, FRA licence, capital, owners, board, logo and checks.', icon: 'pi pi-building', route: '/admin/company', perm: 'ADM.SETTINGS.VIEW' },
      { title: 'User Management', description: 'Maintain system users and access configuration.', icon: 'pi pi-users', route: '/admin/users', perm: 'SEC.USER.ADMIN' },
      { title: 'Role Management', description: 'Configure roles and application permissions.', icon: 'pi pi-shield', route: '/admin/roles', perm: 'SEC.USER.ADMIN' },
      // who can do what (24 Dec 2026): same user on both sides, conflicting roles, approvals switched off
      { title: 'Segregation of duties', description: 'Users who asked and decided the same thing, conflicting roles, and approvals switched off.', icon: 'pi pi-user-minus', route: '/admin/maker-checker-conflicts', perm: 'ADM.SETTINGS.VIEW' },
      // the consents a customer gives (26 Dec 2026, RFP 4.B.2)
      { title: 'Consent types', description: 'The consents a customer gives, their wording and which ones a finance needs.', icon: 'pi pi-check-square', route: '/admin/consent-types', perm: 'ADM.SETTINGS.VIEW' },
      { title: 'Business Calendar', description: 'Weekend days and holidays for all of CAPITRA.', icon: 'pi pi-calendar', route: '/admin/business-calendar', perm: 'ADM.SETTINGS.VIEW' },
      { title: 'System Parameters', description: 'Maintain application parameters.', icon: 'pi pi-cog' }
    ]
  }
]
const live = (sec: SetupSection) => sec.items.some((i) => i.route)
// the item opens only for a user with its permission (the API checks it again); otherwise it says so
const allowed = (item: SetupItem) => !item.perm || hasPermission(item.perm)
const link = (item: SetupItem) => !!item.route && allowed(item)
const today = new Date().toLocaleDateString(ar ? 'ar-EG-u-nu-latn' : undefined, { day: 'numeric', month: 'short' })
const activeUsers = ref<number | null>(null)
const roles = ref<number | null>(null)

onMounted(() => {
  getAdminUsers().then((u) => { activeUsers.value = u.filter((x) => x.isActive).length }).catch(() => {})
  getAdminRoles().then((r) => { roles.value = r.length }).catch(() => {})
})
</script>

<style scoped>
/* FINOVA's setup links, in the launcher card style */
.ad-sec .fm-ico i { font-size: 20px; }
.ad-links { display: flex; flex-direction: column; gap: 8px; }
.ad-link { display: flex; align-items: center; gap: 12px; padding: 11px 12px; border-radius: 12px; border: 1px solid var(--fm-line); background: #fff; color: var(--fm-ink) !important; transition: border-color .15s, background .15s; }
.ad-link:hover { border-color: color-mix(in srgb, var(--c) 45%, #DFE8EC); background: var(--fm-soft); }
.ad-li { width: 34px; height: 34px; border-radius: 10px; display: grid; place-items: center; flex: 0 0 auto; color: var(--c); background: var(--cl); font-size: 15px; }
.ad-lc { flex: 1; min-width: 0; }
.ad-lc b { display: block; font-size: 14px; font-weight: 700; }
.ad-lc small { display: block; margin-top: 2px; font-size: 12.5px; color: var(--fm-muted); line-height: 1.4; }
.ad-arr { color: var(--fm-muted); font-size: 12px; }
.ad-link.is-off { background: #FBFCFD; cursor: default; }
.ad-link.is-off:hover { border-color: var(--fm-line); background: #FBFCFD; }
.ad-link.is-off .ad-li, .ad-link.is-off .ad-lc { filter: grayscale(.55); opacity: .8; }
.ad-soon { flex: 0 0 auto; font-size: 11.5px; font-weight: 700; color: #9A4F08; background: #FFF4E5; border-radius: 99px; padding: 3px 9px; white-space: nowrap; }
/* a link the user has no permission for */
.ad-noperm { color: #C8321F; background: #FDECEA; }
.ad-noperm i { font-size: 10px; }
html[dir=rtl] .ad-arr { transform: scaleX(-1); }
</style>
