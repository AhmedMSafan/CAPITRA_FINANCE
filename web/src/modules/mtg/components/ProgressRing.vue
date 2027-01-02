<template>
  <!-- The completion ring of a Purchased Portfolio step (Ahmed, 2 Jan 2027): 1/3, 2/3, 3/3 … with a short line beside it -->
  <div class="pr">
    <svg class="pr-ring" viewBox="0 0 80 80" role="img" :aria-label="`${done} / ${total} ${label}`">
      <circle cx="40" cy="40" r="34" class="pr-track" />
      <circle cx="40" cy="40" r="34" class="pr-arc" :stroke-dasharray="`${arc} ${C}`" transform="rotate(-90 40 40)" />
      <text x="40" y="40" class="pr-n" text-anchor="middle">{{ done }}/{{ total }}</text>
      <text x="40" y="56" class="pr-l" text-anchor="middle">{{ label }}</text>
    </svg>
    <p class="pr-t"><slot /></p>
  </div>
</template>

<script setup lang="ts">
import { computed } from 'vue'

const props = defineProps<{ done: number; total: number; label: string }>()
const C = 2 * Math.PI * 34
const arc = computed(() => (props.total > 0 ? Math.min(1, props.done / props.total) : 0) * C)
</script>

<style scoped>
.pr { display: flex; align-items: center; gap: 16px; margin-bottom: 12px; }
.pr-ring { flex: 0 0 84px; width: 84px; height: 84px; }
.pr-track { fill: none; stroke: #e3e9ef; stroke-width: 7; }
.pr-arc { fill: none; stroke: #2b4c7e; stroke-width: 7; stroke-linecap: round; transition: stroke-dasharray .3s; }
.pr-n { font-size: 19px; font-weight: 600; fill: #10223a; }
.pr-l { font-size: 10px; fill: #5b6b7b; }
.pr-t { margin: 0; font-size: 13px; color: #5b6b7b; line-height: 1.45; }
</style>
