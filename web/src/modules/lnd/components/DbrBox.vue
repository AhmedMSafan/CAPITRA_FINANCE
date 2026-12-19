<template>
  <!-- DBR (debt burden ratio, FRA, 16 Dec 2026): New Finance and Credit approval. A click on the total or the DBR shows how they are made. -->
  <div class="cfl-box">
    <h3>{{ tr('DBR (debt burden ratio)') }}<HelpTip :title="tr('DBR (debt burden ratio)')">
      <p>{{ tr('The share of the customer\'s monthly income that goes to finance instalments. FRA limit: 50%.') }}</p>
      <code>DBR = ({{ tr('our other finances') }} + {{ tr('other lenders') }} + {{ tr('this finance') }}) ÷ {{ tr('verified monthly income') }} × 100</code>
      <p>{{ tr('Our other finances are added automatically (active and in approval). Other lenders come from the customer\'s statements.') }}</p>
    </HelpTip>
      <span v-if="clientId" class="dbr-act">
        <RouterLink :to="{ name: 'crm-customer-workspace', params: { clientId } }" target="_blank"><span class="fa fa-pencil" aria-hidden="true"></span> {{ tr('Update in CRM') }}</RouterLink>
        <button type="button" @click="emit('refresh')"><span class="fa fa-refresh" aria-hidden="true"></span> {{ tr('Recalculate') }}</button>
      </span>
    </h3>
    <table class="cfl-rows"><tbody>
      <tr v-if="clientId"><td class="cfl-l">{{ tr('Verified monthly income') }}</td><td class="cfl-v">{{ income === null ? '—' : money(income) }}</td></tr>
      <tr><td class="cfl-l">{{ tr('Our other active finances') }}</td><td class="cfl-v">{{ check ? money(check.ourInstalments) : '—' }}</td></tr>
      <tr><td class="cfl-l">{{ tr('Other lenders') }}</td><td class="cfl-v">{{ others === null ? '—' : money(others) }}</td></tr>
      <!-- at Credit approval the term can be changed right here (Ahmed, 20 Dec 2026): the DBR follows a moment later -->
      <tr v-if="term !== undefined"><td class="cfl-l">{{ tr('Term (months)') }}</td><td class="cfl-v">
        <input :value="term ?? ''" type="number" min="1" max="120" class="fx-search dbr-term" :aria-label="tr('Term (months)')"
               @input="emit('update:term', ($event.target as HTMLInputElement).value === '' ? null : Number(($event.target as HTMLInputElement).value))"></td></tr>
      <tr><td class="cfl-l">{{ tr('This finance (about)') }}</td><td class="cfl-v">{{ thisInstalment === null ? '—' : money(thisInstalment) }}
        <small v-if="thisInstalment === null && check?.thisProblem" class="dbr-why">{{ tr(check.thisProblem) }}</small></td></tr>
      <tr class="dbr-drill" :class="{ on: drill }" :title="tr('Show how it is calculated')" @click="drill = !drill">
        <td class="cfl-l"><b>{{ tr('Total monthly instalments') }}</b></td><td class="cfl-v"><b>{{ total === null ? '—' : money(total) }}</b></td></tr>
      <tr class="dbr-drill" :class="{ on: drill }" :title="tr('Show how it is calculated')" @click="drill = !drill"><td class="cfl-l"><b>DBR</b></td><td class="cfl-v">
        <span v-if="share !== null && check?.limitPct != null" class="dbr-share" :class="share > check.limitPct ? 'over' : 'ok'">
          {{ share.toFixed(1) }}% · {{ tr(share > check.limitPct ? 'over the' : 'within the') }} {{ check.limitPct }}% {{ tr('limit') }}</span>
        <template v-else>—</template></td></tr>
    </tbody></table>
    <div v-if="drill && check" class="dbr-calc">
      <h4><span class="fa fa-search-plus" aria-hidden="true"></span> {{ tr('Total monthly instalments: how it is made') }}</h4>
      <table><tbody>
        <tr v-for="f in check.finances ?? []" :key="f.loanId">
          <td><RouterLink :to="{ name: 'lnd-loan', params: { loanId: f.loanId } }" target="_blank">{{ f.loanNumber }}</RouterLink>
            · {{ tr(STATUS_LABELS[f.statusCode] ?? f.statusCode) }}<template v-if="f.nextDueDate"> · {{ tr('next due') }} {{ formatDate(f.nextDueDate) }}</template></td>
          <td class="n">{{ money(f.installmentAmount) }}</td></tr>
        <tr v-if="!(check.finances ?? []).length"><td class="dbr-muted">{{ tr('No other finances with us') }}</td><td class="n">0.00</td></tr>
        <tr class="sub"><td>{{ tr('Our other finances') }}</td><td class="n">{{ money(check.ourInstalments) }}</td></tr>
        <tr><td>{{ tr('Other lenders (entered)') }}</td><td class="n">{{ others === null ? '—' : money(others) }}</td></tr>
        <tr><td>{{ tr('This finance (about)') }}<template v-if="thisText"> · {{ thisText }}</template></td>
          <td class="n">{{ thisInstalment === null ? '—' : money(thisInstalment) }}</td></tr>
        <tr class="tot"><td>{{ tr('Total monthly instalments') }}</td><td class="n">{{ total === null ? '—' : money(total) }}</td></tr>
      </tbody></table>
      <h4><span class="fa fa-calculator" aria-hidden="true"></span> DBR</h4>
      <template v-if="share !== null && total !== null">
        <p>{{ money(total) }} ÷ {{ money(income ?? 0) }} ({{ tr('verified income') }}) × 100 = <b>{{ share.toFixed(1) }}%</b></p>
        <p v-if="check.limitPct != null">{{ tr('Limit') }}: {{ check.limitPct }}% →
          <b :class="share > check.limitPct ? 'bad' : 'good'">{{ share > check.limitPct ? `${tr('over by')} ${(share - check.limitPct).toFixed(1)} ${tr('points')}` : tr('within the limit') }}</b></p>
        <p v-if="check.limitPct">{{ tr('Income needed for this total') }}: <b>{{ money(Math.round(total / check.limitPct * 10000) / 100) }}</b></p>
      </template>
      <p v-else class="dbr-muted">{{ tr('Enter the item, the term and the verified income to see the DBR.') }}</p>
    </div>
  </div>
