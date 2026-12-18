<template>
  <!-- GL > Journal sources (agreed with Ahmed, 11 Dec 2026, sources-preview): where each GL entry comes from and whether it posts at once
       or waits for approval. Same settings as before, in the CAPITRA style. -->
  <div class="fx fc js">
    <div class="fx-head">
      <div>
        <nav class="fc-crumbs" :aria-label="tr('Breadcrumb')">
          <RouterLink to="/">{{ tr('Home') }}</RouterLink><span aria-hidden="true">›</span>
          <span>{{ tr('General Ledger') }}</span><span aria-hidden="true">›</span>
          <b>{{ tr('Module posting controls') }}</b>
        </nav>
        <h1>{{ tr('Module posting controls') }}</h1>
        <p class="js-lead">{{ tr("How each module's entries enter the GL: at once or after approval, and what is allowed.") }}</p>
      </div>
      <div class="fx-actions">
        <button type="button" class="fx-btn" :disabled="loading" @click="load"><span class="fa" :class="loading ? 'fa-spinner fa-spin' : 'fa-refresh'" aria-hidden="true"></span>{{ tr('Refresh') }}</button>
        <button v-if="canEdit" type="button" class="fx-btn fx-btn--teal" @click="open(null)"><span class="fa fa-plus" aria-hidden="true"></span>{{ tr('New module') }}</button>
      </div>
    </div>

    <div class="js-kpis">
      <div class="js-kpi k1"><small>{{ tr('Modules') }}</small><b>{{ rows.length }}</b></div>
      <div class="js-kpi k2"><small>{{ tr('Post at once') }}</small><b>{{ count('POST') }}</b></div>
      <div class="js-kpi k3"><small>{{ tr('Wait for approval') }}</small><b>{{ count('WAIT') }}</b></div>
      <div class="js-kpi k4"><small>{{ tr('Manual entry') }}</small><b>{{ rows.filter((x) => x.isManualAllowed).length }}</b></div>
    </div>

    <div class="js-bar">
      <label class="js-search"><span class="fa fa-search" aria-hidden="true"></span><input v-model="q" :placeholder="tr('Search code or name')"></label>
      <div class="js-pills" role="tablist">
        <button v-for="p in pills" :key="p.key" type="button" role="tab" class="js-pill" :class="{ on: filter === p.key }" :aria-selected="filter === p.key" @click="filter = p.key">
          {{ tr(p.label) }} {{ p.n }}</button>
      </div>
    </div>

    <section class="fx-card js-card">
      <div class="fx-table-wrap">
        <table class="fx-table">
          <thead><tr><th>{{ tr('Module') }}</th><th>{{ tr('Group') }}</th><th>{{ tr('How its entries post') }}</th><th>{{ tr('Also allowed') }}</th><th>{{ tr('Status') }}</th><th></th></tr></thead>
          <tbody>
            <tr v-for="s in shown" :key="s.sourceId">
              <td><span class="js-code">{{ s.sourceCode }}</span><br>{{ s.sourceNameEn }}<span v-if="s.sourceNameAr" class="js-ar"> · {{ s.sourceNameAr }}</span></td>
              <td>{{ s.sourceGroupCode }}</td>
              <td><span class="js-chip" :class="kindCls[postingKind(s)]"><span class="fa" :class="kindIcon[postingKind(s)]" aria-hidden="true"></span>{{ kindText(s) }}</span></td>
              <td><div class="js-ticks">
                <span v-for="a in also(s)" :key="a.label" class="js-t" :class="{ y: a.on }">{{ tr(a.label) }}</span></div></td>
              <td><span class="js-chip" :class="s.isActive ? 'go' : 'off'">{{ s.isActive ? tr('Active') : tr('Inactive') }}</span></td>
              <td class="fx-r"><button v-if="canEdit" type="button" class="fx-btn fx-btn--sm" @click="open(s)"><span class="fa fa-pencil" aria-hidden="true"></span>{{ tr('Edit') }}</button></td>
            </tr>
            <tr v-if="!shown.length && !loading"><td colspan="6" class="js-muted">{{ tr('No sources match.') }}</td></tr>
          </tbody>
        </table>
      </div>
    </section>

    <Crm360Dialog v-model:visible="dlg" :title="edit ? tr('Edit module') + ' · ' + edit.sourceCode : tr('New module')" :subtitle="edit?.description ?? ''"
                  icon="fa-sitemap" :busy="busy" :width="760">
      <div class="js-grid">
        <label class="fc-field"><span>{{ tr('Code') }}<b> *</b></span><input v-model="form.sourceCode" class="fx-search" maxlength="30" :readonly="!!edit"></label>
        <label class="fc-field"><span>{{ tr('Group') }}<b> *</b></span>
          <select v-model="form.sourceGroupCode" class="fx-select"><option v-for="g in groups" :key="g" :value="g">{{ g }}</option></select></label>
        <label class="fc-field"><span>{{ tr('Name') }}<b> *</b></span><input v-model="form.sourceNameEn" class="fx-search" maxlength="200"></label>
        <label class="fc-field"><span>{{ tr('Name in Arabic') }}</span><input v-model="form.sourceNameAr" class="fx-search" maxlength="200" dir="rtl"></label>
        <label class="fc-field js-wide"><span>{{ tr('Description') }}</span><input v-model="form.description" class="fx-search" maxlength="1000"></label>
      </div>
      <h3 class="js-h">{{ tr('How its entries post') }}</h3>
      <div class="js-opts">
        <button v-for="o in postOpts" :key="o.key" type="button" class="js-o" :class="{ on: form[o.key] }" :aria-pressed="form[o.key]" @click="form[o.key] = !form[o.key]">
          <span class="js-sw" aria-hidden="true"></span><span><b>{{ tr(o.label) }}</b><small>{{ tr(o.hint) }}</small></span></button>
      </div>
      <h3 class="js-h">{{ tr('Also allowed') }}</h3>
      <div class="js-opts">
        <button v-for="o in alsoOpts" :key="o.key" type="button" class="js-o" :class="{ on: form[o.key] }" :aria-pressed="form[o.key]" @click="form[o.key] = !form[o.key]">
          <span class="js-sw" aria-hidden="true"></span><span><b>{{ tr(o.label) }}</b><small>{{ tr(o.hint) }}</small></span></button>
      </div>
      <div class="js-result" :class="kindCls[postingKind(form)]"><span class="fa" :class="kindIcon[postingKind(form)]" aria-hidden="true"></span> {{ tr('Result:') }} {{ resultText }}</div>
      <template #footer>
        <button type="button" class="fx-btn" :disabled="busy" @click="dlg = false"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Cancel') }}</button>
        <button type="button" class="fx-btn fx-btn--teal" :disabled="busy" @click="submit"><span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-check'" aria-hidden="true"></span>{{ tr('Save') }}</button>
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
import Crm360Dialog from '@/modules/crm/components/Crm360Dialog.vue'
import { save } from '@/modules/trs/components/trs'
import { glSourcesApi, postingKind, type GlJournalSource, type GlJournalSourceForm } from '../api/glSources.api'

