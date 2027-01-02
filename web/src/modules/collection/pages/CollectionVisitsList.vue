<template>
  <!-- My visits (Collections Phase 3 B, agreed with Ahmed, 18 Dec 2026): the visits planned for the collector (a supervisor sees every
       collector's), overdue first then today then later; Record result logs the visit as a contact (and a promise to pay when one is made). -->
  <div class="cl-card">
    <div class="cl-bar">
      <button v-for="w in WHEN" :key="w.key" type="button" class="cl-chip" :class="{ on: when === w.key }" @click="when = w.key">{{ tr(w.label) }} · {{ count(w.key) }}</button>
      <input v-model="query" class="cl-in" type="search" style="margin-left:auto;width:260px" :placeholder="tr('Search customer or finance')" :aria-label="tr('Search')">
    </div>
    <div class="fx-table-wrap">
      <table class="cl-t">
        <thead>
          <tr><th>{{ tr('Visit date') }}</th><th>{{ tr('Finance') }}</th><th>{{ tr('Customer') }}</th><th>{{ tr('Address') }}</th><th class="cl-rr">{{ tr('Overdue') }}</th>
            <th>{{ tr('Collector') }}</th><th>{{ tr('Result') }}</th><th></th></tr>
        </thead>
        <tbody>
          <tr v-for="v in shown" :key="v.visitId">
            <td><b :class="{ 'lg2-red': late(v) }">{{ formatDate(v.visitDate) }}</b><div v-if="late(v)" class="cl-sub lg2-red">{{ tr('Not done') }}</div>
              <div v-else-if="v.visitDate === today && v.statusCode === 'PLANNED'" class="cl-sub">{{ tr('Today') }}</div></td>
            <td><RouterLink :to="{ name: 'collection-case', params: { loanId: v.loanId } }">{{ v.loanNumber }}</RouterLink><div class="cl-sub">{{ v.daysLate }} {{ tr('days late') }}</div></td>
            <td>{{ v.clientName }}<div class="cl-sub">{{ v.mobile || '—' }}</div></td>
            <td class="vl-addr">{{ v.address || '—' }}<div v-if="v.note" class="cl-sub">{{ v.note }}</div></td>
            <td class="cl-rr"><b>{{ formatAmount(v.overdueAmount) }}</b></td>
            <td>{{ v.collectorName }}<div class="cl-sub">{{ tr('planned by') }} {{ v.plannedByName }}</div></td>
            <td><template v-if="v.statusCode === 'DONE'"><span class="cl-b cl-sp">{{ tr(outcome(v.outcomeCode)) }}</span><div v-if="v.resultNote" class="cl-sub">{{ v.resultNote }}</div></template>
              <span v-else class="cl-sub">—</span></td>
            <td class="cl-rr"><span v-if="v.statusCode === 'PLANNED' && canRecord && v.visitDate > today" class="cl-sub">{{ tr('From') }} {{ formatDate(v.visitDate) }}</span>
              <button v-else-if="v.statusCode === 'PLANNED' && canRecord" type="button" class="cl-btn cl-btn--pri" @click="open(v)">
              <span class="fa fa-check" aria-hidden="true"></span>{{ tr('Record result') }}</button></td>
          </tr>
          <tr v-if="!shown.length"><td colspan="8" class="cl-empty">{{ tr('No visits') }}</td></tr>
        </tbody>
      </table>
    </div>

    <Teleport to="body">
      <div v-if="rec" class="lg2-veil" @click.self="rec = null">
        <div class="lg2-card lg2-pop" role="dialog" :aria-label="tr('Record the visit')">
          <div class="lg2-head"><div class="ic"><span class="fa fa-map-marker" aria-hidden="true"></span></div>
            <div><h3>{{ tr('Record the visit') }} · {{ rec.loanNumber }}</h3><small>{{ rec.clientName }} · {{ rec.address }}</small></div></div>
          <div class="lg2-body">
            <label class="lg2-f lg2-w"><small>{{ tr('Result') }} <b>*</b></small><span class="lg2-in"><span class="fa fa-flag-o" aria-hidden="true"></span>
              <select v-model="res.outcomeCode"><option value="">—</option><option v-for="o in VISIT_OUTCOMES" :key="o.code" :value="o.code">{{ tr(o.name) }}</option></select></span></label>
            <template v-if="isPromise">
              <label class="lg2-f"><small>{{ tr('Promised amount') }} <b>*</b></small><span class="lg2-in"><span class="fa fa-money" aria-hidden="true"></span><input v-model.number="res.promiseAmount" type="number" min="0" step="0.01"></span></label>
              <label class="lg2-f"><small>{{ tr('Pay by') }} <b>*</b></small><span class="lg2-in"><span class="fa fa-calendar" aria-hidden="true"></span><input v-model="res.promiseDate" type="date" :min="today"></span></label>
            </template>
            <label class="lg2-f lg2-w"><small>{{ tr('What happened') }}</small><span class="lg2-in"><span class="fa fa-commenting-o" aria-hidden="true"></span><input v-model="res.note" maxlength="1000"></span></label>
            <div class="lg2-note lg2-w">{{ tr('Saved as a Visit in the contact history; a promise is followed like any other promise to pay.') }}</div>
          </div>
          <div class="lg2-foot">
            <button type="button" class="lg2-btn" @click="rec = null">{{ tr('Cancel') }}</button>
            <button type="button" class="lg2-btn p" :disabled="!ready" @click="save"><span class="fa fa-check" aria-hidden="true"></span>{{ tr('Save the result') }}</button>
          </div>
        </div>
      </div>
    </Teleport>
  </div>
</template>

<script setup lang="ts">
import { computed, reactive, ref } from 'vue'
import { tr } from '@/shared/layout/language'
import { formatAmount } from '@/shared/format/money'
import { formatDate } from '@/shared/format/datetime'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { phase3Api, VISIT_OUTCOMES, type ColVisit } from '../api/phase3.api'
import { messageOf } from './collection'

const props = defineProps<{ visits: ColVisit[]; today: string; canRecord: boolean }>()
const emit = defineEmits<{ changed: [] }>()
type When = 'open' | 'today' | 'late' | 'done'
const WHEN: { key: When; label: string }[] = [{ key: 'open', label: 'To do' }, { key: 'today', label: 'Today' }, { key: 'late', label: 'Not done by their date' }, { key: 'done', label: 'Done' }]
const when = ref<When>('open')
const query = ref('')
const late = (v: ColVisit) => v.statusCode === 'PLANNED' && v.visitDate < props.today
const match = (v: ColVisit, w: When) => (w === 'open' ? v.statusCode === 'PLANNED' : w === 'today' ? v.statusCode === 'PLANNED' && v.visitDate === props.today
  : w === 'late' ? late(v) : v.statusCode === 'DONE')
const count = (w: When) => props.visits.filter((v) => match(v, w)).length
const shown = computed(() => {
  const q = query.value.trim().toLowerCase()
  return props.visits.filter((v) => match(v, when.value) && (!q || [v.loanNumber, v.clientName].some((x) => x.toLowerCase().includes(q))))
    .sort((a, b) => a.visitDate.localeCompare(b.visitDate))
})
const outcome = (c: string | null) => VISIT_OUTCOMES.find((o) => o.code === c)?.name ?? c ?? ''

const rec = ref<ColVisit | null>(null)
const res = reactive<{ outcomeCode: string; note: string; promiseAmount: number | null; promiseDate: string }>({ outcomeCode: '', note: '', promiseAmount: null, promiseDate: '' })
const isPromise = computed(() => !!VISIT_OUTCOMES.find((o) => o.code === res.outcomeCode)?.promise)
const ready = computed(() => !!res.outcomeCode && (!isPromise.value || ((res.promiseAmount ?? 0) > 0 && !!res.promiseDate)))
function open(v: ColVisit) { rec.value = v; Object.assign(res, { outcomeCode: '', note: '', promiseAmount: null, promiseDate: '' }) }
async function save() {
  if (!rec.value) return
  try {
    await phase3Api.recordVisit(rec.value.visitId, { outcomeCode: res.outcomeCode, note: res.note.trim() || null,
      promiseAmount: isPromise.value ? res.promiseAmount : null, promiseDate: isPromise.value ? res.promiseDate : null })
    rec.value = null
    showSuccess(tr('Visit recorded.'))
    emit('changed')
  } catch (e) { showError(messageOf(e)) }
}
</script>

<style scoped>
.vl-addr { max-width: 260px; white-space: normal; }
</style>
