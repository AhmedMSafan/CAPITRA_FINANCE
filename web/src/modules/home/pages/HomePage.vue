<template>
  <!-- App 100 (FINOVA launcher) page 1 "Home", region "Applications": the same markup and CSS (the page's inline CSS),
       with each card opening this app's module instead of an APEX application. -->
  <!-- Home (Ahmed, 30 Nov 2026): the person's own work first, then the main applications and the common services.
       The Mortgage, Collection and Lending sub-pages (group) keep the APEX launcher below. -->
  <div v-if="!group" class="hm">
    <div class="hm-hello">
      <div>
        <h1>{{ tr(greeting) }}{{ tr(',') }} {{ firstName }}</h1>
        <p>{{ todayLong }}<template v-if="myTasks !== null"> · <b>{{ myTasks.length }}</b> {{ tr(myTasks.length === 1 ? 'task waiting for you' : 'tasks waiting for you') }}<template v-if="lateCount">, <b class="hm-bad">{{ lateCount }} {{ tr('late') }}</b></template></template></p>
      </div>
      <div class="hm-hello-r">
        <label v-if="taskRoles.length > 1" class="hm-role">{{ tr('Showing work for') }}
          <select v-model="role"><option value="">{{ tr('All my roles') }}</option><option v-for="r in taskRoles" :key="r" :value="r">{{ r }}</option></select>
        </label>
        <router-link class="hm-req" to="/workflow/start"><span class="fa fa-file-text-o" aria-hidden="true"></span>{{ tr('Start a request') }}</router-link>
      </div>
    </div>

    <div class="hm-h"><h2>{{ tr('Your work') }}</h2><span class="hm-ln"></span><router-link to="/workflow/inbox">{{ tr('Open inbox') }} ({{ myTasks?.length ?? 0 }}) →</router-link></div>
    <div class="hm-box hm-tasks">
      <div v-if="myTasks === null" class="hm-empty">{{ tr('Loading your tasks…') }}</div>
      <div v-else-if="!shownTasks.length" class="hm-empty"><span class="fa fa-check-circle" aria-hidden="true"></span>{{ tr('Nothing is waiting for you. Well done.') }}</div>
      <router-link v-for="r in shownTasks" :key="r.t.inboxId" class="hm-task" :to="{ name: 'workflow-task', params: { inboxId: r.t.inboxId } }" :style="{ '--c': r.color }">
        <span class="hm-bar"></span>
        <span class="hm-step"><small>{{ tr(r.line) }}</small>{{ tr(r.t.stepName || r.t.stepCode || r.t.subject || '') }}</span>
        <span class="hm-who">{{ r.t.clientName || r.t.subject || '—' }}<small>{{ r.t.entityRef || r.t.workflowName || `#${r.t.taskId}` }}</small></span>
        <span class="hm-amt">{{ r.amount }}</span>
        <span class="hm-age" :class="r.cls">{{ r.age }}</span>
        <span class="hm-start">{{ tr('Start') }} →</span>
      </router-link>
      <router-link v-if="filteredTasks.length > shownTasks.length" class="hm-more" to="/workflow/inbox">{{ tr('See all') }} {{ filteredTasks.length }} {{ tr('tasks in the inbox') }} →</router-link>
    </div>

    <div class="hm-h"><h2>{{ tr('Main applications') }}</h2><span class="hm-ln"></span><small>{{ tr('the business lines') }}</small></div>
    <div class="hm-main">
      <router-link v-for="app in mainApps" :key="app.name" :to="app.to!" class="hm-app" :style="{ '--c': app.color, '--cl': app.tint }">
        <span class="hm-ico" v-html="icon(app.icon, 22)"></span><span class="hm-go" v-html="icon(ARROW, 16)"></span>
        <b>{{ tr(app.name) }}</b><small>{{ tr(app.descr) }}</small>
      </router-link>
    </div>

    <div class="hm-h"><h2>{{ tr('Common services') }}</h2><span class="hm-ln"></span><small>{{ tr('used by every business line') }}</small></div>
    <div class="hm-common">
      <router-link v-for="app in tier(2)" :key="app.name" :to="app.to!" class="hm-svc" :style="{ '--c': app.color, '--cl': app.tint }">
        <span class="hm-ico hm-ico--s" v-html="icon(app.icon, 18)"></span>
        <b>{{ tr(app.name === 'Customer Relationship Management' ? 'CRM' : app.name) }}<em v-if="app.inbox && myTasks?.length">{{ myTasks.length }}</em></b>
      </router-link>
    </div>
  </div>

  <div v-else class="fm">
    <section class="fm-hero">
      <div class="fm-hero-l">
        <span class="fm-eyebrow"><i></i>{{ tr('CAPITRA · Digital Finance Platform') }}</span>
        <h1><span>{{ tr(greeting) }}</span>{{ tr(',') }} <em>{{ displayName }}</em></h1>
        <p>{{ tr('Choose an application to continue. You are signed in once for all CAPITRA applications.') }}</p>
        <div class="fm-cta">
          <router-link class="fm-btn fm-btn--inbox" to="/workflow/inbox">
            <svg width="17" height="17" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M22 12h-6l-2 3h-4l-2-3H2" /><path d="M5.45 5.11 2 12v6a2 2 0 0 0 2 2h16a2 2 0 0 0 2-2v-6l-3.45-6.89A2 2 0 0 0 16.76 4H7.24a2 2 0 0 0-1.79 1.11z" /></svg>
            <span>{{ tr('Open my inbox') }}</span><em>{{ tasks === null ? 0 : tasks }}</em>
          </router-link>
          <!-- user-defined workflows (vacation, expense...): every user starts them here, on their document -->
          <router-link class="fm-btn fm-btn--request" to="/workflow/start">
            <svg width="17" height="17" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z" /><path d="M14 2v6h6" /><path d="M12 18v-6" /><path d="M9 15h6" /></svg>
            <span>{{ tr('Start a request') }}</span>
          </router-link>
        </div>
      </div>
      <div class="fm-kpis">
        <div><b>{{ live }}</b><span>{{ tr('Live applications') }}</span></div>
        <router-link class="fm-kpi-link" to="/workflow/inbox"><b>{{ tasks === null ? '–' : tasks }}</b><span>{{ tr('Workflow tasks for you') }}</span></router-link>
        <div><b>{{ today }}</b><span>{{ tr('Today') }}</span></div>
      </div>
    </section>

    <div class="fm-sec">
      <h2>{{ tr(group === 'mortgage' ? 'Mortgage applications' : group === 'collection' ? 'Collection and repayments' : group === 'lending' ? 'Consumer Finance' : group === 'treasury' ? 'Treasury' : 'Business applications') }}</h2>
      <router-link v-if="group" to="/" class="fm-back"><span v-html="icon(BACK, 15)"></span>{{ tr('All applications') }}</router-link>
    </div>
    <div class="fm-grid fm-grid--1">
      <component :is="app.to ? 'router-link' : 'div'" v-for="app in business" :key="app.name" :to="app.to" class="fm-card fm-card--t1"
                 :class="{ 'is-off': !app.to }" :aria-disabled="app.to ? undefined : 'true'" :style="{ '--c': app.color, '--cl': app.tint }">
        <div class="fm-top"><span class="fm-ico" v-html="icon(app.icon)"></span><span class="fm-pill" :class="app.to ? 'fm-pill--live' : 'fm-pill--soon'">{{ tr(app.to ? 'Live' : 'Coming soon') }}</span></div>
        <div class="fm-body">
          <small>{{ tr(app.short) }}</small><h3>{{ tr(app.name) }}</h3><p>{{ tr(app.descr) }}</p>
          <ul v-if="app.feats.length" class="fm-feats"><li v-for="f in app.feats" :key="f">{{ tr(f) }}</li></ul>
        </div>
        <div class="fm-foot">
          <span v-if="app.to" class="fm-go">{{ tr('Open ' + app.short) }}<span v-html="icon(ARROW, 16)"></span></span>
          <span v-else class="fm-muted">{{ tr('In preparation · available soon') }}</span>
        </div>
      </component>
    </div>

    <div v-if="!group" class="fm-sec"><h2>{{ tr('Shared services') }}</h2></div>
    <div v-if="!group" class="fm-grid fm-grid--2">
      <router-link v-for="app in tier(2)" :key="app.name" :to="app.to!" class="fm-card fm-card--t2" :style="{ '--c': app.color, '--cl': app.tint }">
        <div class="fm-top"><span class="fm-ico" v-html="icon(app.icon)"></span><span class="fm-pill fm-pill--live">{{ tr('Live') }}</span></div>
        <div class="fm-body"><small>{{ tr(app.short) }}</small><h3>{{ tr(app.name) }}</h3><p>{{ tr(app.descr) }}</p></div>
        <div v-if="app.inbox && tasks !== null" class="fm-note"><b>{{ tasks }}</b> {{ tr(tasks === 1 ? 'task waiting in your inbox' : 'tasks waiting in your inbox') }}</div>
        <div class="fm-foot"><span class="fm-go">{{ tr('Open ' + app.short) }}<span v-html="icon(ARROW, 16)"></span></span></div>
      </router-link>
    </div>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import type { WorkflowInboxTask } from '@/modules/wfe/models/workflow'
import { getUser } from '@/shared/auth/session'
import { language, tr } from '@/shared/layout/language'
import { workflowService } from '@/modules/wfe/services/workflowService'

type App = { tier: 1 | 2 | 'mortgage' | 'collection' | 'lending' | 'treasury'; name: string; short: string; descr: string; to: string | null; color: string; tint: string; icon: string; feats: string[]; inbox?: boolean }

// group 'mortgage' (route /mortgage-applications) shows the three mortgage applications behind the Mortgage card;
// group 'collection' (route /collection-repayments) the two APEX App 136 functions behind the Collection and Repayments card
const props = defineProps<{ group?: 'mortgage' | 'collection' | 'lending' | 'treasury' }>()

const user = getUser()
const displayName = user?.fullName?.trim() || user?.userName?.trim() || 'CAPITRA User'
const hour = new Date().getHours()
const greeting = hour < 12 ? 'Good morning' : hour < 18 ? 'Good afternoon' : 'Good evening'
const today = new Date().toLocaleDateString(language.value === 'AR' ? 'ar-EG-u-nu-latn' : undefined, { day: 'numeric', month: 'short' })

const ARROW = '<path d="M5 12h14M13 5l7 7-7 7"/>'
const BACK = '<path d="M19 12H5M11 19l-7-7 7-7"/>'
// the card icons of the APEX page (its svg() function)
const icon = (paths: string, size = 24) =>
  `<svg width="${size}" height="${size}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${paths}</svg>`

// Home shows two business cards, Mortgage and Factoring, with the FINOVA_FINANCEING home texts; Mortgage opens the APEX page's
// three mortgage cards (reg calls), each pointed at this app's module. Personal Mortgage is not built here yet.
const apps: App[] = [
  { tier: 1, name: 'Mortgage', short: 'Mortgage', descr: 'Mortgage portfolio purchase, approvals, disbursement, repayment schedules and monitoring.',
    to: '/mortgage-applications', color: '#E87722', tint: '#FFF1E6', icon: '<path d="M3 11l9-7 9 7"/><path d="M5 10v10h14V10"/><path d="M10 20v-5h4v5"/>',
    feats: ['Portfolio Acquisition', 'Subsidized Mortgage Finance', 'Personal Mortgage'] },
  { tier: 1, name: 'Factoring', short: 'Factoring', descr: 'Manage factoring applications, agreements, limits, funding and operational processing.',
    to: '/factoring', color: '#00636D', tint: '#E6F3F4',
    icon: '<path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z"/><path d="M14 2v6h6"/><path d="M12 18v-1M12 11v1"/><path d="M10 16.2c.4.5 1.1.8 2 .8 1.1 0 2-.6 2-1.5s-.9-1.3-2-1.5-2-.6-2-1.5.9-1.5 2-1.5c.9 0 1.6.3 2 .8"/>',
    feats: [] },
  // Screening (the FINOVA screening app merged in): the Federation Final List, its decisions and the member companies' inquiries
  { tier: 1, name: 'Screening', short: 'Screening', descr: 'The Federation Final List: letters, decisions approved through the workflow, and member company screening.',
    to: '/screening', color: '#E87722', tint: '#FDF0E6',
    icon: '<circle cx="11" cy="11" r="7"/><path d="m20 20-3.5-3.5"/><path d="M8.5 11l2 2 3.5-4"/>',
    feats: ['Federation Final List', 'Decisions', 'Member companies', 'Screening Portal'] },
  // Consumer Finance (Microfinance removed 16 Dec 2026): its card opens the module's own cards, as Mortgage does
  { tier: 1, name: 'Consumer Finance', short: 'Consumer Finance', descr: 'Consumer finance: payout, repayments, end of day, write-off and recovery.',
    to: '/lending', color: '#7A3E9D', tint: '#F4ECF9',
    icon: '<rect x="2" y="5" width="20" height="14" rx="2"/><path d="M2 10h20"/><path d="M6 15h4"/><circle cx="17" cy="15" r="1.5"/>',
    feats: ['Consumer Finance Workspace', 'Finances', 'End of Day', 'Consumer Finance Parameters', 'Finance Calculator'] },
  { tier: 'lending', name: 'Finances', short: 'Finances', descr: 'Consumer finance: schedule, payout, payments, paying early, write-off and recovery.',
    to: '/lnd/loans', color: '#7A3E9D', tint: '#F4ECF9', icon: '<path d="M8 6h13M8 12h13M8 18h13"/><path d="M3 6h.01M3 12h.01M3 18h.01"/>', feats: [] },
  { tier: 'lending', name: 'Consumer Finance end of day', short: 'End of Day', descr: 'Lending\'s part of the night batch: its days, the finances in non-accrual and those proposed for write-off.',
    to: '/lnd/eod', color: '#00636D', tint: '#E6F3F4', icon: '<circle cx="12" cy="12" r="9"/><path d="M12 7v5l3 2"/>', feats: [] },
  { tier: 'lending', name: 'Consumer Finance Parameters', short: 'Parameters', descr: 'The legal limits and policy values of each licence, each with an effective date and a second user\'s approval.',
    to: '/lnd/parameters', color: '#E87722', tint: '#FFF1E6', icon: '<path d="M4 21v-7M4 10V3M12 21v-9M12 8V3M20 21v-5M20 12V3"/><path d="M1 14h6M9 8h6M17 16h6"/>', feats: [] },
  // APEX App 136 "Collection And Repayments": its Home cards except Cheques Movements; not built yet
  { tier: 'lending', name: 'Finance Calculator', short: 'Calculator', descr: 'Repayment schedules with saved scenarios, starting from the rate in force in Rate Maintenance.',
    to: '/tools/loan-calculator', color: '#B4570E', tint: '#FFF1E6',
    icon: '<rect x="4" y="2" width="16" height="20" rx="2"/><path d="M8 6h8"/><path d="M8 11h.01M12 11h.01M16 11h.01M8 15h.01M12 15h.01M16 15h.01M8 19h.01M12 19h8"/>', feats: [] },
  { tier: 1, name: 'Collection and Repayments', short: 'Collection', descr: 'Cheques collection and customer repayment transactions.',
    to: '/collection-repayments', color: '#E87722', tint: '#FFF1E6',
    icon: '<rect x="2" y="6" width="20" height="12" rx="2"/><circle cx="12" cy="12" r="2.5"/><path d="M6 12h.01M18 12h.01"/>',
    feats: ['Customer Payment Sources', 'Cheques Collection', 'Cheque Collection History', 'Pay Customer Dues', 'Customer Payments History', 'Collections Worklist', 'Collections Dashboard'] },
  { tier: 'collection', name: 'Customer Payment Sources', short: 'Received', descr: 'Money received from customers: bank transfers and collected cheques.',
    to: '/collection-repayments/payment-sources', color: '#E87722', tint: '#FFF1E6', icon: '<rect x="3" y="4" width="18" height="18" rx="2"/><path d="M16 2v4M8 2v4M3 10h18"/>', feats: [] },
  { tier: 'collection', name: 'Cheques Collection', short: 'Collection', descr: 'Reconcile due factoring cheques against bank statements and record collected, bounced, or rejected results.',
    to: '/collection-repayments/cheques', color: '#00636D', tint: '#E6F3F4', icon: '<path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2"/><circle cx="9" cy="7" r="4"/><path d="M19 8v6M22 11h-6"/>', feats: [] },
  { tier: 'collection', name: 'Cheque Collection History', short: 'History', descr: 'Each cheque collection run: its cheques, the results and the GL entry.',
    to: '/collection-repayments/batches', color: '#E87722', tint: '#FFF1E6', icon: '<path d="M8 6h13M8 12h13M8 18h13"/><path d="M3 6h.01M3 12h.01M3 18h.01"/>', feats: [] },
  { tier: 'collection', name: 'Pay Customer Dues', short: 'Dues', descr: 'Pay a customer\'s due from the customer\'s payment sources.',
    to: '/collection-repayments/customer-payments', color: '#00636D', tint: '#E6F3F4', icon: '<path d="M4 22V4"/><path d="M4 4h12l-2 4 2 4H4"/>', feats: [] },
  { tier: 'collection', name: 'Customer Payments History', short: 'Payments', descr: 'Every payment of a due by every customer, with its sources and GL entry.',
    to: '/collection-repayments/payments-history', color: '#E87722', tint: '#FFF1E6', icon: '<path d="M3 12a9 9 0 1 0 3-6.7L3 8"/><path d="M3 3v5h5"/><path d="M12 7v5l3 2"/>', feats: [] },
  { tier: 'collection', name: 'Collections Worklist', short: 'Overdue', descr: 'Every overdue finance: assign collectors, log calls, visits and letters, and follow promises to pay.',
    to: '/collection-repayments/collections', color: '#146B43', tint: '#E6F4EC', icon: '<path d="M22 16.9v3a2 2 0 0 1-2.2 2 19.8 19.8 0 0 1-8.6-3.1 19.5 19.5 0 0 1-6-6A19.8 19.8 0 0 1 2.1 4.2 2 2 0 0 1 4.1 2h3a2 2 0 0 1 2 1.7c.1.9.4 1.8.7 2.7a2 2 0 0 1-.5 2.1L8 9.8a16 16 0 0 0 6 6l1.3-1.3a2 2 0 0 1 2.1-.4c.9.3 1.8.6 2.7.7a2 2 0 0 1 1.7 2z"/>', feats: [] },
  { tier: 'collection', name: 'Collections Dashboard', short: 'Dashboard', descr: 'Overdue by bucket, promises kept and broken, and each collector\'s results.',
    to: '/collection-repayments/collections/dashboard', color: '#2B4C7E', tint: '#EEF2F8', icon: '<path d="M3 3v18h18"/><path d="M7 15v3M12 10v8M17 6v12"/>', feats: [] },
  { tier: 'treasury', name: 'Banks', short: 'Banks', descr: 'Banks, their current accounts, facilities and tranches, and the bank rules.',
    to: '/trs/banks', color: '#00636D', tint: '#E6F3F4',
    icon: '<path d="M3 21h18"/><path d="M4 10h16"/><path d="M12 3l9 5H3z"/><path d="M6 10v8M10 10v8M14 10v8M18 10v8"/>', feats: [] },
  { tier: 'treasury', name: 'Transaction Posting', short: 'Transaction Posting', descr: 'Capital increase and insurance premium to the insurer, approved by a second user.',
    to: '/trs/transaction-posting', color: '#E87722', tint: '#FFF1E6',
    icon: '<path d="M7 4L3 8l4 4"/><path d="M3 8h14"/><path d="M17 20l4-4-4-4"/><path d="M21 16H7"/>', feats: [] },
  { tier: 'mortgage', name: 'Portfolio Acquisition', short: 'Portfolio', descr: 'Evaluate, screen and acquire real-estate financing portfolios through one controlled, fully audited workflow.',
    to: '/mortgage', color: '#E87722', tint: '#FFF1E6', icon: '<path d="M3 21h18"/><path d="M5 21V7l7-4 7 4v14"/><path d="M9 21v-6h6v6"/><path d="M9 10h.01M15 10h.01"/>',
    feats: ['Due diligence & AML screening', 'Committee approval', 'Acquisition tracking'] },
  { tier: 'mortgage', name: 'Subsidized Mortgage Finance', short: 'Subsidized', descr: 'Government-subsidised home finance: eligibility, subsidy calculation and disbursement under programme rules.',
    to: '/mortgage-finance', color: '#14734F', tint: '#E7F6EF',
    icon: '<path d="M3 11l9-7 9 7"/><path d="M5 10v10h14V10"/><path d="M10 15.5c0-1 .9-1.5 2-1.5s2 .5 2 1.5-1 1.3-2 1.5-2 .5-2 1.5.9 1.5 2 1.5 2-.5 2-1.5"/><path d="M12 13v1M12 19v1"/>',
    feats: ['Eligibility checks', 'Subsidy calculation', 'Programme reporting'] },
  { tier: 'mortgage', name: 'Personal Mortgage', short: 'Mortgage', descr: 'Standard mortgage finance: calculation, offer, origination, credit, booking, servicing and collections.',
    to: null, color: '#5B5BD6', tint: '#EEEEFC', icon: '<path d="M3 11l9-7 9 7"/><path d="M5 10v10h14V10"/><path d="M9 17l2-2 2 1.5 3-3.5"/>',
    feats: ['Calculator & customer offers', 'Origination, credit & booking', 'Servicing & collections'] },
  { tier: 2, name: 'Finance Calculator', short: 'Calculator', descr: 'Repayment schedules with saved scenarios, starting from the rate in force in Rate Maintenance.',
    to: '/tools/loan-calculator', color: '#B4570E', tint: '#FFF1E6',
    icon: '<rect x="4" y="2" width="16" height="20" rx="2"/><path d="M8 6h8"/><path d="M8 11h.01M12 11h.01M16 11h.01M8 15h.01M12 15h.01M16 15h.01M8 19h.01M12 19h8"/>', feats: [] },
  { tier: 2, name: 'General Ledger', short: 'GL', descr: 'Segment-based chart of accounts, balanced journals and controlled period close.', to: '/gl', color: '#0E7490', tint: '#E0F2F7',
    icon: '<path d="M4 19.5A2.5 2.5 0 0 1 6.5 17H20V3H6.5A2.5 2.5 0 0 0 4 5.5z"/><path d="M4 19.5A2.5 2.5 0 0 0 6.5 22H20v-5"/><path d="M9 7h7M9 11h5"/>', feats: [] },
  { tier: 2, name: 'Treasury', short: 'Treasury', descr: 'Banks, their current accounts, facilities and tranches, and the bank rules.',
    to: '/trs', color: '#00636D', tint: '#E6F3F4',
    icon: '<path d="M3 21h18"/><path d="M4 10h16"/><path d="M12 3l9 5H3z"/><path d="M6 10v8M10 10v8M14 10v8M18 10v8"/>', feats: [] },
  // Regulatory Reports (30 Dec 2026): the reports sent to iScore and the FRA, starting with the iScore monthly data file
  { tier: 2, name: 'Regulatory Reports', short: 'Regulatory', descr: 'The reports sent to iScore and the Financial Regulatory Authority, starting with the iScore monthly data file.',
    to: '/regulatory-reports', color: '#2b4c7e', tint: '#E8EEF6',
    icon: '<path d="M3 21h18"/><path d="M12 3l9 5H3z"/><path d="M8 11v6M12 11v6M16 11v6"/>', feats: [] },
  { tier: 2, name: 'Workflow Engine', short: 'Workflow', descr: 'Design approval workflows and follow every task, SLA and decision.', to: '/workflowengine', color: '#00636D', tint: '#E6F3F4',
    icon: '<rect x="3" y="3" width="7" height="6" rx="1.5"/><rect x="14" y="15" width="7" height="6" rx="1.5"/><path d="M6.5 9v3a3 3 0 0 0 3 3h4.5"/><circle cx="18" cy="6" r="3"/>', feats: [], inbox: true },
  { tier: 2, name: 'Cheques Wallet', short: 'Wallet', descr: 'Client cheque batches from upload to custody, deposit and collection.', to: '/cheque-wallet', color: '#B4570E', tint: '#FFF1E6',
    icon: '<path d="M20 7H5a2 2 0 0 1 0-4h13v4"/><path d="M3 5v14a2 2 0 0 0 2 2h15V7H5"/><path d="M16 14h.01"/>', feats: [] },
  // End of Day: the night batch of every application, run by an administrator for today or up to a day
  { tier: 2, name: 'End of Day', short: 'End of Day', descr: 'The night batch of every application: daily accrual, period-end invoices, licence notices and more, day by day.',
    to: '/eod', color: '#1E3A5F', tint: '#E8EEF6',
    icon: '<path d="M21 12.8A9 9 0 1 1 11.2 3a7 7 0 0 0 9.8 9.8z"/>', feats: [] },
  // Communication Center: the mail servers every e-mail of CAPITRA goes through, and the log of every e-mail sent
  { tier: 2, name: 'Communication Center', short: 'Communication', descr: 'The mail servers every e-mail goes through, test e-mails, and the log of every e-mail sent.',
    to: '/communication', color: '#0E7490', tint: '#E0F2F7',
    icon: '<path d="M22 2 11 13"/><path d="M22 2 15 22l-4-9-9-4z"/>', feats: [] },
  { tier: 2, name: 'Admin Setup', short: 'Admin', descr: 'Users, roles, modules and platform-wide settings in one place.', to: '/admin', color: '#475569', tint: '#EEF2F6',
    icon: '<circle cx="12" cy="12" r="3"/><path d="M19.4 15a1.7 1.7 0 0 0 .3 1.8l.1.1a2 2 0 1 1-2.8 2.8l-.1-.1a1.7 1.7 0 0 0-1.8-.3 1.7 1.7 0 0 0-1 1.5V21a2 2 0 1 1-4 0v-.1a1.7 1.7 0 0 0-1.1-1.5 1.7 1.7 0 0 0-1.8.3l-.1.1a2 2 0 1 1-2.8-2.8l.1-.1a1.7 1.7 0 0 0 .3-1.8 1.7 1.7 0 0 0-1.5-1H3a2 2 0 1 1 0-4h.1a1.7 1.7 0 0 0 1.5-1.1 1.7 1.7 0 0 0-.3-1.8l-.1-.1a2 2 0 1 1 2.8-2.8l.1.1a1.7 1.7 0 0 0 1.8.3H9a1.7 1.7 0 0 0 1-1.5V3a2 2 0 1 1 4 0v.1a1.7 1.7 0 0 0 1 1.5 1.7 1.7 0 0 0 1.8-.3l.1-.1a2 2 0 1 1 2.8 2.8l-.1.1a1.7 1.7 0 0 0-.3 1.8V9a1.7 1.7 0 0 0 1.5 1H21a2 2 0 1 1 0 4h-.1a1.7 1.7 0 0 0-1.5 1z"/>', feats: [] },
  { tier: 2, name: 'Customer Relationship Management', short: 'CRM', descr: 'Manage clients, customer information, factoring offers and commercial relationships.',
    to: '/crm/customers', color: '#004A52', tint: '#E3EEF0',
    icon: '<circle cx="9" cy="8" r="3"/><circle cx="17" cy="9" r="2.4"/><path d="M3.5 19c0-3 2.4-5 5.5-5s5.5 2 5.5 5"/><path d="M13.8 14.3c2.7-.8 6.2.5 6.7 4.2"/>',
    feats: [] }
]
const tier = (n: App['tier']) => apps.filter((a) => a.tier === n)
const business = computed(() => tier(props.group ?? 1))
// the live applications themselves: the Mortgage and Collection and Repayments cards only open their cards
const live = computed(() => apps.filter((a) => a.to && !['Mortgage', 'Collection and Repayments'].includes(a.name)).length)

const myTasks = ref<WorkflowInboxTask[] | null>(null)
const tasks = computed(() => myTasks.value?.length ?? null)
onMounted(async () => {
  try {
    myTasks.value = await workflowService.getMyInbox()
  } catch {
    myTasks.value = []
  }
})

// ---- the new Home (30 Nov 2026) ----
const firstName = (user?.fullName?.trim() || user?.userName?.trim() || 'CAPITRA User').split(/\s+/)[0]
const todayLong = new Date().toLocaleDateString(language.value === 'AR' ? 'ar-EG-u-nu-latn' : 'en-GB',
  { timeZone: 'Africa/Cairo', weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' })
const MAIN_ORDER = ['Factoring', 'Consumer Finance', 'Mortgage', 'Collection and Repayments', 'Screening']
const mainApps = computed(() => MAIN_ORDER.map((n) => apps.find((a) => a.tier === 1 && a.name === n)).filter((a): a is App => !!a?.to))
// each business line's colour, as on its card
// (matched on the task's module, workflow or entity: LND / LENDING, FCT / FACTORING ...)
const LINES: { keys: string[]; line: string; color: string }[] = [
  { keys: ['LND', 'LEND'], line: 'Consumer Finance', color: '#7A3E9D' }, { keys: ['FCT', 'FACTOR'], line: 'Factoring', color: '#00636D' },
  { keys: ['SCR', 'SCREEN'], line: 'Screening', color: '#B4570E' }, { keys: ['MTG', 'MFF', 'MORTGAGE'], line: 'Mortgage', color: '#E87722' },
  { keys: ['COL', 'COLLECT'], line: 'Collection', color: '#1E3A5F' }, { keys: ['CRM'], line: 'Customers', color: '#004A52' },
  { keys: ['TRS', 'TREASUR'], line: 'Treasury', color: '#0E7490' }
]
function lineOf(t: WorkflowInboxTask) {
  const text = [t.moduleCode, t.entityType, t.workflowCode].map((x) => (x || '').toUpperCase())
  return LINES.find((l) => l.keys.some((k) => text.some((x) => x.startsWith(k)))) ?? { line: t.workflowName || 'Workflow', color: '#00636D' }
}
const role = ref('')
const taskRoles = computed(() => [...new Set((myTasks.value ?? []).map((t) => t.assignedRole).filter((r): r is string => !!r))].sort())
const DAY = 86_400_000
function since(ms: number) {
  const m = Math.max(1, Math.floor(ms / 60000))
  return m < 60 ? `${m} ${tr('min')}` : m < 1440 ? `${Math.floor(m / 60)} ${tr(Math.floor(m / 60) === 1 ? 'hour' : 'hours')}` : `${Math.floor(m / 1440)} ${tr(Math.floor(m / 1440) === 1 ? 'day' : 'days')}`
}
// the same order and the same late / due soon rules as the Inbox
const rows = computed(() => {
  const now = Date.now()
  return (myTasks.value ?? []).map((t) => {
    const due = t.dueDate ? new Date(t.dueDate).getTime() : null
    const soon = t.remindAt ? new Date(t.remindAt).getTime() : due !== null ? due - 2 * DAY : Infinity
    const rank = due !== null && due < now ? 0 : due !== null && now >= soon ? 1 : 2
    const waited = since(now - new Date(t.createdOn).getTime())
    const l = lineOf(t)
    return {
      t, rank, due: due ?? Number.MAX_SAFE_INTEGER, line: l.line, color: l.color,
      age: rank === 0 ? `${since(now - due!)} · ${tr('late')}` : rank === 1 ? `${waited} · ${tr('due soon')}` : waited,
      cls: rank === 0 ? 'bad' : rank === 1 ? 'warn' : 'ok',
      amount: t.amount != null ? `${t.currencyCode ?? ''} ${t.amount.toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 })}`.trim() : '—'
    }
  }).sort((a, b) => a.rank - b.rank || a.due - b.due || a.t.createdOn.localeCompare(b.t.createdOn))
})
const filteredTasks = computed(() => rows.value.filter((r) => !role.value || r.t.assignedRole === role.value))
const shownTasks = computed(() => filteredTasks.value.slice(0, 6))
const lateCount = computed(() => rows.value.filter((r) => r.rank === 0).length)
</script>

<style scoped>
.hm { max-width: 1400px; margin: 0 auto; padding: 26px 28px 44px; color: #1d2b36; }
.hm-hello { display: flex; align-items: flex-end; justify-content: space-between; gap: 16px; flex-wrap: wrap; }
.hm-hello h1 { margin: 0; font-size: 28px; font-weight: 800; letter-spacing: -.4px; }
.hm-hello p { margin: 4px 0 0; font-size: 14.5px; color: #34495a; }
.hm-bad { color: #b42318; }
.hm-hello-r { display: flex; gap: 10px; align-items: center; flex-wrap: wrap; }
.hm-role, .hm-req { display: inline-flex; align-items: center; gap: 8px; padding: 8px 12px; border-radius: 10px; background: #fff; border: 1px solid #e3e8ec; font-size: 13.5px; font-weight: 600; color: #1d2b36; text-decoration: none; }
.hm-role select { border: 0; font: inherit; font-weight: 700; color: #00636D; background: none; }
.hm-req:hover { border-color: #00636D; color: #00636D; }
.hm-h { display: flex; align-items: center; gap: 10px; margin: 26px 0 12px; }
.hm-h h2 { margin: 0; font-size: 13px; font-weight: 800; letter-spacing: 1.5px; text-transform: uppercase; color: #1d2b36; }
.hm-ln { flex: 1; height: 1px; background: #e3e8ec; }
.hm-h a { font-size: 13.5px; font-weight: 700; color: #00636D; text-decoration: none; }
.hm-h small { font-size: 13px; color: #34495a; }
.hm-box { background: #fff; border: 1px solid #e3e8ec; border-radius: 14px; overflow: hidden; }
.hm-empty { padding: 24px; text-align: center; color: #34495a; font-size: 14.5px; }
.hm-empty .fa { margin-inline-end: 8px; color: #14734F; }
.hm-task { display: grid; grid-template-columns: 6px minmax(0, 1.3fr) minmax(0, 1fr) 170px 150px 100px; gap: 16px; align-items: center;
  padding: 13px 18px 13px 0; border-bottom: 1px solid #e3e8ec; color: #1d2b36; text-decoration: none; transition: background .15s; }
.hm-task:hover { background: #f8fafb; }
.hm-bar { align-self: stretch; background: var(--c); }
.hm-step { font-weight: 800; font-size: 15px; }
.hm-step small, .hm-who small { display: block; font-size: 12.5px; }
.hm-step small { font-weight: 700; color: var(--c); text-transform: uppercase; letter-spacing: .3px; }
.hm-who { font-size: 14px; font-weight: 600; }
.hm-who small { font-weight: 500; color: #34495a; }
.hm-amt { font-weight: 800; text-align: end; white-space: nowrap; font-variant-numeric: tabular-nums; }
.hm-age { justify-self: start; padding: 4px 10px; border-radius: 999px; font-size: 12.5px; font-weight: 700; white-space: nowrap; }
.hm-age.ok { background: #E7F6EF; color: #14734F; } .hm-age.warn { background: #FFF1E6; color: #B4570E; } .hm-age.bad { background: #FDECEA; color: #b42318; }
.hm-start { justify-self: end; padding: 8px 14px; border-radius: 10px; background: #00636D; color: #fff; font-weight: 700; font-size: 13.5px; white-space: nowrap; }
.hm-more { display: block; padding: 12px; text-align: center; font-weight: 700; font-size: 13.5px; color: #00636D; text-decoration: none; }
.hm-main { display: grid; grid-template-columns: repeat(5, minmax(0, 1fr)); gap: 12px; }
.hm-app { position: relative; display: flex; flex-direction: column; gap: 4px; padding: 18px 16px 16px; border-radius: 14px; background: #fff; border: 1px solid #e3e8ec;
  overflow: hidden; color: #1d2b36; text-decoration: none; transition: border-color .15s, box-shadow .15s, transform .15s; }
.hm-app::before { content: ""; position: absolute; inset: 0 0 auto 0; height: 4px; background: var(--c); }
.hm-app:hover { border-color: var(--c); box-shadow: 0 10px 24px rgba(2, 42, 47, .10); transform: translateY(-2px); }
.hm-ico { width: 44px; height: 44px; margin-bottom: 8px; border-radius: 12px; display: grid; place-items: center; background: var(--c); color: #fff; }
.hm-ico--s { width: 36px; height: 36px; margin: 0; border-radius: 10px; background: var(--cl); color: var(--c); }
.hm-go { position: absolute; right: 14px; top: 16px; color: var(--c); }
.hm-app b { font-size: 16px; font-weight: 800; }
.hm-app small { font-size: 13px; line-height: 1.4; color: #34495a; display: -webkit-box; -webkit-line-clamp: 2; line-clamp: 2; -webkit-box-orient: vertical; overflow: hidden; }
.hm-common { display: grid; grid-template-columns: repeat(auto-fill, minmax(140px, 1fr)); gap: 10px; }
.hm-svc { display: flex; flex-direction: column; gap: 8px; padding: 14px; border-radius: 12px; background: #fff; border: 1px solid #e3e8ec; color: #1d2b36; text-decoration: none; transition: border-color .15s; }
.hm-svc:hover { border-color: var(--c); }
.hm-svc b { font-size: 13.5px; font-weight: 700; }
.hm-svc em { margin-inline-start: 6px; padding: 1px 7px; border-radius: 999px; background: #E87722; color: #fff; font-style: normal; font-size: 12px; }
[dir='rtl'] .hm-go { right: auto; left: 14px; transform: scaleX(-1); }
[dir='rtl'] .hm-task { padding: 13px 0 13px 18px; }
@media (max-width: 1200px) { .hm-main { grid-template-columns: repeat(3, minmax(0, 1fr)); } .hm-task { grid-template-columns: 6px minmax(0, 1fr) minmax(0, 1fr) auto; row-gap: 8px; } .hm-amt { text-align: start; } }
@media (max-width: 640px) { .hm { padding: 18px 16px 32px; } .hm-main { grid-template-columns: repeat(2, minmax(0, 1fr)); } .hm-task { grid-template-columns: 6px minmax(0, 1fr); } .hm-task > :not(.hm-bar) { grid-column: 2; } .hm-start { justify-self: start; } }
.fm-back { order: 2; display: inline-flex; align-items: center; gap: 6px; margin: 0; line-height: 1; font-size: 13px; font-weight: 600; color: #00636D; text-decoration: none; white-space: nowrap; }
.fm-back span { display: inline-flex; }
/* the same smaller greeting as the Workflow Engine home: it carries the full name */
.fm-hero h1 { font-size: clamp(20px, 1.9vw, 26px); }
/* five shared services (CRM after Admin) on one row on wide screens */
@media (min-width: 1201px) { .fm-grid--2 { grid-template-columns: repeat(5, minmax(0, 1fr)); } }
/* compact cards: an application is a small tile, four on a row on wide screens */
.fm-grid { gap: 12px; }
.fm-grid--1 { grid-template-columns: repeat(4, minmax(0, 1fr)); }
@media (max-width: 1200px) { .fm-grid--1 { grid-template-columns: repeat(3, minmax(0, 1fr)); } }
@media (max-width: 900px) { .fm-grid--1, .fm-grid--2 { grid-template-columns: repeat(2, minmax(0, 1fr)); } }
@media (max-width: 560px) { .fm-grid--1, .fm-grid--2 { grid-template-columns: 1fr; } }
.fm-card, .fm-card--t1 { min-height: 0; gap: 8px; padding: 14px 16px; border-radius: 14px; }
.fm-card::before { height: 3px; }
a.fm-card:hover { transform: translateY(-2px); }
.fm-card--t1::after { width: 110px; height: 110px; right: -45px; bottom: -55px; }
.fm-ico, .fm-card--t1 .fm-ico { width: 36px; height: 36px; border-radius: 10px; }
.fm-ico :deep(svg), .fm-card--t1 .fm-ico :deep(svg) { width: 19px; height: 19px; }
.fm-card--t1 .fm-ico { box-shadow: 0 8px 16px -10px var(--c); }
.fm-pill { height: 20px; padding: 0 8px; font-size: 10.5px; }
.fm-body small { font-size: 10.5px; }
.fm-body h3, .fm-card--t1 .fm-body h3 { margin-top: 2px; font-size: 16px; }
.fm-body p { margin-top: 4px; font-size: 12.5px; line-height: 1.45; display: -webkit-box; -webkit-line-clamp: 2; -webkit-box-orient: vertical; overflow: hidden; }
.fm-feats { flex-direction: row; flex-wrap: wrap; gap: 2px 12px; margin-top: 6px; }
.fm-feats li { font-size: 12px; padding-inline-start: 15px; }
.fm-feats li::before { width: 8px; height: 4px; top: 5px; }
.fm-note { padding: 4px 8px; font-size: 12px; }
.fm-foot { padding-top: 8px; }
.fm-go { font-size: 12.5px; }
.fm-btn--request { background: rgba(255, 255, 255, .1); border: 1px solid rgba(255, 255, 255, .35); color: #fff !important; }
.fm-btn--request:hover { background: rgba(255, 255, 255, .18); border-color: #fff; }
</style>