const canEdit = hasPermission('GL.SETUP.EDIT')
const rows = ref<GlJournalSource[]>([])
const loading = ref(false)
const busy = ref(false)
const q = ref('')
const filter = ref<'ALL' | 'POST' | 'WAIT' | 'INACTIVE'>('ALL')

async function load() {
  loading.value = true
  try {
    rows.value = await glSourcesApi.list()
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  } finally {
    loading.value = false
  }
}
onMounted(load)

type Kind = ReturnType<typeof postingKind>
const count = (k: Kind) => rows.value.filter((x) => x.isActive && postingKind(x) === k).length
const pills = computed(() => [
  { key: 'ALL' as const, label: 'All', n: rows.value.length },
  { key: 'POST' as const, label: 'Post at once', n: count('POST') },
  { key: 'WAIT' as const, label: 'Wait for approval', n: count('WAIT') },
  { key: 'INACTIVE' as const, label: 'Inactive', n: rows.value.filter((x) => !x.isActive).length }
])
const shown = computed(() => {
  const t = q.value.trim().toLowerCase()
  return rows.value.filter((s) =>
    (filter.value === 'ALL' || (filter.value === 'INACTIVE' ? !s.isActive : s.isActive && postingKind(s) === filter.value))
    && (!t || `${s.sourceCode} ${s.sourceNameEn} ${s.sourceNameAr ?? ''}`.toLowerCase().includes(t)))
})

