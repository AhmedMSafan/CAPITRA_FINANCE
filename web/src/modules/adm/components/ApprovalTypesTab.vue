<template>
  <!-- the module's approvals (Ahmed, 19 Dec 2026, Preview 42e): needs approval, approver role, maker selects a specific approver; a change is saved at once -->
  <section class="c3-panel at">
    <div class="at-row at-h"><span>{{ tr('Approval') }}</span><span>{{ tr('Needs approval') }}</span><span>{{ tr('Approver role') }}</span><span>{{ tr('Maker selects a specific approver') }}</span><span></span></div>
    <div v-for="t in types" :key="t.typeCode" class="at-row">
      <div><b>{{ tr(t.name) }}</b><small v-if="t.description">{{ tr(t.description) }}</small>
        <small v-if="t.pendingBy" class="at-wait">{{ tr('Waiting for approval') }}: {{ t.pendingIsRequired ? tr('Yes') : tr('No') }} · {{ t.pendingApproverRole }} ·
          {{ tr('maker picks') }} {{ t.pendingIsMakerPicks ? tr('Yes') : tr('No') }} — {{ t.pendingReason }} ({{ t.pendingBy }})</small></div>
      <span><span class="at-chip" :class="{ no: !t.isRequired }">{{ t.isAlways ? tr('Always') : t.isRequired ? tr('Yes') : tr('No') }}</span></span>
      <span>{{ t.approverRole || '—' }}</span>
      <span><span class="at-chip" :class="{ no: !t.isMakerPicks }">{{ t.isMakerPicks ? tr('Yes') : tr('No') }}</span></span>
      <span class="at-acts">
        <template v-if="t.pendingBy && canEdit">
          <button type="button" class="fx-btn fx-btn--sm" :disabled="busy || !t.canApprovePending" :title="t.canApprovePending ? '' : tr('You asked for this change; another user must approve it.')" @click="decide(t, true)">{{ tr('Approve') }}</button>
          <button type="button" class="fx-btn fx-btn--sm" :disabled="busy" @click="decide(t, false)">{{ tr('Reject') }}</button>
        </template>
        <button v-else-if="canEdit" type="button" class="fx-btn fx-btn--sm" :disabled="busy" @click="open(t)"><span class="fa fa-pencil" aria-hidden="true"></span>{{ tr('Change') }}</button>
      </span>
    </div>
    <p class="at-note">{{ tr('The maker can never approve their own request. The approval goes to the Inbox of the approver role, or of the user the maker selects.') }}</p>
  </section>

  <Crm360Dialog v-model:visible="show" :title="tr('Change') + ': ' + tr(edit?.name ?? '')" :subtitle="tr('The change is saved at once')" icon="fa-check-square-o" :busy="busy" :width="560">
    <div v-if="edit" class="at-form">
      <div class="fs-group">{{ tr('Approval') }}</div>
      <label class="fc-field"><span>{{ tr('Needs approval') }}</span>
        <select v-model="form.isRequired" class="fx-select" :disabled="edit.isAlways"><option :value="true">{{ tr('Yes') }}</option><option :value="false">{{ tr('No') }}</option></select></label>
      <label class="fc-field"><span>{{ tr('Approver role') }}</span>
        <select v-model="form.approverRole" class="fx-select"><option v-for="r in roles" :key="r" :value="r">{{ r }}</option></select>
        <small>{{ tr('The approval goes to the Inbox of this role') }}</small></label>
      <label class="fc-field"><span>{{ tr('Maker selects a specific approver') }}</span>
        <select v-model="form.isMakerPicks" class="fx-select"><option :value="false">{{ tr('No: anyone with the approver role') }}</option><option :value="true">{{ tr('Yes: the maker selects one user of the approver role') }}</option></select></label>
    </div>
    <template #footer>
      <button type="button" class="fx-btn" :disabled="busy" @click="show = false">{{ tr('Cancel') }}</button>
      <button type="button" class="fx-btn fx-btn--primary at-send" :disabled="busy || !form.approverRole" @click="send">{{ tr('Save') }}</button>
    </template>
  </Crm360Dialog>
</template>

<script setup lang="ts">
import { onMounted, reactive, ref, watch } from 'vue'
import Crm360Dialog from '@/modules/crm/components/Crm360Dialog.vue'
import { approvalApi, type ApprovalType } from '@/modules/wfe/services/approvalService'
import { tr } from '@/shared/layout/language'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { hasPermission } from '@/shared/auth/session'

const props = defineProps<{ module: string; types: ApprovalType[] }>()
const emit = defineEmits<{ changed: [] }>()
const canEdit = hasPermission('ADM.SETTINGS.EDIT')
const roles = ref<string[]>([])
const busy = ref(false)
const show = ref(false)
const edit = ref<ApprovalType | null>(null)
const form = reactive({ isRequired: true, approverRole: '', isMakerPicks: false })
const msg = (e: unknown) => (e instanceof Error ? e.message : String(e))

onMounted(async () => { try { roles.value = await approvalApi.roles() } catch { roles.value = [] } })
watch(() => props.module, () => { show.value = false })

function open(t: ApprovalType) {
  edit.value = t
  Object.assign(form, { isRequired: t.isRequired, approverRole: t.approverRole, isMakerPicks: t.isMakerPicks })
  show.value = true
}
async function send() {
  if (!edit.value) return
  busy.value = true
  try {
    await approvalApi.changeType(edit.value.typeCode, { ...form, reason: null })
    showSuccess(tr('Saved.'))
    show.value = false
    emit('changed')
  } catch (e) { showError(msg(e)) } finally { busy.value = false }
}
async function decide(t: ApprovalType, approve: boolean) {
  busy.value = true
  try {
    await approvalApi.decideType(t.typeCode, approve)
    showSuccess(tr(approve ? 'Approved.' : 'Rejected.'))
    emit('changed')
  } catch (e) { showError(msg(e)) } finally { busy.value = false }
}
</script>

<style scoped>
.at { padding: 6px 18px 12px; }
.at-row { display: grid; grid-template-columns: minmax(0, 2.4fr) 0.9fr 1.3fr 1.2fr auto; gap: 14px; align-items: center; padding: 12px 0; border-bottom: 1px solid #eef1f4; }
.at-row b { font-weight: 600; color: #10223a; }
.at-row small { display: block; color: #5b6b7b; font-size: 12.5px; margin-top: 2px; }
.at-row small.at-wait { color: #b4560c; }
.at-h { color: #5b6b7b; font-size: 12.5px; padding: 8px 0; }
.at-chip { display: inline-block; padding: 2px 10px; border-radius: 12px; font-size: 12.5px; background: #e3f1f1; color: #0f6e6e; }
.at-chip.no { background: #eef1f4; color: #34495e; }
.at-acts { display: flex; gap: 6px; justify-content: flex-end; }
.at-note { margin: 10px 0 0; color: #5b6b7b; font-size: 12.5px; }
.at-form { display: grid; gap: 18px; }
.at-form .fs-group { margin-bottom: -4px; }
.at-send { background: #e87722; border-color: #e87722; color: #fff; font-weight: 500; }
.at-send:hover:not(:disabled) { background: #d0661a; border-color: #d0661a; }
</style>
