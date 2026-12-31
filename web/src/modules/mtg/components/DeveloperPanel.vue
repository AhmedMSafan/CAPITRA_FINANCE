<template>
  <!--
    Customer 360 › Real Estate Developer (Ahmed, 1 Jan 2027), as the Consumer Finance Supplier tab: the developer of a CRM customer with the Real
    Estate Developer role, made when the role is activated. Its limit (a new limit waits for approval in the Inbox) and risk level, its projects,
    portfolios and signatories. Its names and registration are the customer's, changed in Profile.
  -->
  <div class="cf-panel">
    <header class="c3-panel-head dv-head">
      <h3>
        <span class="fa fa-building-o" aria-hidden="true"></span>
        <span dir="ltr">{{ dev ? dev.developerCode : tr('Real Estate Developer') }}</span>
        <span v-if="dev" class="fx-chip" :class="dev.isActive ? 'fx-chip--info' : 'fx-chip--plain'">{{ tr(dev.isActive ? 'Active' : 'Inactive') }}</span>
      </h3>
    </header>

    <div v-if="loaded && !dev" class="fx-empty"><span class="fa fa-info-circle" aria-hidden="true"></span>{{ tr('Activate the Real Estate Developer role in Roles and Programs: it makes the developer.') }}</div>

    <template v-if="dev">
      <div class="dv-facts">
        <div><small>{{ tr('Limit') }}</small><b>{{ dev.limit.limit === null ? tr('Not set') : money(dev.limit.limit) }}</b></div>
        <div><small>{{ tr('Used') }}</small><b>{{ money(dev.limit.used) }}</b></div>
        <div><small>{{ tr('Available') }}</small><b :class="{ 'dv-bad': (dev.limit.left ?? 0) < 0 }">{{ dev.limit.left === null ? '—' : money(dev.limit.left) }}</b></div>
        <div><small>{{ tr('Counted as') }}</small><b>{{ tr(dev.limit.basisName) }}</b></div>
      </div>

      <div class="fc-tabs cf-sub" role="tablist">
        <button v-for="t in tabs" :key="t.key" type="button" role="tab" class="fc-tab" :aria-selected="tab === t.key" @click="tab = t.key">
          <span class="fa" :class="t.icon" aria-hidden="true"></span>{{ tr(t.label) }}<em v-if="t.count !== undefined">{{ t.count }}</em>
        </button>
      </div>

      <!-- Limit -->
      <div v-if="dev" v-show="tab === 'limit'" class="dv-pane">
        <div class="dv-grid">
          <div class="dv-f"><span>{{ tr('Limit') }}</span><b class="dv-val">{{ dev.limit.limit === null ? tr('Not set') : money(dev.limit.limit) }}</b></div>
          <div class="dv-f"><span>{{ tr('Counted as') }}</span><b class="dv-val">{{ tr(dev.limit.basisName) }}</b></div>
          <div class="dv-f"><span>{{ tr(dev.limit.basis === 'TOTAL' ? 'Paid portfolios, purchase value' : 'Paid portfolios, still due') }}</span>
            <b class="dv-val">{{ money(dev.limit.basis === 'TOTAL' ? dev.limit.paidTotal : dev.limit.paidOutstanding) }}</b></div>
          <div class="dv-f"><span>{{ tr('Approved, not paid yet') }}</span><b class="dv-val">{{ money(dev.limit.approvedNotPaid) }}</b></div>
          <div class="dv-f"><span>{{ tr('Used') }}</span><b class="dv-val">{{ money(dev.limit.used) }}</b></div>
          <div class="dv-f"><span>{{ tr('Left') }}</span><b class="dv-val" :class="{ 'dv-bad': (dev.limit.left ?? 0) < 0 }">{{ dev.limit.left === null ? '—' : money(dev.limit.left) }}</b></div>
        </div>
        <div class="dv-grid">
          <label class="dv-f"><span>{{ tr('Risk level') }}</span>
            <span class="dv-risk"><select v-model="risk" :disabled="!canEdit"><option :value="null">—</option>
              <option v-for="r in dev.riskLevels" :key="r.value" :value="r.value">{{ r.label }}</option></select>
              <button v-if="canEdit && risk !== dev.riskLevelCode" type="button" class="dv-save" :disabled="busy" @click="saveRisk">{{ tr('Save') }}</button></span></label>
        </div>
        <p class="dv-note"><span class="fa fa-info-circle" aria-hidden="true"></span>{{ tr('A purchased portfolio of this developer is checked against its limit when it is approved. What is counted is set in Purchased Portfolio Settings.') }}</p>

        <div v-if="dev.limit.pendingLimit !== null" class="dv-pending">
          <span class="fa fa-clock-o" aria-hidden="true"></span>
          <span>{{ tr('New limit waits for approval') }}: <b>{{ money(dev.limit.pendingLimit) }}</b> · {{ dev.limit.pendingReason }} · {{ dev.limit.pendingBy }}</span>
        </div>
        <template v-else-if="canEdit">
          <h3 class="dv-h">{{ tr(dev.limit.limit === null ? 'Set the limit' : 'Change the limit') }}</h3>
          <div class="dv-grid">
            <label class="dv-f"><span>{{ tr('New limit') }} <b>*</b></span><input v-model.number="newLimit" type="number" min="0" step="0.01">
              <small v-if="errors.amount" class="dv-err">{{ tr(errors.amount) }}</small></label>
            <label class="dv-f dv-wide"><span>{{ tr('Why') }} <b>*</b></span><input v-model="limitReason" maxlength="500">
              <small v-if="errors.reason" class="dv-err">{{ tr(errors.reason) }}</small></label>
          </div>
          <div class="dv-actions">
            <button type="button" class="dv-save" :disabled="busy" @click="askLimit"><span class="fa fa-paper-plane" aria-hidden="true"></span>{{ tr('Send for approval') }}</button>
          </div>
        </template>
      </div>

      <!-- Portfolios -->
      <div v-if="dev" v-show="tab === 'portfolios'" class="dv-pane">
        <div class="fx-table-wrap">
          <table class="fx-table gs">
            <thead><tr><th>{{ tr('Portfolio') }}</th><th>{{ tr('Project') }}</th><th>{{ tr('Status') }}</th><th class="fx-r">{{ tr('Amount') }}</th>
              <th>{{ tr('Paid on') }}</th><th class="fx-r">{{ tr('Still due') }}</th></tr></thead>
            <tbody>
              <tr v-for="p in dev.portfolios" :key="p.portfolioId">
                <td><RouterLink :to="{ name: 'mtg-203', query: { P203_PORTFOLIO_ID: p.portfolioId } }">{{ p.portfolioNo }}</RouterLink></td>
                <td>{{ p.project }}</td>
                <td><span class="gs-st" :class="p.statusCode === 'REJECTED' ? 'grey' : p.statusCode === 'APPROVED' || p.statusCode === 'BOARD_REVIEW_ACCEPTED' || p.paidOn ? 'navy' : 'amber'">{{ tr(p.status) }}</span></td>
                <td class="fx-r">{{ money(p.amount) }}</td><td>{{ p.paidOn ? formatDate(p.paidOn) : '—' }}</td><td class="fx-r">{{ money(p.outstanding) }}</td>
              </tr>
            </tbody>
          </table>
          <div v-if="!dev.portfolios.length" class="fx-empty"><span class="fa fa-folder-open-o" aria-hidden="true"></span>{{ tr('No portfolios yet.') }}</div>
        </div>
      </div>

      <!-- Projects -->
      <div v-if="dev" v-show="tab === 'projects'" class="dv-pane">
        <div class="fx-table-wrap">
          <table class="fx-table gs">
            <thead><tr><th>{{ tr('Project') }}</th><th>{{ tr('Location') }}</th><th>{{ tr('Status') }}</th></tr></thead>
            <tbody>
              <tr v-for="p in dev.projects" :key="p.projectId">
                <td>{{ p.projectCode }}<small class="dv-sub">{{ p.name }}</small></td><td>{{ p.location ?? '—' }}</td>
                <td><span class="gs-st" :class="p.isActive ? 'navy' : 'grey'">{{ tr(p.status ?? (p.isActive ? 'Active' : 'Inactive')) }}</span></td>
              </tr>
            </tbody>
          </table>
          <div v-if="!dev.projects.length" class="fx-empty"><span class="fa fa-map-marker" aria-hidden="true"></span>{{ tr('No projects yet.') }}</div>
        </div>
      </div>

      <!-- Signatories -->
      <div v-if="dev" v-show="tab === 'signatories'" class="dv-pane">
        <div class="fx-table-wrap">
          <table class="fx-table gs">
            <thead><tr><th>{{ tr('Name') }}</th><th>{{ tr('National ID') }}</th><th>{{ tr('Job title') }}</th><th>{{ tr('Valid from') }}</th><th>{{ tr('Valid to') }}</th><th>{{ tr('Status') }}</th></tr></thead>
            <tbody>
              <tr v-for="s in dev.signatories" :key="s.signatoryId">
                <td>{{ s.name }}</td><td>{{ s.nationalId ?? '—' }}</td><td>{{ s.jobTitle ?? '—' }}</td>
                <td>{{ s.validFrom ? formatDate(s.validFrom) : '—' }}</td><td>{{ s.validTo ? formatDate(s.validTo) : '—' }}</td>
                <td><span class="gs-st" :class="s.isActive ? 'navy' : 'grey'">{{ tr(s.isActive ? 'Active' : 'Inactive') }}</span></td>
              </tr>
            </tbody>
          </table>
          <div v-if="!dev.signatories.length" class="fx-empty"><span class="fa fa-user-o" aria-hidden="true"></span>{{ tr('No signatories yet.') }}</div>
        </div>
      </div>
    </template>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/grid-style.css'
