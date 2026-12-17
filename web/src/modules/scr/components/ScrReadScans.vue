<template>
  <!-- Read the scans (Ahmed, 17 Dec 2026, Preview 22): the letter's scans read in the browser, the green line running over the page while it
       is read; then the people of each list (name and national ID, checked, correctable) and the text of the other pages; Download Excel. -->
  <ScrDialog :title="tr('Read the scans')" :subtitle="`${letter.letterNo} · ${letter.senderName} · ${letter.files.length} ${tr('scans')}`" icon="fa-magic" @close="close">
    <div v-if="!results" class="rs">
      <div class="rs-page">
        <template v-if="progress?.picture">
          <img :src="progress.picture" alt="">
          <div class="rs-done"></div>
          <div class="rs-line"></div>
        </template>
        <div v-else class="rs-wait"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Opening the scans...') }}</div>
      </div>
      <div class="rs-side">
        <div class="rs-files">
          <span v-for="(f, i) in readable" :key="f.letterFileId" :class="{ on: progress && progress.fileNo === i + 1 }">
            <span class="fa" :class="!progress || progress.fileNo < i + 1 ? 'fa-file-pdf-o' : progress.fileNo > i + 1 ? 'fa-check' : 'fa-spinner fa-spin'" aria-hidden="true"></span>
            <span dir="auto">{{ f.fileName }}</span>
          </span>
        </div>
        <h3>{{ progress ? `${tr('Reading page')} ${progress.page} ${tr('of')} ${progress.pages}` : tr('Opening the scans...') }}</h3>
        <p>{{ progress?.fileName ?? '' }} · {{ tr('in your browser, nothing leaves this PC') }}</p>
        <div class="rs-bar"><i :style="{ width: `${percent}%` }"></i></div>
        <ul class="rs-steps">
          <li v-for="(s, i) in STEPS" :key="s" :class="!progress || progress.step < i ? 'w' : progress.step > i ? 'd' : 'n'">
            <span class="fa" :class="!progress || progress.step < i ? 'fa-circle-o' : progress.step > i ? 'fa-check' : 'fa-circle-o-notch fa-spin'" aria-hidden="true"></span>
            {{ tr(s) }}<template v-if="i === 0 && progress?.skew != null"> ({{ Math.abs(progress.skew).toFixed(1) }}°)</template>
            <template v-if="i === 1 && progress?.rows != null"> · {{ progress.rows ? `${progress.rows} ${tr('rows')}` : tr('no table: read as text') }}</template>
          </li>
        </ul>
        <div v-if="skipped.length" class="rs-note"><span class="fa fa-info-circle" aria-hidden="true"></span> {{ tr('Not read (TIFF):') }} {{ skipped.join(', ') }}</div>
      </div>
    </div>

    <template v-else>
      <div class="rs-tabs" role="tablist">
        <button v-for="(f, i) in results" :key="f.fileName" type="button" role="tab" :class="{ on: tab === i }" @click="tab = i">
          <span class="fa" :class="f.people.length ? 'fa-table' : 'fa-file-text-o'" aria-hidden="true"></span>
          <span dir="auto">{{ f.fileName }}</span> · {{ f.people.length ? `${f.people.length} ${tr('people')}` : tr('text') }}
        </button>
      </div>
      <template v-if="current && current.people.length">
        <div class="rs-sum">
          <span class="rs-chip rs-all">{{ current.people.length }} {{ tr('read') }}</span>
          <span class="rs-chip rs-ok">✓ {{ validCount }} {{ tr('valid IDs') }}</span>
          <span v-if="current.people.length - validCount" class="rs-chip rs-bad">✗ {{ current.people.length - validCount }} {{ tr('to correct') }}</span>
          <span class="rs-hint">{{ tr('Check each name against the scan beside it; correct any cell, the ID check updates as you type.') }}</span>
        </div>
        <div class="rs-scroll">
          <table class="rs-t">
            <thead>
              <tr>
                <th>#</th><th>{{ tr('Page') }}</th><th>{{ tr('Name (scan)') }}</th><th class="rs-wn">{{ tr('Name') }}</th><th>{{ tr('National ID (scan)') }}</th>
                <th class="rs-wi">{{ tr('National ID') }}</th><th>{{ tr('Check') }}</th><th>{{ tr('Born') }}</th><th>{{ tr('Governorate') }}</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="(p, i) in current.people" :key="i">
                <td>{{ i + 1 }}</td><td>{{ p.page }}</td>
                <td><img v-if="p.nameImage" :src="p.nameImage" alt=""></td>
                <td><input v-model="p.name" dir="rtl" :aria-label="`${tr('Name')} ${i + 1}`"></td>
                <td><img :src="p.idImage" alt=""></td>
                <td><input v-model="p.nationalId" dir="ltr" :class="{ bad: !checkNationalId(p.nationalId).ok }" :aria-label="`${tr('National ID')} ${i + 1}`"></td>
                <td>
                  <span v-if="checkNationalId(p.nationalId).ok" class="rs-chip rs-ok">✓ {{ tr('valid') }}</span>
                  <span v-else class="rs-chip rs-bad">✗ {{ checkNationalId(p.nationalId).problem }}</span>
                </td>
                <td>{{ checkNationalId(p.nationalId).born ?? '' }}</td>
                <td>{{ tr(checkNationalId(p.nationalId).governorate ?? '') }}</td>
              </tr>
            </tbody>
          </table>
        </div>
      </template>
      <div v-else-if="current" class="rs-email" dir="auto">{{ current.text || tr('No text was found on these pages.') }}</div>
    </template>

    <template #actions>
      <template v-if="!results"><button type="button" class="fx-btn" @click="close">{{ tr('Cancel') }}</button></template>
      <template v-else>
        <button v-if="current && !current.people.length && current.text" type="button" class="fx-btn" @click="copy"><span class="fa fa-copy" aria-hidden="true"></span>{{ tr('Copy the text') }}</button>
        <button type="button" class="fx-btn" @click="close">{{ tr('Close') }}</button>
        <button type="button" class="fx-btn fx-btn--primary" :disabled="!peopleCount" @click="excel"><span class="fa fa-file-excel-o" aria-hidden="true"></span>{{ tr('Download Excel') }}</button>
      </template>
    </template>
  </ScrDialog>
