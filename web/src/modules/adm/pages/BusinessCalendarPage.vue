<template>
  <!-- Admin > System Setup > Business Calendar (agreed with Ahmed, 11 Dec 2026, business-date-preview): the weekend days and the holidays of
       all of CAPITRA. The night batch, the business date and the workflow due dates use them. -->
  <div class="fx fc">
    <div class="fx-head">
      <div>
        <nav class="fc-crumbs" :aria-label="tr('Breadcrumb')">
          <RouterLink to="/">{{ tr('Home') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink :to="{ name: 'adm-home' }">{{ tr('Administration') }}</RouterLink><span aria-hidden="true">›</span>
          <b>{{ tr('Business Calendar') }}</b>
        </nav>
        <h1>{{ tr('Business Calendar') }}</h1>
      </div>
      <div class="fx-actions">
        <RouterLink :to="{ name: 'adm-home' }" class="fx-btn"><span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Back to Administration') }}</RouterLink>
      </div>
    </div>

    <section class="fx-card bc-card">
      <div class="fc-card-head"><h2><span class="fa fa-calendar-o" aria-hidden="true"></span> {{ tr('Weekend days') }}</h2></div>
      <div class="bc-days">
        <label v-for="d in DAYS" :key="d.no" class="bc-day" :class="{ on: weekend.includes(d.no) }">
          <input type="checkbox" :checked="weekend.includes(d.no)" :disabled="!canEdit" @change="toggleDay(d.no)">
          <span v-if="weekend.includes(d.no)" class="fa fa-check" aria-hidden="true"></span>{{ tr(d.name) }}
        </label>
        <button v-if="canEdit" type="button" class="fx-btn fx-btn--sm fx-btn--teal bc-save" :disabled="busy || !weekendChanged" @click="saveWeekend">
          <span class="fa fa-check" aria-hidden="true"></span>{{ tr('Save') }}</button>
      </div>
    </section>

    <section class="fx-card bc-card">
      <div class="fc-card-head"><h2><span class="fa fa-flag" aria-hidden="true"></span> {{ tr('Holidays') }} ({{ data?.holidays.length ?? 0 }})</h2>
        <div class="bc-tools">
          <select v-model.number="year" class="fx-search bc-year" :aria-label="tr('Year')" @change="load">
            <option v-for="y in data?.years ?? []" :key="y" :value="y">{{ y }}</option></select>
          <button v-if="canEdit" type="button" class="fx-btn fx-btn--sm fx-btn--teal" @click="openAdd"><span class="fa fa-plus" aria-hidden="true"></span>{{ tr('Holiday') }}</button>
        </div>
      </div>
      <div class="fx-table-wrap">
        <table class="fx-table">
          <thead><tr><th>{{ tr('Date') }}</th><th>{{ tr('Day') }}</th><th>{{ tr('Name') }}</th><th>{{ tr('Name in Arabic') }}</th><th></th></tr></thead>
          <tbody>
            <tr v-for="h in data?.holidays ?? []" :key="h.holidayId" :class="{ 'bc-wk': weekend.includes(dayNo(h.holidayDate)) }">
              <td class="bc-nw">{{ formatDate(h.holidayDate) }}</td>
              <td>{{ tr(DAYS[dayNo(h.holidayDate)]!.long) }}</td>
              <td>{{ h.nameEn }}</td>
              <td dir="rtl">{{ h.nameAr }}</td>
              <td class="fx-r"><button v-if="canEdit" type="button" class="fx-btn fx-btn--sm" :aria-label="tr('Delete')" @click="removing = h"><span class="fa fa-trash" aria-hidden="true"></span></button></td>
            </tr>
          </tbody>
        </table>
      </div>
      <div v-if="!loading && !data?.holidays.length" class="fx-empty"><span class="fa fa-calendar-o" aria-hidden="true"></span>{{ tr('No holidays in this year.') }}</div>
    </section>

    <Crm360Dialog v-model:visible="adding" :title="tr('New holiday')" icon="fa-flag" :busy="busy" :width="560">
      <div class="bc-form">
        <label class="fc-field"><span>{{ tr('Date') }}<b> *</b></span><input v-model="form.holidayDate" type="date" class="fx-search"></label>
        <label class="fc-field"><span>{{ tr('Name') }}<b> *</b></span><input v-model="form.nameEn" class="fx-search" maxlength="160"></label>
        <label class="fc-field"><span>{{ tr('Name in Arabic') }}<b> *</b></span><input v-model="form.nameAr" class="fx-search" maxlength="160" dir="rtl"></label>
      </div>
      <template #footer>
        <button type="button" class="fx-btn" :disabled="busy" @click="adding = false"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Cancel') }}</button>
        <button type="button" class="fx-btn fx-btn--teal" :disabled="busy" @click="add"><span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-check'" aria-hidden="true"></span>{{ tr('Save') }}</button>
      </template>
    </Crm360Dialog>

    <Crm360Dialog :visible="!!removing" :title="tr('Delete holiday')" :subtitle="removing ? formatDate(removing.holidayDate) + ' · ' + removing.nameEn : ''" icon="fa-trash" :busy="busy" :width="480"
                  @update:visible="(v: boolean) => { if (!v) removing = null }">
      <p class="bc-q">{{ tr('This day becomes a business day again.') }}</p>
      <template #footer>
        <button type="button" class="fx-btn" :disabled="busy" @click="removing = null"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Cancel') }}</button>
        <button type="button" class="fx-btn fx-btn--teal" :disabled="busy" @click="remove"><span class="fa fa-trash" aria-hidden="true"></span>{{ tr('Delete') }}</button>
      </template>
    </Crm360Dialog>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import { computed, onMounted, ref } from 'vue'
import { hasPermission } from '@/shared/auth/session'
import { showError } from '@/shared/feedback/feedback'
import { tr } from '@/shared/layout/language'
import { formatDate } from '@/modules/scr/utils/dates'
import Crm360Dialog from '@/modules/crm/components/Crm360Dialog.vue'
import { save } from '@/modules/trs/components/trs'
import { calendarApi, type AdmCalendar, type AdmHoliday, type AdmHolidayForm } from '../api/calendar.api'

const DAYS = [
  { no: 0, name: 'Sun', long: 'Sunday' }, { no: 1, name: 'Mon', long: 'Monday' }, { no: 2, name: 'Tue', long: 'Tuesday' },
  { no: 3, name: 'Wed', long: 'Wednesday' }, { no: 4, name: 'Thu', long: 'Thursday' }, { no: 5, name: 'Fri', long: 'Friday' },
  { no: 6, name: 'Sat', long: 'Saturday' }
]

const canEdit = hasPermission('ADM.SETTINGS.EDIT')
const data = ref<AdmCalendar | null>(null)
const year = ref(new Date().getFullYear())
const weekend = ref<number[]>([5, 6])
const loading = ref(false)
const busy = ref(false)
const adding = ref(false)
const removing = ref<AdmHoliday | null>(null)
const form = ref<AdmHolidayForm>({ holidayDate: null, nameEn: '', nameAr: '' })

const weekendChanged = computed(() => [...weekend.value].sort().join() !== [...(data.value?.weekendDays ?? [])].sort().join())
const dayNo = (iso: string) => new Date(`${iso}T00:00:00`).getDay()

function show(c: AdmCalendar) {
  data.value = c
  year.value = c.year
  weekend.value = [...c.weekendDays]
}

async function load() {
  loading.value = true
  try {
    show(await calendarApi.get(year.value))
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  } finally {
    loading.value = false
  }
}

function toggleDay(no: number) {
  weekend.value = weekend.value.includes(no) ? weekend.value.filter((x) => x !== no) : [...weekend.value, no]
}

async function run(action: () => Promise<AdmCalendar>, done: string, after: () => void = () => {}) {
  busy.value = true
  await save(async () => show(await action()), done, after)
  busy.value = false
}

const saveWeekend = () => run(() => calendarApi.saveWeekend(weekend.value), 'Weekend days saved.')

function openAdd() {
  form.value = { holidayDate: null, nameEn: '', nameAr: '' }
  adding.value = true
}

const add = () => run(() => calendarApi.addHoliday({ ...form.value, holidayDate: form.value.holidayDate || null }), 'Holiday added.', () => { adding.value = false })

function remove() {
  const h = removing.value
  if (h) void run(() => calendarApi.deleteHoliday(h.holidayId), 'Holiday deleted.', () => { removing.value = null })
}

onMounted(load)
</script>

<style scoped>
.bc-card { margin-bottom: 14px; }
.bc-card h2 .fa { color: #b4570e; }
.bc-days { display: flex; flex-wrap: wrap; gap: 8px; align-items: center; padding: 14px 16px; }
.bc-day { display: inline-flex; align-items: center; gap: 7px; border: 1px solid var(--fin-line, #d7dfe6); border-radius: 9px; padding: 7px 12px; font-weight: 700; color: #10223a; cursor: pointer; }
.bc-day input { position: absolute; opacity: 0; width: 0; height: 0; }
.bc-day:focus-within { outline: 2px solid #0f6e6e; outline-offset: 1px; }
.bc-day.on { background: #fff1e6; border-color: #f0c9a5; color: #b4570e; }
.bc-save { margin-inline-start: auto; }
.bc-tools { display: flex; gap: 8px; align-items: center; }
.bc-year { width: 100px; height: 30px; }
.bc-nw { white-space: nowrap; }
.bc-wk td { color: #5d6b78; }
.bc-form { display: grid; gap: 12px; padding: 14px 18px; }
.bc-q { padding: 14px 18px; margin: 0; color: #10223a; }
</style>
