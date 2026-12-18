<template>
  <!-- A finance's bills (agreed with Ahmed, 18 Dec 2026): full = every bill with its parts, paid, left and status (the details popup);
       otherwise the bills still to pay with what the payment typed pays on each (Pay bills). Charges and Insurance show only when a bill has them. -->
  <table class="fb">
    <thead>
      <tr v-if="full">
        <th>{{ tr('Bill') }}</th><th>{{ tr('Due date') }}</th><th class="r">{{ tr('Principal') }}</th><th class="r">{{ tr('Interest') }}</th>
        <th class="r">{{ tr('Late fee') }}</th><th v-if="hasCharges" class="r">{{ tr('Charges') }}</th><th v-if="hasInsurance" class="r">{{ tr('Insurance') }}</th>
        <th class="r">{{ tr('Total') }}</th><th class="r">{{ tr('Paid') }}</th><th class="r">{{ tr('Left') }}</th><th>{{ tr('Status') }}</th>
      </tr>
      <tr v-else>
        <th>{{ tr('Bill') }}</th><th>{{ tr('Due date') }}</th><th class="r">{{ tr('Left') }}</th><th class="r">{{ tr('This payment') }}</th><th>{{ tr('After payment') }}</th>
      </tr>
    </thead>
    <tbody>
      <tr v-for="b in shown" :key="b.installmentNo" :class="{ 'fb-done': full && b.statusCode === 'PAID', 'fb-on': !full && payOf(b) }">
        <td>{{ b.installmentNo }}/{{ b.count }}</td>
        <td>{{ formatDate(b.dueDate) }}</td>
        <template v-if="full">
          <td class="r">{{ formatAmount(b.principal) }}</td><td class="r">{{ formatAmount(b.interest) }}</td><td class="r">{{ amt(b.lateFee) }}</td>
          <td v-if="hasCharges" class="r">{{ amt(b.charges) }}</td><td v-if="hasInsurance" class="r">{{ amt(b.insurance) }}</td>
          <td class="r">{{ formatAmount(b.total) }}</td><td class="r">{{ amt(b.paid) }}</td><td class="r"><b>{{ amt(b.left) }}</b></td>
          <td><span class="fb-st" :class="'s-' + b.statusCode.toLowerCase()">{{ tr(STATUS[b.statusCode]) }}</span></td>
        </template>
        <template v-else>
          <td class="r">{{ formatAmount(b.left) }}</td>
          <td class="r"><template v-if="payOf(b)"><b>{{ formatAmount(payOf(b)!.total) }}</b>
            <div class="fb-sub">{{ parts(payOf(b)!) }}</div></template><template v-else>—</template></td>
          <td><span v-if="payOf(b)" class="fb-st" :class="payOf(b)!.full ? 's-paid' : 's-part'">{{ tr(payOf(b)!.full ? 'Paid' : 'Part paid') }}</span>
            <span v-else class="fb-st" :class="'s-' + b.statusCode.toLowerCase()">{{ tr(STATUS[b.statusCode]) }}</span></td>
        </template>
      </tr>
      <tr v-if="rest.length" class="fb-rest">
        <td colspan="2">{{ rest.length }} {{ tr(rest.length === 1 ? 'later bill' : 'later bills') }} · {{ tr('not reached by this amount') }}</td>
        <td class="r">{{ formatAmount(restLeft) }}</td><td class="r">—</td><td></td>
      </tr>
      <tr v-if="full" class="fb-tot">
        <td>{{ tr('Total') }}</td><td></td><td class="r">{{ formatAmount(sum('principal')) }}</td><td class="r">{{ formatAmount(sum('interest')) }}</td>
        <td class="r">{{ formatAmount(sum('lateFee')) }}</td><td v-if="hasCharges" class="r">{{ formatAmount(sum('charges')) }}</td>
        <td v-if="hasInsurance" class="r">{{ formatAmount(sum('insurance')) }}</td><td class="r">{{ formatAmount(sum('total')) }}</td>
        <td class="r">{{ formatAmount(sum('paid')) }}</td><td class="r">{{ formatAmount(sum('left')) }}</td><td></td>
      </tr>
      <tr v-else class="fb-tot">
        <td>{{ tr('Total') }}</td><td></td><td class="r">{{ formatAmount(Math.round((sum('left') + restLeft) * 100) / 100) }}</td>
        <td class="r">{{ formatAmount(Math.round((pay ?? []).reduce((t, x) => t + x.total, 0) * 100) / 100) }}</td><td></td>
      </tr>
    </tbody>
  </table>
