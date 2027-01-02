<template>
  <!-- A file field (Ahmed, 22 Dec 2026): a boxed drop area with a cloud icon; once a file is picked, its name and size with ✕ to remove it -->
  <div class="fd" :class="{ over, has: !!modelValue, off: disabled }" @dragover.prevent="over = !disabled" @dragleave="over = false" @drop.prevent="drop">
    <template v-if="modelValue">
      <span class="fd-ic fd-ic--file"><span class="fa fa-file-text-o" aria-hidden="true"></span></span>
      <span class="fd-t"><b>{{ modelValue.name }}</b><small>{{ size(modelValue.size) }}</small></span>
      <button type="button" class="fd-x" :disabled="disabled" :aria-label="tr('Remove the file')" @click="emit('update:modelValue', null)"><span class="fa fa-times" aria-hidden="true"></span></button>
    </template>
    <label v-else class="fd-pick">
      <span class="fd-ic"><span class="fa fa-cloud-upload" aria-hidden="true"></span></span>
      <span class="fd-t"><b>{{ tr('Choose a file or drop it here') }}</b><small>{{ tr('PDF, image, Word, Excel or text · up to 20 MB') }}</small></span>
      <input type="file" class="fd-in" :accept="accept" :disabled="disabled" @change="pick">
    </label>
  </div>
</template>

<script setup lang="ts">
import { ref } from 'vue'
import { tr } from '@/shared/layout/language'

withDefaults(defineProps<{ modelValue: File | null; accept?: string; disabled?: boolean }>(), {
  accept: '.pdf,.png,.jpg,.jpeg,.tif,.tiff,.doc,.docx,.xls,.xlsx,.txt', disabled: false,
})
const emit = defineEmits<{ 'update:modelValue': [file: File | null] }>()
const over = ref(false)

function pick(e: Event) {
  const input = e.target as HTMLInputElement
  emit('update:modelValue', input.files?.[0] ?? null)
  input.value = ''
}
function drop(e: DragEvent) {
  over.value = false
  const f = e.dataTransfer?.files?.[0]
  if (f) emit('update:modelValue', f)
}
const size = (n: number) => (n >= 1048576 ? `${(n / 1048576).toFixed(1)} MB` : `${Math.max(1, Math.round(n / 1024))} KB`)
</script>

<style scoped>
.fd { display: flex; align-items: center; min-height: 56px; box-sizing: border-box; border: 1px solid #9fb0c3; border-radius: 8px; background: #f7f9fb; color: #10223a; }
.fd.over { border-color: #2b4c7e; background: #eef3fa; box-shadow: 0 0 0 3px rgba(43, 76, 126, 0.12); }
.fd.has { padding: 8px 10px 8px 12px; gap: 12px; }
.fd.off { opacity: 0.6; }
.fd-pick { display: flex; align-items: center; gap: 12px; width: 100%; padding: 8px 12px; cursor: pointer; }
.fd-ic { flex: none; width: 38px; height: 38px; border-radius: 8px; display: flex; align-items: center; justify-content: center; background: #e8eef6; color: #2b4c7e; font-size: 20px; }
.fd-ic--file { background: #fff1e6; color: #b4560c; font-size: 17px; }
.fd-t { display: grid; gap: 1px; min-width: 0; }
.fd-t b { font-size: 15px; font-weight: 500; color: #10223a; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.fd-t small { font-size: 12.5px; color: #5b6b7b; }
.fd-in { position: absolute; width: 1px; height: 1px; opacity: 0; pointer-events: none; }
.fd-pick:focus-within { outline: 2px solid #2b4c7e; outline-offset: 2px; border-radius: 8px; }
.fd-x { margin-inline-start: auto; width: 30px; height: 30px; border: 1px solid #cfd8e3; border-radius: 6px; background: #fff; color: #5b6b7b; cursor: pointer; }
.fd-x:hover:not(:disabled) { color: #10223a; border-color: #9fb0c3; }
</style>
