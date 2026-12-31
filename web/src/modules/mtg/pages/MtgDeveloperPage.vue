<template>
  <!--
    Purchased Portfolio › a Real Estate Developer (31 Dec 2026): CAPITRA's own page in place of the APEX one. Tabs: Details (the developer's data),
    Limit (the limit, what is used of it and a new limit, approved in the Inbox), Projects and portfolios, Signatories.
  -->
  <div class="fx fc">
    <div class="fx-head">
      <div class="fc-title">
        <span class="fc-title-ic" aria-hidden="true"><span class="fa fa-building-o"></span></span>
        <div>
          <h1>{{ isNew ? tr('New developer') : (dev?.legalNameEn || dev?.legalNameAr || '') }}</h1>
          <p v-if="dev">{{ dev.developerCode }}<template v-if="dev.legalNameEn"> · {{ dev.legalNameAr }}</template></p>
        </div>
      </div>
      <div class="fx-actions">
        <RouterLink :to="{ name: 'mtg-developers' }" class="fx-btn"><span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Back to developers') }}</RouterLink>
      </div>
    </div>

    <!-- the limit at a glance -->
    <div v-if="dev" class="dv-facts">
      <div><small>{{ tr('Limit') }}</small><b>{{ dev.limit.limit === null ? tr('Not set') : money(dev.limit.limit) }}</b></div>
      <div><small>{{ tr('Used') }}</small><b>{{ money(dev.limit.used) }}</b></div>
      <div><small>{{ tr('Left') }}</small><b :class="{ 'dv-bad': (dev.limit.left ?? 0) < 0 }">{{ dev.limit.left === null ? '—' : money(dev.limit.left) }}</b></div>
      <div><small>{{ tr('Counted as') }}</small><b>{{ tr(dev.limit.basisName) }}</b></div>
    </div>

    <section class="fx-card">
      <div class="fc-tabs dv-tabs" role="tablist">
        <button v-for="t in tabs" :key="t.key" type="button" role="tab" class="fc-tab" :aria-selected="tab === t.key" @click="tab = t.key">
          <span class="fa" :class="t.icon" aria-hidden="true"></span>{{ tr(t.label) }}<em v-if="t.count !== undefined">{{ t.count }}</em>
        </button>
      </div>

      <!-- Details -->
      <div v-show="tab === 'details'" class="dv-pane">
        <!-- made from CRM (31 Dec 2026): its details are changed in CRM; only the risk level here -->
        <p v-if="fromCrm" class="dv-crm"><span class="fa fa-info-circle" aria-hidden="true"></span>{{ tr('The details come from the CRM customer.') }}
          <RouterLink :to="{ name: 'crm-customer-workspace', params: { clientId: dev!.clientId! } }">{{ tr('Edit in CRM') }}</RouterLink></p>
        <div class="dv-grid">
          <label class="dv-f"><span>{{ tr('Code') }} <b>*</b></span><input v-model="form.developerCode" maxlength="30" :disabled="!canEdit || fromCrm">
            <small v-if="errors.developerCode" class="dv-err">{{ tr(errors.developerCode) }}</small></label>
          <label class="dv-f"><span>{{ tr('Name in Arabic') }} <b>*</b></span><input v-model="form.legalNameAr" maxlength="300" dir="rtl" :disabled="!canEdit || fromCrm">
            <small v-if="errors.legalNameAr" class="dv-err">{{ tr(errors.legalNameAr) }}</small></label>
          <label class="dv-f"><span>{{ tr('Name in English') }}</span><input v-model="form.legalNameEn" maxlength="300" :disabled="!canEdit || fromCrm"></label>
          <label class="dv-f"><span>{{ tr('Commercial registration') }}</span><input v-model="form.commercialRegNo" maxlength="100" :disabled="!canEdit || fromCrm"></label>
          <label class="dv-f"><span>{{ tr('Tax registration') }}</span><input v-model="form.taxRegNo" maxlength="100" :disabled="!canEdit || fromCrm"></label>
          <label class="dv-f"><span>{{ tr('Incorporation date') }}</span><input v-model="form.incorporationDate" type="date" :disabled="!canEdit || fromCrm"></label>
          <label class="dv-f"><span>{{ tr('Phone') }}</span><input v-model="form.phoneNo" maxlength="100" :disabled="!canEdit || fromCrm"></label>
          <label class="dv-f"><span>{{ tr('Email') }}</span><input v-model="form.emailAddress" type="email" maxlength="320" :disabled="!canEdit || fromCrm"></label>
          <label class="dv-f"><span>{{ tr('Risk level') }}</span>
            <select v-model="form.riskLevelCode" :disabled="!canEdit"><option :value="null">—</option>
              <option v-for="r in dev?.riskLevels ?? riskLevels" :key="r.value" :value="r.value">{{ tr(r.label) }}</option></select></label>
          <label class="dv-f dv-full"><span>{{ tr('Address') }}</span><input v-model="form.addressText" maxlength="1000" :disabled="!canEdit || fromCrm"></label>
          <label class="dv-check"><input v-model="form.isActive" type="checkbox" :disabled="!canEdit || fromCrm">{{ tr('Active') }}</label>
        </div>
        <div v-if="canEdit" class="dv-actions">
          <button type="button" class="dv-save" :disabled="busy" @click="save"><span class="fa fa-floppy-o" aria-hidden="true"></span>{{ tr('Save') }}</button>
        </div>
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

      <!-- Projects and portfolios -->
      <div v-if="dev" v-show="tab === 'portfolios'" class="dv-pane">
        <h3 class="dv-h">{{ tr('Portfolios') }}</h3>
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
        <h3 class="dv-h">{{ tr('Projects') }}</h3>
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
    </section>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import '@/shared/styles/grid-style.css'
