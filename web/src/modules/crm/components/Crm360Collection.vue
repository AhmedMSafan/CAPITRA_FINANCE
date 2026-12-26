<template>
  <!-- Customer 360 › Payment Sources, Payments and Account history (agreed with Ahmed, 11 Dec 2026, customer-account-preview): the
       customer's account with us and what made it, from Collection. Display only. -->
  <div class="c3-tab">
    <div v-if="view === 'sources'" class="fx-table-wrap">
      <table class="fx-table gs">
        <thead><tr>
          <th>{{ tr('Repayment No.') }}</th><th>{{ tr('Type') }}</th><th>{{ tr('Reference') }}</th><th>{{ tr('Value Date') }}</th>
          <th class="fx-r">{{ tr('Amount') }}</th><th class="fx-r">{{ tr('Used') }}</th><th class="fx-r">{{ tr('Refunded') }}</th><th class="fx-r">{{ tr('Remaining') }}</th><th>{{ tr('Status') }}</th>
        </tr></thead>
        <tbody>
          <tr v-for="s in data.sources" :key="s.repaymentTxnId">
            <td>{{ s.repaymentNumber }}</td>
            <td>{{ tr(s.repaymentMethod === 'CHEQUE' ? 'Collected cheque' : 'Bank transfer') }}</td>
            <td>{{ s.reference ?? '—' }}</td>
            <td>{{ formatDate(s.valueDate) }}</td>
            <td class="fx-r">{{ formatAmount(s.amount) }}</td>
            <td class="fx-r">{{ formatAmount(s.usedAmount) }}</td>
            <td class="fx-r">{{ formatAmount(s.refundedAmount ?? 0) }}</td>
            <td class="fx-r"><b v-if="s.remainingAmount">{{ formatAmount(s.remainingAmount) }}</b><template v-else>{{ s.remainingAmount === null ? '—' : formatAmount(0) }}</template></td>
            <td><span class="fx-chip" :class="chip(s.statusCode)">{{ tr(STATUS[s.statusCode] ?? s.statusCode) }}</span></td>
          </tr>
        </tbody>
      </table>
      <div v-if="!data.sources.length" class="fx-empty">{{ tr('No data found') }}</div>
    </div>

    <div v-else-if="view === 'payments'" class="fx-table-wrap">
      <table class="fx-table gs">
        <thead><tr>
          <th>{{ tr('Date') }}</th><th>{{ tr('Paid for') }}</th><th>{{ tr('From source') }}</th><th class="fx-r">{{ tr('Amount') }}</th>
          <th>{{ tr('GL tran set') }}</th><th>{{ tr('Status') }}</th>
        </tr></thead>
        <tbody>
          <tr v-for="(x, i) in data.payments" :key="i">
            <td>{{ formatDate(x.paymentDate) }}</td><td>{{ x.paidFor }}<div v-if="claimSplit(x)" class="c3c-split">{{ claimSplit(x) }}</div></td><td>{{ x.fromSource ?? '—' }}</td>
            <td class="fx-r">{{ formatAmount(x.amount) }}</td><td>{{ x.glTranSetId ?? '—' }}</td>
            <td><span class="fx-chip c3c-paid">{{ tr('Paid') }}</span></td>
          </tr>
        </tbody>
      </table>
      <div v-if="!data.payments.length" class="fx-empty">{{ tr('No data found') }}</div>
    </div>

    <div v-else>
      <div class="c3c-sum">
        <span>{{ tr('In') }} <b class="c3c-in">{{ formatAmount(data.totalIn) }}</b></span>
        <span>{{ tr('Out') }} <b class="c3c-out">{{ formatAmount(data.totalOut) }}</b></span>
        <span>{{ tr('Balance') }} <b>{{ formatAmount(data.balance) }} {{ data.currencyCode }}</b></span>
      </div>
      <div class="fx-table-wrap">
        <table class="fx-table gs">
          <thead><tr>
            <th>{{ tr('Date') }}</th><th>{{ tr('Movement') }}</th><th>{{ tr('Reference') }}</th><th class="fx-r">{{ tr('In') }}</th><th class="fx-r">{{ tr('Out') }}</th>
            <th class="fx-r">{{ tr('Balance') }}</th><th>{{ tr('GL tran set') }}</th>
          </tr></thead>
          <tbody>
            <tr v-for="(m, i) in data.movements" :key="m.movementId">
              <td>{{ formatDate(m.movementDate) }}</td><td>{{ m.description ?? m.sourceCode }}</td><td>{{ m.sourceRef ?? '—' }}</td>
              <td class="fx-r c3c-in">{{ m.amount > 0 ? formatAmount(m.amount) : '' }}</td>
              <td class="fx-r c3c-out">{{ m.amount < 0 ? formatAmount(-m.amount) : '' }}</td>
              <td class="fx-r"><b v-if="i === data.movements.length - 1">{{ formatAmount(m.balanceAfterAmount) }}</b><template v-else>{{ formatAmount(m.balanceAfterAmount) }}</template></td>
              <td>{{ m.glTranSetId ?? '—' }}</td>
            </tr>
          </tbody>
        </table>
        <div v-if="!data.movements.length" class="fx-empty">{{ tr('No data found') }}</div>
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
import { tr } from '@/shared/layout/language'
import { formatDate } from '@/shared/format/datetime'
import { formatAmount } from '@/shared/format/money'
import { claimSplit } from '@/shared/format/claimSplit'
import type { CrmCustomerCollection } from '../api/crm.api'

defineProps<{ data: CrmCustomerCollection; view: 'sources' | 'payments' | 'account' }>()

const STATUS: Record<string, string> = { PENDING_APPROVAL: 'Waiting for approval', UNALLOCATED: 'Not allocated', PARTIALLY_ALLOCATED: 'Partly allocated',
  ALLOCATED: 'Allocated', REFUNDED: 'Refunded', CANCELLED: 'Rejected', REVERSAL_PENDING: 'Reversal pending', REVERSED: 'Reversed' }
const chip = (code: string) => ({ ALLOCATED: 'fx-chip--ok', PARTIALLY_ALLOCATED: 'fx-chip--teal', UNALLOCATED: 'fx-chip--teal', PENDING_APPROVAL: 'fx-chip--warn', REVERSAL_PENDING: 'fx-chip--warn',
  CANCELLED: 'fx-chip--bad', REVERSED: 'fx-chip--bad' } as Record<string, string>)[code] ?? 'fx-chip--plain'
</script>

<style scoped>
.c3c-split { margin-top: 2px; font-size: 13px; color: #5b6b7b; }
.c3c-paid { background: #e6edf7; color: #2b4c7e; }
.c3c-sum { display: flex; gap: 28px; margin-block-end: 12px; font-size: 14px; color: #2b3d4f; }
.c3c-sum b { font-size: 16px; color: #10223a; }
.c3c-in, .c3c-sum b.c3c-in { color: #2b4c7e; font-weight: 600; }
.c3c-out, .c3c-sum b.c3c-out { color: #b4560c; font-weight: 600; }
</style>
