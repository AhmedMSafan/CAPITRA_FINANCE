<template>
  <!-- the finance's field visits (Collections Phase 3 B, 18 Dec 2026): a supervisor plans one (date, address, collector); the collector
       records the result from My visits on the worklist. -->
  <div>
    <div class="sx-head"><div class="sx-ic"><span class="fa fa-map-marker" aria-hidden="true"></span></div>
      <div><h3>{{ tr('Field visits') }}</h3><small>{{ tr('Planned by a supervisor; the collector records the result from My visits') }}</small></div>
      <span class="sx-sp"></span>
      <button v-if="canPlan" type="button" class="cl-btn cl-btn--pri" @click="plan = !plan"><span class="fa fa-plus" aria-hidden="true"></span>{{ tr('Plan a visit') }}</button>
    </div>
    <div v-if="plan" class="lg2-body cv-plan">
      <label class="lg2-f"><small>{{ tr('Visit date') }} <b>*</b></small><span class="lg2-in"><span class="fa fa-calendar" aria-hidden="true"></span><input v-model="f.visitDate" type="date" :min="today"></span></label>
      <label class="lg2-f"><small>{{ tr('Collector') }} <b>*</b></small><span class="lg2-in"><span class="fa fa-user" aria-hidden="true"></span>
        <select v-model="f.collector"><option value="">—</option><option v-for="x in collectors" :key="x.userName" :value="x.userName">{{ x.name }}</option></select></span></label>
      <label class="lg2-f lg2-w"><small>{{ tr('Address') }} <b>*</b></small><span class="lg2-in"><span class="fa fa-home" aria-hidden="true"></span><input v-model="f.address" maxlength="300"></span></label>
      <label class="lg2-f lg2-w"><small>{{ tr('Note for the collector') }}</small><span class="lg2-in"><span class="fa fa-commenting-o" aria-hidden="true"></span><input v-model="f.note" maxlength="500"></span></label>
      <div class="lg2-w cv-btns"><button type="button" class="lg2-btn" @click="plan = false">{{ tr('Cancel') }}</button>
        <button type="button" class="lg2-btn p" :disabled="!ready" @click="save"><span class="fa fa-check" aria-hidden="true"></span>{{ tr('Plan the visit') }}</button></div>
    </div>
    <table class="cl-t cs-t">
      <thead><tr><th>{{ tr('Visit date') }}</th><th>{{ tr('Collector') }}</th><th>{{ tr('Address') }}</th><th>{{ tr('Result') }}</th></tr></thead>
      <tbody>
        <tr v-for="v in visits" :key="v.visitId">
          <td><b :class="{ 'lg2-red': v.statusCode === 'PLANNED' && v.visitDate < today }">{{ formatDate(v.visitDate) }}</b></td>
          <td>{{ v.collectorName }}<div class="cl-sub">{{ tr('planned by') }} {{ v.plannedByName }}</div></td>
          <td>{{ v.address }}<div v-if="v.note" class="cl-sub">{{ v.note }}</div></td>
          <td><template v-if="v.statusCode === 'DONE'"><span class="cl-b cl-sp">{{ tr(outcome(v.outcomeCode)) }}</span><div v-if="v.resultNote" class="cl-sub">{{ v.resultNote }}</div></template>
            <span v-else class="cl-b" :class="v.visitDate < today ? 'cl-pb' : 'cl-po'">{{ tr(v.visitDate < today ? 'Not done' : 'Planned') }}</span></td>
        </tr>
        <tr v-if="!visits.length"><td colspan="4" class="cl-empty">{{ tr('No visits yet') }}</td></tr>
      </tbody>
    </table>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue'
import { tr } from '@/shared/layout/language'
import { formatDate } from '@/shared/format/datetime'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { phase3Api, VISIT_OUTCOMES, type ColVisit } from '../api/phase3.api'
import { messageOf } from './collection'

const props = defineProps<{ loanId: number; today: string; address: string | null; collector: string | null; collectors: { userName: string; name: string }[]; canPlan: boolean }>()
const visits = ref<ColVisit[]>([])
const plan = ref(false)
const f = reactive({ visitDate: '', collector: props.collector ?? '', address: props.address ?? '', note: '' })
const ready = computed(() => !!f.visitDate && !!f.collector && !!f.address.trim())
const outcome = (c: string | null) => VISIT_OUTCOMES.find((o) => o.code === c)?.name ?? c ?? ''
async function load() { try { visits.value = await phase3Api.visitsOf(props.loanId) } catch (e) { showError(messageOf(e)) } }
async function save() {
  try {
    await phase3Api.planVisit(props.loanId, { visitDate: f.visitDate, collector: f.collector, address: f.address.trim(), note: f.note.trim() || null })
    plan.value = false
    showSuccess(tr('Visit planned.'))
    await load()
  } catch (e) { showError(messageOf(e)) }
}
onMounted(load)
</script>

<style scoped>
.cv-plan { border-top: 1px solid #e3e8ec; border-bottom: 1px solid #e3e8ec; background: #fbfcfd; }
.cv-btns { display: flex; justify-content: flex-end; gap: 10px; }
</style>
