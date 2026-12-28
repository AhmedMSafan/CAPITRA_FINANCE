<template>
  <!-- Customer 360 > Complaints (28 Dec 2026, RFP 4.I.2; FRA Decision 204/2020): the customer's complaints with their deadline; New complaint
       records one; a row opens it. Money never moves here: a refund or waiver goes through its own flow. -->
  <div class="c3-tab">
    <section class="c3-panel">
      <header class="c3-panel-head">
        <h3><span class="fa fa-comments-o" aria-hidden="true"></span>{{ tr('Complaints') }}</h3>
        <button v-if="canEdit" type="button" class="fx-btn fx-btn--primary cc-new" @click="openNew"><span class="fa fa-plus" aria-hidden="true"></span>{{ tr('New complaint') }}</button>
      </header>
      <p class="c3-note"><span class="fa fa-info-circle" aria-hidden="true"></span>{{ tr('A complaint is decided within') }} {{ data?.decideDays ?? 14 }} {{ tr('days of having all its documents.') }}
        <HelpTip :title="tr('FRA Decision 204/2020')">{{ tr('The company decides on a complaint within two weeks of receiving it with its documents, and tells the customer the result.') }}</HelpTip></p>
      <div class="fx-table-wrap">
        <table class="fx-table gs">
          <thead>
            <tr><th>{{ tr('Complaint') }}</th><th>{{ tr('Received') }}</th><th>{{ tr('About') }}</th><th>{{ tr('Finance') }}</th><th>{{ tr('Status') }}</th><th>{{ tr('To be decided by') }}</th><th>{{ tr('Handled by') }}</th></tr>
          </thead>
          <tbody>
            <tr v-for="r in data?.rows ?? []" :key="r.complaintId" class="cc-row" @click="openOne(r.complaintId)">
              <td><b class="cc-no">{{ r.complaintNumber }}</b><div class="c3-muted">{{ tr(CHANNELS[r.channelCode] ?? r.channelCode) }}<span v-if="r.isEscalatedToFra && r.channelCode !== 'FRA'"> · {{ tr('FRA') }}</span></div></td>
              <td>{{ formatDate(r.receivedDate) }}</td>
              <td>{{ tr(CATEGORIES[r.categoryCode] ?? r.categoryCode) }}</td>
              <td>{{ r.loanNumber || '—' }}</td>
              <td><span class="gs-st" :class="tone(r)">{{ tr(STATUSES[r.statusCode] ?? r.statusCode) }}</span></td>
              <td><ComplaintDue :row="r" /></td>
              <td>{{ r.assignedTo || '—' }}</td>
            </tr>
          </tbody>
        </table>
        <div v-if="loading" class="fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading...') }}</div>
        <div v-else-if="!data?.rows.length" class="fx-empty"><span class="fa fa-comments-o" aria-hidden="true"></span>{{ tr('No complaints.') }}</div>
      </div>
    </section>

    <Crm360Dialog v-model:visible="adding" :title="tr('New complaint')" icon="fa-comments-o" :busy="busy" :width="820">
      <div class="cc-grid">
        <label class="fc-field" :class="bad('receivedDate')"><span>{{ tr('Received on') }}<b> *</b></span><input v-model="form.receivedDate" type="date" class="fx-search" :max="today"></label>
        <label class="fc-field" :class="bad('channelCode')"><span>{{ tr('How it came') }}<b> *</b></span>
          <select v-model="form.channelCode" class="fx-select"><option value="">{{ tr('Choose') }}</option><option v-for="(l, k) in CHANNELS" :key="k" :value="k">{{ tr(l) }}</option></select></label>
        <label class="fc-field" :class="bad('categoryCode')"><span>{{ tr('About') }}<b> *</b></span>
          <select v-model="form.categoryCode" class="fx-select"><option value="">{{ tr('Choose') }}</option><option v-for="(l, k) in CATEGORIES" :key="k" :value="k">{{ tr(l) }}</option></select></label>
        <label class="fc-field" :class="bad('loanId')"><span>{{ tr('Finance') }}</span>
          <select v-model="form.loanId" class="fx-select"><option :value="null">{{ tr('None') }}</option><option v-for="l in data?.finances ?? []" :key="l.loanId" :value="l.loanId">{{ l.loanNumber }}</option></select></label>
        <label v-if="form.channelCode === 'FRA'" class="fc-field" :class="bad('fraReference')"><span>{{ tr('FRA reference') }}<b> *</b></span><input v-model="form.fraReference" class="fx-search" maxlength="100"></label>
        <label class="fc-field cc-check"><span>{{ tr('Documents') }}</span>
          <span class="cc-box"><input v-model="form.documentsComplete" type="checkbox">{{ tr('All documents received') }}</span></label>
        <div class="fc-field"><span>{{ tr('To be decided by') }}</span><span class="fs-val">{{ form.documentsComplete && form.receivedDate ? formatDate(addDays(form.receivedDate, data?.decideDays ?? 14)) : tr('When the documents are complete') }}</span></div>
        <label class="fc-field c3-wide" :class="bad('description')"><span>{{ tr('What the customer complains about') }}<b> *</b></span>
          <textarea v-model="form.description" class="fx-search cc-area" rows="4" maxlength="4000"></textarea></label>
        <div class="fc-field c3-wide" :class="bad('file')"><span>{{ tr('Document') }}</span><FileDrop v-model="file" :disabled="busy" /></div>
      </div>
      <template #footer>
        <button type="button" class="fx-btn" :disabled="busy" @click="adding = false"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Cancel') }}</button>
        <button type="button" class="fx-btn fx-btn--primary" :disabled="busy" @click="create"><span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-check'" aria-hidden="true"></span>{{ tr('Save') }}</button>
      </template>
    </Crm360Dialog>

    <ComplaintDialog v-model:visible="showing" :complaint-id="showingId" :can-edit="canEdit" :decide-days="data?.decideDays ?? 14" @changed="load" />
  </div>