const kindCls: Record<Kind, string> = { POST: 'go', WAIT: 'wait', HOLD: 'wait', MANUAL: 'man' }
const kindIcon: Record<Kind, string> = { POST: 'fa-bolt', WAIT: 'fa-hourglass-half', HOLD: 'fa-pause', MANUAL: 'fa-user' }
function kindText(s: Pick<GlJournalSource, 'sourceCode' | 'isApprovalRequired' | 'isAutoPostAllowed'>) {
  const k = postingKind(s)
  if (k === 'MANUAL') return tr('Typed by users') + (s.isApprovalRequired ? ' · ' + tr('approval') : '')
  return tr(k === 'POST' ? 'Posts at once' : k === 'WAIT' ? 'Waits for approval' : 'Approved, posted by hand')
}
const also = (s: GlJournalSource) => [
  { label: 'Manual entry', on: s.isManualAllowed }, { label: 'Import', on: s.isImportAllowed }, { label: 'Reversal', on: s.isReversalAllowed },
  { label: 'Duplicate check', on: s.isDuplicateCheck }
]

// ------------------------------------------------------------------ edit

type Flag = 'isApprovalRequired' | 'isAutoPostAllowed' | 'isManualAllowed' | 'isImportAllowed' | 'isReversalAllowed' | 'isDuplicateCheck' | 'isSystemSource' | 'isActive'
const postOpts: { key: Flag; label: string; hint: string }[] = [
  { key: 'isApprovalRequired', label: 'Needs approval', hint: 'A second user approves each entry before it posts.' },
  { key: 'isAutoPostAllowed', label: 'Posts automatically', hint: 'An entry posts as soon as CAPITRA makes it.' }
]
const alsoOpts: { key: Flag; label: string; hint: string }[] = [
  { key: 'isManualAllowed', label: 'Manual entry', hint: 'Users can type journals with this source.' },
  { key: 'isImportAllowed', label: 'Import', hint: 'Journals can be loaded from a file.' },
  { key: 'isReversalAllowed', label: 'Reversal', hint: 'A posted entry can be reversed.' },
  { key: 'isDuplicateCheck', label: 'Duplicate check', hint: 'The same entry cannot be posted twice.' },
  { key: 'isSystemSource', label: 'System source', hint: 'Made by CAPITRA, not typed.' },
  { key: 'isActive', label: 'Active', hint: 'Entries can use this source.' }
]

const dlg = ref(false)
const edit = ref<GlJournalSource | null>(null)
const blank = (): GlJournalSourceForm => ({
  sourceCode: '', sourceNameEn: '', sourceNameAr: null, sourceGroupCode: groups.value[0] ?? 'GL', description: null, isSystemSource: true,
  isManualAllowed: false, isImportAllowed: true, isApprovalRequired: false, isAutoPostAllowed: true, isReversalAllowed: true, isDuplicateCheck: true,
  isActive: true
})
const groups = computed(() => [...new Set(rows.value.map((x) => x.sourceGroupCode))].sort())
const form = ref<GlJournalSourceForm>(blank())
function open(s: GlJournalSource | null) {
  edit.value = s
  form.value = s ? { ...s } : blank()
  dlg.value = true
}
const resultText = computed(() => {
  const name = form.value.sourceNameEn || form.value.sourceCode || tr('This source')
  const k = postingKind(form.value)
  if (k === 'MANUAL') return `${name}: ${tr('typed by users')}${form.value.isApprovalRequired ? ', ' + tr('then approved by a second user') : ''}.`
  if (k === 'POST') return `${name} ${tr('entries post as soon as CAPITRA makes them.')}`
  if (k === 'WAIT') return `${name} ${tr('entries wait until a second user approves them.')}`
  return `${name} ${tr('entries are approved at once but wait for someone to post them.')}`
})
async function submit() {
  busy.value = true
  const f = form.value
  const body: GlJournalSourceForm = { ...f, sourceNameAr: f.sourceNameAr || null, description: f.description || null }
  await save(() => glSourcesApi.save(edit.value?.sourceId ?? null, body), 'Source saved.', () => { dlg.value = false })
  busy.value = false
  await load()
}
</script>

