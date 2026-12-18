<template>
  <!-- Demand letter (Collections Phase 1, 16 Dec 2026): the overdue bills of one finance, printed or saved as PDF and sent by post or by hand.
       Sending it is logged on the customer collection page as a contact by Letter. -->
  <div class="fx fc ld-page">
    <div class="fx-head ld-no-print">
      <nav class="fc-crumbs" :aria-label="tr('Breadcrumb')">
        <RouterLink :to="{ name: 'collections-worklist' }">{{ tr('Collections Worklist') }}</RouterLink><span aria-hidden="true">›</span>
        <RouterLink :to="{ name: 'collection-case', params: { loanId } }">{{ c?.loanNumber ?? '…' }}</RouterLink><span aria-hidden="true">›</span>
        <b>{{ tr('Demand letter') }}</b>
      </nav>
      <div class="fx-actions">
        <button type="button" class="fx-btn fx-btn--primary" @click="print"><span class="fa fa-print" aria-hidden="true"></span>{{ tr('Print / PDF') }}</button>
      </div>
    </div>

    <article v-if="c" class="fx-card ld-doc">
      <header class="ld-head">
        <div><div class="ld-brand">CAPITRA</div><small>{{ tr('Consumer Finance') }}</small></div>
        <div class="ld-title"><h1>{{ tr('Overdue payment notice') }}</h1><b dir="ltr">{{ c.loanNumber }}</b><small>{{ tr('Issued') }} {{ formatDate(c.today) }}</small></div>
      </header>
      <section class="ld-to">
        <b>{{ c.clientName }}</b>
        <div>{{ c.clientNumber }}</div>
        <div v-if="c.address">{{ c.address }}</div>
        <div v-if="c.mobile" dir="ltr">{{ c.mobile }}</div>
      </section>
      <p class="ld-lead">{{ tr('Dear') }} {{ c.clientName }},</p>
      <p class="ld-lead">
        {{ tr('Our records show that the following bills of your finance') }} <b dir="ltr">{{ c.loanNumber }}</b><template v-if="c.goods"> ({{ c.goods }})</template>
        {{ tr('are past their due date and not yet paid:') }}
      </p>
      <table class="ld-rows">
        <thead><tr><th>{{ tr('Bill') }}</th><th>{{ tr('Due') }}</th><th>{{ tr('Days late') }}</th><th>{{ tr('Amount') }}</th><th>{{ tr('Late fee') }}</th></tr></thead>
        <tbody>
          <tr v-for="b in c.bills.filter((x) => x.daysLate > 0)" :key="b.installmentNo">
            <td>#{{ b.installmentNo }}</td><td>{{ formatDate(b.dueDate) }}</td><td>{{ b.daysLate }}</td>
            <td dir="ltr">{{ formatAmount(b.amount) }}</td><td dir="ltr">{{ b.lateFee ? formatAmount(b.lateFee) : '—' }}</td>
          </tr>
          <tr class="tot"><td colspan="4">{{ tr('Total overdue') }} (EGP)</td><td dir="ltr">{{ formatAmount(c.overdueAmount) }}</td></tr>
        </tbody>
      </table>
      <p class="ld-lead">{{ tr('Please pay the overdue amount at your earliest convenience at any of our branches or by bank transfer, or contact us to agree a date.') }}</p>
      <p class="ld-lead">{{ tr('If you have already paid, please ignore this letter.') }}</p>
      <div class="ld-sign">
        <div>{{ tr('Collections Department') }}<br>CAPITRA Finance</div>
        <div>{{ tr('Signature') }} ____________________</div>
      </div>
    </article>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import { onMounted, ref } from 'vue'
import { useFeedback } from '@/shared/feedback/useFeedback'
import { tr } from '@/shared/layout/language'
import { formatDate } from '@/shared/format/datetime'
import { formatAmount } from '@/shared/format/money'
import { collectionsApi, type ColCase } from '../api/collections.api'

const props = defineProps<{ loanId: number }>()
const c = ref<ColCase | null>(null)
const error = ref('')
useFeedback({ errors: [error] })

const print = () => window.print()

onMounted(async () => {
  try {
    c.value = await collectionsApi.get(props.loanId)
  } catch (e) {
    error.value = e instanceof Error ? e.message : String(e)
  }
})
</script>

<style scoped>
.fc-crumbs { display: flex; gap: 6px; align-items: center; }
.ld-doc { max-width: 900px; margin: 16px auto; padding: 28px 34px; color: #1f2d3a; }
.ld-head { display: flex; justify-content: space-between; gap: 16px; padding-bottom: 14px; border-bottom: 2px solid #146b43; }
.ld-brand { font-size: 22px; font-weight: 800; letter-spacing: .5px; color: #146b43; }
.ld-title { text-align: end; }
.ld-title h1 { margin: 0 0 4px; font-size: 22px; }
.ld-title small, .ld-head small { display: block; color: #34495a; font-size: 13px; }
.ld-to { margin: 18px 0; line-height: 1.6; }
.ld-lead { font-size: 15px; line-height: 1.8; }
.ld-rows { width: 100%; border-collapse: collapse; margin: 8px 0 16px; font-size: 14.5px; }
.ld-rows th { text-align: start; font-size: 12.5px; color: #34495a; padding: 6px 4px; border-bottom: 2px solid #1f2d3a; }
.ld-rows td { padding: 8px 4px; border-bottom: 1px solid #e3e8ec; }
.ld-rows tr.tot td { font-size: 16px; font-weight: 800; border-top: 2px solid #1f2d3a; }
.ld-sign { display: flex; justify-content: space-between; flex-wrap: wrap; gap: 12px; margin-top: 36px; font-size: 14px; }
@media print {
  .t-Header, .ld-no-print, .fx-devtools { display: none !important; }
  .ld-page { padding: 0 !important; background: #fff; }
  .ld-doc { box-shadow: none; border: 0; max-width: none; margin: 0; padding: 0; }
}
</style>
