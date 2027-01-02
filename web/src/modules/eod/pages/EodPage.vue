<template>
  <!-- End of Day: the night batch of every application (Ahmed, 11 Dec 2026): ready for the next run (the business day to close, each task's
       last run), then the history of the business days closed. Days run in order, business days only; weekends and holidays are covered by
       the business day before or after them. The tasks and the setting are in Admin > Core Services > End of Day. -->
  <div class="fx fc">
    <div class="fx-head">
      <div class="fc-title">
        <span class="fc-title-ic" aria-hidden="true"><span class="fa fa-moon-o"></span></span>
        <div>
          <h1>{{ tr('End of Day') }}</h1>
        </div>
      </div>
      <div class="fx-actions">
        <button type="button" class="fx-btn" @click="openScreeningManual(10)"><span class="fa fa-question-circle" aria-hidden="true"></span>{{ tr('Help') }}</button>
        <button v-if="page?.canRun" type="button" class="fx-btn fx-btn--teal" :disabled="busy" @click="openRun">
          <span class="fa fa-play" aria-hidden="true"></span>{{ tr(page.isNextDayOpen ? 'Run again' : 'Run night batch') }}
        </button>
      </div>
    </div>

    <!-- one status line: ready for the next run (Ahmed, 11 Dec 2026) -->
    <div v-if="page" class="eod-strip" :class="page.isNextDayOpen ? 'bad' : page.daysToClose > 1 ? 'behind' : page.nextDate ? 'ready' : 'ok'" role="status">
      <span class="eod-strip-st"><span class="eod-strip-dot" aria-hidden="true"></span>{{ tr(page.isNextDayOpen ? 'A day is open: a task failed' : page.nextDate ? 'Ready for the next run' : 'Closed up to today') }}</span>
      <span>{{ tr('Day to close') }} <b>{{ formatDate(page.businessDate) }}</b></span>
      <span>{{ tr('Calendar') }} <b>{{ formatDate(page.today) }}</b></span>
      <span v-if="page.daysToClose > 1"><b class="eod-behind">{{ page.daysToClose - 1 }} {{ tr('business day(s) behind') }}</b> – {{ tr('Run closes') }} {{ page.daysToClose }} {{ tr('business days in order') }}</span>
      <small v-if="page.isNextDayOpen">{{ tr('Open: only the tasks not done will run') }}</small>
    </div>

    <div v-if="openDay && failedJobs.length" class="fx-card fx-card-pad eod-alert" role="alert">
      <span class="fa fa-exclamation-triangle" aria-hidden="true"></span>
      <div>
        <b>{{ formatDate(openDay.businessDate) }}: {{ tr('these jobs failed. Fix the cause, then run again: only the jobs not done will run.') }}</b>
        <ul>
          <li v-for="j in failedJobs" :key="j.jobCode"><b>{{ jobName(j) }}</b> — <span dir="auto">{{ tr(j.errorMessage ?? '') }}</span></li>
        </ul>
      </div>
    </div>

    <div v-if="page" class="fx-card eod-tasks">
      <div class="fc-card-head"><h2>{{ tr('Tasks') }} ({{ page.tasks.length }})</h2></div>
      <div class="fx-table-wrap">
        <table class="fx-table">
          <thead><tr><th>{{ tr('Task') }}</th><th>{{ tr('Last run for') }}</th><th>{{ tr('Result') }}</th></tr></thead>
          <tbody>
            <tr v-for="t in page.tasks" :key="t.jobCode">
              <td><span class="eod-mod">{{ t.moduleCode }}</span><b>{{ language === 'AR' ? t.nameAr : t.nameEn }}</b></td>
              <td class="eod-nw">{{ t.lastRunDate ? formatDate(t.lastRunDate) : tr('Not run yet') }}</td>
              <td><span v-if="t.lastStatusCode" class="fx-chip" :class="STATUS_CHIP[t.lastStatusCode]">{{ tr(STATUS[t.lastStatusCode] ?? t.lastStatusCode) }}</span>
                <small v-if="t.lastSummary" class="eod-sum" dir="ltr">{{ t.lastSummary }}</small></td>
            </tr>
          </tbody>
        </table>
      </div>
      <div v-if="!page.tasks.length" class="fx-empty"><span class="fa fa-moon-o" aria-hidden="true"></span>{{ tr('No task is switched on. Switch them on in Admin > Core Services > End of Day.') }}</div>
    </div>

    <div class="fx-card">
      <div class="fc-card-head"><h2>{{ tr('History') }} ({{ page?.days.length ?? 0 }})</h2>
        <button type="button" class="fx-btn fx-btn--sm" :disabled="loading" @click="load"><span :class="['fa', loading ? 'fa-spinner fa-spin' : 'fa-refresh']" aria-hidden="true"></span>{{ tr('Refresh') }}</button></div>
      <div class="fx-table-wrap">
        <table class="fx-table">
          <thead><tr><th class="eod-toggle-col"></th><th>{{ tr('Business day') }}</th><th>{{ tr('Status') }}</th><th>{{ tr('Jobs') }}</th><th>{{ tr('Started') }}</th><th>{{ tr('Finished') }}</th><th>{{ tr('By') }}</th></tr></thead>
          <tbody>
            <template v-for="d in page?.days ?? []" :key="d.dayId">
              <tr class="eod-day" @click="toggle(d.dayId)">
                <td class="eod-toggle-col"><span :class="['fa', open.has(d.dayId) ? 'fa-chevron-down' : 'fa-chevron-right']" aria-hidden="true"></span></td>
                <td><b>{{ formatDate(d.businessDate) }}</b><small v-if="d.accruedToDate && d.accruedToDate !== d.businessDate" class="c3-muted"> · {{ tr('accrued to') }} {{ formatDate(d.accruedToDate) }}</small></td>
                <td><span class="fx-chip" :class="STATUS_CHIP[d.statusCode]">{{ tr(STATUS[d.statusCode] ?? d.statusCode) }}</span></td>
                <td><span class="eod-dots">
                  <span v-for="j in d.jobs" :key="j.jobCode" class="eod-dot" :class="'eod-dot--' + j.statusCode.toLowerCase()" :title="jobName(j) + ': ' + tr(STATUS[j.statusCode] ?? j.statusCode)"></span>
                </span> <small class="c3-muted">{{ countDone(d) }} / {{ d.jobs.length }} {{ tr('done') }}</small></td>
                <td>{{ formatDateTime(d.startedAt) }}</td>
                <td>{{ d.finishedAt ? formatDateTime(d.finishedAt) : '-' }}</td>
                <td dir="ltr">{{ d.runBy }}</td>
              </tr>
              <tr v-if="open.has(d.dayId)" class="eod-jobs-row">
                <td colspan="7">
                  <table class="eod-jobs">
                    <tbody>
                      <tr v-for="j in d.jobs" :key="j.jobCode">
                        <td class="eod-job-name"><b>{{ jobName(j) }}</b><small>{{ tr(MODULES[j.moduleCode] ?? j.moduleCode) }}</small></td>
                        <td><span class="fx-chip" :class="STATUS_CHIP[j.statusCode]">{{ tr(STATUS[j.statusCode] ?? j.statusCode) }}</span>
                          <small v-if="j.attempts > 1" class="eod-attempts">{{ j.attempts }} {{ tr('attempts') }}</small></td>
                        <td class="eod-job-text">
                          <span v-if="j.summary" dir="ltr">{{ j.summary }}</span>
                          <span v-if="j.errorMessage" class="eod-error" dir="ltr">{{ j.errorMessage }}</span>
                        </td>
                        <td class="eod-job-time">{{ j.finishedAt ? formatDateTime(j.finishedAt) : '' }}</td>
                      </tr>
                    </tbody>
                  </table>
                  <RouterLink v-if="d.jobs.some((j) => j.jobCode === 'LND_DAILY')" :to="{ name: 'lnd-eod' }" class="eod-detail-link">
                    <span class="fa fa-external-link" aria-hidden="true"></span>{{ tr('Consumer Finance detail: finances in non-accrual and proposed for write-off') }}</RouterLink>
                </td>
              </tr>
            </template>
          </tbody>
        </table>
      </div>
      <div v-if="loading && !page" class="fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading...') }}</div>
      <div v-else-if="!page?.days.length" class="fx-empty"><span class="fa fa-calendar-o" aria-hidden="true"></span>{{ tr('End of day has not run yet.') }}</div>
    </div>

    <ScrDialog v-if="running && page" :title="tr(page.isNextDayOpen ? 'Run again' : 'Run night batch')" :subtitle="tr('Administrators only. Business days close in order and never ahead of today.')" icon="fa-play" @close="running = false">
      <div class="eod-run">
        <div class="eod-choice">
          <label class="eod-radio"><input v-model="mode" type="radio" value="next">
            <span><b>{{ tr('One business day') }}: {{ formatDate(page.nextDate!) }}</b><small>{{ tr(page.isNextDayOpen ? 'The open day: only its tasks not done run.' : 'The next business day not closed yet.') }}</small></span></label>
          <label v-if="page.daysToClose > 1" class="eod-radio"><input v-model="mode" type="radio" value="upto">
            <span><b>{{ tr('All business days up to today') }} ({{ page.daysToClose }})</b><small>{{ tr('In order. It stops at a day where a task fails.') }}</small></span></label>
        </div>
        <h3>{{ tr('Tasks, in this order') }}</h3>
        <ol class="eod-run-jobs">
          <li v-for="t in page.tasks" :key="t.jobCode"><span>{{ language === 'AR' ? t.nameAr : t.nameEn }}</span></li>
        </ol>
      </div>
      <template #actions>
        <button type="button" class="fx-btn" :disabled="busy" @click="running = false"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Cancel') }}</button>
        <button type="button" class="fx-btn fx-btn--teal" :disabled="busy" @click="run">
          <span :class="['fa', busy ? 'fa-spinner fa-spin' : 'fa-play']" aria-hidden="true"></span>{{ tr('Run') }}</button>
      </template>
    </ScrDialog>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import '@/modules/scr/components/scr.css'
