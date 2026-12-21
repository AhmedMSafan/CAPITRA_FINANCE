<script setup lang="ts">
// Administration > Company profile (Ahmed, 21 Dec 2026, Preview 61): the primary legal entity's name and registration, FRA licence and
// capital, shareholders and board, the logo shown next to CAPITRA (top bar and sign-in page), and the checks of Law 18/2020 Art 9 and
// Decree 53/2018. Each check is a switch with its figure (Company module settings, with defaults). Changes take effect at once.
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/grid-style.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import '@/shared/styles/form-style.css'
import { computed, onMounted, reactive, ref, watch } from 'vue'
import { tr } from '@/shared/layout/language'
import { askConfirm, showError, showSuccess } from '@/shared/feedback/feedback'
import { hasPermission } from '@/shared/auth/session'
import { formatDate } from '@/shared/format/datetime'
import { ApiError } from '@/shared/api/http'
import { loginCompanyLogoUrl, loginCompany } from '@/modules/sec/api/auth.api'
import { refreshCompanyBrand } from '@/shared/layout/companyBrand'
import HelpTip from '@/shared/components/HelpTip.vue'
import { moduleSettingsApi, type ModuleSetting } from '../api/moduleSettings.api'
import {
  companyApi, type BoardMember, type BoardMemberSave, type CompanyHistory, type CompanyPage, type ProfileSave, type Shareholder, type ShareholderSave
} from '../api/company.api'

type Tab = 'profile' | 'licence' | 'owners' | 'board' | 'logo' | 'checks'
const tab = ref<Tab>('profile')
const page = ref<CompanyPage | null>(null)
const loading = ref(true)
const saving = ref(false)
const canEdit = hasPermission('ADM.SETTINGS.EDIT')
const errors = ref<Record<string, string[]>>({})
const bad = (f: string) => !!errors.value[f]

const LEGAL_FORMS = [{ v: 'JSC', l: 'Joint stock company (S.A.E.)' }, { v: 'LLC', l: 'Limited liability company (LLC)' }]
const HOLDER_TYPES: Record<string, string> = { PERSON: 'Person', COMPANY: 'Legal person', FIN_INSTITUTION: 'Legal person · financial institution' }
const FRA_STATUS: Record<string, string> = { NONE: 'None', NOTIFIED: 'Notified', APPROVED: 'Approved' }
const ROLES: Record<string, string> = { CHAIR: 'Chair', VICE_CHAIR: 'Vice chair', MANAGING_DIRECTOR: 'Managing director', MEMBER: 'Member' }
const SCREENING: Record<string, string> = { CLEAR: 'Clear', MATCH: 'Match' }

const empty = (): ProfileSave => ({
  nameEn: '', nameAr: null, shortName: null, commercialRegisterNo: null, taxRegistrationNo: null, legalFormCode: null, addressEn: null,
  addressAr: null, phoneNo: null, emailAddress: null, websiteUrl: null, fraLicenceNo: null, fraLicenceDate: null, activityStartDate: null,
  licensedActivities: null, issuedCapitalAmount: null, paidCapitalAmount: null
})
const form = reactive<ProfileSave>(empty())
const saved = ref('')
const dirty = computed(() => JSON.stringify(form) !== saved.value)

function apply(p: CompanyPage) {
  page.value = p
  if (p.profile) {
    for (const k of Object.keys(form) as (keyof ProfileSave)[]) (form as Record<string, unknown>)[k] = p.profile[k]
    saved.value = JSON.stringify(form)
  }
}

function problem(err: unknown): string {
  if (err instanceof ApiError) {
    if (err.problem?.errors) {
      errors.value = err.problem.errors
      return Object.values(err.problem.errors).flat().join('\n')
    }
    return err.message
  }
  return err instanceof Error ? err.message : tr('Something went wrong.')
}

async function load() {
  loading.value = true
  try {
    apply(await companyApi.get())
    await loadSettings()
  } catch (e) {
    showError(problem(e))
  } finally {
    loading.value = false
  }
}
onMounted(load)

async function run(action: () => Promise<CompanyPage>, done?: string): Promise<boolean> {
  saving.value = true
  errors.value = {}
  try {
    apply(await action())
    void refreshCompanyBrand()
    if (done) showSuccess(tr(done))
    return true
  } catch (e) {
    showError(problem(e))
    return false
  } finally {
    saving.value = false
  }
}

const saveProfile = () => run(() => companyApi.saveProfile({ ...form }), 'The company profile is saved.')
const makePrimary = (id: number) => run(() => companyApi.makePrimary(id), 'This legal entity is now the company.')

// ---------- shareholders ----------
const owners = computed(() => page.value?.shareholders ?? [])
const ownersTotal = computed(() => owners.value.reduce((s, h) => s + h.sharePct, 0))
const holderDlg = ref<{ id: number | null; f: ShareholderSave } | null>(null)
function editHolder(h?: Shareholder) {
  errors.value = {}
  holderDlg.value = {
    id: h?.shareholderId ?? null,
    f: {
      shareholderName: h?.shareholderName ?? '', holderTypeCode: h?.holderTypeCode ?? 'COMPANY', sharePct: h?.sharePct ?? 0,
      beneficialOwner: h?.beneficialOwner ?? null, fraStatusCode: h?.fraStatusCode ?? 'NONE', fraReference: h?.fraReference ?? null,
      fraDate: h?.fraDate ?? null, screeningResultCode: h?.screeningResultCode ?? null
    }
  }
}
async function saveHolder() {
  const d = holderDlg.value
  if (!d) return
  if (await run(() => (d.id ? companyApi.saveShareholder(d.id, d.f) : companyApi.addShareholder(d.f)))) holderDlg.value = null
}
async function removeHolder(h: Shareholder) {
  if (await askConfirm(`${tr('Remove')} ${h.shareholderName}?`, { danger: true, ok: tr('Remove') })) await run(() => companyApi.removeShareholder(h.shareholderId))
}

