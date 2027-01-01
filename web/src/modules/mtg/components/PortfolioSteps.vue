<template>
  <!-- Where the portfolio's workflow stands (Ahmed, 1 Jan 2027), as the consumer finance steps strip: a completed step opens its screen view only;
       the step waiting now is in amber and is done from the Inbox; later steps are for information only. -->
  <section class="fx-card pst">
    <h3 class="pst-h"><span class="fa fa-sitemap" aria-hidden="true"></span>{{ tr('Workflow steps') }}</h3>
    <p v-if="!started" class="pst-none">{{ tr('The workflow has not started yet: start it from the Developer Workspace.') }}</p>
    <ol class="pst-list">
      <li v-for="s in steps" :key="s.stepCode" class="pst-li">
        <component :is="s.status === 'DONE' && target(s) ? RouterLink : 'div'" class="pst-step"
                   :class="s.status === 'DONE' ? 'pst-step--done' + (target(s) ? ' pst-step--tab' : '') : s.status === 'OPEN' ? 'pst-step--now' : 'pst-step--later'"
                   v-bind="s.status === 'DONE' && target(s) ? { to: target(s) } : {}">
          <span class="pst-dot" aria-hidden="true"><span class="fa" :class="s.status === 'DONE' ? (s.outcome === 'REJECT' ? 'fa-times' : 'fa-check') : s.status === 'OPEN' ? 'fa-circle-o-notch fa-spin' : 'fa-circle-o'"></span></span>
          <span v-if="s.status === 'OPEN'" class="pst-tag">{{ tr('In progress') }}</span>
          <div class="pst-body">
            <b>{{ tr(s.stepName) }}</b>
            <small v-if="s.role">{{ s.role }}</small>
            <small v-if="s.status === 'DONE'">{{ s.doneBy ?? '' }}<template v-if="s.doneAt"> · {{ formatDateTime(s.doneAt) }}</template><template v-if="s.outcome === 'REJECT'"> · {{ tr('Rejected') }}</template></small>
            <small v-else-if="s.status === 'OPEN'">{{ tr('Next: done from the Inbox') }}<template v-if="s.since"> · {{ tr('since') }} {{ formatDate(s.since) }}</template></small>
            <small v-else>{{ tr('Not reached yet') }}</small>
          </div>
        </component>
      </li>
    </ol>
  </section>
</template>

<script setup lang="ts">
import { RouterLink } from 'vue-router'
import { formatDate, formatDateTime } from '@/shared/format/datetime'
import { tr } from '@/shared/layout/language'
import type { MtgPortfolioStep } from '../api/developers.api'

const props = defineProps<{ portfolioId: number; steps: MtgPortfolioStep[]; started: boolean }>()
// a completed step opens its page (the step's route, mtg-<page>) view only for this portfolio
function target(s: MtgPortfolioStep) {
  const page = /^mtg-(\d+)$/.exec(s.route ?? '')?.[1]
  return page ? { name: `mtg-${page}`, query: { request: 'VIEW', [`p${page}_portfolio_id`]: String(props.portfolioId) } } : null
}
</script>

<style scoped>
.pst { padding: 14px 18px; margin-bottom: 14px; background: #e6edf7; border: 1px solid #8ea4c2; }
.pst-h { display: flex; align-items: center; gap: 8px; margin: 0 0 12px; font-size: 15px; font-weight: 600; color: #2b4c7e; }
.pst-none { margin: 0 0 10px; color: #34495e; font-size: 13.5px; }
.pst-list { display: grid; grid-template-columns: repeat(5, minmax(0, 1fr)); gap: 14px 10px; margin: 0; padding: 8px 0 0; list-style: none; }
.pst-li { display: flex; }
.pst-step { position: relative; flex: 1; display: flex; gap: 10px; padding: 10px 12px; border: 1px solid #a9b6c3; border-radius: 8px; background: #fff; color: inherit; text-decoration: none; }
.pst-step--done { border-left: 4px solid #2b4c7e; }
.pst-step--later { background: #f4f6f8; color: #4a5b6b; }
.pst-step--tab { cursor: pointer; }
.pst-step--tab:hover { border-color: #2b4c7e; box-shadow: 0 2px 8px rgba(43, 76, 126, .18); }
.pst-step--now { border: 2px solid #c27a12; border-left: 6px solid #c27a12; background: #fff8ec; color: #10223a; }
.pst-step--now .pst-body > b { color: #9a5b13; }
.pst-step--now .pst-dot { color: #c27a12; }
.pst-tag { position: absolute; top: -10px; inset-inline-end: 10px; padding: 1px 9px; border-radius: 10px; background: #c27a12; color: #fff; font-size: 11.5px; font-weight: 600; }
.pst-dot { margin-top: 2px; color: #2b4c7e; }
.pst-step--later .pst-dot { color: #9aa7b1; }
.pst-body { display: flex; flex-direction: column; gap: 2px; min-width: 0; font-size: 13.5px; }
.pst-body small { color: #34495e; font-size: 12.5px; }
.pst-step--later .pst-body small { color: #6b7b88; }
@media (max-width: 1200px) { .pst-list { grid-template-columns: repeat(3, minmax(0, 1fr)); } }
</style>