<style scoped>
.js { --js-ink: #10223a; --js-ink2: #2b3d4f; }
.js-lead { margin: 2px 0 0; color: var(--js-ink2); }
.js-kpis { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 12px; margin-bottom: 14px; }
.js-kpi { background: #fff; border: 1px solid var(--fin-line); border-top: 4px solid; border-radius: 12px; padding: 12px 16px; }
.js-kpi small { color: var(--js-ink2); }
.js-kpi b { display: block; font-size: 22px; }
.js-kpi.k1 { border-top-color: #1d5bbf; } .js-kpi.k1 b { color: #1d5bbf; }
.js-kpi.k2 { border-top-color: #0f6e6e; } .js-kpi.k2 b { color: #0f6e6e; }
.js-kpi.k3 { border-top-color: #e87722; } .js-kpi.k3 b { color: #b4520b; }
.js-kpi.k4 { border-top-color: #5b5bd6; } .js-kpi.k4 b { color: #4646b8; }
.js-bar { display: flex; gap: 10px; align-items: center; margin-bottom: 10px; flex-wrap: wrap; }
.js-search { flex: 1; min-width: 220px; height: 38px; border: 1px solid var(--fin-line); border-radius: 9px; background: #fff; display: flex; align-items: center; gap: 8px; padding: 0 12px; color: #5f7787; }
.js-search input { border: 0; outline: 0; flex: 1; font: inherit; color: var(--js-ink); background: transparent; }
.js-pills { display: flex; gap: 6px; flex-wrap: wrap; }
.js-pill { padding: 6px 12px; border-radius: 999px; border: 1px solid var(--fin-line); background: #fff; font: inherit; font-weight: 700; font-size: 13px; color: var(--js-ink); cursor: pointer; }
.js-pill.on { background: #e3f3f1; border-color: #0f6e6e; color: #0f6e6e; }
.js-card { padding: 0; overflow: hidden; }
.js-card td { color: var(--js-ink); vertical-align: middle; }
.js-code { font-family: ui-monospace, monospace; font-weight: 700; }
.js-ar, .js-muted { color: var(--js-ink2); font-size: 12.5px; }
.js-chip { display: inline-flex; align-items: center; gap: 5px; padding: 3px 10px; border-radius: 999px; font-size: 12px; font-weight: 700; white-space: nowrap; }
.js-chip.go, .js-result.go { background: #dff3e8; color: #146b43; }
.js-chip.wait, .js-result.wait { background: #fff1e6; color: #8a3a0a; }
.js-chip.man, .js-result.man { background: #eef4ff; color: #1d5bbf; }
.js-chip.off { background: #eef2f4; color: #2b3d4f; }
.js-ticks { display: flex; gap: 6px; flex-wrap: wrap; }
.js-t { font-size: 12px; padding: 2px 8px; border-radius: 6px; background: #f2f5f7; color: #5f7787; text-decoration: line-through; }
.js-t.y { background: #e7f6ef; color: #146b43; text-decoration: none; }
.js-grid { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 12px 14px; }
.js-wide { grid-column: 1 / -1; }
.js-h { margin: 4px 0 0; font-size: 14px; color: var(--js-ink); }
.js-opts { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 8px; }
.js-o { border: 1px solid var(--fin-line); border-radius: 10px; padding: 10px 12px; display: flex; gap: 10px; align-items: flex-start; background: #fff; text-align: start; font: inherit; color: var(--js-ink); cursor: pointer; }
.js-o.on { border-color: #0f6e6e; background: #f3faf8; }
.js-o b { display: block; font-size: 13.5px; }
.js-o small { color: var(--js-ink2); }
.js-sw { width: 34px; height: 20px; border-radius: 99px; background: #c9d4da; position: relative; flex: none; margin-top: 2px; }
.js-sw::after { content: ""; position: absolute; top: 3px; inset-inline-start: 3px; width: 14px; height: 14px; border-radius: 50%; background: #fff; transition: inset-inline-start .15s; }
.js-o.on .js-sw { background: #0f6e6e; }
.js-o.on .js-sw::after { inset-inline-start: 17px; }
.js-result { border-radius: 10px; padding: 10px 12px; font-weight: 600; }
@media (max-width: 900px) { .js-kpis, .js-grid, .js-opts { grid-template-columns: 1fr 1fr; } }
@media (max-width: 600px) { .js-kpis, .js-grid, .js-opts { grid-template-columns: 1fr; } }
</style>