import { computed, onMounted, reactive, ref } from 'vue'
import { hasPermission } from '@/shared/auth/session'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { tr } from '@/shared/layout/language'
import { formatDate } from '@/shared/format/datetime'
import { developersApi, type MtgDeveloper, type MtgDeveloperSave } from '../api/developers.api'

const props = defineProps<{ developerId?: number }>()
const canEdit = hasPermission('MTG.MASTER_DATA.EDIT')
const isNew = computed(() => !props.developerId)
const fromCrm = computed(() => !!dev.value?.clientId)
const dev = ref<MtgDeveloper | null>(null)
const riskLevels = ref<{ value: string; label: string }[]>([])
const tab = ref('details')
const busy = ref(false)
const errors = reactive<Record<string, string>>({})
const newLimit = ref<number | null>(null)
const limitReason = ref('')
const form = reactive<MtgDeveloperSave>({
  developerCode: '', legalNameAr: '', legalNameEn: null, commercialRegNo: null, taxRegNo: null, incorporationDate: null,
  addressText: null, phoneNo: null, emailAddress: null, riskLevelCode: null, isActive: true
})

const tabs = computed(() => isNew.value ? [{ key: 'details', label: 'Details', icon: 'fa-id-card-o', count: undefined as number | undefined }] : [
  { key: 'details', label: 'Details', icon: 'fa-id-card-o', count: undefined },
  { key: 'limit', label: 'Limit', icon: 'fa-tachometer', count: undefined },
  { key: 'portfolios', label: 'Projects and portfolios', icon: 'fa-folder-open-o', count: dev.value?.portfolios.length },
  { key: 'signatories', label: 'Signatories', icon: 'fa-pencil-square-o', count: dev.value?.signatories.length }
])

const egp = new Intl.NumberFormat('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
const money = (n: number) => egp.format(n)

function fill(d: MtgDeveloper) {
  Object.assign(form, {
    developerCode: d.developerCode, legalNameAr: d.legalNameAr, legalNameEn: d.legalNameEn, commercialRegNo: d.commercialRegNo, taxRegNo: d.taxRegNo,
    incorporationDate: d.incorporationDate, addressText: d.addressText, phoneNo: d.phoneNo, emailAddress: d.emailAddress, riskLevelCode: d.riskLevelCode, isActive: d.isActive
  })
}

function setErrors(err: unknown) {
  Object.keys(errors).forEach((k) => delete errors[k])
  const found = (err as { problem?: { errors?: Record<string, string[]> } } | null)?.problem?.errors
  if (found && Object.keys(found).length) for (const [k, v] of Object.entries(found)) errors[k] = v[0] ?? ''
  else if (err instanceof Error) showError(err.message)
}

async function load() {
  if (!props.developerId) return
  try {
    dev.value = await developersApi.get(props.developerId)
    fill(dev.value)
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  }
}

async function save() {
  busy.value = true
  try {
    if (props.developerId) {
      await developersApi.update(props.developerId, form)
      showSuccess(tr('Saved.'))
      await load()
    }
    setErrors({})
  } catch (err) {
    setErrors(err)
  } finally {
    busy.value = false
  }
}

async function askLimit() {
  if (!props.developerId) return
  busy.value = true
  try {
    await developersApi.requestLimit(props.developerId, newLimit.value ?? 0, limitReason.value)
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
.dv-facts { display: flex; gap: 12px; margin-bottom: 14px; }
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
.dv-sub { display: block; font-size: 12px; color: #5b6b7b; }
@media (max-width: 900px) { .dv-grid { grid-template-columns: 1fr; } .dv-facts { flex-direction: column; } .dv-wide { grid-column: auto; } }
</style>
