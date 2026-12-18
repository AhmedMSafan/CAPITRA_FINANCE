<template>
  <!-- The steps of a consumer finance in order (Ahmed, 28 Nov 2026), the factoring standard: a completed step opens view only (its GL
       Tran Set IDs show in that screen's header); the next step and later ones show for information only (29 Nov 2026), not highlighted
       and not clickable; the next step is worked on from the Inbox. Only the step being viewed is outlined. -->
  <section v-if="steps.length" class="fx-card cst">
    <h3 class="cst-h"><span class="fa fa-sitemap" aria-hidden="true"></span>{{ tr('Workflow steps') }}</h3>
    <ol class="cst-list">
      <li v-for="s in steps" :key="s.stepCode" class="cst-li">
        <!-- a completed step is a tab (29 Nov 2026): click the card to see it view only; New Finance shows the finance itself -->
        <component :is="s.status === 'DONE' ? RouterLink : 'div'" class="cst-step"
                   :class="[s.status === 'DONE' ? 'cst-step--done cst-step--tab' : 'cst-step--later', { 'cst-step--here': s.stepCode === current }]"
                   v-bind="s.status === 'DONE' ? { to: target(s.stepCode), 'aria-current': s.stepCode === current ? 'page' : undefined } : {}">
        <span class="cst-dot" aria-hidden="true"><span class="fa" :class="s.status === 'DONE' ? (s.outcome === 'REJECT' ? 'fa-times' : 'fa-check') : s.status === 'OPEN' ? 'fa-circle' : 'fa-circle-o'"></span></span>
        <div class="cst-body">
          <b>{{ tr(s.stepName) }}</b>
          <small v-if="s.role">{{ s.role }}</small>
          <template v-if="s.status === 'DONE'">
            <small>{{ s.doneBy ?? '' }}<template v-if="s.doneAt"> · {{ formatDateTime(s.doneAt) }}</template><template v-if="s.outcome === 'REJECT'"> · {{ tr('Rejected') }}</template></small>
          </template>
          <small v-else-if="s.status === 'OPEN'">{{ tr('Next: done from the Inbox') }}</small>
          <small v-else>{{ tr('Not reached yet') }}</small>
        </div>
        </component>
      </li>
    </ol>
  </section>
</template>

<script setup lang="ts">
import { ref, watch } from 'vue'
import { RouterLink } from 'vue-router'
import { showError } from '@/shared/feedback/feedback'
import { formatDateTime } from '@/shared/format/datetime'
import { tr } from '@/shared/layout/language'
import { loansApi, type CfStepView } from '../api/loans.api'

const props = defineProps<{ loanId: number; version: number; current?: string | null }>()
const steps = ref<CfStepView[]>([])
const target = (code: string) => code === 'CF_NEW'
  ? { name: 'lnd-loan', params: { loanId: props.loanId } }
  : { name: 'lnd-loan', params: { loanId: props.loanId }, query: { step: code, view: '1' } }

watch(() => [props.loanId, props.version], async () => {
  try {
    steps.value = await loansApi.cfSteps(props.loanId)
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  }
}, { immediate: true })
</script>

<style scoped>
.cst { padding: 14px 18px; margin-bottom: 16px; }
.cst-h { display: flex; align-items: center; gap: 8px; margin: 0 0 12px; font-size: 15px; color: var(--fin-teal-700, #0b5c64); }
.cst-list { display: grid; grid-template-columns: repeat(auto-fit, minmax(180px, 1fr)); gap: 10px; margin: 0; padding: 0; list-style: none; }
.cst-li { display: flex; }
.cst-step { flex: 1; display: flex; color: inherit; text-decoration: none; gap: 10px; padding: 10px 12px; border: 1px solid #e3e8ec; border-radius: 10px; background: #fff; }
.cst-step--done { background: #f3faf6; border-color: #cfe9da; }
.cst-step--later { background: #f6f8fa; color: #6b7b88; }
.cst-step--tab { cursor: pointer; }
.cst-step--tab:hover { border-color: var(--fin-teal-600, #0f7c86); box-shadow: 0 2px 8px rgba(15, 124, 134, .15); }
.cst-step--here { outline: 2px solid var(--fin-teal-600, #0f7c86); outline-offset: -1px; background: #e6f3f4; }
.cst-dot { margin-top: 2px; color: #1f8a4c; }
.cst-step--later .cst-dot { color: #9aa7b1; }
.cst-body { display: flex; flex-direction: column; gap: 2px; min-width: 0; font-size: 13.5px; }
.cst-body small { color: #34495a; font-size: 12.5px; }
.cst-step--later .cst-body small { color: #6b7b88; }
</style>
