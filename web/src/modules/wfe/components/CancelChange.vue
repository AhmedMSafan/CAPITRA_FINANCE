<template>
  <!-- Cancel change (Ahmed, 21 Dec 2026): only for the user who made the change, only while it waits for approval. It brings back what was
       there before and takes the task out of the approver's Inbox. Once decided it is no longer shown. -->
  <button v-if="mine" type="button" class="fx-btn fx-btn--sm cc-btn" :disabled="busy" @click="cancel">
    <span class="fa fa-undo" aria-hidden="true"></span>{{ tr('Cancel change') }}
  </button>
</template>

<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { askConfirm } from '@/shared/feedback/feedback'
import { tr } from '@/shared/layout/language'
import { myWaiting, refreshMyWaiting } from '../myWaiting'
import { approvalApi } from '../services/approvalService'

const props = defineProps<{ type: string | string[]; entity: number | null | undefined }>()
const emit = defineEmits<{ done: [] }>()
const busy = ref(false)
const types = computed(() => (Array.isArray(props.type) ? props.type : [props.type]))
const mine = computed(() => props.entity != null && myWaiting.list.find((x) => x.entityId === props.entity && types.value.includes(x.typeCode)))

onMounted(() => refreshMyWaiting())

async function cancel() {
  const m = mine.value
  if (!m) return
  if (!await askConfirm(tr('Cancel this change? What was there before stays, and the approval request is withdrawn.'), { ok: tr('Cancel change'), cancel: tr('Keep it') })) return
  busy.value = true
  // already decided by the approver: nothing happens, the page simply refreshes (no message)
  try { await approvalApi.cancel(m.typeCode, m.entityId) } catch { /* refreshed below */ }
  await refreshMyWaiting()
  busy.value = false
  emit('done')
}
</script>

<style scoped>
.cc-btn { white-space: nowrap; }
</style>
