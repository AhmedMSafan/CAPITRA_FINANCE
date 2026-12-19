<template>
  <!-- the approver the maker picks, when the approval type says the maker picks (Ahmed, 19 Dec 2026); hidden otherwise -->
  <label v-if="users.length" class="apk">
    <span>{{ tr('Who approves it') }}<b> *</b></span>
    <select class="fx-select" :value="modelValue ?? ''" @change="emit('update:modelValue', ($event.target as HTMLSelectElement).value || null)">
      <option value="">—</option>
      <option v-for="u in users" :key="u.userName" :value="u.userName">{{ u.fullName || u.userName }}</option>
    </select>
  </label>
</template>

<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { approvalApi, type PickableUser } from '../services/approvalService'
import { tr } from '@/shared/layout/language'

const props = defineProps<{ typeCode: string; modelValue: string | null }>()
const emit = defineEmits<{ 'update:modelValue': [value: string | null] }>()
const users = ref<PickableUser[]>([])
onMounted(async () => { try { users.value = await approvalApi.pickable(props.typeCode) } catch { users.value = [] } })
</script>

<style scoped>
.apk { display: flex; flex-direction: column; gap: 5px; margin-top: 12px; }
.apk span { font-size: 13px; color: #34495e; }
.apk b { color: #c0392b; font-weight: 400; }
</style>