</template>

<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import { tr } from '@/shared/layout/language'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import ScrDialog from './ScrDialog.vue'
import { scrApi, type ScrLetter } from '../api/scr.api'
import { STEPS, checkNationalId, downloadExcel, readScans, type ReadFile, type ReadProgress } from './letterReader'

const props = defineProps<{ letter: ScrLetter }>()
const emit = defineEmits<{ close: [] }>()

// TIFF scans cannot be opened by the browser
const readable = props.letter.files.filter((f) => f.mimeType !== 'image/tiff')
const skipped = props.letter.files.filter((f) => f.mimeType === 'image/tiff').map((f) => f.fileName)
const progress = ref<ReadProgress | null>(null)
const results = ref<ReadFile[] | null>(null)
const tab = ref(0)
let stop = false

// the people's lists first, then the texts
const current = computed(() => results.value?.[tab.value] ?? null)
const validCount = computed(() => (current.value?.people ?? []).filter((p) => checkNationalId(p.nationalId).ok).length)
const peopleCount = computed(() => (results.value ?? []).reduce((s, f) => s + f.people.length, 0))
const percent = computed(() => {
  const p = progress.value
  if (!p) return 2
  return Math.round(((p.fileNo - 1) + ((p.page - 1) + (p.step + 1) / STEPS.length) / p.pages) / p.files * 100)
})

function close() {
  stop = true
  emit('close')
}

onMounted(async () => {
  try {
    const files = []
    for (const f of readable) files.push({ fileName: f.fileName, blob: await scrApi.letterFile(f.letterFileId) })
    const r = await readScans(files, (p) => { progress.value = p }, () => stop)
    if (stop) return
    results.value = [...r.filter((f) => f.people.length), ...r.filter((f) => !f.people.length)]
  } catch (e) {
    if (!stop) {
      showError(`${tr('The scans could not be read:')} ${e instanceof Error ? e.message : String(e)}`)
      emit('close')
    }
  }
})
onBeforeUnmount(() => { stop = true })

async function copy() {
  try {
    await navigator.clipboard.writeText(current.value?.text ?? '')
    showSuccess(tr('Copied.'))
  } catch {
    showError(tr('Could not copy; select the text and copy it.'))
  }
}

async function excel() {
  try {
    await downloadExcel(`${props.letter.letterNo} people.xlsx`, props.letter.letterNo, (results.value ?? []).filter((f) => f.people.length))
  } catch (e) {
    showError(e instanceof Error ? e.message : String(e))
  }
}
</script>

