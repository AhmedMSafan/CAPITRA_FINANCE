<template>
  <!-- Administration > Collection > Assignment rules (agreed with Ahmed, 18 Dec 2026, Collections Phase 3 A): the rules End of Day (and a
       supervisor's Assign automatically now) use to give each unassigned overdue finance a collector. Read top to bottom: the first active rule a
       finance matches decides. A change waits for a second user's approval. -->
  <div class="fx cl">
    <div class="cl-head">
      <div class="cl-hic" aria-hidden="true"><span class="fa fa-random"></span></div>
      <div>
        <nav class="ar-crumbs"><RouterLink to="/admin">{{ tr('Administration') }}</RouterLink> › <span>{{ tr('Collection') }}</span> › <b>{{ tr('Assignment rules') }}</b></nav>
        <h1>{{ tr('Assignment rules') }}</h1>
        <div class="cl-hsub">{{ tr('How overdue finances are given to collectors automatically. The first active rule a finance matches decides.') }}</div>
      </div>
      <button v-if="data?.canEdit" type="button" class="cl-btn cl-btn--pri" style="margin-left:auto" @click="edit(null)"><span class="fa fa-plus" aria-hidden="true"></span>{{ tr('New rule') }}</button>
    </div>

    <div class="ar-top">
      <div class="lg2-card ar-set">
        <div class="sx-head"><div class="sx-ic"><span class="fa fa-exchange" aria-hidden="true"></span></div><h3>{{ tr('When a finance\'s conditions change') }}</h3></div>
        <div class="ar-set-b">
          <b>{{ tr(data?.moveOnChange ? 'Move automatically' : 'Keep with the collector') }}</b>
          <div class="cl-sub">{{ tr(data?.moveOnChange ? 'A finance that matches another rule later (more days late, a larger amount) moves to that rule\'s collector.'
            : 'A finance stays with its collector; a supervisor moves it by hand.') }}</div>
          <RouterLink class="ar-link" :to="{ name: 'adm-module-settings-one', params: { code: 'col' } }">{{ tr('Change it in Collection Settings') }} ›</RouterLink>
        </div>
      </div>
      <div class="lg2-card">
        <div class="sx-head"><div class="sx-ic"><span class="fa fa-users" aria-hidden="true"></span></div><h3>{{ tr('Collectors now') }}</h3></div>
        <div class="ar-load">
          <div v-for="c in data?.collectors ?? []" :key="c.userName"><span>{{ c.name }}</span><b>{{ c.finances }}</b></div>
        </div>
      </div>
    </div>

    <div class="cl-card">
      <div class="fx-table-wrap">
        <table class="cl-t">
          <thead>
            <tr><th>{{ tr('Order') }}</th><th>{{ tr('Rule') }}</th><th>{{ tr('Days late') }}</th><th>{{ tr('Overdue amount') }}</th><th>{{ tr('Product') }}</th>
              <th>{{ tr('Governorate') }}</th><th>{{ tr('Collectors') }}</th><th>{{ tr('How to pick') }}</th><th class="cl-rr">{{ tr('Max each') }}</th><th>{{ tr('Status') }}</th><th></th></tr>
          </thead>
          <tbody>
            <tr v-for="r in data?.rules ?? []" :key="r.ruleId" :class="{ 'ar-off': !r.isActive }">
              <td><b>{{ r.orderNo }}</b></td>
              <td><b>{{ r.name }}</b></td>
              <td>{{ range(r.daysFrom, r.daysTo, false) }}</td>
              <td>{{ range(r.amountFrom, r.amountTo, true) }}</td>
              <td>{{ r.productName || tr('Any') }}</td>
              <td>{{ r.governorates.length ? r.governorates.map(govName).join(', ') : tr('Any') }}</td>
              <td>{{ r.collectorNames.join(', ') }}</td>
              <td>{{ tr(r.pickCode === 'FEWEST' ? 'Fewest finances' : 'In turn') }}</td>
              <td class="cl-rr">{{ r.maxPerCollector ?? '—' }}</td>
              <td><template v-if="r.pendingBy"><span class="cl-b cl-po">{{ tr(r.isNew ? 'New rule waiting for approval' : 'Change waiting for approval') }}</span>
                <div class="cl-sub">{{ tr('by') }} {{ r.pendingBy }}</div>
                <div v-if="r.canDecide" class="ar-dec"><button type="button" class="lg2-btn p" @click="decide(r, true)">{{ tr('Approve') }}</button>
                  <button type="button" class="lg2-btn" @click="decide(r, false)">{{ tr('Reject') }}</button></div></template>
                <span v-else class="cl-b" :class="r.isActive ? 'ar-on' : 'cl-sx'">{{ tr(r.isActive ? 'Active' : 'Off') }}</span></td>
              <td class="cl-rr"><button v-if="data?.canEdit" type="button" class="lg2-edit" @click="edit(r)"><span class="fa fa-pencil" aria-hidden="true"></span>{{ tr('Edit') }}</button></td>
            </tr>
            <tr v-if="!(data?.rules ?? []).length"><td colspan="11" class="cl-empty">{{ tr('No rules yet: every overdue finance waits for a supervisor.') }}</td></tr>
          </tbody>
        </table>
      </div>
      <div class="cl-foot"><span class="cl-sub">{{ tr('No rule matches, or every collector of the rule is at the maximum: the finance stays Not assigned for a supervisor. Finances assigned by hand are never changed.') }}</span></div>
    </div>

    <Teleport to="body">
      <div v-if="form" class="lg2-veil" @click.self="form = null">
        <div class="lg2-card lg2-pop ar-pop" role="dialog" :aria-label="tr('Assignment rule')">
          <div class="lg2-head"><div class="ic"><span class="fa fa-random" aria-hidden="true"></span></div>
            <div><h3>{{ tr(form.ruleId ? 'Edit rule' : 'New rule') }}</h3><small>{{ tr('Saved changes wait for a second user\'s approval.') }}</small></div></div>
          <div class="lg2-body">
            <label class="lg2-f"><small>{{ tr('Order') }} <b>*</b></small><span class="lg2-in"><span class="fa fa-sort-numeric-asc" aria-hidden="true"></span><input v-model.number="form.orderNo" type="number" min="1"></span></label>
            <label class="lg2-f"><small>{{ tr('Rule name') }} <b>*</b></small><span class="lg2-in"><span class="fa fa-tag" aria-hidden="true"></span><input v-model="form.name" maxlength="100"></span></label>
            <label class="lg2-f"><small>{{ tr('Days late from') }}</small><span class="lg2-in"><span class="fa fa-clock-o" aria-hidden="true"></span><input v-model.number="form.daysFrom" type="number" min="0"></span></label>
            <label class="lg2-f"><small>{{ tr('Days late to') }}</small><span class="lg2-in"><span class="fa fa-clock-o" aria-hidden="true"></span><input v-model.number="form.daysTo" type="number" min="0" :placeholder="tr('no limit')"></span></label>
            <label class="lg2-f"><small>{{ tr('Overdue amount from') }}</small><span class="lg2-in"><span class="fa fa-money" aria-hidden="true"></span><input v-model.number="form.amountFrom" type="number" min="0"></span></label>
            <label class="lg2-f"><small>{{ tr('Overdue amount to') }}</small><span class="lg2-in"><span class="fa fa-money" aria-hidden="true"></span><input v-model.number="form.amountTo" type="number" min="0" :placeholder="tr('no limit')"></span></label>
            <label class="lg2-f"><small>{{ tr('Product') }}</small><span class="lg2-in"><span class="fa fa-cube" aria-hidden="true"></span>
              <select v-model="form.productCode"><option :value="null">{{ tr('Any product') }}</option><option v-for="p in data?.products ?? []" :key="p.code" :value="p.code">{{ p.name }}</option></select></span></label>
            <label class="lg2-f"><small>{{ tr('How to pick the collector') }} <b>*</b></small><span class="lg2-in"><span class="fa fa-random" aria-hidden="true"></span>
              <select v-model="form.pickCode"><option value="FEWEST">{{ tr('Fewest finances') }}</option><option value="ROTATE">{{ tr('In turn') }}</option></select></span></label>
            <!-- governorates: one field that opens a short list to tick (18 Dec 2026) -->
            <div class="lg2-f lg2-w ar-gov"><small>{{ tr('Customer governorate') }}</small>
              <button type="button" class="lg2-in ar-gov-btn" :aria-expanded="govOpen" @click="govOpen = !govOpen">
                <span class="fa fa-map-o" aria-hidden="true"></span><span class="ar-gov-v">{{ form.governorates.length ? form.governorates.map(govName).join(', ') : tr('Any governorate') }}</span>
                <span class="fa fa-caret-down ar-gov-c" aria-hidden="true"></span></button>
              <div v-if="govOpen" class="ar-gov-list">
                <label v-for="g in data?.governorates ?? []" :key="g.code"><input v-model="form.governorates" type="checkbox" :value="g.code">{{ g.name }}</label>
                <div class="ar-gov-foot"><button type="button" class="lg2-btn" @click="form.governorates = []">{{ tr('Any governorate') }}</button>
                  <button type="button" class="lg2-btn p" @click="govOpen = false">{{ tr('Done') }}</button></div>
              </div></div>
            <div class="lg2-f lg2-w"><small>{{ tr('Collectors') }} <b>*</b></small>
              <div class="ar-ticks"><label v-for="c in data?.collectors ?? []" :key="c.userName"><input v-model="form.collectors" type="checkbox" :value="c.userName">{{ c.name }} <span class="cl-sub">· {{ c.finances }}</span></label></div></div>
            <label class="lg2-f"><small>{{ tr('Max finances per collector') }}</small><span class="lg2-in"><span class="fa fa-hand-paper-o" aria-hidden="true"></span><input v-model.number="form.maxPerCollector" type="number" min="1" :placeholder="tr('no limit')"></span></label>
            <label class="lg2-f ar-act"><input v-model="form.isActive" type="checkbox"> {{ tr('Active') }}</label>
          </div>
          <div class="lg2-foot">
            <button type="button" class="lg2-btn" @click="form = null">{{ tr('Cancel') }}</button>
            <button type="button" class="lg2-btn p" :disabled="!ready" @click="save"><span class="fa fa-check" aria-hidden="true"></span>{{ tr('Save · another user approves') }}</button>
          </div>
        </div>
      </div>
    </Teleport>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import './collections.css'
import { computed, onMounted, ref } from 'vue'
import { tr } from '@/shared/layout/language'
import { formatAmount } from '@/shared/format/money'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { phase3Api, type ColAssignRule, type ColAssignRuleSave, type ColAssignRules } from '../api/phase3.api'
import { messageOf } from './collection'

const data = ref<ColAssignRules | null>(null)
const form = ref<ColAssignRuleSave | null>(null)
const govOpen = ref(false)
const govName = (c: string) => data.value?.governorates.find((g) => g.code === c)?.name ?? c
const range = (a: number | null, b: number | null, money: boolean) => {
  const f = (n: number) => (money ? formatAmount(n) : String(n))
  if (a == null && b == null) return tr('Any')
  if (b == null) return `${f(a ?? 0)} ${tr('and above')}`
  return `${f(a ?? 0)} – ${f(b)}`
}
function edit(r: ColAssignRule | null) {
  govOpen.value = false
  form.value = r ? { ruleId: r.ruleId, orderNo: r.orderNo, name: r.name, daysFrom: r.daysFrom, daysTo: r.daysTo, amountFrom: r.amountFrom, amountTo: r.amountTo,
    productCode: r.productCode, governorates: [...r.governorates], collectors: [...r.collectors], pickCode: r.pickCode, maxPerCollector: r.maxPerCollector, isActive: r.isActive }
    : { ruleId: null, orderNo: (data.value?.rules.length ?? 0) + 1, name: '', daysFrom: 1, daysTo: null, amountFrom: null, amountTo: null, productCode: null,
      governorates: [], collectors: [], pickCode: 'FEWEST', maxPerCollector: null, isActive: true }
}
const ready = computed(() => !!form.value && !!form.value.name.trim() && form.value.collectors.length > 0 && (form.value.orderNo ?? 0) > 0)
async function save() {
  if (!form.value) return
  try { data.value = await phase3Api.saveAssignRule(form.value); form.value = null; showSuccess(tr('Saved; another user must approve the change.')) } catch (e) { showError(messageOf(e)) }
}
async function decide(r: ColAssignRule, approve: boolean) {
  try { data.value = await phase3Api.decideRule(r.ruleId, approve); showSuccess(tr(approve ? 'Approved.' : 'Rejected.')) } catch (e) { showError(messageOf(e)) }
}
onMounted(async () => { try { data.value = await phase3Api.assignRules() } catch (e) { showError(messageOf(e)) } })
</script>

<style scoped>
.ar-crumbs { font-size: 12.5px; color: #5b6b7a; margin-bottom: 2px; }
.ar-crumbs a { color: #5b6b7a; text-decoration: none; }
.ar-top { display: grid; grid-template-columns: minmax(0, 1fr) minmax(0, 1fr); gap: 14px; margin-bottom: 14px; }
.ar-set-b { padding: 4px 18px 16px; display: grid; gap: 4px; font-size: 14px; }
.ar-link { color: var(--cl-navy); font-weight: 600; font-size: 13px; text-decoration: none; margin-top: 4px; }
.ar-load { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 8px 18px; padding: 4px 18px 16px; font-size: 14px; }
.ar-load div { display: flex; justify-content: space-between; border-bottom: 1px solid #eef2f6; padding: 4px 0; }
.ar-off td { color: #8a96a3; }
.ar-on { background: #e6f3f3; color: #0f6e6e; }
.ar-dec { display: flex; gap: 6px; margin-top: 6px; }
.ar-dec .lg2-btn { padding: 4px 10px; font-size: 12.5px; }
.ar-pop { width: min(820px, 100%); }
.ar-ticks { display: flex; flex-wrap: wrap; gap: 6px 16px; border: 1px solid #d5dde6; border-radius: 8px; padding: 9px 12px; font-size: 14px; }
.ar-ticks label { display: inline-flex; gap: 6px; align-items: center; }
.ar-gov { position: relative; }
.ar-gov-btn { width: 100%; padding: 0; cursor: pointer; font: inherit; text-align: left; align-items: center; }
.ar-gov-v { flex: 1; min-width: 0; padding: 7px 12px; font-size: 14px; color: var(--cl-ink); white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
.ar-gov-c { padding: 0 12px; color: #7a8896; }
.ar-gov-list { margin-top: 4px; background: #fff; border: 1px solid #d5dde6; border-radius: 8px;
  box-shadow: 0 10px 30px rgba(0, 0, 0, .15); max-height: 260px; overflow-y: auto; padding: 6px 0; }
.ar-gov-list label { display: flex; gap: 8px; align-items: center; padding: 6px 12px; font-size: 14px; cursor: pointer; }
.ar-gov-list label:hover { background: #f3f6fa; }
.ar-gov-foot { position: sticky; bottom: -6px; z-index: 1; display: flex; justify-content: space-between; gap: 8px; padding: 8px 12px; background: #fff; border-top: 1px solid #eef2f6; }
.ar-gov-foot .lg2-btn { padding: 5px 12px; font-size: 13px; }
.ar-act { display: flex; align-items: center; gap: 8px; font-size: 14px; padding-top: 22px; }
</style>
