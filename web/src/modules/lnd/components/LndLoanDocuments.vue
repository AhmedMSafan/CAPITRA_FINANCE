<template>
  <!-- A finance's documents (27 Nov 2026), the same list as the supplier documents: any user adds one at any time, noting the step;
       the delivery note the customer signed is added at Delivery and customer receipt. -->
  <section class="fx-card ld">
    <header class="ld-head">
      <h3><span class="fa fa-paperclip" aria-hidden="true"></span>{{ tr('Documents') }} <span class="ld-cnt">{{ docs.length }}</span></h3>
      <div class="ld-add">
        <select v-model="typeCode" class="fx-select" :aria-label="tr('Document type')">
          <option value="">{{ tr('Type (optional)') }}</option>
          <option v-for="t in TYPES" :key="t[0]" :value="t[0]">{{ tr(t[1]) }}</option>
        </select>
        <input v-model="title" class="fx-search" :placeholder="tr('Document title (optional)')" :aria-label="tr('Document title')">
        <label class="fx-btn ld-upload" :class="{ 'is-busy': busy }">
          <span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-upload'" aria-hidden="true"></span>{{ tr('Add document') }}
          <input type="file" accept=".pdf,.png,.jpg,.jpeg,.tif,.tiff,.doc,.docx,.xls,.xlsx,.txt" :disabled="busy" @change="upload($event)">
        </label>
      </div>
    </header>
    <!-- tiles (13 Dec 2026, docs-preview): a small picture of each document, its file name and type; hover for the rest -->
    <div v-if="docs.length" class="ld-grid">
      <div v-for="d in docs" :key="d.documentId" class="ld-tile"
           :title="`${d.documentTitle} · ${tr(d.stepName)} · ${d.createdBy} · ${formatDateTime(d.createdAt)}`">
        <button type="button" class="ld-thumb" :aria-label="`${tr('View')} ${d.fileName}`" @click="viewing = d">
          <img v-if="pictures[d.documentId]" :src="pictures[d.documentId] ?? undefined" alt="">
          <span v-else class="fa" :class="pictures[d.documentId] === undefined && isPicture(d) ? 'fa-spinner fa-spin' : 'fa-file-text-o'" aria-hidden="true"></span>
        </button>
        <button v-if="d.canRemove" type="button" class="ld-x" :disabled="busy" :aria-label="`${tr('Remove')} ${d.fileName}`" @click="remove(d)">
          <span class="fa fa-times" aria-hidden="true"></span></button>
        <div class="ld-fn" dir="auto">{{ d.fileName }}</div>
        <span v-if="d.documentTypeCode" class="ld-type" :class="'t-' + d.documentTypeCode.toLowerCase()">{{ tr(typeName(d.documentTypeCode)) }}</span>
      </div>
    </div>
    <small v-if="!docs.length" class="c3-muted">{{ tr('No documents yet.') }}</small>
    <ScrDocViewer v-if="viewing" :title="viewing.documentTitle" :file-name="viewing.fileName" :mime-type="viewing.mimeType"
                  :subtitle="`${tr(viewing.stepName)} · ${viewing.createdBy} · ${formatDateTime(viewing.createdAt)}`"
                  :load="() => loansApi.documentFile(viewing!.documentId)" @close="viewing = null" />
  </section>
</template>

<script setup lang="ts">
import { onBeforeUnmount, ref, watch } from 'vue'
import { askConfirm, showError, showSuccess } from '@/shared/feedback/feedback'
import { formatDateTime } from '@/shared/format/datetime'
import { tr } from '@/shared/layout/language'
import ScrDocViewer from '@/modules/scr/components/ScrDocViewer.vue'
import { proofPicture } from '@/modules/collection/pages/proofReader'
import { loansApi, type LoanDocument } from '../api/loans.api'

const props = defineProps<{ loanId: number; version: number }>()
const emit = defineEmits<{ changed: [] }>()

