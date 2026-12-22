<template>
  <!-- The maker-checker conflicts report (Ahmed, 23 Dec 2026), read only: one user on both sides, users whose roles let them do both sides, and
       the approvals switched off with what was done by one user alone. -->
  <div class="fx fc std">
    <div class="fx-head">
      <div class="fc-title">
        <span class="fc-title-ic" aria-hidden="true"><span class="fa fa-user-secret"></span></span>
        <div><h1>{{ tr('Maker-checker conflicts') }}</h1></div>
      </div>
      <div class="fx-actions">
        <button type="button" class="fx-btn" :disabled="!data" @click="exportTab"><span class="fa fa-file-excel-o" aria-hidden="true"></span>{{ tr('Excel') }}</button>
      </div>
    </div>

    <section class="fx-card gs-card">
      <div class="gs-tools">
        <label class="mc-f"><span>{{ tr('From') }}</span><input v-model="from" type="date" class="fx-search" @change="load"></label>
        <label class="mc-f"><span>{{ tr('To') }}</span><input v-model="to" type="date" class="fx-search" @change="load"></label>
        <label class="mc-f"><span>{{ tr('User') }}</span><input v-model="user" class="fx-search" :placeholder="tr('Any user')"></label>
      </div>
      <div class="fc-tabs" role="tablist">
        <button v-for="t in tabs" :key="t.key" type="button" role="tab" class="fc-tab" :aria-selected="tab === t.key" @click="tab = t.key">
          <span class="fa" :class="t.icon" aria-hidden="true"></span>{{ tr(t.label) }}<em v-if="t.count" class="mc-count">{{ t.count }}</em></button>
      </div>
      <div v-if="!data" class="fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading...') }}</div>
      <table v-else-if="tab === 'same'" class="fx-table gs">
        <thead><tr><th>{{ tr('What') }}</th><th>{{ tr('Reference') }}</th><th>{{ tr('Customer or title') }}</th><th>{{ tr('User') }}</th><th>{{ tr('First') }}</th><th>{{ tr('Then') }}</th></tr></thead>
        <tbody>
          <tr v-for="(r, i) in same" :key="i">
            <td>{{ tr(r.kind) }}</td>
            <td><RouterLink v-if="r.route && r.routeId" :to="{ name: r.route, params: { loanId: r.routeId } }">{{ r.reference }}</RouterLink><template v-else>{{ r.reference }}</template></td>
            <td>{{ r.title }}</td><td><b>{{ r.userName }}</b></td>
            <td>{{ tr(r.firstStep) }}<div class="mc-sub">{{ r.firstAt ? formatDateTime(r.firstAt) : '' }}</div></td>
            <td>{{ tr(r.secondStep) }}<div class="mc-sub">{{ r.secondAt ? formatDateTime(r.secondAt) : '' }}</div></td>
          </tr>
          <tr v-if="!same.length"><td colspan="6" class="fx-empty">{{ tr('No user was on both sides in this period.') }}</td></tr>
        </tbody>
      </table>
      <table v-else-if="tab === 'roles'" class="fx-table gs">
        <thead><tr><th>{{ tr('User') }}</th><th>{{ tr('Conflict') }}</th><th>{{ tr('Roles') }}</th></tr></thead>
        <tbody>
          <tr v-for="(r, i) in roles" :key="i">
            <td><b>{{ r.userName ?? '—' }}</b><div v-if="r.fullName" class="mc-sub">{{ r.fullName }}</div></td><td>{{ tr(r.conflict) }}</td><td>{{ r.roles }}</td>
          </tr>
          <tr v-if="!roles.length"><td colspan="3" class="fx-empty">{{ tr('No conflicting roles.') }}</td></tr>
        </tbody>
      </table>
      <table v-else class="fx-table gs">
        <thead><tr><th>{{ tr('Module') }}</th><th>{{ tr('Approval') }}</th><th>{{ tr('Approver role') }}</th><th>{{ tr('Last changed') }}</th><th class="fx-r">{{ tr('Done alone') }}</th><th>{{ tr('By') }}</th></tr></thead>
        <tbody>
          <tr v-for="o in off" :key="o.typeCode">
            <td>{{ o.moduleCode }}</td><td>{{ tr(o.typeName) }}</td><td>{{ o.approverRole }}</td>
            <td>{{ o.changedBy ?? '—' }}<div class="mc-sub">{{ o.changedAt ? formatDateTime(o.changedAt) : '' }}</div></td>
            <td class="fx-r"><span v-if="o.doneAlone" class="gs-st amber">{{ o.doneAlone }}</span><template v-else>0</template></td><td>{{ o.doneBy ?? '—' }}</td>
          </tr>
          <tr v-if="!off.length"><td colspan="6" class="fx-empty">{{ tr('Every approval is switched on.') }}</td></tr>
        </tbody>
      </table>
    </section>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import '@/shared/styles/grid-style.css'
