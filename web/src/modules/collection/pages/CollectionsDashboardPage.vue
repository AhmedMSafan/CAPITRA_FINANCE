<template>
  <!-- Collections Dashboard (Collections Phase 1, 16 Dec 2026): overdue by bucket, the promises to pay made this month and what became of
       them, and each collector's finances, overdue amount and what was collected on them this month. -->
  <div class="fx cl">
    <div class="cl-head">
      <div class="cl-hic" aria-hidden="true"><span class="fa fa-bar-chart"></span></div>
      <div>
        <h1>{{ tr('Collections Dashboard') }}</h1>
        <div class="cl-hsub">{{ tr('Overdue by bucket, promises to pay this month and each collector\'s results.') }}</div>
      </div>
      <RouterLink class="cl-btn" style="margin-left:auto" :to="{ name: 'collections-worklist' }"><span class="fa fa-list-alt" aria-hidden="true"></span>{{ tr('Collections Worklist') }}</RouterLink>
    </div>

    <!-- the overview and each collector's performance (Collections Phase 3 D, 18 Dec 2026) -->
    <div class="cl-tabs" role="tablist">
      <button type="button" role="tab" :aria-selected="dtab === 'overview'" :class="{ on: dtab === 'overview' }" @click="dtab = 'overview'"><span class="fa fa-bar-chart" aria-hidden="true"></span>{{ tr('Overview') }}</button>
      <button type="button" role="tab" :aria-selected="dtab === 'performance'" :class="{ on: dtab === 'performance' }" @click="dtab = 'performance'"><span class="fa fa-trophy" aria-hidden="true"></span>{{ tr('Collector performance') }}</button>
    </div>
    <CollectionPerformance v-if="dtab === 'performance'" :today="d?.today ?? ''" />
    <template v-else-if="d">
      <div class="cl-tiles cl-tiles--4">
        <div class="cl-tile cl-n"><div class="cl-ti"><span class="fa fa-handshake-o"></span></div><div><small>{{ tr('Promises made this month') }}</small><b>{{ d.promisesMade }}</b></div></div>
        <div class="cl-tile cl-g"><div class="cl-ti"><span class="fa fa-check"></span></div><div><small>{{ tr('Kept') }}</small><b>{{ d.promisesKept }}</b></div></div>
        <div class="cl-tile cl-r"><div class="cl-ti"><span class="fa fa-chain-broken"></span></div><div><small>{{ tr('Broken') }}</small><b>{{ d.promisesBroken }}</b></div></div>
        <div class="cl-tile cl-a"><div class="cl-ti"><span class="fa fa-clock-o"></span></div><div><small>{{ tr('Still open') }}</small><b>{{ d.promisesOpen }}</b></div></div>
      </div>

      <div class="cl-card cl-br">
        <div class="cl-ch"><div class="cl-ci"><span class="fa fa-money"></span></div><h2>{{ tr('Overdue by bucket') }}</h2></div>
        <table class="cl-t">
          <thead><tr><th>{{ tr('Days late') }}</th><th class="cl-rr">{{ tr('Finances') }}</th><th class="cl-rr">{{ tr('Overdue') }}</th><th style="width:40%"><span class="db-sr">{{ tr('Share') }}</span></th></tr></thead>
          <tbody>
            <tr v-for="b in d.buckets" :key="b.bucket">
              <td><span class="cl-b" :class="bucketClass(b.bucket)">{{ b.bucket }}</span></td>
              <td class="cl-rr">{{ b.count }}</td>
              <td class="cl-rr"><b>{{ formatAmount(b.amount) }}</b></td>
              <td><div class="db-bar"><span :style="{ width: `${share(b.amount)}%` }"></span></div></td>
            </tr>
            <tr v-if="!d.buckets.length"><td colspan="4" class="cl-empty">{{ tr('No overdue finances') }}</td></tr>
            <tr v-else class="db-tot"><td>{{ tr('Total') }}</td><td class="cl-rr">{{ count }}</td><td class="cl-rr">{{ formatAmount(total) }}</td><td></td></tr>
          </tbody>
        </table>
      </div>

      <div class="cl-card cl-n">
        <div class="cl-ch"><div class="cl-ci"><span class="fa fa-users"></span></div><h2>{{ tr('By collector') }}</h2></div>
        <table class="cl-t">
          <thead>
            <tr>
              <th>{{ tr('Collector') }}</th><th class="cl-rr">{{ tr('Overdue finances') }}</th><th class="cl-rr">{{ tr('Overdue') }}</th>
              <th class="cl-rr">{{ tr('Collected this month') }}</th><th class="cl-rr">{{ tr('Promises kept') }}</th><th class="cl-rr">{{ tr('Promises broken') }}</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="s in d.collectors" :key="s.collector ?? '-'">
              <td><template v-if="s.collector">{{ s.name }}</template><span v-else class="cl-b cl-na">{{ tr('Not assigned') }}</span></td>
              <td class="cl-rr">{{ s.finances }}</td>
              <td class="cl-rr"><b>{{ formatAmount(s.overdueAmount) }}</b></td>
              <td class="cl-rr">{{ s.collector ? formatAmount(s.collectedThisMonth) : '—' }}</td>
              <td class="cl-rr">{{ s.collector ? s.promisesKept : '—' }}</td>
              <td class="cl-rr">{{ s.collector ? s.promisesBroken : '—' }}</td>
            </tr>
            <tr v-if="!d.collectors.length"><td colspan="6" class="cl-empty">{{ tr('No overdue finances') }}</td></tr>
          </tbody>
        </table>
      </div>
    </template>
    <div v-else class="cl-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span> {{ tr('Loading...') }}</div>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import './collections.css'
import { computed, onMounted, ref } from 'vue'
import { useFeedback } from '@/shared/feedback/useFeedback'
import { tr } from '@/shared/layout/language'
import { formatAmount } from '@/shared/format/money'
import { bucketClass, collectionsApi, type ColDashboard } from '../api/collections.api'
import CollectionPerformance from './CollectionPerformance.vue'
import { useRoute } from 'vue-router'

const dtab = ref<'overview' | 'performance'>(useRoute().query.tab === 'performance' ? 'performance' : 'overview')

const d = ref<ColDashboard | null>(null)
const error = ref('')
useFeedback({ errors: [error] })

const total = computed(() => (d.value?.buckets ?? []).reduce((s, b) => s + b.amount, 0))
const count = computed(() => (d.value?.buckets ?? []).reduce((s, b) => s + b.count, 0))
const share = (amount: number) => (total.value ? Math.round((amount / total.value) * 100) : 0)

onMounted(async () => {
  try {
    d.value = await collectionsApi.dashboard()
  } catch (e) {
    error.value = e instanceof Error ? e.message : String(e)
  }
})
</script>

<style scoped>
.db-bar { height: 10px; border-radius: 99px; background: #f6eee6; overflow: hidden; }
.db-bar span { display: block; height: 100%; background: #9a5b13; border-radius: 99px; }
.db-tot td { font-weight: 800; border-bottom: 0; }
.db-sr { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); }
</style>