const TYPES: [string, string][] = [['DELIVERY_NOTE', 'Signed delivery note'], ['NEW_SCHEDULE', 'Signed new schedule'], ['CONTRACT', 'Contract'], ['DOWN_PAYMENT_RECEIPT', 'Down payment receipt'], ['KEY_FACTS_SIGNED', 'Signed key facts'], ['HARDSHIP', 'Hardship'], ['LATE_FEE_WAIVER', 'Late fee waiver'], ['BOARD_RESOLUTION', 'Board resolution'], ['OTHER', 'Other']]
const typeName = (code: string) => TYPES.find((t) => t[0] === code)?.[1] ?? code
const docs = ref<LoanDocument[]>([])
const busy = ref(false)
const title = ref('')
const typeCode = ref('')
const viewing = ref<LoanDocument | null>(null)
const message = (err: unknown) => (err instanceof Error ? err.message : String(err))
// the tiles' pictures: an image as it is, a PDF's first page; null when there is none (other files show an icon)
const pictures = ref<Record<number, string | null>>({})
const isPicture = (d: LoanDocument) => /^image\/(png|jpe?g|gif|webp)$/i.test(d.mimeType) || /pdf/i.test(d.mimeType) || /\.(pdf|png|jpe?g)$/i.test(d.fileName)
function freePictures() {
  for (const url of Object.values(pictures.value)) if (url?.startsWith('blob:')) URL.revokeObjectURL(url)
  pictures.value = {}
}
async function loadPictures(list: LoanDocument[]) {
  for (const d of list) {
    if (!isPicture(d)) {
      pictures.value[d.documentId] = null
      continue
    }
    try {
      const blob = await loansApi.documentFile(d.documentId)
      pictures.value[d.documentId] = await proofPicture(new File([blob], d.fileName, { type: d.mimeType || blob.type }))
    } catch {
      pictures.value[d.documentId] = null
    }
  }
}

async function load() {
  try {
    docs.value = await loansApi.documents(props.loanId)
    freePictures()
    void loadPictures(docs.value)
  } catch (err) {
    showError(message(err))
  }
}

async function upload(e: Event) {
  const input = e.target as HTMLInputElement
  const file = input.files?.[0]
  input.value = ''
  if (!file) return
  busy.value = true
  try {
    await loansApi.addDocument(props.loanId, file, title.value.trim(), typeCode.value || null)
    title.value = ''
    typeCode.value = ''
    showSuccess(`${tr('Document added')}: ${file.name}`)
    await load()
    emit('changed')
  } catch (err) {
    showError(message(err))
  } finally {
    busy.value = false
  }
}

async function remove(d: LoanDocument) {
  if (!(await askConfirm(`${tr('Remove this document?')} ${d.documentTitle}`, { ok: tr('Remove'), cancel: tr('Keep it'), danger: true }))) return
  busy.value = true
  try {
    await loansApi.removeDocument(d.documentId)
    await load()
  } catch (err) {
    showError(message(err))
  } finally {
    busy.value = false
  }
}

watch(() => [props.loanId, props.version], load, { immediate: true })
onBeforeUnmount(freePictures)
</script>

<style scoped>
.ld { padding: 14px 18px; }
.ld-head { display: flex; flex-wrap: wrap; align-items: center; gap: 10px; margin-bottom: 8px; }
.ld-head h3 { display: flex; align-items: center; gap: 8px; margin: 0; font-size: 14px; color: var(--fin-teal-700); flex: 1; }
.ld-cnt { padding: 0 7px; border-radius: 999px; background: #eef1f3; color: #34495a; font-size: 11.5px; }
.ld-add { display: flex; flex-wrap: wrap; align-items: center; gap: 8px; }
.ld-add .fx-select { max-width: 200px; }
.ld-add .fx-search { width: 220px; }
.ld-upload { position: relative; overflow: hidden; cursor: pointer; }
.ld-upload input { position: absolute; inset: 0; opacity: 0; cursor: pointer; }
.ld-grid { display: flex; flex-wrap: wrap; gap: 14px; padding-top: 4px; }
.ld-tile { position: relative; width: 132px; }
.ld-thumb { width: 132px; height: 113px; padding: 0; border: 1px solid #d6e0e6; border-radius: 8px; background: #fff; overflow: hidden; display: grid; place-items: center; cursor: pointer; }
.ld-thumb:hover, .ld-thumb:focus-visible { border-color: var(--fin-teal-700); outline: none; box-shadow: 0 0 0 3px rgba(15, 110, 110, .15); }
.ld-thumb img { width: 100%; height: 100%; object-fit: cover; object-position: top; display: block; }
.ld-thumb .fa { font-size: 30px; color: #2b3d4f; }
.ld-x { position: absolute; top: 5px; inset-inline-end: 5px; width: 22px; height: 22px; padding: 0; border: 0; border-radius: 6px; background: rgba(16, 34, 58, .75); color: #fff; font-size: 12px; display: grid; place-items: center; cursor: pointer; }
.ld-fn { margin-top: 6px; font-size: 12.5px; font-weight: 600; color: #10223a; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
.ld-type { display: inline-block; margin-top: 3px; border-radius: 6px; padding: 1px 7px; font-size: 11.5px; font-weight: 700; background: #eef1f3; color: #34495a; }
.ld-type.t-down_payment_receipt { background: #e8f0fd; color: #1f5bb8; }
.ld-type.t-delivery_note, .ld-type.t-new_schedule { background: #e7f5ee; color: #146b43; }
</style>