import { computed, onMounted, ref } from 'vue'
import { http } from '@/shared/api/http'
import { showError } from '@/shared/feedback/feedback'
import { formatDateTime } from '@/shared/format/datetime'
import { tr } from '@/shared/layout/language'
import { downloadExcel } from '@/shared/export/excel'

type Same = { kind: string; reference: string; title: string; userName: string; firstStep: string; firstAt: string | null; secondStep: string; secondAt: string | null; route: string | null; routeId: number | null }
type Role = { userName: string | null; fullName: string | null; conflict: string; roles: string }
type Off = { moduleCode: string; typeCode: string; typeName: string; approverRole: string; changedBy: string | null; changedAt: string | null; doneAlone: number; doneBy: string | null }
type Conflicts = { from: string; to: string; sameUser: Same[]; roles: Role[]; off: Off[] }

const iso = (d: Date) => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`
const now = new Date()
const from = ref(iso(new Date(now.getFullYear(), now.getMonth(), 1)))
const to = ref(iso(now))
const user = ref('')
const data = ref<Conflicts | null>(null)
type Tab = 'same' | 'roles' | 'off'
const tab = ref<Tab>('same')

const mine = (u: string | null) => !user.value.trim() || (u ?? '').toLowerCase().includes(user.value.trim().toLowerCase())
const same = computed(() => (data.value?.sameUser ?? []).filter((r) => mine(r.userName)))
const roles = computed(() => (data.value?.roles ?? []).filter((r) => mine(r.userName)))
const off = computed(() => (data.value?.off ?? []).filter((o) => !user.value.trim() || mine(o.doneBy) || mine(o.changedBy)))
const tabs = computed(() => [
  { key: 'same' as Tab, label: 'Same user, both sides', icon: 'fa-exchange', count: same.value.length },
  { key: 'roles' as Tab, label: 'Conflicting roles', icon: 'fa-users', count: roles.value.length },
  { key: 'off' as Tab, label: 'Approvals switched off', icon: 'fa-toggle-off', count: off.value.length },
])

async function load() {
  try {
    data.value = await http.get<Conflicts>(`/api/wfe/conflicts?${new URLSearchParams({ from: from.value, to: to.value }).toString()}`)
  } catch (e) {
    showError(e instanceof Error ? e.message : String(e))
  }
}
function exportTab() {
  const name = `Maker-checker conflicts ${from.value} to ${to.value}`
  if (tab.value === 'same')
    void downloadExcel(name, tr('Same user, both sides'), [{ header: tr('What'), width: 30 }, { header: tr('Reference'), width: 20 }, { header: tr('Customer or title'), width: 34 },
      { header: tr('User') }, { header: tr('First'), width: 22 }, { header: tr('At') , width: 20 }, { header: tr('Then'), width: 24 }, { header: tr('At'), width: 20 }],
    same.value.map((r) => [tr(r.kind), r.reference, r.title, r.userName, tr(r.firstStep), r.firstAt ? formatDateTime(r.firstAt) : '', tr(r.secondStep), r.secondAt ? formatDateTime(r.secondAt) : '']))
  else if (tab.value === 'roles')
    void downloadExcel(name, tr('Conflicting roles'), [{ header: tr('User') }, { header: tr('Name'), width: 26 }, { header: tr('Conflict'), width: 60 }, { header: tr('Roles'), width: 36 }],
      roles.value.map((r) => [r.userName, r.fullName, tr(r.conflict), r.roles]))
  else
    void downloadExcel(name, tr('Approvals switched off'), [{ header: tr('Module') }, { header: tr('Approval'), width: 34 }, { header: tr('Approver role'), width: 24 },
      { header: tr('Last changed by') }, { header: tr('At'), width: 20 }, { header: tr('Done alone') }, { header: tr('By'), width: 40 }],
    off.value.map((o) => [o.moduleCode, tr(o.typeName), o.approverRole, o.changedBy, o.changedAt ? formatDateTime(o.changedAt) : '', o.doneAlone, o.doneBy]))
}
onMounted(load)
</script>

<style scoped>
.mc-f { display: flex; flex-direction: column; gap: 6px; font-size: 13px; color: #5b6b7b; }
.mc-f .fx-search { flex: none; width: 200px; min-width: 0; }
.mc-sub { color: #5b6b7b; font-size: 12.5px; }
.mc-count { font-style: normal; margin-inline-start: 6px; padding: 0 7px; border-radius: 999px; background: #e87722; color: #fff; font-size: 11px; line-height: 18px; }
</style>
