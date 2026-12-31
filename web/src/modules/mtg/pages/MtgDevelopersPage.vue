<template>
  <!-- Purchased Portfolio › Real Estate Developers (31 Dec 2026): CAPITRA's own list in place of the APEX page; each developer with its limit. -->
  <div class="fx fc">
    <div class="fx-head">
      <div class="fc-title">
        <span class="fc-title-ic" aria-hidden="true"><span class="fa fa-building-o"></span></span>
        <div>
          <h1>{{ tr('Real Estate Developers') }}</h1>
          <p>{{ tr('The developers we buy portfolios from, with their limit and what is used of it.') }}</p>
        </div>
      </div>
      <div class="fx-actions">
        <input v-model="q" class="fx-search md-search" :placeholder="tr('Search by code or name')">
        <RouterLink v-if="canEdit" :to="{ name: 'mtg-developer-new' }" class="md-new"><span class="fa fa-plus" aria-hidden="true"></span>{{ tr('New developer') }}</RouterLink>
      </div>
    </div>

    <section class="fx-card">
      <div class="fx-table-wrap">
        <table class="fx-table gs">
          <thead>
            <tr><th>{{ tr('Developer') }}</th><th>{{ tr('Risk level') }}</th><th class="fx-r">{{ tr('Projects') }}</th><th class="fx-r">{{ tr('Portfolios') }}</th>
              <th class="fx-r">{{ tr('Limit') }}</th><th class="fx-r">{{ tr('Used') }}</th><th class="fx-r">{{ tr('Left') }}</th><th>{{ tr('Status') }}</th></tr>
          </thead>
          <tbody>
            <tr v-for="d in shown" :key="d.developerId" class="md-row" @click="open(d.developerId)">
              <td><RouterLink :to="{ name: 'mtg-developer', params: { developerId: d.developerId } }" @click.stop>{{ d.developerCode }}</RouterLink>
                <small class="md-sub">{{ d.name }}</small></td>
              <td>{{ d.riskLevel ?? '—' }}</td>
              <td class="fx-r">{{ d.projects }}</td>
              <td class="fx-r">{{ d.portfolios }}</td>
              <td class="fx-r">{{ d.limit === null ? tr('Not set') : money(d.limit) }}</td>
              <td class="fx-r">{{ money(d.used) }}</td>
              <td class="fx-r" :class="{ 'md-bad': d.left !== null && d.left < 0 }">{{ d.left === null ? '—' : money(d.left) }}</td>
              <td>
                <span class="gs-st" :class="d.isActive ? 'navy' : 'grey'">{{ tr(d.isActive ? 'Active' : 'Inactive') }}</span>
                <small v-if="d.isPending" class="md-sub">{{ tr('New limit waits for approval') }}</small>
              </td>
            </tr>
          </tbody>
        </table>
        <div v-if="loaded && !shown.length" class="fx-empty"><span class="fa fa-building-o" aria-hidden="true"></span>{{ tr('No developers.') }}</div>
      </div>
    </section>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import '@/shared/styles/grid-style.css'
import { computed, onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import { hasPermission } from '@/shared/auth/session'
import { showError } from '@/shared/feedback/feedback'
import { tr } from '@/shared/layout/language'
import { developersApi, type MtgDeveloperRow } from '../api/developers.api'

const router = useRouter()
const canEdit = hasPermission('MTG.MASTER_DATA.EDIT')
const rows = ref<MtgDeveloperRow[]>([])
const loaded = ref(false)
const q = ref('')
const shown = computed(() => {
  const t = q.value.trim().toLowerCase()
  return t ? rows.value.filter((d) => `${d.developerCode} ${d.name} ${d.nameAr ?? ''}`.toLowerCase().includes(t)) : rows.value
})
const egp = new Intl.NumberFormat('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
const money = (n: number) => egp.format(n)
const open = (id: number) => router.push({ name: 'mtg-developer', params: { developerId: id } })

onMounted(async () => {
  try {
    rows.value = await developersApi.list()
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  } finally {
    loaded.value = true
  }
})
</script>

<style scoped>
.md-search { min-width: 240px; }
.md-new { display: inline-flex; align-items: center; gap: 8px; background: #E87722; color: #fff; border-radius: 6px; padding: 9px 16px; font-weight: 600; text-decoration: none; }
.md-row { cursor: pointer; }
.md-sub { display: block; font-size: 12px; color: #5b6b7b; }
.md-bad { color: #c0392b; font-weight: 600; }
</style>