// ---------- board ----------
const board = computed(() => page.value?.board ?? [])
const memberDlg = ref<{ id: number | null; f: BoardMemberSave } | null>(null)
function editMember(m?: BoardMember) {
  errors.value = {}
  memberDlg.value = {
    id: m?.boardMemberId ?? null,
    f: {
      memberName: m?.memberName ?? '', boardRoleCode: m?.boardRoleCode ?? 'MEMBER', genderCode: m?.genderCode ?? '', isIndependent: m?.isIndependent ?? false,
      isExecutive: m?.isExecutive ?? false, represents: m?.represents ?? null, startDate: m?.startDate ?? null, endDate: m?.endDate ?? null,
      screeningResultCode: m?.screeningResultCode ?? null
    }
  }
}
async function saveMember() {
  const d = memberDlg.value
  if (!d) return
  if (await run(() => (d.id ? companyApi.saveBoardMember(d.id, d.f) : companyApi.addBoardMember(d.f)))) memberDlg.value = null
}
async function removeMember(m: BoardMember) {
  if (await askConfirm(`${tr('Remove')} ${m.memberName}?`, { danger: true, ok: tr('Remove') })) await run(() => companyApi.removeBoardMember(m.boardMemberId))
}

// ---------- logo ----------
const logoVersion = ref<string | null>(null)
async function loadBrand() {
  try {
    logoVersion.value = (await loginCompany())?.logoVersion ?? null
  } catch {
    logoVersion.value = null
  }
}
watch(() => page.value?.logo?.changedAt, loadBrand, { immediate: true })
const logoUrl = computed(() => (logoVersion.value && page.value?.logo ? loginCompanyLogoUrl(logoVersion.value) : null))
const initials = computed(() =>
  (form.shortName || form.nameEn || '').split(/\s+/).filter((w) => /^[A-Za-z]/.test(w)).slice(0, 2).map((w) => w[0]!.toUpperCase()).join('')
)
const dragging = ref(false)
function pickLogo(files: FileList | null | undefined) {
  const f = files?.[0]
  if (!f) return
  if (f.size > 512 * 1024) return showError(tr('The logo is empty or larger than 512 KB.'))
  void run(() => companyApi.saveLogo(f), 'The logo is saved.')
}
async function removeLogo() {
  if (await askConfirm(tr('Remove the logo?'), { danger: true, ok: tr('Remove') })) await run(() => companyApi.removeLogo())
}

// ---------- checks: each a Company module setting (a switch and its figure) ----------
const settings = ref<ModuleSetting[]>([])
async function loadSettings() {
  try {
    settings.value = (await moduleSettingsApi.get()).modules.find((m) => m.code === 'FIN')?.settings ?? []
  } catch {
    settings.value = []
  }
}
const setting = (code: string | null) => (code ? settings.value.find((s) => s.code === code) ?? null : null)
const figures = reactive<Record<string, string>>({})
watch(settings, (list) => { for (const s of list) figures[s.code] = s.value }, { immediate: true })
async function changeSetting(code: string, value: string) {
  if (setting(code)?.value === value) return
  saving.value = true
  try {
    settings.value = (await moduleSettingsApi.request(code, value, null)).modules.find((m) => m.code === 'FIN')?.settings ?? []
    apply(await companyApi.get())
  } catch (e) {
    showError(problem(e))
    await loadSettings()
  } finally {
    saving.value = false
  }
}
const failing = computed(() => (page.value?.checks ?? []).filter((c) => c.isMet === false).length)

// ---------- history ----------
const history = ref<CompanyHistory[] | null>(null)
async function openHistory() {
  try {
    history.value = await companyApi.history()
  } catch (e) {
    showError(problem(e))
  }
}
const AREAS: Record<string, string> = { PROFILE: 'Profile', SHAREHOLDER: 'Shareholders', BOARD: 'Board', LOGO: 'Logo' }

const pct = (v: number) => `${v.toLocaleString('en-US', { maximumFractionDigits: 2 })}%`
const stamp = (at: string | null) => (at ? formatDate(at.slice(0, 10)) : '')
</script>

