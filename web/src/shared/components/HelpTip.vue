<template>
  <!-- A "?" beside a title (16 Dec 2026): its help opens on hover or click and closes on a second click, Esc or a click outside.
       The box floats above the page, so a card that hides what overflows it does not cut it. -->
  <span class="ht" @mouseenter="open(false)" @mouseleave="hover = false">
    <button ref="btn" type="button" class="ht-q fa fa-question" :aria-label="title" :aria-expanded="shown" @click.stop="toggle"></button>
    <Teleport to="body">
      <span v-if="shown" ref="box" class="ht-box" role="tooltip" :style="{ top: `${pos.top}px`, left: `${pos.left}px` }"
            @mouseenter="hover = true" @mouseleave="hover = false" @click.stop>
        <b class="ht-title">{{ title }}</b>
        <slot />
      </span>
    </Teleport>
  </span>
</template>

<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, reactive, ref } from 'vue'

defineProps<{ title: string }>()

const WIDTH = 340
const btn = ref<HTMLElement | null>(null)
const hover = ref(false)
const pinned = ref(false)
const shown = computed(() => hover.value || pinned.value)
const pos = reactive({ top: 0, left: 0 })

/** Under the "?", kept inside the window. */
function place() {
  const r = btn.value?.getBoundingClientRect()
  if (!r) return
  pos.top = r.bottom + 6
  pos.left = Math.max(8, Math.min(r.left - 10, window.innerWidth - WIDTH - 16))
}
function open(pin: boolean) {
  place()
  if (pin) pinned.value = true
  else hover.value = true
}
function toggle() {
  if (pinned.value) pinned.value = false
  else open(true)
}
function close() {
  pinned.value = false
  hover.value = false
}
function esc(e: KeyboardEvent) {
  if (e.key === 'Escape') close()
}
onMounted(() => {
  document.addEventListener('click', close)
  document.addEventListener('keydown', esc)
  window.addEventListener('scroll', close, true)
})
onBeforeUnmount(() => {
  document.removeEventListener('click', close)
  document.removeEventListener('keydown', esc)
  window.removeEventListener('scroll', close, true)
})
</script>

<style scoped>
.ht { display: inline-block; vertical-align: middle; margin-inline-start: 8px; text-transform: none; letter-spacing: normal; }
/* small and quiet (21 Dec 2026): a grey outline "?", orange on hover */
.ht-q { width: 15px; height: 15px; border: 1px solid #9fb0c3; border-radius: 50%; background: #fff; color: #5b6b7b; font-size: 9px; line-height: 13px;
  cursor: pointer; padding: 0; transition: color .15s, border-color .15s; }
.ht-q:hover, .ht-q[aria-expanded="true"] { color: #e87722; border-color: #e87722; }
.ht-box {
  position: fixed; z-index: 3000; width: 340px; padding: 12px 14px; border-radius: 10px; background: #fff; border: 1px solid #c9d3e2;
  box-shadow: 0 8px 24px rgb(16 24 40 / 16%); color: #1f2937; font-size: 13.5px; font-weight: 400; line-height: 1.5; text-align: start;
  text-transform: none; letter-spacing: normal; white-space: normal;
}
.ht-title { display: block; margin-bottom: 6px; color: #2b4c7e; font-size: 14px; }
.ht-box :deep(p) { margin: 0 0 6px; }
.ht-box :deep(code) {
  display: block; margin: 4px 0 8px; padding: 6px 8px; border-radius: 6px; background: #eef2f8; color: #1f2937; font-family: inherit;
  font-size: 13px; font-weight: 600; white-space: normal;
}
</style>