</template>

<script setup lang="ts">
import { onMounted, reactive, ref, watch } from 'vue'
import { ApiError } from '@/shared/api/http'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { formatDate, todayInCairo } from '@/shared/format/datetime'
import { tr } from '@/shared/layout/language'
import { CATEGORIES, CHANNELS, STATUSES, complaintsApi, type ClientComplaints, type ComplaintRow } from '../api/complaints.api'
import Crm360Dialog from './Crm360Dialog.vue'
import ComplaintDialog from './ComplaintDialog.vue'
import ComplaintDue from './ComplaintDue.vue'
import FileDrop from '@/shared/components/FileDrop.vue'
import HelpTip from '@/shared/components/HelpTip.vue'

const props = defineProps<{ clientId: number; canEdit: boolean }>()
const today = todayInCairo()
const data = ref<ClientComplaints | null>(null)
const loading = ref(false)
const busy = ref(false)
const adding = ref(false)
const showing = ref(false)
const showingId = ref<number | null>(null)
const file = ref<File | null>(null)
const errors = ref<Record<string, string[]>>({})
const form = reactive({ receivedDate: today, channelCode: '', categoryCode: '', loanId: null as number | null, fraReference: '', documentsComplete: true, description: '' })
const bad = (k: string) => ({ 'c3-bad': !!errors.value[k] })

function tone(r: ComplaintRow) {
  if (r.statusCode === 'CLOSED') return 'grey'
  if (r.statusCode === 'ANSWERED') return 'teal'
  return r.dueState === 'OVERDUE' ? 'red' : r.dueState === 'DUE_SOON' ? 'amber' : 'navy'
}
function addDays(d: string, n: number) {
  const x = new Date(`${d}T00:00:00Z`)
  x.setUTCDate(x.getUTCDate() + n)
  return x.toISOString().slice(0, 10)
}
async function load() {
  loading.value = true
  try {
    data.value = await complaintsApi.client(props.clientId)
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  } finally {
    loading.value = false
  }
}
function openNew() {
  errors.value = {}
  file.value = null
  Object.assign(form, { receivedDate: today, channelCode: '', categoryCode: '', loanId: null, fraReference: '', documentsComplete: true, description: '' })
  adding.value = true
}
function openOne(id: number) {
  showingId.value = id
  showing.value = true
}
async function create() {
  busy.value = true
  errors.value = {}
  try {
    const id = await complaintsApi.create(props.clientId, { ...form }, file.value)
    adding.value = false
    showSuccess(tr('Complaint recorded.'))
    await load()
    openOne(id)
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
.cc-new { margin-inline-start: auto; }
.cc-row { cursor: pointer; }
.cc-no { color: #2b4c7e; font-weight: 500; }
.cc-grid { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 12px 14px; }
.cc-grid .fc-field { flex: none; }
.cc-box { display: inline-flex; align-items: center; gap: 8px; min-height: 40px; font-size: 15px; color: #10223a; }
.cc-area { resize: vertical; font: inherit; }
@media (max-width: 700px) { .cc-grid { grid-template-columns: 1fr; } }
</style>