<template>
  <div class="fx fc std fs2 cp">
    <div class="fx-head">
      <div>
        <nav class="fc-crumbs" :aria-label="tr('Breadcrumb')">
          <RouterLink to="/">{{ tr('Home') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink :to="{ name: 'adm-home' }">{{ tr('Administration') }}</RouterLink><span aria-hidden="true">›</span>
          <b>{{ tr('Company profile') }}</b>
        </nav>
        <h1>{{ tr('Company profile') }}</h1>
      </div>
      <div v-if="page?.profile" class="fx-actions">
        <button type="button" class="fx-btn" @click="openHistory"><span class="fa fa-history" aria-hidden="true"></span>{{ tr('History') }}</button>
        <button v-if="canEdit && (tab === 'profile' || tab === 'licence')" type="button" class="fx-btn cp-save" :disabled="saving || !dirty" @click="saveProfile">
          <span class="fa" :class="saving ? 'fa-spinner fa-spin' : 'fa-check'" aria-hidden="true"></span>{{ tr('Save') }}
        </button>
      </div>
    </div>

    <p v-if="loading" class="cp-muted">{{ tr('Loading…') }}</p>

    <!-- no primary legal entity yet: pick one -->
    <section v-else-if="page && !page.profile" class="cp-card">
      <h3 class="cp-bar t-amber"><span class="fa fa-info-circle" aria-hidden="true"></span>{{ tr('No legal entity is the company yet') }}</h3>
      <div class="cp-body">
        <p class="cp-muted">{{ tr('Choose the legal entity CAPITRA works for. Its profile is kept here.') }}</p>
        <table class="fx-table gs">
          <thead><tr><th>{{ tr('Code') }}</th><th>{{ tr('Name') }}</th><th></th></tr></thead>
          <tbody>
            <tr v-for="c in page.candidates" :key="c.legalEntityId">
              <td>{{ c.legalEntityCode }}</td><td>{{ c.nameEn }}</td>
              <td class="cp-r"><button v-if="canEdit" type="button" class="fx-btn cp-save" :disabled="saving" @click="makePrimary(c.legalEntityId)">{{ tr('This is the company') }}</button></td>
            </tr>
            <tr v-if="!page.candidates.length"><td colspan="3" class="cp-muted">{{ tr('No active legal entity. Add one in Accounting setup.') }}</td></tr>
          </tbody>
        </table>
      </div>
    </section>

    <template v-else-if="page?.profile">
      <nav class="cp-tabs" role="tablist">
        <button type="button" :class="{ on: tab === 'profile' }" @click="tab = 'profile'">{{ tr('Profile') }}</button>
        <button type="button" :class="{ on: tab === 'licence' }" @click="tab = 'licence'">{{ tr('Licence and capital') }}</button>
        <button type="button" :class="{ on: tab === 'owners' }" @click="tab = 'owners'">{{ tr('Shareholders') }} <i>{{ owners.length }}</i></button>
        <button type="button" :class="{ on: tab === 'board' }" @click="tab = 'board'">{{ tr('Board') }} <i>{{ board.length }}</i></button>
        <button type="button" :class="{ on: tab === 'logo' }" @click="tab = 'logo'">{{ tr('Logo and look') }}</button>
        <button type="button" :class="{ on: tab === 'checks' }" @click="tab = 'checks'">{{ tr('Checks') }} <i :class="{ warn: failing > 0 }">{{ failing }}</i></button>
      </nav>

      <!-- Profile -->
      <div v-show="tab === 'profile'" class="cp-stack">
        <section class="cp-card">
          <h3 class="cp-bar t-navy"><span class="fa fa-id-card-o" aria-hidden="true"></span>{{ tr('Name and registration') }}</h3>
          <div class="cp-body cp-g3">
            <label class="fc-field" :class="{ 'cp-bad': bad('nameEn') }"><span>{{ tr('Name (English)') }} <b>*</b></span>
              <input v-model="form.nameEn" class="fx-search" :disabled="!canEdit" maxlength="240"></label>
            <label class="fc-field" :class="{ 'cp-bad': bad('nameAr') }"><span>{{ tr('Name (Arabic)') }} <b>*</b></span>
              <input v-model="form.nameAr" class="fx-search" dir="rtl" :disabled="!canEdit" maxlength="240"></label>
            <label class="fc-field" :class="{ 'cp-bad': bad('shortName') }"><span>{{ tr('Short name (top bar)') }} <b>*</b></span>
              <input v-model="form.shortName" class="fx-search" :disabled="!canEdit" maxlength="80"></label>
            <label class="fc-field"><span>{{ tr('Commercial register') }}</span>
              <input v-model="form.commercialRegisterNo" class="fx-search" :disabled="!canEdit" maxlength="80"></label>
            <label class="fc-field"><span>{{ tr('Tax registration') }}</span>
              <input v-model="form.taxRegistrationNo" class="fx-search" :disabled="!canEdit" maxlength="80"></label>
            <label class="fc-field" :class="{ 'cp-bad': bad('legalFormCode') }"><span>{{ tr('Legal form') }}</span>
              <select v-model="form.legalFormCode" class="fx-select" :disabled="!canEdit">
                <option :value="null">{{ tr('- Select -') }}</option>
                <option v-for="f in LEGAL_FORMS" :key="f.v" :value="f.v">{{ tr(f.l) }}</option>
              </select></label>
          </div>
        </section>
        <section class="cp-card">
          <h3 class="cp-bar t-teal"><span class="fa fa-map-marker" aria-hidden="true"></span>{{ tr('Address and contacts (on documents)') }}</h3>
          <div class="cp-body cp-g3">
            <label class="fc-field cp-span2"><span>{{ tr('Address (English)') }}</span>
              <input v-model="form.addressEn" class="fx-search" :disabled="!canEdit" maxlength="500"></label>
            <label class="fc-field"><span>{{ tr('Phone') }}</span>
              <input v-model="form.phoneNo" class="fx-search" :disabled="!canEdit" maxlength="50"></label>
            <label class="fc-field cp-span2"><span>{{ tr('Address (Arabic)') }}</span>
              <input v-model="form.addressAr" class="fx-search" dir="rtl" :disabled="!canEdit" maxlength="500"></label>
            <label class="fc-field" :class="{ 'cp-bad': bad('emailAddress') }"><span>{{ tr('Email') }}</span>
              <input v-model="form.emailAddress" class="fx-search" type="email" :disabled="!canEdit" maxlength="150"></label>
            <label class="fc-field cp-span2"></label>
            <label class="fc-field"><span>{{ tr('Website') }}</span>
              <input v-model="form.websiteUrl" class="fx-search" :disabled="!canEdit" maxlength="250"></label>
          </div>
        </section>
      </div>

      <!-- Licence and capital -->
      <div v-show="tab === 'licence'" class="cp-stack">
        <section class="cp-card">
          <h3 class="cp-bar t-amber"><span class="fa fa-certificate" aria-hidden="true"></span>{{ tr('FRA licence and capital') }}</h3>
          <div class="cp-body cp-g3">
            <label class="fc-field"><span>{{ tr('FRA licence number') }}</span>
              <input v-model="form.fraLicenceNo" class="fx-search" :disabled="!canEdit" maxlength="80"></label>
            <label class="fc-field"><span>{{ tr('Licence date') }}</span>
              <input v-model="form.fraLicenceDate" class="fx-search" type="date" :disabled="!canEdit"></label>
            <label class="fc-field"><span>{{ tr('Activity started') }}</span>
              <input v-model="form.activityStartDate" class="fx-search" type="date" :disabled="!canEdit"></label>
            <label class="fc-field cp-span3"><span>{{ tr('Licensed activities') }}</span>
              <input v-model="form.licensedActivities" class="fx-search" :disabled="!canEdit" maxlength="500"></label>
            <label class="fc-field" :class="{ 'cp-bad': bad('issuedCapitalAmount') }"><span>{{ tr('Issued capital (EGP)') }}</span>
              <input v-model.number="form.issuedCapitalAmount" class="fx-search" type="number" min="0" step="1000" :disabled="!canEdit"></label>
            <label class="fc-field" :class="{ 'cp-bad': bad('paidCapitalAmount') }"><span>{{ tr('Paid capital (EGP)') }}</span>
              <input v-model.number="form.paidCapitalAmount" class="fx-search" type="number" min="0" step="1000" :disabled="!canEdit"></label>
          </div>
        </section>
      </div>

      <!-- Shareholders -->
      <section v-show="tab === 'owners'" class="cp-card">
        <h3 class="cp-bar t-navy"><span class="fa fa-pie-chart" aria-hidden="true"></span>{{ tr('Shareholders and beneficial owners') }}
          <span class="cp-tot">{{ tr('Total') }} {{ pct(ownersTotal) }}</span>
          <button v-if="canEdit" type="button" class="fx-btn cp-save cp-add" @click="editHolder()"><span class="fa fa-plus" aria-hidden="true"></span>{{ tr('Add shareholder') }}</button>
        </h3>
        <table class="fx-table gs">
          <thead><tr><th>{{ tr('Shareholder') }}</th><th>{{ tr('Type') }}</th><th class="cp-r">{{ tr('Share') }}</th><th>{{ tr('Beneficial owner') }}</th><th>{{ tr('FRA status') }}</th><th>{{ tr('Screening') }}</th><th></th></tr></thead>
          <tbody>
            <tr v-for="h in owners" :key="h.shareholderId">
              <td>{{ h.shareholderName }}</td>
              <td>{{ tr(HOLDER_TYPES[h.holderTypeCode] ?? h.holderTypeCode) }}</td>
              <td class="cp-r">{{ pct(h.sharePct) }}</td>
              <td>{{ h.beneficialOwner ?? '—' }}</td>
              <td>
                <span class="gs-st" :class="h.fraStatusCode === 'APPROVED' ? 'navy' : h.fraStatusCode === 'NOTIFIED' ? 'grey' : 'grey'">{{ tr(FRA_STATUS[h.fraStatusCode] ?? h.fraStatusCode) }}</span>
                <span v-if="h.fraNeeded" class="gs-st amber cp-ml">{{ tr(h.fraNeeded === 'APPROVAL' ? 'FRA approval missing' : 'FRA notice missing') }}</span>
              </td>
              <td><span class="gs-st" :class="h.screeningResultCode === 'CLEAR' ? 'teal' : h.screeningResultCode === 'MATCH' ? 'red' : 'grey'">{{ tr(h.screeningResultCode ? SCREENING[h.screeningResultCode]! : 'Not screened') }}</span></td>
              <td class="cp-r cp-nowrap">
                <button v-if="canEdit" type="button" class="cp-ic" :title="tr('Change')" @click="editHolder(h)"><span class="fa fa-pencil"></span></button>
                <button v-if="canEdit" type="button" class="cp-ic" :title="tr('Remove')" @click="removeHolder(h)"><span class="fa fa-trash-o"></span></button>
              </td>
            </tr>
            <tr v-if="!owners.length"><td colspan="7" class="cp-muted">{{ tr('No shareholders yet.') }}</td></tr>
          </tbody>
        </table>
        <p class="cp-note"><span class="fa fa-info-circle" aria-hidden="true"></span>
          {{ tr('A stake at the notice share needs the FRA told; at the approval share, the FRA approval. The shares are in the Checks tab.') }}</p>
      </section>

      <!-- Board -->
      <section v-show="tab === 'board'" class="cp-card">
        <h3 class="cp-bar t-navy"><span class="fa fa-users" aria-hidden="true"></span>{{ tr('Board of directors') }}
          <button v-if="canEdit" type="button" class="fx-btn cp-save cp-add" @click="editMember()"><span class="fa fa-plus" aria-hidden="true"></span>{{ tr('Add member') }}</button>
        </h3>
        <table class="fx-table gs">
          <thead><tr><th>{{ tr('Member') }}</th><th>{{ tr('Role') }}</th><th>{{ tr('Gender') }}</th><th>{{ tr('Independent') }}</th><th>{{ tr('Executive') }}</th><th>{{ tr('Represents') }}</th><th>{{ tr('From') }}</th><th>{{ tr('To') }}</th><th>{{ tr('Screening') }}</th><th></th></tr></thead>
          <tbody>
            <tr v-for="m in board" :key="m.boardMemberId">
              <td>{{ m.memberName }}</td>
              <td>{{ tr(ROLES[m.boardRoleCode] ?? m.boardRoleCode) }}</td>
              <td>{{ tr(m.genderCode === 'F' ? 'Female' : 'Male') }}</td>
              <td>{{ tr(m.isIndependent ? 'Yes' : 'No') }}</td>
              <td>{{ tr(m.isExecutive ? 'Yes' : 'No') }}</td>
              <td>{{ m.represents ?? '—' }}</td>
              <td>{{ m.startDate ? formatDate(m.startDate) : '—' }}</td>
              <td>{{ m.endDate ? formatDate(m.endDate) : '—' }}</td>
              <td><span class="gs-st" :class="m.screeningResultCode === 'CLEAR' ? 'teal' : m.screeningResultCode === 'MATCH' ? 'red' : 'grey'">{{ tr(m.screeningResultCode ? SCREENING[m.screeningResultCode]! : 'Not screened') }}</span></td>
              <td class="cp-r cp-nowrap">
                <button v-if="canEdit" type="button" class="cp-ic" :title="tr('Change')" @click="editMember(m)"><span class="fa fa-pencil"></span></button>
                <button v-if="canEdit" type="button" class="cp-ic" :title="tr('Remove')" @click="removeMember(m)"><span class="fa fa-trash-o"></span></button>
              </td>
            </tr>
            <tr v-if="!board.length"><td colspan="10" class="cp-muted">{{ tr('No board members yet.') }}</td></tr>
          </tbody>
        </table>
      </section>

      <!-- Logo and look -->
      <div v-show="tab === 'logo'" class="cp-two">
        <section class="cp-card">
          <h3 class="cp-bar t-brown"><span class="fa fa-picture-o" aria-hidden="true"></span>{{ tr('Logo') }}</h3>
          <div class="cp-body">
            <div class="cp-logo-now">
              <span class="cp-logo-box"><img v-if="logoUrl" :src="logoUrl" alt=""><b v-else>{{ initials }}</b></span>
              <span v-if="page.logo"><b>{{ page.logo.fileName }}</b><small>{{ Math.ceil(page.logo.fileSizeBytes / 1024) }} KB · {{ stamp(page.logo.changedAt) }}</small></span>
              <span v-else class="cp-muted">{{ tr('No logo yet: the initials are shown.') }}</span>
              <button v-if="canEdit && page.logo" type="button" class="cp-ic cp-push" :title="tr('Remove')" @click="removeLogo"><span class="fa fa-trash-o"></span></button>
            </div>
            <label v-if="canEdit" class="cp-drop" :class="{ over: dragging }" @dragover.prevent="dragging = true" @dragleave="dragging = false"
              @drop.prevent="dragging = false; pickLogo($event.dataTransfer?.files)">
              <span class="fa fa-cloud-upload" aria-hidden="true"></span>
              <span>{{ tr('Drop the logo here or') }} <b>{{ tr('choose a file') }}</b></span>
              <small>PNG, JPEG, WebP · {{ tr('up to 512 KB') }} · {{ tr('square works best') }}</small>
              <input type="file" accept="image/png,image/jpeg,image/webp" @change="pickLogo(($event.target as HTMLInputElement).files); ($event.target as HTMLInputElement).value = ''">
            </label>
          </div>
        </section>
        <section class="cp-card">
          <h3 class="cp-bar t-navy"><span class="fa fa-eye" aria-hidden="true"></span>{{ tr('How it looks') }}</h3>
          <div class="cp-body">
            <small class="cp-lbl">{{ tr('Top bar') }}</small>
            <div class="cp-topbar">
              <span class="cp-c">C</span><b>CAPITRA</b><i></i>
              <span class="cp-chip"><span class="cp-logo-sm"><img v-if="logoUrl" :src="logoUrl" alt=""><template v-else>{{ initials }}</template></span>{{ form.shortName || form.nameEn }}</span>
            </div>
            <small class="cp-lbl">{{ tr('Sign-in page') }}</small>
            <div class="cp-login">
              <span class="cp-chip"><span class="cp-logo-sm"><img v-if="logoUrl" :src="logoUrl" alt=""><template v-else>{{ initials }}</template></span>{{ form.shortName || form.nameEn }}</span>
              <span class="cp-welcome">{{ tr('Welcome to') }} {{ form.shortName || form.nameEn }}</span>
            </div>
          </div>
        </section>
      </div>

      <!-- Checks -->
      <section v-show="tab === 'checks'" class="cp-card">
        <h3 class="cp-bar t-brown"><span class="fa fa-check-square-o" aria-hidden="true"></span>{{ tr('Checks (each a switch with its figure)') }}</h3>
        <table class="fx-table gs">
          <thead><tr><th>{{ tr('On') }}</th><th>{{ tr('Check') }}</th><th>{{ tr('Figure') }}</th><th>{{ tr('The company has') }}</th><th>{{ tr('Result') }}</th></tr></thead>
          <tbody>
            <tr v-for="c in page.checks" :key="c.code">
              <td>
                <label class="cp-sw" :class="{ on: c.isOn }">
                  <input type="checkbox" :checked="c.isOn" :disabled="!canEdit || saving" @change="changeSetting(c.switchCode, c.isOn ? 'false' : 'true')"><i></i>
                </label>
              </td>
              <td><span class="cp-chk">{{ tr(c.label) }}<HelpTip :title="tr('Source')">{{ tr(c.source) }}</HelpTip></span></td>
              <td>
                <template v-if="c.code === 'OWNER_FRA'">
                  <span class="cp-fig"><input v-model="figures['FIN.OWNER_NOTICE_PCT']" class="fx-search" :disabled="!canEdit || !c.isOn" @change="changeSetting('FIN.OWNER_NOTICE_PCT', figures['FIN.OWNER_NOTICE_PCT']!)"><em>% {{ tr('notice') }}</em></span>
                  <span class="cp-fig"><input v-model="figures['FIN.OWNER_APPROVAL_PCT']" class="fx-search" :disabled="!canEdit || !c.isOn" @change="changeSetting('FIN.OWNER_APPROVAL_PCT', figures['FIN.OWNER_APPROVAL_PCT']!)"><em>% {{ tr('approval') }}</em></span>
                </template>
                <span v-else-if="c.figureCode" class="cp-fig"><input v-model="figures[c.figureCode]" class="fx-search" :disabled="!canEdit || !c.isOn" @change="changeSetting(c.figureCode, figures[c.figureCode]!)"><em>{{ setting(c.figureCode)?.unit }}</em></span>
                <span v-else class="cp-muted">—</span>
              </td>
              <td>{{ c.actual }}</td>
              <td>
                <span v-if="c.isMet === null" class="gs-st grey">{{ tr('Off') }}</span>
                <span v-else-if="c.isMet" class="gs-st teal"><span class="fa fa-check" aria-hidden="true"></span> {{ tr('Met') }}</span>
                <span v-else class="gs-st amber"><span class="fa fa-exclamation-triangle" aria-hidden="true"></span> {{ tr('Not met') }}</span>
              </td>
            </tr>
          </tbody>
        </table>
        <p class="cp-note"><span class="fa fa-info-circle" aria-hidden="true"></span>{{ tr('A check that is not met warns here; it does not stop any work. Switches and figures take effect at once.') }}</p>
      </section>
    </template>

    <!-- shareholder dialog -->
    <div v-if="holderDlg" class="cp-ov" @click.self="holderDlg = null">
      <div class="cp-dlg" role="dialog">
        <h3 class="cp-bar t-navy">{{ tr(holderDlg.id ? 'Change shareholder' : 'Add shareholder') }}</h3>
        <div class="cp-body cp-g2">
          <label class="fc-field cp-span2" :class="{ 'cp-bad': bad('shareholderName') }"><span>{{ tr('Shareholder') }} <b>*</b></span>
            <input v-model="holderDlg.f.shareholderName" class="fx-search" maxlength="200"></label>
          <label class="fc-field" :class="{ 'cp-bad': bad('holderTypeCode') }"><span>{{ tr('Type') }} <b>*</b></span>
            <select v-model="holderDlg.f.holderTypeCode" class="fx-select"><option v-for="(l, v) in HOLDER_TYPES" :key="v" :value="v">{{ tr(l) }}</option></select></label>
          <label class="fc-field" :class="{ 'cp-bad': bad('sharePct') }"><span>{{ tr('Share (%)') }} <b>*</b></span>
            <input v-model.number="holderDlg.f.sharePct" class="fx-search" type="number" min="0" max="100" step="0.01"></label>
          <label class="fc-field cp-span2"><span>{{ tr('Beneficial owner') }}</span>
            <input v-model="holderDlg.f.beneficialOwner" class="fx-search" maxlength="300"></label>
          <label class="fc-field"><span>{{ tr('FRA status') }}</span>
            <select v-model="holderDlg.f.fraStatusCode" class="fx-select"><option v-for="(l, v) in FRA_STATUS" :key="v" :value="v">{{ tr(l) }}</option></select></label>
          <label class="fc-field"><span>{{ tr('Screening') }}</span>
            <select v-model="holderDlg.f.screeningResultCode" class="fx-select"><option :value="null">{{ tr('Not screened') }}</option><option v-for="(l, v) in SCREENING" :key="v" :value="v">{{ tr(l) }}</option></select></label>
          <template v-if="holderDlg.f.fraStatusCode !== 'NONE'">
            <label class="fc-field"><span>{{ tr('FRA reference') }}</span><input v-model="holderDlg.f.fraReference" class="fx-search" maxlength="100"></label>
            <label class="fc-field"><span>{{ tr('FRA date') }}</span><input v-model="holderDlg.f.fraDate" class="fx-search" type="date"></label>
          </template>
        </div>
        <div class="cp-foot">
          <button type="button" class="fx-btn" @click="holderDlg = null">{{ tr('Cancel') }}</button>
          <button type="button" class="fx-btn cp-save" :disabled="saving" @click="saveHolder"><span class="fa fa-check" aria-hidden="true"></span>{{ tr('Save') }}</button>
        </div>
      </div>
    </div>

    <!-- board member dialog -->
    <div v-if="memberDlg" class="cp-ov" @click.self="memberDlg = null">
      <div class="cp-dlg" role="dialog">
        <h3 class="cp-bar t-navy">{{ tr(memberDlg.id ? 'Change member' : 'Add member') }}</h3>
        <div class="cp-body cp-g2">
          <label class="fc-field cp-span2" :class="{ 'cp-bad': bad('memberName') }"><span>{{ tr('Member') }} <b>*</b></span>
            <input v-model="memberDlg.f.memberName" class="fx-search" maxlength="200"></label>
          <label class="fc-field" :class="{ 'cp-bad': bad('boardRoleCode') }"><span>{{ tr('Role') }} <b>*</b></span>
            <select v-model="memberDlg.f.boardRoleCode" class="fx-select"><option v-for="(l, v) in ROLES" :key="v" :value="v">{{ tr(l) }}</option></select></label>
          <label class="fc-field" :class="{ 'cp-bad': bad('genderCode') }"><span>{{ tr('Gender') }} <b>*</b></span>
            <select v-model="memberDlg.f.genderCode" class="fx-select"><option value="">{{ tr('- Select -') }}</option><option value="F">{{ tr('Female') }}</option><option value="M">{{ tr('Male') }}</option></select></label>
          <label class="cp-check"><input v-model="memberDlg.f.isIndependent" type="checkbox">{{ tr('Independent') }}</label>
          <label class="cp-check"><input v-model="memberDlg.f.isExecutive" type="checkbox">{{ tr('Executive') }}</label>
          <label class="fc-field cp-span2"><span>{{ tr('Represents (shareholder)') }}</span>
            <input v-model="memberDlg.f.represents" class="fx-search" maxlength="200" list="cp-holders"></label>
          <datalist id="cp-holders"><option v-for="h in owners" :key="h.shareholderId" :value="h.shareholderName"></option></datalist>
          <label class="fc-field"><span>{{ tr('From') }}</span><input v-model="memberDlg.f.startDate" class="fx-search" type="date"></label>
          <label class="fc-field" :class="{ 'cp-bad': bad('endDate') }"><span>{{ tr('To') }}</span><input v-model="memberDlg.f.endDate" class="fx-search" type="date"></label>
          <label class="fc-field"><span>{{ tr('Screening') }}</span>
            <select v-model="memberDlg.f.screeningResultCode" class="fx-select"><option :value="null">{{ tr('Not screened') }}</option><option v-for="(l, v) in SCREENING" :key="v" :value="v">{{ tr(l) }}</option></select></label>
        </div>
        <div class="cp-foot">
          <button type="button" class="fx-btn" @click="memberDlg = null">{{ tr('Cancel') }}</button>
          <button type="button" class="fx-btn cp-save" :disabled="saving" @click="saveMember"><span class="fa fa-check" aria-hidden="true"></span>{{ tr('Save') }}</button>
        </div>
      </div>
    </div>

    <!-- history -->
    <div v-if="history" class="cp-ov" @click.self="history = null">
      <div class="cp-dlg cp-wide" role="dialog">
        <h3 class="cp-bar t-navy">{{ tr('History') }}</h3>
        <div class="cp-scroll">
          <table class="fx-table gs">
            <thead><tr><th>{{ tr('When') }}</th><th>{{ tr('By') }}</th><th>{{ tr('Area') }}</th><th>{{ tr('What changed') }}</th></tr></thead>
            <tbody>
              <tr v-for="h in history" :key="h.historyId">
                <td class="cp-nowrap">{{ stamp(h.at) }}</td><td>{{ h.by }}</td><td>{{ tr(AREAS[h.areaCode] ?? h.areaCode) }}</td><td>{{ h.details }}</td>
              </tr>
              <tr v-if="!history.length"><td colspan="4" class="cp-muted">{{ tr('No changes yet.') }}</td></tr>
            </tbody>
          </table>
        </div>
        <div class="cp-foot"><button type="button" class="fx-btn" @click="history = null">{{ tr('Close') }}</button></div>
      </div>
    </div>
  </div>
</template>

<style scoped>
.cp-save { background: #e87722 !important; border-color: #e87722 !important; color: #fff !important; font-weight: 500; }
.cp-save:hover:not(:disabled) { background: #d0661a !important; border-color: #d0661a !important; }
.cp-save:disabled { opacity: .55; }
.cp-muted { color: #5b6b7b; font-size: 13.5px; }
.cp-tabs { display: flex; gap: 6px; border-bottom: 2px solid #8ea4c2; margin: 4px 0 12px; flex-wrap: wrap; }
.cp-tabs button { border: 1px solid #a9b6c3; border-bottom: none; background: #fff; color: #2b3d4f; padding: 9px 16px; border-radius: 8px 8px 0 0;
  font: 400 14.5px/1 Inter, 'Segoe UI', Arial, sans-serif; cursor: pointer; display: inline-flex; gap: 8px; align-items: center; }
.cp-tabs button.on { background: #2b4c7e; border-color: #2b4c7e; color: #fff; }
.cp-tabs i { font-style: normal; font-size: 12px; padding: 1px 7px; border-radius: 10px; background: #eef1f4; color: #5b6b7b; }
.cp-tabs button.on i { background: rgba(255, 255, 255, .2); color: #fff; }
.cp-tabs i.warn { background: #fff1e6; color: #b4560c; }
.cp-stack { display: flex; flex-direction: column; gap: 12px; }
.cp-two { display: grid; grid-template-columns: 1fr 1fr; gap: 12px; }
@media (max-width: 1000px) { .cp-two { grid-template-columns: 1fr; } }
.cp-card { background: #fff; border: 1px solid #a9b6c3; border-radius: 10px; overflow: hidden; }
.cp-bar { display: flex; align-items: center; gap: 8px; margin: 0; padding: 9px 14px; border-bottom: 1px solid #a9b6c3; font-size: 15px; font-weight: 500; }
.cp-bar.t-navy { background: #e6edf7; color: #2b4c7e; }
.cp-bar.t-teal { background: #e1f0f0; color: #0f6e6e; }
.cp-bar.t-amber { background: #fbefdc; color: #8a5a0c; }
.cp-bar.t-brown { background: #f5e9dc; color: #7a4510; }
.cp-tot { margin-inline-start: 12px; font-size: 13px; color: #5b6b7b; font-weight: 400; }
.cp-add { margin-inline-start: auto; height: 32px !important; }
.cp-body { padding: 14px 16px; }
.cp-g3 { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 14px 16px; }
.cp-g2 { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 12px 14px; }
@media (max-width: 900px) { .cp-g3 { grid-template-columns: 1fr; } }
.cp-span2 { grid-column: span 2; }
.cp-span3 { grid-column: 1 / -1; }
.cp-g2 .cp-span2 { grid-column: 1 / -1; }
.cp-bad .fx-search, .cp-bad .fx-select { border-color: #c0392b !important; }
.fs2 .fx-search, .fs2 .fx-select { border-color: #9fb0c3; }
.cp-r { text-align: end; }
.cp-nowrap { white-space: nowrap; }
.cp-ml { margin-inline-start: 6px; }
.cp-ic { border: 1px solid #cfd8e3; background: #fff; color: #2b4c7e; width: 30px; height: 30px; border-radius: 7px; cursor: pointer; margin-inline-start: 4px; }
.cp-ic:hover { background: #fff8ec; }
.cp-note { display: flex; gap: 8px; align-items: center; margin: 0; padding: 10px 14px; background: #fbefdc; color: #8a5a0c; font-size: 13px; border-top: 1px solid #f0d9b5; }
/* logo */
.cp-logo-now { display: flex; align-items: center; gap: 12px; margin-bottom: 14px; }
.cp-logo-now b { display: block; color: #10223a; font-weight: 500; }
.cp-logo-now small { color: #5b6b7b; }
.cp-push { margin-inline-start: auto; }
.cp-logo-box { width: 64px; height: 64px; border-radius: 12px; border: 1px solid #a9b6c3; background: #fff; display: grid; place-items: center; overflow: hidden; flex: none; }
.cp-logo-box img { width: 100%; height: 100%; object-fit: contain; }
.cp-logo-box b { font-size: 22px; font-weight: 600; color: #b4560c; }
.cp-drop { position: relative; display: flex; flex-direction: column; align-items: center; gap: 6px; padding: 22px; border: 1.5px dashed #8ea4c2; border-radius: 10px;
  background: #f7f9fb; color: #34495e; cursor: pointer; text-align: center; }
.cp-drop.over { border-color: #2b4c7e; background: #eef3fa; }
.cp-drop .fa { font-size: 26px; color: #2b4c7e; }
.cp-drop b { color: #2b4c7e; font-weight: 500; text-decoration: underline; }
.cp-drop small { color: #5b6b7b; }
.cp-drop input { position: absolute; inset: 0; opacity: 0; cursor: pointer; }
.cp-lbl { display: block; margin: 0 0 6px; font-size: 13px; color: #5b6b7b; }
.cp-topbar { display: flex; align-items: center; gap: 10px; height: 54px; padding: 0 14px; border-radius: 10px; background: linear-gradient(180deg, #013F48 0%, #014B55 100%);
  color: #fff; margin-bottom: 14px; }
.cp-topbar b { font-weight: 600; }
.cp-topbar i { width: 1px; height: 26px; background: rgba(255, 255, 255, .3); margin: 0 4px; }
.cp-c { width: 32px; height: 32px; border-radius: 8px; background: #0c5a63; display: grid; place-items: center; color: #f0b44c; font-weight: 600; }
.cp-chip { display: inline-flex; align-items: center; gap: 8px; padding: 4px 12px 4px 4px; border-radius: 9px; background: #fff; color: #10223a; font-size: 14px; font-weight: 500; }
.cp-logo-sm { width: 28px; height: 28px; border-radius: 7px; border: 1px solid #cfd8e3; display: grid; place-items: center; overflow: hidden; color: #b4560c; font-size: 12px; font-weight: 600; }
.cp-logo-sm img { width: 100%; height: 100%; object-fit: contain; }
.cp-login { display: flex; flex-direction: column; align-items: flex-start; gap: 12px; padding: 16px; border-radius: 10px; background: radial-gradient(120% 120% at 0% 0%, #14524c 0%, #0d2a2e 50%, #081c1f 100%); }
.cp-welcome { background: #fff; border-radius: 10px; padding: 10px 14px; font-size: 18px; font-weight: 600; color: #14213a; }
/* checks */
.cp-sw { position: relative; display: inline-block; width: 40px; height: 22px; }
.cp-sw input { position: absolute; inset: 0; opacity: 0; cursor: pointer; margin: 0; z-index: 1; }
.cp-sw i { position: absolute; inset: 0; border-radius: 11px; background: #cfd8e3; transition: background .2s; }
.cp-sw i::after { content: ''; position: absolute; top: 3px; inset-inline-start: 3px; width: 16px; height: 16px; border-radius: 50%; background: #fff; transition: transform .2s; }
.cp-sw.on i { background: #2b4c7e; }
.cp-sw.on i::after { transform: translateX(18px); }
[dir=rtl] .cp-sw.on i::after { transform: translateX(-18px); }
.cp-chk { display: flex; align-items: center; justify-content: space-between; gap: 10px; }
.cp-fig { display: inline-flex; align-items: center; gap: 6px; margin-inline-end: 10px; }
.cp-fig input { width: 120px; min-height: 34px !important; }
.cp-fig em { font-style: normal; color: #5b6b7b; font-size: 13px; white-space: nowrap; }
/* dialogs */
.cp-ov { position: fixed; inset: 0; z-index: 200; background: rgba(16, 34, 58, .35); display: grid; place-items: center; }
.cp-dlg { width: min(640px, 94vw); background: #fff; border: 1px solid #a9b6c3; border-radius: 12px; overflow: hidden; box-shadow: 0 20px 50px -20px rgba(0, 0, 0, .4); }
.cp-wide { width: min(900px, 94vw); }
.cp-scroll { max-height: 60vh; overflow: auto; }
.cp-foot { display: flex; justify-content: flex-end; gap: 8px; padding: 12px 16px; border-top: 1px solid #eef1f4; }
.cp-check { display: flex; align-items: center; gap: 8px; font-size: 14px; color: #10223a; }
</style>
