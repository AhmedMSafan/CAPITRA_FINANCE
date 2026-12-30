<template>
  <!-- Regulatory Reports › FRA monthly operational activity (30 Dec 2026, RFP 6.E.3): make the month's file, and the files already made. -->
  <div class="fx fc">
    <div class="fx-head">
      <div class="fc-title">
        <span class="fc-title-ic" aria-hidden="true"><span class="fa fa-bar-chart"></span></span>
        <div>
          <h1>{{ tr('FRA monthly operational activity') }}</h1>
          <p>{{ tr('Contracts, financed values, active clients, governorates and payments received in the month.') }}<HelpTip :title="tr('Credit limits granted come with the Factoring column; the solvency indicators come from the financial statements, outside the system.')" /></p>
        </div>
      </div>
      <div class="fx-actions">
        <RouterLink :to="{ name: 'reg-home' }" class="fx-btn"><span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Back to Regulatory Reports') }}</RouterLink>
      </div>
    </div>

    <section v-if="canMake && screen" class="fx-card rf-make">
      <h2 class="rf-title">{{ tr('Make the file') }}</h2>
      <div class="rf-row">
        <label class="rf-field"><span>{{ tr('Month') }}</span>
          <select v-model="month">
            <option v-for="m in screen.months" :key="m" :value="m">{{ monthLabel(m) }}</option>
          </select>
        </label>
        <button type="button" class="rf-save" :disabled="busy || !month" @click="make">
          <span class="fa fa-cogs" aria-hidden="true"></span>{{ tr('Make the file') }}
        </button>
      </div>
      <p v-if="month === screen.months[0]" class="rf-note"><span class="fa fa-info-circle" aria-hidden="true"></span>{{ tr('This month is not over yet: the figures are as at today.') }}</p>
    </section>

    <section class="fx-card">
      <h2 class="rf-title">{{ tr('Files made') }}</h2>
      <div class="fx-table-wrap">
        <table class="fx-table gs">
          <thead><tr><th>{{ tr('Month') }}</th><th>{{ tr('Made by') }}</th><th>{{ tr('File') }}</th></tr></thead>
          <tbody>
            <tr v-for="f in screen?.files ?? []" :key="f.reportFileId">
              <td>{{ monthLabel(f.periodStartDate) }}</td>
              <td>{{ f.madeBy }}<small class="rf-sub">{{ formatDateTime(f.madeAt) }}</small></td>
              <td><button type="button" class="fx-btn" @click="download(f)"><span class="fa fa-download" aria-hidden="true"></span>{{ f.fileName }}</button></td>
            </tr>
          </tbody>
        </table>
        <div v-if="screen && !screen.files.length" class="fx-empty"><span class="fa fa-file-excel-o" aria-hidden="true"></span>{{ tr('No file made yet.') }}</div>
      </div>
    </section>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import '@/shared/styles/grid-style.css'
import { onMounted, ref } from 'vue'
import { hasPermission } from '@/shared/auth/session'
import { showError } from '@/shared/feedback/feedback'
import { tr } from '@/shared/layout/language'
import { formatDateTime } from '@/shared/format/datetime'
import HelpTip from '@/shared/components/HelpTip.vue'
import { regReportsApi, type RegReportFile, type RegReportScreen } from '../api/reg.api'

const CODE = 'FRA_MONTHLY_ACTIVITY'
const canMake = hasPermission('REG.REPORTS.MAKE')
const screen = ref<RegReportScreen | null>(null)
const month = ref('')
const busy = ref(false)

const MONTHS = ['January', 'February', 'March', 'April', 'May', 'June', 'July', 'August', 'September', 'October', 'November', 'December']
const monthLabel = (d: string) => `${tr(MONTHS[Number(d.slice(5, 7)) - 1] ?? '')} ${d.slice(0, 4)}`

async function load() {
  try {
    screen.value = await regReportsApi.get(CODE)
    // the last month that is over
    if (!month.value) month.value = screen.value.months[1] ?? screen.value.months[0] ?? ''
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  }
}

async function make() {
  busy.value = true
  try {
    await regReportsApi.make(CODE, month.value)
    await load()
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  } finally {
    busy.value = false
  }
}

async function download(f: RegReportFile) {
  try {
    const b = await regReportsApi.file(f.reportFileId)
    const a = document.createElement('a')
    a.href = URL.createObjectURL(b)
    a.download = f.fileName
    a.click()
    URL.revokeObjectURL(a.href)
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  }
}

onMounted(load)
</script>

<style scoped>
.rf-title { margin: 0; padding: 12px 16px; font-size: 15px; font-weight: 600; color: #2b4c7e; border-bottom: 1px solid #e2e8f0; }
.rf-row { display: flex; align-items: flex-end; gap: 18px; padding: 16px; flex-wrap: wrap; }
.rf-field { display: grid; gap: 6px; min-width: 220px; }
.rf-field > span { font-size: 13px; color: #5b6b7b; }
.rf-field select { font-size: 15px; color: #10223a; background: #f7f9fb; border: 1px solid #9fb0c3; border-radius: 6px; padding: 8px 12px; min-height: 40px; }
.rf-save { margin-inline-start: auto; display: inline-flex; align-items: center; gap: 8px; background: #E87722; color: #fff; border: 0; border-radius: 6px; padding: 10px 18px; font-size: 14px; font-weight: 600; cursor: pointer; }
.rf-save:disabled { opacity: .6; cursor: default; }
.rf-note { display: flex; gap: 6px; align-items: center; margin: 0; padding: 0 16px 14px; font-size: 13px; color: #5b6b7b; }
.rf-sub { display: block; font-size: 12px; color: #5b6b7b; }
.rf-make { margin-bottom: 14px; }
</style>
