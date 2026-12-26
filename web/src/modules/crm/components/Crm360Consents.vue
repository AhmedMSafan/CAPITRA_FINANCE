<template>
  <!-- Customer 360 > Consents (26 Dec 2026, RFP 4.B.2, Law 151/2020): each consent the customer gave or withdrew, with the wording's version
       and the signed copy. Nothing is edited or deleted: a withdrawal is a new line. Credit of a consumer finance waits for the required ones. -->
  <div class="c3-tab">
    <section class="c3-panel">
      <header class="c3-panel-head">
        <h3><span class="fa fa-check-square-o" aria-hidden="true"></span>{{ tr('Consents') }}</h3>
      </header>
      <p class="c3-note"><span class="fa fa-info-circle" aria-hidden="true"></span>{{ tr('A consent marked Required for a finance must be given on its current version before Credit of a consumer finance.') }}</p>
      <div class="fx-table-wrap">
        <table class="fx-table gs">
          <thead>
            <tr>
              <th>{{ tr('Consent') }}</th><th>{{ tr('Required for a finance') }}</th><th>{{ tr('Status') }}</th><th>{{ tr('Version') }}</th>
              <th>{{ tr('Given on') }}</th><th>{{ tr('Signed copy') }}</th><th></th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="c in consents" :key="c.consentTypeId">
              <td><b>{{ c.nameEn }}</b><div class="c3-muted" dir="rtl">{{ c.nameAr }}</div></td>
              <td>{{ c.isRequiredForFinance ? tr('Yes') : tr('No') }}</td>
              <td><span class="fx-chip" :class="stateChip(c)">{{ tr(stateLabel(c)) }}</span></td>
              <td>{{ c.latest ? c.latest.versionNo : '—' }}<span v-if="c.latest && c.latest.versionNo !== c.versionNo" class="c3-muted"> · {{ tr('current version') }} {{ c.versionNo }}</span></td>
              <td>
                <template v-if="c.latest">{{ formatDate(c.latest.actionDate) }}<div class="c3-muted">{{ tr(METHOD[c.latest.methodCode] ?? c.latest.methodCode) }} · {{ c.latest.createdBy }}</div></template>
                <span v-else class="c3-muted">—</span>
              </td>
              <td>
                <button v-if="c.latest?.fileName" type="button" class="fx-btn fx-btn--sm" @click="viewing = c.latest"><span class="fa fa-file-pdf-o" aria-hidden="true"></span>{{ tr('Open') }}</button>
                <span v-else class="c3-muted">—</span>
              </td>
              <td>
                <div class="c3-row-actions">
                  <button v-if="canEdit && c.state !== 'GIVEN'" type="button" class="fx-btn fx-btn--sm" @click="open(c, 'GIVEN')"><span class="fa fa-check" aria-hidden="true"></span>{{ tr('Record consent') }}</button>
                  <button v-if="canEdit && (c.state === 'GIVEN' || c.state === 'GIVEN_OLD_VERSION')" type="button" class="fx-btn fx-btn--sm" @click="open(c, 'WITHDRAWN')"><span class="fa fa-undo" aria-hidden="true"></span>{{ tr('Withdraw') }}</button>
                </div>
              </td>
            </tr>
          </tbody>
        </table>
        <div v-if="!consents.length && !loading" class="fx-empty"><span class="fa fa-check-square-o" aria-hidden="true"></span>{{ tr('No consent types are set up.') }}</div>
      </div>
    </section>

    <section class="c3-panel">
      <header class="c3-panel-head"><h3><span class="fa fa-history" aria-hidden="true"></span>{{ tr('History') }}</h3></header>
      <div class="fx-table-wrap">
        <table class="fx-table gs">
          <thead><tr><th>{{ tr('Date') }}</th><th>{{ tr('Consent') }}</th><th>{{ tr('Action') }}</th><th>{{ tr('Version') }}</th><th>{{ tr('How') }}</th><th>{{ tr('Notes') }}</th><th>{{ tr('Recorded by') }}</th><th>{{ tr('Signed copy') }}</th></tr></thead>
          <tbody>
            <tr v-for="h in history" :key="h.row.clientConsentId">
              <td>{{ formatDate(h.row.actionDate) }}</td><td>{{ h.name }}</td>
              <td><span class="fx-chip" :class="h.row.actionCode === 'GIVEN' ? 'c3-given' : ''">{{ tr(h.row.actionCode === 'GIVEN' ? 'Given' : 'Withdrawn') }}</span></td>
              <td>{{ h.row.versionNo }}</td><td>{{ tr(METHOD[h.row.methodCode] ?? h.row.methodCode) }}</td><td>{{ h.row.notes || '' }}</td>
              <td>{{ h.row.createdBy }}<div class="c3-muted">{{ formatDateTime(h.row.createdAt) }}</div></td>
              <td><button v-if="h.row.fileName" type="button" class="fx-btn fx-btn--sm" @click="viewing = h.row"><span class="fa fa-file-pdf-o" aria-hidden="true"></span>{{ tr('Open') }}</button></td>
            </tr>
          </tbody>
        </table>
        <div v-if="!history.length" class="fx-empty"><span class="fa fa-history" aria-hidden="true"></span>{{ tr('No consent recorded yet.') }}</div>
      </div>
    </section>

    <Crm360Dialog v-model:visible="editing" :title="tr(form.actionCode === 'GIVEN' ? 'Record consent' : 'Withdraw consent')" icon="fa-check-square-o" :busy="busy" :width="680">
      <template v-if="current">
        <div class="fs-group">{{ current.nameEn }} · {{ tr('version') }} {{ current.versionNo }}</div>
        <p class="c3-wording" dir="rtl">{{ current.wordingAr }}</p>
      </template>
      <div class="c3-grid c3-grid--2">
        <label class="fc-field" :class="bad('actionDate')"><span>{{ tr(form.actionCode === 'GIVEN' ? 'Signed or confirmed on' : 'Withdrawn on') }}<b> *</b></span>
          <input v-model="form.actionDate" type="date" class="fx-search" :max="today"></label>
        <label class="fc-field" :class="bad('methodCode')"><span>{{ tr('How') }}<b> *</b></span>
          <select v-model="form.methodCode" class="fx-select"><option value="SIGNED_PAPER">{{ tr('Signed on paper') }}</option><option value="VERBAL">{{ tr('Confirmed verbally') }}</option></select></label>
        <label v-if="form.methodCode === 'SIGNED_PAPER'" class="fc-field c3-wide" :class="bad('file')"><span>{{ tr('Signed copy (PDF or image)') }}<b> *</b></span>
          <input type="file" class="fx-search" accept="application/pdf,image/png,image/jpeg,image/tiff" @change="pick"></label>
        <label class="fc-field c3-wide" :class="bad('notes')"><span>{{ tr('Notes') }}<b v-if="form.methodCode === 'VERBAL'"> *</b></span>
          <input v-model="form.notes" class="fx-search" maxlength="500"></label>
      </div>
      <template #footer>
        <button type="button" class="fx-btn" :disabled="busy" @click="editing = false"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Cancel') }}</button>
        <button type="button" class="fx-btn fx-btn--primary" :disabled="busy" @click="save"><span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-check'" aria-hidden="true"></span>{{ tr('Save') }}</button>
      </template>
    </Crm360Dialog>

    <ScrDocViewer v-if="viewing" :title="tr('Signed copy')" :file-name="viewing.fileName ?? ''" :mime-type="viewing.mimeType ?? ''"
                  :subtitle="`${viewing.createdBy} · ${formatDateTime(viewing.createdAt)}`" :load="() => crmConsentsApi.file(viewing!.clientConsentId)" @close="viewing = null" />
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, reactive, ref, watch } from 'vue'
import { ApiError } from '@/shared/api/http'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { formatDate, formatDateTime, todayInCairo } from '@/shared/format/datetime'
import { tr } from '@/shared/layout/language'
import { crmConsentsApi, type CrmClientConsent, type CrmClientConsentRow } from '../api/crm.api'
import Crm360Dialog from './Crm360Dialog.vue'
import ScrDocViewer from '@/modules/scr/components/ScrDocViewer.vue'