import './eod.css'
import { computed, onMounted, ref } from 'vue'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { language, tr } from '@/shared/layout/language'
import { formatDate, formatDateTime } from '@/modules/scr/utils/dates'
import ScrDialog from '@/modules/scr/components/ScrDialog.vue'
import { MODULES, STATUS, STATUS_CHIP, eodApi, errorText, type EodDay, type EodDayJob, type EodPage } from '../api/eod.api'
import { openScreeningManual } from '@/modules/scr/utils/manual'

const page = ref<EodPage | null>(null)
const loading = ref(false)
const busy = ref(false)
const running = ref(false)
const mode = ref<'next' | 'upto'>('next')
const open = ref(new Set<number>())

const openDay = computed(() => page.value?.days.find((d) => d.statusCode === 'OPEN') ?? null)
const failedJobs = computed(() => openDay.value?.jobs.filter((j) => j.statusCode === 'FAILED') ?? [])

const jobName = (j: EodDayJob) => (language.value === 'AR' ? j.nameAr : j.nameEn)
const countDone = (d: EodDay) => d.jobs.filter((j) => j.statusCode === 'DONE' || j.statusCode === 'SKIPPED').length

function toggle(id: number) {
  const s = new Set(open.value)
  if (s.has(id)) s.delete(id)
  else s.add(id)
  open.value = s
}

