<template>
  <!-- Collector performance (Collections Phase 3 D, agreed with Ahmed, 18 Dec 2026): each collector's work and results in the period, ranked by
       the amount collected on their finances. -->
  <div class="cl-card">
    <div class="cl-bar">
      <button v-for="p in PERIODS" :key="p.key" type="button" class="cl-chip" :class="{ on: period === p.key }" @click="pick(p.key)">{{ tr(p.label) }}</button>
      <template v-if="period === 'custom'">
        <input v-model="from" class="cl-in" type="date" :aria-label="tr('From')"><input v-model="to" class="cl-in" type="date" :aria-label="tr('To')">
        <button type="button" class="cl-btn cl-btn--pri" :disabled="!from || !to" @click="load"><span class="fa fa-search" aria-hidden="true"></span>{{ tr('Show') }}</button>
      </template>
      <span class="cl-sub" style="margin-left:auto">{{ data ? `${formatDate(data.from)} – ${formatDate(data.to)}` : '' }}</span>
    </div>
    <div class="fx-table-wrap">
      <table class="cl-t">
        <thead>
          <tr><th>#</th><th>{{ tr('Collector') }}</th><th class="cl-rr">{{ tr('Finances') }}</th><th class="cl-rr">{{ tr('Overdue') }}</th><th class="cl-rr">{{ tr('Contacts') }}</th>
            <th class="cl-rr">{{ tr('Visits') }}</th><th class="cl-rr">{{ tr('Promises') }}</th><th class="cl-rr">{{ tr('Kept') }}</th><th class="cl-rr">{{ tr('Broken') }}</th>
            <th class="cl-rr">{{ tr('Kept %') }}</th><th class="cl-rr">{{ tr('Collected') }}</th><th class="cl-rr">{{ tr('Settlements') }}</th><th class="cl-rr">{{ tr('Sent to legal') }}</th></tr>
        </thead>
        <tbody>
          <tr v-for="(r, i) in rows" :key="r.collector">
            <td><span class="pf-rank" :class="{ top: i === 0 }">{{ i + 1 }}</span></td>
            <td><b>{{ r.name }}</b></td>
            <td class="cl-rr">{{ r.finances }}</td>
            <td class="cl-rr">{{ formatAmount(r.overdueAmount) }}</td>
            <td class="cl-rr">{{ r.contacts }}</td>
            <td class="cl-rr">{{ r.visits }}</td>
            <td class="cl-rr">{{ r.promisesMade }}</td>
            <td class="cl-rr">{{ r.promisesKept }}</td>
            <td class="cl-rr" :class="{ 'lg2-red': r.promisesBroken > 0 }">{{ r.promisesBroken }}</td>
            <td class="cl-rr">{{ keptPct(r) }}</td>
            <td class="cl-rr"><b>{{ formatAmount(r.collected) }}</b><div class="pf-bar"><span :style="{ width: `${share(r.collected)}%` }"></span></div></td>
            <td class="cl-rr">{{ r.settlements }}</td>
            <td class="cl-rr">{{ r.sentToLegal }}</td>
          </tr>
          <tr v-if="!rows.length"><td colspan="13" class="cl-empty">{{ tr('No collectors') }}</td></tr>
          <tr v-else class="db-tot"><td></td><td>{{ tr('Total') }}</td><td class="cl-rr">{{ sum('finances') }}</td><td class="cl-rr">{{ formatAmount(sum('overdueAmount')) }}</td>
            <td class="cl-rr">{{ sum('contacts') }}</td><td class="cl-rr">{{ sum('visits') }}</td><td class="cl-rr">{{ sum('promisesMade') }}</td><td class="cl-rr">{{ sum('promisesKept') }}</td>
            <td class="cl-rr">{{ sum('promisesBroken') }}</td><td></td><td class="cl-rr">{{ formatAmount(sum('collected')) }}</td><td class="cl-rr">{{ sum('settlements') }}</td><td class="cl-rr">{{ sum('sentToLegal') }}</td></tr>
        </tbody>
      </table>
    </div>
    <div class="cl-foot"><span class="cl-sub">{{ tr('Collected: payments on the collector\'s finances in the period. Kept %: promises kept of those that came due (kept + broken).') }}</span></div>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { tr } from '@/shared/layout/language'
import { formatAmount } from '@/shared/format/money'
import { formatDate } from '@/shared/format/datetime'
import { showError } from '@/shared/feedback/feedback'
import { phase3Api, type ColPerformance, type ColPerformanceRow } from '../api/phase3.api'
import { messageOf } from './collection'

const props = defineProps<{ today: string }>()
type P = 'month' | 'last' | 'custom'
const PERIODS: { key: P; label: string }[] = [{ key: 'month', label: 'This month' }, { key: 'last', label: 'Last month' }, { key: 'custom', label: 'From – to' }]
const period = ref<P>('month')
const from = ref('')
const to = ref('')
const data = ref<ColPerformance | null>(null)
const rows = computed(() => [...(data.value?.rows ?? [])].sort((a, b) => b.collected - a.collected))
const top = computed(() => Math.max(1, ...rows.value.map((r) => r.collected)))
const share = (n: number) => Math.round((n / top.value) * 100)
const keptPct = (r: ColPerformanceRow) => (r.promisesKept + r.promisesBroken ? `${Math.round((r.promisesKept / (r.promisesKept + r.promisesBroken)) * 100)}%` : '—')
type Num = 'finances' | 'overdueAmount' | 'contacts' | 'visits' | 'promisesMade' | 'promisesKept' | 'promisesBroken' | 'collected' | 'settlements' | 'sentToLegal'
const sum = (k: Num) => Math.round(rows.value.reduce((t, r) => t + r[k], 0) * 100) / 100
const iso = (d: Date) => d.toISOString().slice(0, 10)
// the period comes from the business date (19 Dec 2026): never the computer's clock; until the business date is known, "This month" asks the
// server without dates (it uses the business date) and "Last month" waits for it
function pick(p: P) {
  period.value = p
  if (!props.today) {
    from.value = ''
    to.value = ''
    if (p === 'month') void load()
    return
  }
  const t = new Date(`${props.today}T00:00:00Z`)
  if (p === 'month') { from.value = iso(new Date(Date.UTC(t.getUTCFullYear(), t.getUTCMonth(), 1))); to.value = iso(t) }
  if (p === 'last') { from.value = iso(new Date(Date.UTC(t.getUTCFullYear(), t.getUTCMonth() - 1, 1))); to.value = iso(new Date(Date.UTC(t.getUTCFullYear(), t.getUTCMonth(), 0))) }
  if (p !== 'custom') void load()
}
async function load() { try { data.value = await phase3Api.performance(from.value, to.value) } catch (e) { showError(messageOf(e)) } }
onMounted(() => pick('month'))
watch(() => props.today, (d) => { if (d && period.value !== 'custom') pick(period.value) })
</script>

<style scoped>
.pf-rank { display: inline-grid; place-items: center; width: 24px; height: 24px; border-radius: 50%; background: #eef1f4; color: #2b3d4f; font-weight: 600; font-size: 12.5px; }
.pf-rank.top { background: var(--cl-navy); color: #fff; }
.pf-bar { height: 4px; background: #eef1f4; border-radius: 2px; margin-top: 4px; min-width: 80px; }
.pf-bar span { display: block; height: 100%; background: var(--cl-teal, #0f6e6e); border-radius: 2px; }
</style>