const props = defineProps<{ clientId: number; canEdit: boolean }>()
const emit = defineEmits<{ changed: [] }>()
const METHOD: Record<string, string> = { SIGNED_PAPER: 'Signed on paper', VERBAL: 'Confirmed verbally' }
const consents = ref<CrmClientConsent[]>([])
const loading = ref(false)
const busy = ref(false)
const editing = ref(false)
const current = ref<CrmClientConsent | null>(null)
const viewing = ref<CrmClientConsentRow | null>(null)
const file = ref<File | null>(null)
const errors = ref<Record<string, string[]>>({})
const today = todayInCairo()
const form = reactive({ actionCode: 'GIVEN', actionDate: today, methodCode: 'SIGNED_PAPER', notes: '' })
const bad = (f: string) => ({ 'c3-bad': !!errors.value[f] })

const history = computed(() => consents.value
  .flatMap((c) => c.history.map((row) => ({ name: c.nameEn, row })))
  .sort((a, b) => b.row.clientConsentId - a.row.clientConsentId))

// a required consent not given is what stops Credit: amber; one given on an old version too
function stateLabel(c: CrmClientConsent) {
  if (c.state === 'GIVEN') return 'Given'
  if (c.state === 'GIVEN_OLD_VERSION') return 'Old version'
  if (c.state === 'WITHDRAWN') return 'Withdrawn'
  return c.isRequiredForFinance ? 'Missing' : 'Not given'
}
function stateChip(c: CrmClientConsent) {
  if (c.state === 'GIVEN') return 'c3-given'
  if (c.state === 'GIVEN_OLD_VERSION' || c.isRequiredForFinance) return 'fx-chip--warn'
  return ''
}