function openRun() {
  mode.value = 'next'
  running.value = true
}

async function run() {
  busy.value = true
  try {
    const r = await eodApi.run(mode.value === 'upto' ? page.value?.today ?? null : page.value?.nextDate ?? null)
    page.value = r.page
    running.value = false
    if (r.result.openDate) {
      showError(`${r.result.daysDone ? `${r.result.daysDone} ${tr('day(s) done.')} ` : ''}${formatDate(r.result.openDate)}: ${tr('a job failed. Fix the cause and run again; only the jobs not done run.')}`)
      open.value = new Set(r.page.days.filter((d) => d.businessDate === r.result.openDate).map((d) => d.dayId))
    } else {
      showSuccess(`${tr('End of day done up to')} ${formatDate(r.page.lastDoneDate)} (${r.result.daysDone} ${tr('day(s)')})`)
      if (r.page.days[0]) open.value = new Set([r.page.days[0].dayId])
    }
  } catch (err) {
    showError(errorText(err))
    await load()
  } finally {
    busy.value = false
  }
}

async function load() {
  loading.value = true
  try {
    page.value = await eodApi.page()
    if (open.value.size === 0 && page.value.days[0]) open.value = new Set([page.value.days[0].dayId])
  } catch (err) {
    showError(errorText(err))
  } finally {
    loading.value = false
  }
}

onMounted(load)
</script>

<style scoped>
.eod-strip { display: flex; align-items: center; gap: 22px; flex-wrap: wrap; background: #fff; border: 1px solid var(--fin-line); border-inline-start: 5px solid #146b43;
  border-radius: 10px; padding: 10px 16px; margin-bottom: 12px; color: #2b3d4f; }
.eod-strip b { color: #10223a; }
.eod-strip a { color: #2b3d4f; text-decoration: none; }
.eod-strip a:hover { text-decoration: underline; }
.eod-strip-st { display: inline-flex; align-items: center; gap: 7px; font-weight: 800; color: #146b43; }
.eod-strip-dot { width: 9px; height: 9px; border-radius: 50%; background: currentColor; }
.eod-strip.ready { border-inline-start-color: #1d5bbf; } .eod-strip.ready .eod-strip-st { color: #1d5bbf; }
.eod-strip.bad { border-inline-start-color: #b4231a; } .eod-strip.bad .eod-strip-st { color: #b4231a; }
.eod-strip.behind { border-inline-start-color: #b4570e; } .eod-strip.behind .eod-strip-st, .eod-behind { color: #b4570e; }
.eod-tasks { margin-bottom: 12px; }
.eod-mod { display: inline-block; font-size: 11px; font-weight: 800; padding: 1px 7px; border-radius: 6px; background: #eef4ff; color: #1d5bbf; margin-inline-end: 8px; }
.eod-nw { white-space: nowrap; }
.eod-sum { display: block; color: #2b3d4f; margin-top: 3px; }
</style>