<style scoped>
.rs { display: grid; grid-template-columns: 360px 1fr; gap: 18px; }
.rs-page { position: relative; border: 1px solid #e3e8ec; border-radius: 10px; overflow: hidden; background: #fff; height: 500px; }
.rs-page img { width: 100%; display: block; }
.rs-wait { display: grid; place-items: center; height: 100%; color: #5b6b7a; gap: 8px; }
/* the scanner's green line runs down and up over the page while it is read */
.rs-line { position: absolute; left: 0; right: 0; top: 0; height: 3px; background: #22c55e; box-shadow: 0 0 14px 4px rgba(34, 197, 94, .55);
  animation: rs-scan 2.6s ease-in-out infinite alternate; }
.rs-done { position: absolute; left: 0; right: 0; top: 0; height: 0; background: rgba(34, 197, 94, .07); border-bottom: 1px solid rgba(34, 197, 94, .3);
  animation: rs-tint 2.6s ease-in-out infinite alternate; }
@keyframes rs-scan { from { top: 0; } to { top: calc(100% - 3px); } }
@keyframes rs-tint { from { height: 0; } to { height: 100%; } }
@media (prefers-reduced-motion: reduce) { .rs-line, .rs-done { animation-duration: 8s; } }
.rs-side h3 { margin: 4px 0 2px; font-size: 16px; }
.rs-side p { margin: 0 0 14px; color: #5b6b7a; font-size: 13px; }
.rs-bar { height: 8px; border-radius: 99px; background: #eef2f8; overflow: hidden; margin: 6px 0 16px; }
.rs-bar i { display: block; height: 100%; background: #2b4c7e; border-radius: 99px; transition: width .4s; }
.rs-steps { list-style: none; padding: 0; margin: 0; display: grid; gap: 10px; font-size: 14px; }
.rs-steps li { display: flex; gap: 10px; align-items: center; }
.rs-steps .fa { width: 22px; height: 22px; border-radius: 50%; display: grid; place-items: center; font-size: 11px; flex: none; }
.rs-steps .d .fa { background: #eef2f8; color: #2b4c7e; }
.rs-steps .n .fa { background: #2b4c7e; color: #fff; }
.rs-steps .w { color: #8a96a3; }
.rs-steps .w .fa { background: #f3f6fa; color: #b0bac5; }
.rs-files { display: flex; gap: 8px; margin-bottom: 14px; flex-wrap: wrap; }
.rs-files > span { border: 1px solid #e3e8ec; border-radius: 8px; padding: 6px 10px; font-size: 12.5px; font-weight: 600; display: flex; gap: 6px; align-items: center; }
.rs-files > span.on { border-color: #2b4c7e; color: #2b4c7e; background: #eef2f8; }
.rs-note { margin-top: 14px; font-size: 13px; color: #6b4a08; background: #fdf6ea; border-radius: 8px; padding: 8px 10px; }
.rs-tabs { display: flex; gap: 4px; border-bottom: 2px solid #e3e8ec; margin-bottom: 12px; flex-wrap: wrap; }
.rs-tabs button { border: 0; background: none; padding: 10px 16px; font: inherit; font-weight: 700; font-size: 14px; color: #2b3d4f; border-bottom: 3px solid transparent;
  margin-bottom: -2px; cursor: pointer; display: flex; gap: 6px; align-items: center; }
.rs-tabs button.on { color: #2b4c7e; border-bottom-color: #2b4c7e; }
.rs-sum { display: flex; gap: 10px; margin-bottom: 10px; align-items: center; flex-wrap: wrap; }
.rs-hint { color: #5b6b7a; font-size: 13px; margin-left: auto; }
.rs-chip { border-radius: 99px; padding: 4px 12px; font-weight: 700; font-size: 12.5px; white-space: nowrap; }
.rs-ok { background: #eef2f8; color: #2b4c7e; }
.rs-bad { background: #fdecea; color: #b4231a; }
.rs-all { background: #f6eee6; color: #9a5b13; }
.rs-scroll { max-height: 470px; overflow: auto; border: 1px solid #e3e8ec; border-radius: 10px; }
.rs-t { width: 100%; border-collapse: collapse; font-size: 13.5px; }
.rs-t th { background: #f3f6fa; text-align: left; padding: 7px 8px; font-size: 11.5px; text-transform: uppercase; color: #2b3d4f; position: sticky; top: 0; z-index: 1; }
.rs-t td { border-bottom: 1px solid #e3e8ec; padding: 5px 8px; vertical-align: middle; }
.rs-t img { height: 26px; display: block; max-width: 220px; object-fit: contain; }
.rs-t input { width: 100%; border: 1.5px solid #c9d5e8; border-radius: 7px; padding: 5px 8px; font: inherit; font-weight: 600; }
.rs-t input.bad { border-color: #b4231a; background: #fff6f5; }
.rs-wn { width: 300px; }
.rs-wi { width: 190px; }
.rs-email { border: 1px solid #e3e8ec; border-radius: 10px; padding: 14px 18px; white-space: pre-wrap; line-height: 1.8; font-size: 15px; max-height: 470px; overflow: auto; }
:global(.scr-modal:has(.rs, .rs-tabs)) { width: min(1280px, 96vw); max-width: none; }
</style>