</template>

<script setup lang="ts">
import { computed, ref } from 'vue'
import HelpTip from '@/shared/components/HelpTip.vue'
import { formatDate } from '@/shared/format/datetime'
import { tr } from '@/shared/layout/language'
import type { IncomeCheck } from '../api/loans.api'

const props = defineProps<{
  check: IncomeCheck | null
  income: number | null
  others: number | null
  thisInstalment: number | null
  thisText?: string | null
  /** At Credit approval: the customer, for Update in CRM and Recalculate. */
  clientId?: number | null
  /** At Credit approval: the term in months, changed here too (v-model:term). */
  term?: number | null
}>()
const emit = defineEmits<{ refresh: []; 'update:term': [value: number | null] }>()

const STATUS_LABELS: Record<string, string> = { ACTIVE: 'Active', APPROVED: 'Approved', IN_APPROVAL: 'In approval' }
const drill = ref(false)
const fmt = new Intl.NumberFormat('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
const money = (n: number) => fmt.format(n)
const total = computed(() => (props.check && props.thisInstalment !== null && props.others !== null
  ? Math.round((props.check.ourInstalments + props.others + props.thisInstalment) * 100) / 100 : null))
const share = computed(() => (total.value !== null && props.income ? Math.round((total.value / props.income) * 1000) / 10 : null))
</script>

<style scoped>
.dbr-act { float: inline-end; display: inline-flex; gap: 12px; align-items: center; text-transform: none; letter-spacing: normal; font-size: 13px; font-weight: 600; }
.dbr-act a, .dbr-act button { color: #2b4c7e; background: none; border: 0; padding: 0; cursor: pointer; font: inherit; text-decoration: none; }
.dbr-act a:hover, .dbr-act button:hover { text-decoration: underline; }
.dbr-term.dbr-term { width: 110px; max-width: 110px; }
.dbr-why { display: block; margin-top: 3px; font-size: 12.5px; font-weight: 400; color: #b4560c; white-space: normal; }
.dbr-drill { cursor: zoom-in; }
.dbr-drill td { text-decoration: underline dotted #2b4c7e; text-underline-offset: 4px; }
.dbr-drill:hover td, .dbr-drill.on td { background: #eef2f8; }
.dbr-drill.on { cursor: zoom-out; }
.dbr-share { display: inline-block; padding: 3px 10px; border-radius: 999px; font-weight: 700; text-decoration: none; }
.dbr-share.ok { background: #e6f4ec; color: #146b43; }
.dbr-share.over { background: #fdecea; color: #b4231a; }
.dbr-calc { margin: 0; padding: 12px 16px 14px; border-top: 2px solid #2b4c7e; background: #f7f9fc; color: #1f2937; }
.dbr-calc h4 { margin: 4px 0 8px; color: #2b4c7e; font-size: 14px; }
.dbr-calc table { width: 100%; border-collapse: collapse; margin-bottom: 10px; }
.dbr-calc td { padding: 5px 0; border-bottom: 1px solid #e3e8f0; }
.dbr-calc td.n { text-align: end; white-space: nowrap; font-variant-numeric: tabular-nums; }
.dbr-calc tr.sub td { font-weight: 700; }
.dbr-calc tr.tot td { font-weight: 800; border-top: 2px solid #2b4c7e; border-bottom: 0; }
.dbr-calc p { margin: 4px 0; }
.dbr-calc .bad { color: #b4231a; }
.dbr-calc .good { color: #146b43; }
.dbr-muted { color: #5b6472; }
</style>
