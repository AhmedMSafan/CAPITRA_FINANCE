<template>
  <!-- A complaint's deadline in words (28 Dec 2026): red only when overdue; waiting for documents has no deadline yet -->
  <span v-if="row.dueState === 'WAITING_DOCS'" class="cd-muted">{{ tr('Waiting for documents') }}</span>
  <span v-else-if="row.dueState === 'DONE'">{{ row.dueDate ? formatDate(row.dueDate) : '—' }}<span v-if="row.isLate" class="cd-red"> · {{ tr('answered late') }}</span></span>
  <span v-else :class="{ 'cd-red': row.dueState === 'OVERDUE', 'cd-amber': row.dueState === 'DUE_SOON' }">
    {{ formatDate(row.dueDate) }} · {{ row.dueState === 'OVERDUE' ? `${-(row.daysLeft ?? 0)} ${tr('days overdue')}` : row.daysLeft === 0 ? tr('today') : `${row.daysLeft} ${tr('days left')}` }}
  </span>
</template>

<script setup lang="ts">
import { formatDate } from '@/shared/format/datetime'
import { tr } from '@/shared/layout/language'
import type { ComplaintRow } from '../api/complaints.api'

defineProps<{ row: ComplaintRow }>()
</script>

<style scoped>
.cd-muted { color: #5b6b7b; }
.cd-red { color: #c0392b; }
.cd-amber { color: #b4560c; }
</style>