</template>

<script setup lang="ts">
import { computed } from 'vue'
import { tr } from '@/shared/layout/language'
import { formatDate } from '@/shared/format/datetime'
import { formatAmount } from '@/shared/format/money'
import type { FinanceBill, FinancePlan } from '../api/collection.api'

const props = defineProps<{ bills: FinanceBill[]; full?: boolean; pay?: FinancePlan['bills'] }>()
const STATUS: Record<FinanceBill['statusCode'], string> = { PAID: 'Paid', PART: 'Part paid', OVERDUE: 'Overdue', DUE: 'Due today', NOT_DUE: 'Not due yet' }
// Pay bills: the bills the amount pays and those already due; the later ones it does not reach are counted in one line
const open = computed(() => props.bills.filter((b) => b.statusCode !== 'PAID'))
const shown = computed(() => (props.full ? props.bills : open.value.filter((b) => payOf(b) || b.statusCode !== 'NOT_DUE')))
const rest = computed(() => (props.full ? [] : open.value.filter((b) => !shown.value.includes(b))))
const restLeft = computed(() => Math.round(rest.value.reduce((t, b) => t + b.left, 0) * 100) / 100)
const hasCharges = computed(() => props.bills.some((b) => b.charges > 0))
const hasInsurance = computed(() => props.bills.some((b) => b.insurance > 0))
type Num = 'principal' | 'interest' | 'lateFee' | 'charges' | 'insurance' | 'total' | 'paid' | 'left'
const sum = (k: Num) => Math.round(shown.value.reduce((t, b) => t + b[k], 0) * 100) / 100
const amt = (n: number) => (n ? formatAmount(n) : '—')
const payOf = (b: FinanceBill) => props.pay?.find((x) => x.installmentNo === b.installmentNo)
const parts = (x: FinancePlan['bills'][number]) => [x.other ? `${tr('fees')} ${formatAmount(x.other)}` : '', x.interest ? `${tr('interest')} ${formatAmount(x.interest)}` : '',
  x.principal ? `${tr('principal')} ${formatAmount(x.principal)}` : ''].filter(Boolean).join(' · ')
</script>

<style scoped>
.fb { width: 100%; border-collapse: collapse; font-size: 13.5px; color: #10223a; }
.fb th { padding: 8px 8px; font-size: 12px; font-weight: 600; color: #2b3d4f; background: #f3f6fa; text-align: left; border-bottom: 1px solid #d9e1ea; white-space: nowrap; }
.fb td { padding: 8px 8px; border-bottom: 1px solid #e6ecf2; white-space: nowrap; }
.fb .r { text-align: right; }
.fb-done td { color: #8a97a5; }
.fb-on td { background: #f7fafd; }
.fb-tot td { font-weight: 700; border-bottom: 0; }
.fb-sub { font-size: 12px; color: #5b6b7a; white-space: normal; }
.fb-rest td { color: #5b6b7a; font-size: 13px; }
.fb-st { display: inline-block; padding: 2px 9px; border-radius: 999px; font-size: 12px; font-weight: 600; }
.s-paid { background: #f4ece2; color: #9a5b13; }
.s-part { background: #fff1e6; color: #b4560c; }
.s-overdue { background: #fdecec; color: #b42318; }
.s-due { background: #eef2f8; color: #2b4c7e; }
.s-not_due { background: #eef1f4; color: #5b6b7a; }
</style>
