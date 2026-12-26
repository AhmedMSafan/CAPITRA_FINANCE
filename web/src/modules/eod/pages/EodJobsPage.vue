<template>
  <!-- Admin › End of Day › Tasks (compact, Ahmed 11 Dec 2026; moved to Admin the same day): one line per job, grouped by application; what a job, its order or a setting means
       shows on hover; one Save for every change. -->
  <div class="fx fc">
    <div class="fx-head">
      <div>
        <nav class="fc-crumbs" :aria-label="tr('Breadcrumb')">
          <RouterLink :to="{ name: 'adm-home' }">{{ tr('Administration') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink :to="{ name: 'adm-eod' }">{{ tr('End of Day') }}</RouterLink><span aria-hidden="true">›</span><b>{{ tr('Tasks') }}</b>
        </nav>
        <h1 class="ej-h1">{{ tr('End of Day tasks') }}</h1>
      </div>
      <div class="fx-actions">
        <button type="button" class="fx-btn" @click="openScreeningManual(10)"><span class="fa fa-question-circle" aria-hidden="true"></span>{{ tr('Help') }}</button>
      </div>
    </div>

    <div v-if="loading && !forms.length" class="fx-card fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading...') }}</div>
    <section v-else class="fx-card ej-card">
      <template v-for="g in groups" :key="g.module">
        <div class="ej-grp"><span class="ej-mod">{{ g.module }}</span>{{ tr(MODULES[g.module] ?? g.module) }}</div>
        <div v-for="f in g.forms" :key="f.job.jobCode" class="ej-row" :class="{ off: !f.isEnabled }">
          <label class="ej-sw" :title="tr('Runs each night')">
            <input v-model="f.isEnabled" type="checkbox" :disabled="!canEdit" :aria-label="tr('Runs each night') + ': ' + shortName(f)">
            <span aria-hidden="true"></span>
          </label>
          <input v-model.number="f.sequenceNo" class="fx-search ej-in ej-order" type="number" min="1" max="9999" :disabled="!canEdit"
                 :title="tr('Order') + ': ' + tr('Jobs run from the lowest number up.')" :aria-label="tr('Order')">
          <span class="ej-name" :title="language === 'AR' ? f.job.descriptionAr : f.job.descriptionEn" tabindex="0">{{ shortName(f) }}
            <span v-if="!f.job.isAvailable" class="fx-chip fx-chip--bad">{{ tr('Not in this version') }}</span></span>
          <span class="ej-params">
            <input v-for="p in f.job.parameters" :key="p.code" v-model="f.parameters[p.code]" class="fx-search ej-in" dir="ltr" :placeholder="p.defaultValue"
                   :disabled="!canEdit" :aria-label="language === 'AR' ? p.labelAr : p.labelEn"
                   :title="(language === 'AR' ? p.labelAr : p.labelEn) + ': ' + (language === 'AR' ? p.helpAr : p.helpEn) + ' ' + tr('Default') + ': ' + p.defaultValue">
            <span v-if="!f.job.parameters.length" class="ej-none">—</span>
          </span>
          <input v-model="f.notes" class="fx-search ej-in" :placeholder="tr('Notes')" :aria-label="tr('Notes')" :disabled="!canEdit">
        </div>
      </template>
      <div v-if="canEdit" class="ej-foot">
        <small>{{ tr('Switch on what runs each night. Hover a job for what it does, an order or setting for its meaning.') }}</small>
        <button type="button" class="fx-btn" :disabled="busy || !changed.length" @click="load">{{ tr('Cancel') }}</button>
        <button type="button" class="fx-btn fx-btn--teal" :disabled="busy || !changed.length" @click="saveAll">
          <span :class="['fa', busy ? 'fa-spinner fa-spin' : 'fa-check']" aria-hidden="true"></span>{{ tr('Save changes') }}<template v-if="changed.length"> ({{ changed.length }})</template></button>
      </div>
    </section>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import '@/modules/scr/components/scr.css'
import './eod.css'
import { computed, onMounted, ref } from 'vue'
import { hasPermission } from '@/shared/auth/session'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { language, tr } from '@/shared/layout/language'
import { MODULES, eodApi, errorText, type EodJob } from '../api/eod.api'
import { openScreeningManual } from '@/modules/scr/utils/manual'

type Form = { job: EodJob; isEnabled: boolean; sequenceNo: number; notes: string; parameters: Record<string, string> }

const canEdit = hasPermission('EOD.JOBS.EDIT')
const forms = ref<Form[]>([])
const loading = ref(false)
const busy = ref(false)

const toForm = (job: EodJob): Form => ({
  job, isEnabled: job.isEnabled, sequenceNo: job.sequenceNo, notes: job.notes ?? '',
  parameters: Object.fromEntries(job.parameters.map((p) => [p.code, p.value ?? '']))
})

// the job's name without its application, which the group title already shows ("Screening: licence expiry notices" → "Licence expiry notices")
function shortName(f: Form) {
  const name = language.value === 'AR' ? f.job.nameAr : f.job.nameEn
  const i = name.indexOf(':')
  const rest = i > 0 ? name.slice(i + 1).trim() : name
  return rest.charAt(0).toUpperCase() + rest.slice(1)
}

// grouped by application, in the order the first job of each runs
const groups = computed(() => {
  const list: { module: string; forms: Form[] }[] = []
  for (const f of [...forms.value].sort((a, b) => a.job.sequenceNo - b.job.sequenceNo)) {
    let g = list.find((x) => x.module === f.job.moduleCode)
    if (!g) list.push(g = { module: f.job.moduleCode, forms: [] })
    g.forms.push(f)
  }
  return list
})

const changed = computed(() => forms.value.filter((f) => f.isEnabled !== f.job.isEnabled || f.sequenceNo !== f.job.sequenceNo || f.notes !== (f.job.notes ?? '')
  || f.job.parameters.some((p) => (f.parameters[p.code] ?? '') !== (p.value ?? ''))))

async function saveAll() {
  busy.value = true
  try {
    for (const f of changed.value)
      await eodApi.saveJob(f.job.jobCode, { isEnabled: f.isEnabled, sequenceNo: f.sequenceNo, notes: f.notes || null, parameters: f.parameters })
    showSuccess(tr('Saved.'))
    await load()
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
    forms.value = (await eodApi.jobs()).map(toForm)
  } catch (err) {
    showError(errorText(err))
  } finally {
    loading.value = false
  }
}

onMounted(load)
</script>

<style scoped>
.ej-h1 { margin: 2px 0 0; }
.ej-card { padding: 0; overflow: hidden; }
.ej-grp { display: flex; align-items: center; gap: 8px; background: #f4f7f9; padding: 7px 14px; font-weight: 800; font-size: 12.5px; letter-spacing: .05em;
  text-transform: uppercase; color: #2b3d4f; border-top: 1px solid var(--fin-line); }
.ej-grp:first-child { border-top: 0; }
.ej-mod { font-size: 11px; padding: 1px 7px; border-radius: 6px; background: #eef4ff; color: #1d5bbf; letter-spacing: .04em; }
.ej-row { display: grid; grid-template-columns: 52px 76px minmax(0, 1fr) 180px 220px; gap: 12px; align-items: center; padding: 8px 14px; border-top: 1px solid #e8edf1; color: #10223a; }
.ej-row.off .ej-name { color: #5f7787; }
.ej-in { height: 30px; min-width: 0; width: 100%; font-size: 13px; padding: 0 8px; }
.ej-name { font-weight: 700; cursor: help; text-decoration: underline dotted #9aa8b2; text-underline-offset: 4px; display: flex; align-items: center; gap: 8px; }
.ej-params { display: flex; gap: 6px; }
.ej-none { color: #9aa8b2; }
.ej-sw { position: relative; display: inline-block; width: 36px; height: 20px; cursor: pointer; }
.ej-sw input { position: absolute; opacity: 0; inset: 0; margin: 0; cursor: pointer; }
.ej-sw span { position: absolute; inset: 0; border-radius: 99px; background: #c9d4da; transition: background .15s; }
.ej-sw span::after { content: ""; position: absolute; top: 3px; inset-inline-start: 3px; width: 14px; height: 14px; border-radius: 50%; background: #fff; transition: inset-inline-start .15s; }
.ej-sw input:checked + span { background: #0f6e6e; }
.ej-sw input:checked + span::after { inset-inline-start: 19px; }
.ej-sw input:focus-visible + span { outline: 2px solid #1d5bbf; outline-offset: 2px; }
.ej-foot { display: flex; justify-content: flex-end; align-items: center; gap: 8px; padding: 10px 14px; border-top: 1px solid var(--fin-line); background: #fafbfc; }
.ej-foot small { color: #2b3d4f; margin-inline-end: auto; }
@media (max-width: 900px) { .ej-row { grid-template-columns: 52px 70px minmax(0, 1fr); } .ej-params, .ej-row > input:last-child { grid-column: 3; } }
</style>