async function load() {
  loading.value = true
  try {
    consents.value = await crmConsentsApi.client(props.clientId)
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  } finally {
    loading.value = false
  }
}
function open(c: CrmClientConsent, action: string) {
  current.value = c
  errors.value = {}
  file.value = null
  Object.assign(form, { actionCode: action, actionDate: today, methodCode: 'SIGNED_PAPER', notes: '' })
  editing.value = true
}
function pick(e: Event) {
  file.value = (e.target as HTMLInputElement).files?.[0] ?? null
}
async function save() {
  if (!current.value) return
  busy.value = true
  try {
    await crmConsentsApi.record(props.clientId, { consentTypeId: current.value.consentTypeId, actionCode: form.actionCode, actionDate: form.actionDate,
      methodCode: form.methodCode, notes: form.notes.trim() || null }, form.methodCode === 'SIGNED_PAPER' ? file.value : null)
    editing.value = false
    showSuccess(tr(form.actionCode === 'GIVEN' ? 'Consent recorded.' : 'Consent withdrawn.'))
    await load()
    emit('changed')
  } catch (err) {
    if (err instanceof ApiError && err.problem?.errors) {
      errors.value = err.problem.errors
      showError(Object.values(err.problem.errors).flat().map((m) => tr(m)).join('\n'))
    } else showError(err instanceof Error ? err.message : String(err))
  } finally {
    busy.value = false
  }
}
onMounted(load)
watch(() => props.clientId, load)
</script>

<style scoped>
@import './crm360.css';
.c3-grid--2 { grid-template-columns: repeat(2, minmax(0, 1fr)); }
.c3-wording { margin: 10px 0 14px; padding: 12px 14px; border: 1px solid #9fb0c3; border-radius: 8px; background: #f7f9fb; color: #10223a; font-size: 15px; line-height: 1.7; }
.c3-given { background: #e6edf7; color: #2b4c7e; }
</style>