import { computed, onMounted, reactive, ref } from 'vue'
import { hasPermission } from '@/shared/auth/session'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { tr } from '@/shared/layout/language'
import { formatDate } from '@/shared/format/datetime'
import { developersApi, type MtgDeveloper } from '../api/developers.api'

const props = defineProps<{ clientId: number }>()
const canEdit = hasPermission('MTG.MASTER_DATA.EDIT')
const dev = ref<MtgDeveloper | null>(null)
const loaded = ref(false)
const tab = ref('limit')
const busy = ref(false)
const errors = reactive<Record<string, string>>({})
const newLimit = ref<number | null>(null)
const limitReason = ref('')
const risk = ref<string | null>(null)

const tabs = computed(() => [
  { key: 'limit', label: 'Limit', icon: 'fa-tachometer', count: undefined as number | undefined },
  { key: 'portfolios', label: 'Portfolios', icon: 'fa-folder-open-o', count: dev.value?.portfolios.length },
  { key: 'projects', label: 'Projects', icon: 'fa-map-marker', count: dev.value?.projects.length },
  { key: 'signatories', label: 'Signatories', icon: 'fa-pencil-square-o', count: dev.value?.signatories.length }
])

const egp = new Intl.NumberFormat('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
const money = (n: number) => egp.format(n)

function setErrors(err: unknown) {
  Object.keys(errors).forEach((k) => delete errors[k])
  const found = (err as { problem?: { errors?: Record<string, string[]> } } | null)?.problem?.errors
  if (found && Object.keys(found).length) for (const [k, v] of Object.entries(found)) errors[k] = v[0] ?? ''
  else if (err instanceof Error) showError(err.message)
}

async function load() {
  try {
    dev.value = (await developersApi.byClient(props.clientId)) || null
    risk.value = dev.value?.riskLevelCode ?? null
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  } finally {
    loaded.value = true
  }
}

/** The risk level, the one detail of the developer kept in Mortgage. */
async function saveRisk() {
  const d = dev.value
  if (!d) return
  busy.value = true
  try {
    await developersApi.update(d.developerId, {
      developerCode: d.developerCode, legalNameAr: d.legalNameAr, legalNameEn: d.legalNameEn, commercialRegNo: d.commercialRegNo, taxRegNo: d.taxRegNo,
      incorporationDate: d.incorporationDate, addressText: d.addressText, phoneNo: d.phoneNo, emailAddress: d.emailAddress, riskLevelCode: risk.value, isActive: d.isActive
    })
    showSuccess(tr('Saved.'))
    await load()
  } catch (err) {
    setErrors(err)
  } finally {
    busy.value = false
  }
}

async function askLimit() {
  const d = dev.value
  if (!d) return
  busy.value = true
  try {
    await developersApi.requestLimit(d.developerId, newLimit.value ?? 0, limitReason.value)
    newLimit.value = null
    limitReason.value = ''
    setErrors({})
    showSuccess(tr('Sent for approval.'))
    await load()
  } catch (err) {
    setErrors(err)
  } finally {
    busy.value = false
  }
}

onMounted(load)
</script>

<style scoped>
.dv-head h3 { display: flex; align-items: center; gap: 10px; }
.cf-sub { padding-inline: 4px; }
.dv-facts { display: flex; gap: 12px; margin: 12px 0 14px; }
.dv-facts > div { flex: 1 1 0; display: grid; gap: 4px; background: #fff; border: 1px solid #e3e8ec; border-radius: 10px; padding: 12px 16px; }
.dv-facts small { font-size: 13px; color: #5b6b7b; }
.dv-facts b { font-size: 18px; color: #10223a; }
.dv-tabs { padding-inline: 16px; }
.dv-pane { padding: 16px 20px 20px; display: grid; gap: 14px; }
.dv-grid { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 14px 18px; }
.dv-f { display: grid; gap: 6px; }
.dv-f > span { font-size: 13px; color: #5b6b7b; }
.dv-f > span b { color: #c0392b; }
.dv-f input, .dv-f select, .dv-val { font-size: 15px; color: #10223a; background: #f7f9fb; border: 1px solid #9fb0c3; border-radius: 6px; padding: 8px 12px; min-height: 40px; font-weight: 400; }
.dv-f input:disabled, .dv-f select:disabled { opacity: 1; }
.dv-full { grid-column: 1 / -1; }
.dv-wide { grid-column: span 2; }
.dv-check { display: flex; align-items: center; gap: 8px; font-size: 15px; color: #10223a; }
.dv-err { color: #c0392b; font-size: 12px; }
.dv-actions { display: flex; justify-content: flex-end; }
.dv-crm { display: flex; align-items: center; gap: 8px; margin: 0 0 14px; padding: 10px 14px; border-radius: 8px; background: #e6edf7; color: #10223a; font-size: 13.5px; }
.dv-crm .fa { color: #2b4c7e; }
.dv-save { display: inline-flex; align-items: center; gap: 8px; background: #E87722; color: #fff; border: 0; border-radius: 6px; padding: 10px 20px; font-size: 14px; font-weight: 600; cursor: pointer; }
.dv-save:disabled { opacity: .6; cursor: default; }
.dv-bad { color: #c0392b !important; }
.dv-note { display: flex; gap: 6px; align-items: center; margin: 0; font-size: 13px; color: #5b6b7b; }
.dv-pending { display: flex; gap: 8px; align-items: center; padding: 10px 14px; border: 1px solid #f0d9a8; background: #fff8e8; border-radius: 8px; color: #10223a; }
.dv-h { margin: 6px 0 0; font-size: 15px; font-weight: 600; color: #2b4c7e; }
.dv-risk { display: flex; gap: 8px; align-items: center; }
.dv-risk select { flex: 1; }
.dv-sub { display: block; font-size: 12px; color: #5b6b7b; }
@media (max-width: 900px) { .dv-grid { grid-template-columns: 1fr; } .dv-facts { flex-direction: column; } .dv-wide { grid-column: auto; } }
</style>
