<template>
  <!-- App 100 (FINOVA launcher) page 920 "My Inbox", region "FINOVA Workflow Inbox": the same markup, CSS and script behaviour,
       fed from this app's inbox API. -->
  <div class="fx" id="fxInbox">
    <div class="fx-head">
      <div>
        <h1>{{ tr('My Inbox') }}</h1>
        <p>{{ tr('Tasks for your roles. Overdue tasks are listed first.') }}</p>
      </div>
      <div class="fx-actions">
        <button type="button" class="fx-btn" @click="openWorkflowManual(7)"><span class="fa fa-question-circle" aria-hidden="true"></span>{{ tr('Help') }}</button>
        <RouterLink class="fx-btn" :to="{ name: 'workflow-out-of-office' }"><span class="fa fa-plane" aria-hidden="true"></span>{{ tr('Out of office') }}</RouterLink>
        <button type="button" class="fx-btn" @click="load"><span class="fa fa-refresh" aria-hidden="true"></span>{{ tr('Refresh') }}</button>
        <button type="button" class="fx-btn fx-btn--teal" :disabled="!selected.length || busy" @click="claim(selected)">
          <span class="fa fa-hand-grab-o" aria-hidden="true"></span>{{ tr('Claim selected') }} (<span>{{ selected.length }}</span>)
        </button>
      </div>
    </div>

    <!-- the result of a claim, as a notice region: what happened, which tasks, and the next step -->
    <section v-if="notice" class="ib-note" :class="{ 'is-bad': notice.bad }" role="status" aria-live="polite">
      <span class="ib-note-ic" aria-hidden="true"><span class="fa" :class="notice.bad ? 'fa-exclamation' : 'fa-hand-grab-o'"></span></span>
      <div class="ib-note-body">
        <b>{{ notice.title }}</b>
        <span>{{ notice.detail }}</span>
        <ul v-if="notice.failed.length" class="ib-note-list"><li v-for="f in notice.failed" :key="f">{{ f }}</li></ul>
      </div>
      <button v-if="notice.open" type="button" class="fx-btn fx-btn--teal fx-btn--sm" :disabled="busy" @click="open(notice.open)">
        <span class="fa fa-play" aria-hidden="true"></span>{{ tr('Open task') }}
      </button>
      <button type="button" class="ib-note-x" :aria-label="tr('Close')" @click="notice = null"><span class="fa fa-times" aria-hidden="true"></span></button>
    </section>

    <!-- whom the user covers today: their tasks are listed here too -->
    <section v-if="covering.length" class="ib-cover" role="status">
      <span class="fa fa-plane" aria-hidden="true"></span>
      <span>
        {{ tr('You are covering for') }}
        <template v-for="(c, i) in covering" :key="c.userName + (c.workflowCode || '')">
          <b>{{ c.fullName || c.userName }}</b> ({{ c.workflowCode || tr('all workflows') }}, {{ tr('until') }} {{ day(c.toDate) }})<template v-if="i < covering.length - 1">, </template>
        </template>.
        {{ tr('Their tasks are listed here with a "For" tag. Claim one to work it; a task they had claimed is taken over.') }}
      </span>
    </section>

    <!-- the inbox at a glance (Ahmed, 28 Nov 2026): count tiles filter the list; one search; workflow chips -->
    <!-- the views as tabs (Ahmed, 19 Dec 2026): Open to me (the default: every task not on my desk, a covered colleague's included),
         Claimed by me, Overdue, Done; "All tasks" removed the same day -->
    <div class="ib-tabs" role="tablist">
      <!-- approval tasks in a tab of their own, set apart at the end (Ahmed, 21 Dec 2026) -->
      <button v-for="v in views" :key="v.key" type="button" role="tab" class="ib-tab" :class="{ 'ib-tab--ap': v.key === 'approval' }" :aria-selected="view === v.key" @click="view = v.key">
        {{ tr(v.label) }}<em :class="{ bad: v.key === 'overdue' && v.count > 0 }">{{ v.count }}</em>
      </button>
    </div>
    <div class="ib-bar">
      <input v-model="search" class="fx-search" type="search" :placeholder="tr('Search by reference, customer or step')" :aria-label="tr('Search tasks')">
      <div v-if="view !== 'approval'" class="ib-wf" role="group" :aria-label="tr('Workflow')">
        <button type="button" :class="{ on: !workflow }" @click="workflow = ''">{{ tr('All') }} {{ rows.length }}</button>
        <button v-for="w in workflows" :key="w.code" type="button" :class="{ on: workflow === w.code }" @click="workflow = w.code">
          {{ w.name }} {{ rows.filter((r) => r.t.workflowCode === w.code).length }}</button>
      </div>
    </div>
    <div class="fx-card">
      <div class="fx-table-wrap">
        <table class="fx-table">
          <thead>
            <tr>
              <th style="width:34px"><input type="checkbox" class="fx-check" aria-label="Select all unclaimed tasks" :checked="allChecked" @change="selectAll(($event.target as HTMLInputElement).checked)"></th>
              <th>{{ tr('Reference') }}</th><th>{{ tr('Customer') }}</th><th>{{ tr('Step') }}</th><th class="fx-r">{{ tr('Amount') }}</th>
              <th>{{ tr('Received') }}</th><th>{{ tr('Due') }}</th><th>{{ tr('Claimed by') }}</th><th></th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="r in shown" :key="r.t.inboxId" :class="{ 'ib-od': r.rank === 0 }">
              <td><input v-if="r.claimable && view !== 'approval'" v-model="selected" type="checkbox" class="fx-check" :value="r.t.inboxId" :aria-label="`Select ${r.ref}`"></td>
              <td>
                <!-- the reference: an approval opens its screen; my task opens its working screen; any other shows its details -->
                <RouterLink v-if="view === 'approval'" :to="taskLink(r.t)"><b>{{ r.t.entityRef || r.t.subject || r.ref }}</b></RouterLink>
                <a v-else href="#" @click.prevent="r.t.isClaimedByMe && view !== 'done' ? open(r.t) : showInfo(r.t)"><b>{{ r.t.entityRef || r.t.subject || r.ref }}</b></a>
                <span v-if="r.t.workflowName" class="ib-wtag">{{ r.t.workflowName }}</span>
                <span v-if="r.t.onBehalfOf" class="ib-for">{{ tr('For') }} {{ r.t.onBehalfOf }}</span>
              </td>
              <td>{{ r.t.clientName || '—' }}<span v-if="r.t.clientNumber" class="fx-cell-sub">{{ r.t.clientNumber }}</span></td>
              <td v-if="view === 'approval'">
                <!-- what the approver approves (22 Dec 2026): the change, then who asked -->
                <span class="ib-step">{{ r.t.stepName || r.t.stepCode || '-' }}</span>
                <span v-if="summary[r.t.inboxId]?.what" class="ib-what">{{ summary[r.t.inboxId]!.what }}</span>
                <span v-if="summary[r.t.inboxId]" class="fx-cell-sub">{{ tr('Asked by') }} {{ summary[r.t.inboxId]!.by }}</span></td>
              <td v-else><span class="ib-step">{{ r.t.stepName || r.t.stepCode || '-' }}</span><span class="fx-cell-sub">{{ tr(roleName(r.t.assignedRole)) || r.t.assignedUserName || r.t.assignedGroup }}</span></td>
              <td class="fx-r">{{ full(r.t.amount, r.t.currencyCode) }}</td>
              <td>{{ received(r.t.createdOn) }}<span class="fx-cell-sub">{{ age(r.t.createdOn) }}</span></td>
              <td>
                <span class="fx-chip" :class="r.slaClass" :title="r.t.dueDate ? tr('Due') + ' ' + dueLabel(new Date(r.t.dueDate)) : ''">{{ r.sla }}</span>
                <span v-if="r.t.escalatedFrom" class="fx-chip fx-chip--esc" :title="tr('Escalated from') + ' ' + r.t.escalatedFrom">{{ tr('Escalated') }}</span>
              </td>
              <td><b v-if="r.t.isClaimedByMe" class="ib-me">{{ tr('You') }}</b><template v-else>{{ r.t.claimedByName || r.t.claimedBy || '—' }}</template></td>
              <td class="fx-r">
                <!-- the task page is merged into the Inbox (Ahmed, 2 Jan 2027): Info shows its details here; Claim, then Open the working screen -->
                <button v-if="view !== 'approval'" type="button" class="fx-btn fx-btn--sm ib-gap" :title="tr('Task details')" :aria-label="tr('Task details')" @click="showInfo(r.t)">
                  <span class="fa fa-info-circle" aria-hidden="true"></span>{{ tr('Info') }}</button>
                <template v-if="view === 'done'"></template>
                <!-- an approval task: Approve or Reject on the line (Ahmed, 21 Dec 2026) -->
                <template v-else-if="view === 'approval'">
                  <RouterLink class="fx-btn fx-btn--sm ib-gap" :to="taskLink(r.t)">{{ tr('Details') }}</RouterLink>
                  <button type="button" class="fx-btn fx-btn--sm" :disabled="busy" @click="openReject(r.t)">{{ tr('Reject') }}</button>
                  <button type="button" class="fx-btn fx-btn--sm ib-approve" :disabled="busy" @click="approve(r.t)">{{ tr('Approve') }}</button>
                </template>
                <template v-else-if="r.claimable">
                  <button type="button" class="fx-btn fx-btn--teal fx-btn--sm" :disabled="busy" @click="claim([r.t.inboxId])">{{ r.t.claimedBy ? tr('Take over') : tr('Claim') }}</button>
                </template>
                <template v-else-if="r.t.isClaimedByMe">
                  <button type="button" class="fx-btn fx-btn--sm ib-gap" :disabled="busy" :title="tr('Give the task back to the shared list')" @click="release(r.t)">{{ tr('Release') }}</button>
                  <button type="button" class="fx-btn fx-btn--teal fx-btn--sm" :disabled="busy" @click="open(r.t)">{{ tr('Open') }} ›</button>
                </template>
              </td>
            </tr>
          </tbody>
        </table>
      </div>
      <div v-if="!shown.length" class="fx-empty"><span class="fa fa-inbox" aria-hidden="true"></span>{{ tr('No tasks match these filters.') }}</div>
    </div>

    <!-- a task's details (the former task page, 2 Jan 2027) -->
    <Crm360Dialog v-model:visible="infoOpen" :title="info ? info.stepName || info.stepCode || tr('Task') : ''" :subtitle="info ? [info.workflowName, info.entityRef].filter(Boolean).join(' · ') : ''"
                  icon="fa-info-circle" :width="760">
      <template v-if="info">
        <dl class="ib-info">
          <dt>{{ tr('Reference') }}</dt><dd>{{ info.entityRef || info.subject || '#' + info.taskId }}</dd>
          <dt>{{ tr('Customer') }}</dt><dd>{{ info.clientName || '—' }}<template v-if="info.clientNumber"> · {{ info.clientNumber }}</template></dd>
          <dt>{{ tr('Amount') }}</dt><dd>{{ full(info.amount, info.currencyCode) }}</dd>
          <dt>{{ tr('Module') }}</dt><dd>{{ info.moduleCode || '—' }}</dd>
          <dt>{{ tr('Received') }}</dt><dd>{{ received(info.createdOn) }} <span class="fx-cell-sub">{{ age(info.createdOn) }}</span></dd>
          <dt>{{ tr('Priority') }}</dt><dd>{{ tr(info.priority || 'NORMAL') }}</dd>
          <dt>{{ tr('Due') }}</dt><dd>{{ info.dueDate ? dueLabel(new Date(info.dueDate)) : '—' }}</dd>
          <dt>{{ tr('Assigned to') }}</dt><dd>{{ tr(roleName(info.assignedRole)) || info.assignedUserName || info.assignedTo || '—' }}</dd>
          <dt>{{ tr('Claimed by') }}</dt><dd>{{ info.isClaimedByMe ? tr('You') : info.claimedByName || info.claimedBy || '—' }}</dd>
          <template v-if="info.escalatedFrom"><dt>{{ tr('Escalated from') }}</dt><dd>{{ info.escalatedFrom }}</dd></template>
          <template v-if="info.completedOn"><dt>{{ tr('Completed') }}</dt><dd>{{ received(info.completedOn) }}<template v-if="info.outcome"> · {{ tr(info.outcome) }}</template></dd></template>
        </dl>
        <p v-if="info.instructions" class="ib-info-note"><span class="fa fa-info-circle" aria-hidden="true"></span> {{ info.instructions }}</p>
        <h4 class="ib-info-h">{{ tr('Workflow data') }}</h4>
        <div v-if="infoData === undefined" class="fx-cell-sub">{{ tr('Loading...') }}</div>
        <div v-else-if="infoData && (infoData.fields.length || infoData.other.length)" class="ib-info-data">
          <div v-for="f in [...infoData.fields, ...infoData.other]" :key="f.name"><small>{{ f.label || f.name }}</small><b>{{ f.value || '—' }}</b></div>
        </div>
        <div v-else class="fx-cell-sub">{{ tr('No workflow data.') }}</div>
      </template>
      <template #footer>
        <button type="button" class="fx-btn" @click="infoOpen = false">{{ tr('Close') }}</button>
        <button v-if="info && info.isClaimedByMe && !info.completedOn" type="button" class="fx-btn fx-btn--teal" :disabled="busy" @click="open(info)">{{ tr('Open') }} ›</button>
      </template>
    </Crm360Dialog>

    <Crm360Dialog v-model:visible="rejecting" :title="tr('Reject')" :subtitle="rejectTask ? rejectTask.subject || rejectTask.entityRef || '' : ''" icon="fa-times" :busy="busy" :width="520">
      <label class="fc-field ib-why"><span>{{ tr('Why') }}<b> *</b></span><textarea v-model="rejectWhy" class="fx-search" rows="3"></textarea></label>
      <template #footer>
        <button type="button" class="fx-btn" :disabled="busy" @click="rejecting = false">{{ tr('Cancel') }}</button>
        <button type="button" class="fx-btn fx-btn--primary" :disabled="busy || !rejectWhy.trim()" @click="reject">{{ tr('Reject') }}</button>
      </template>
    </Crm360Dialog>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
// the dialog shell (Info, Reject) is styled there
import '@/modules/fct/pages/factoring.css'
import { openWorkflowManual } from '../utils/manual'
import { computed, onMounted, ref, watch } from 'vue'
import type { WorkflowInboxTask } from '../models/workflow'
import { workflowService, type WorkflowInstanceData } from '../services/workflowService'
import { taskTarget } from '../utils/taskTarget'
import { outOfOfficeApi, type CoverInfo } from '../services/outOfOfficeService'
import { tr } from '@/shared/layout/language'
import { useRouter } from 'vue-router'
import Crm360Dialog from '@/modules/crm/components/Crm360Dialog.vue'
import { approvalApi, roleName } from '../services/approvalService'
import { askConfirm, showError, showSuccess } from '@/shared/feedback/feedback'


type View = 'mine' | 'unclaimed' | 'overdue' | 'done' | 'approval'
const isApproval = (t: WorkflowInboxTask) => t.workflowCode === 'APPROVAL'

const tasks = ref<WorkflowInboxTask[]>([])
const doneTasks = ref<WorkflowInboxTask[]>([])
const covering = ref<CoverInfo[]>([])
function day(d: string) { return new Date(d + 'T00:00:00').toLocaleDateString('en-GB', { day: '2-digit', month: 'short', year: 'numeric' }) }
const view = ref<View>('unclaimed')
const search = ref('')
const workflow = ref('')
const selected = ref<number[]>([])
const busy = ref(false)
type Notice = { bad: boolean; title: string; detail: string; failed: string[]; open?: WorkflowInboxTask }
const notice = ref<Notice | null>(null)

const DAY = 86400000
// the page's warning window: a task is "Due soon" within two days of its due date
const WARNING_DAYS = 2

/** The amount in full with its currency (EGP 90,000.00). */
function full(n?: number | null, ccy?: string | null) {
  if (n == null) return '—'
  return `${ccy ? ccy + ' ' : ''}${n.toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 })}`
}
function received(v?: string | null) {
  if (!v) return '—'
  return new Date(v).toLocaleString('en-GB', { day: '2-digit', month: 'short', hour: '2-digit', minute: '2-digit' })
}
function age(v?: string | null) {
  if (!v) return ''
  const ms = Date.now() - new Date(v).getTime()
  return ms >= DAY ? `${Math.floor(ms / DAY)} d ${tr('ago')}` : `${Math.max(1, Math.floor(ms / 3600000))} h ${tr('ago')}`
}
function dueLabel(d: Date) {
  const mon = d.toLocaleString('en-US', { month: 'short' }).toUpperCase()
  const p = (v: number) => String(v).padStart(2, '0')
  return `${p(d.getDate())}-${mon} ${p(d.getHours())}:${p(d.getMinutes())}`
}

// the normal tasks; approval tasks have their own tab
const allRows = computed(() => toRows(tasks.value))
const rows = computed(() => allRows.value.filter((r) => !isApproval(r.t)))
const approvalRows = computed(() => allRows.value.filter((r) => isApproval(r.t)))
// the Done tab: the tasks I completed, newest first
const doneRows = computed(() => toRows(doneTasks.value).map((r) => ({ ...r, rank: 2, claimable: false, unclaimed: false,
  sla: r.t.completedOn ? `${tr('Done')} ${received(r.t.completedOn)}` : tr('Done'), slaClass: '' }))
  .sort((a, b) => (b.t.completedOn ?? '').localeCompare(a.t.completedOn ?? '')))
function toRows(list: WorkflowInboxTask[]) {
  const now = Date.now()
  return list.map((t) => {
    const due = t.dueDate ? new Date(t.dueDate) : null
    const open = (t.status || '').toUpperCase() === 'OPEN'
    const overdue = !!due && due.getTime() < now
    // "due soon" starts at the step's reminder time when it has one, else two days before the due date
    const soonFrom = t.remindAt ? new Date(t.remindAt).getTime() : due ? due.getTime() - WARNING_DAYS * DAY : Infinity
    const rank = overdue ? 0 : due && now >= soonFrom ? 1 : 2
    let sla = tr('No due date')
    let slaClass = ''
    if (overdue) {
      const late = now - due.getTime()
      sla = `${tr('Overdue')} ${late >= DAY ? Math.floor(late / DAY) + 'd' : Math.max(1, Math.floor(late / 3600000)) + 'h'}`
      slaClass = 'fx-chip--bad'
    }
    else if (rank === 1) { sla = tr('Due soon'); slaClass = 'fx-chip--warn' }
    else if (due) sla = dueLabel(due)
    const actions = (t.allowedActions || 'CLAIM').toUpperCase()
    return {
      t, rank, sla, slaClass,
      ref: `#${t.taskId}`,
      unclaimed: !t.claimedBy && open,
      // a task the away user had claimed can be taken over by their delegate
      claimable: ((!t.claimedBy && open) || (!!t.onBehalfOf && !!t.claimedBy && !t.isClaimedByMe)) && actions.includes('CLAIM'),
      due: due ? due.getTime() : Number.MAX_SAFE_INTEGER,
      search: [`#${t.taskId}`, t.moduleCode, t.subject, t.entityRef, t.clientName, t.stepName].join(' ').toUpperCase()
    }
  }).sort((a, b) => a.rank - b.rank || a.due - b.due || b.t.createdOn.localeCompare(a.t.createdOn) || b.t.taskId - a.t.taskId)
}

const views = computed(() => [
  { key: 'unclaimed' as View, label: 'Open to me', count: rows.value.filter((r) => !r.t.isClaimedByMe).length },
  { key: 'mine' as View, label: 'Claimed by me', count: rows.value.filter((r) => r.t.isClaimedByMe).length },
  { key: 'overdue' as View, label: 'Overdue', count: rows.value.filter((r) => r.rank === 0).length },
  { key: 'done' as View, label: 'Done', count: doneTasks.value.length },
  { key: 'approval' as View, label: 'Approval tasks', count: approvalRows.value.length }
])

const workflows = computed(() => {
  const m = new Map<string, string>()
  for (const t of tasks.value) if (t.workflowCode && !isApproval(t)) m.set(t.workflowCode, t.workflowName || t.workflowCode)
  return [...m].map(([code, name]) => ({ code, name })).sort((a, b) => a.name.localeCompare(b.name))
})

const shown = computed(() => {
  const q = search.value.trim().toUpperCase()
  if (view.value === 'approval') return approvalRows.value.filter((r) => (!q || r.search.includes(q)) && (!workflow.value || r.t.workflowCode === workflow.value))
  if (view.value === 'done') return doneRows.value.filter((r) => (!q || r.search.includes(q)) && (!workflow.value || r.t.workflowCode === workflow.value))
  return rows.value.filter((r) =>
    (!q || r.search.includes(q)) &&
    (!workflow.value || r.t.workflowCode === workflow.value) &&
    ((view.value === 'mine' && r.t.isClaimedByMe) || (view.value === 'unclaimed' && !r.t.isClaimedByMe) || (view.value === 'overdue' && r.rank === 0)))
})

// a filter change unticks the rows it hides, as the APEX script does
watch(shown, (s) => { const ids = new Set(s.map((r) => r.t.inboxId)); selected.value = selected.value.filter((id) => ids.has(id)) })

const claimableShown = computed(() => shown.value.filter((r) => r.claimable).map((r) => r.t.inboxId))
const allChecked = computed(() => claimableShown.value.length > 0 && claimableShown.value.every((id) => selected.value.includes(id)))
function selectAll(on: boolean) { selected.value = on ? [...claimableShown.value] : [] }

function taskLink(t: WorkflowInboxTask) {
  // a generic approval opens its approval screen in one click (Ahmed, 19 Dec 2026)
  if (t.workflowCode === 'APPROVAL') return { name: 'workflow-approval', params: { inboxId: t.inboxId } }
  return { name: 'workflow-task', params: { inboxId: t.inboxId } }
}

async function claim(ids: number[]) {
  if (!ids.length) return
  busy.value = true
  const failed: string[] = []
  const done: WorkflowInboxTask[] = []
  for (const id of ids) {
    const t = tasks.value.find((x) => x.inboxId === id)
    try { await workflowService.claim(id); if (t) done.push(t) } catch (e) {
      failed.push(`#${t?.taskId ?? id} ${t?.subject || t?.stepName || ''}: ${e instanceof Error ? e.message : 'error'}`)
    }
  }
  busy.value = false
  await load()
  // a successful claim shows in the Status column; only failures need a notice
  if (!failed.length) return
  const name = (t: WorkflowInboxTask) => `${t.subject || t.stepName || ''} #${t.taskId}${t.entityRef ? ' · ' + t.entityRef : ''}`
  notice.value = {
    bad: done.length === 0,
    title: done.length === 0 ? tr('The task could not be claimed') : done.length === 1 ? tr('Task claimed') : `${done.length} ${tr('tasks claimed')}`,
    detail: done.length === 1 ? `${name(done[0]!)} ${tr('is now assigned to you. Open it to start work.')}`
      : done.length > 1 ? tr('They are now assigned to you and listed under Claimed by me.')
      : tr('Nothing was claimed.'),
    failed,
    open: done.length === 1 ? done[0] : undefined
  }
}

// Approve or Reject on the line (Ahmed, 21 Dec 2026); a type that needs the approval document opens the approval page to attach it
const router = useRouter()
const err = (e: unknown) => (e instanceof Error ? e.message : String(e))
async function approve(t: WorkflowInboxTask) {
  busy.value = true
  try {
    const a = await approvalApi.screen(t.inboxId)
    if (a.isDocumentNeeded && !a.documentName) { await router.push(taskLink(t)); return }
    if (!await askConfirm(`${tr('Approve')}: ${a.title}?`, { ok: tr('Approve') })) return
    showSuccess(tr((await approvalApi.decide(t.inboxId, true, null)).message))
    await load()
  } catch (e) { showError(err(e)) } finally { busy.value = false }
}
// the change and who asked, for each approval task on the tab (22 Dec 2026): taken from its approval screen
const summary = ref<Record<number, { what: string; by: string }>>({})
function whatOf(a: Awaited<ReturnType<typeof approvalApi.screen>>): string {
  const c = a.detail.changes
  if (c.length) return c.slice(0, 2).join(' · ') + (c.length > 2 ? ` · +${c.length - 2} ${tr('more')}` : '')
  return a.detail.facts.slice(0, 3).map((f) => `${tr(f.label)}: ${f.value}`).join(' · ')
}
async function loadSummaries() {
  const ids = approvalRows.value.map((r) => r.t.inboxId).filter((id) => !summary.value[id]).slice(0, 50)
  const got = await Promise.allSettled(ids.map((id) => approvalApi.screen(id)))
  const next = { ...summary.value }
  got.forEach((g, i) => {
    if (g.status !== 'fulfilled') return
    const a = g.value
    next[ids[i]!] = { what: whatOf(a), by: `${a.maker} · ${received(a.askedAt)}` }
  })
  summary.value = next
}
const rejecting = ref(false)
const rejectTask = ref<WorkflowInboxTask | null>(null)
const rejectWhy = ref('')
function openReject(t: WorkflowInboxTask) { rejectTask.value = t; rejectWhy.value = ''; rejecting.value = true }
async function reject() {
  if (!rejectTask.value || !rejectWhy.value.trim()) return
  busy.value = true
  try {
    showSuccess(tr((await approvalApi.decide(rejectTask.value.inboxId, false, rejectWhy.value.trim())).message))
    rejecting.value = false
    await load()
  } catch (e) { showError(err(e)) } finally { busy.value = false }
}

// Open (2 Jan 2027): my task's working screen, started the first time; a step without a screen of its own (a designer form step)
// still opens the task page, where its form is
async function open(t: WorkflowInboxTask) {
  busy.value = true
  try {
    const task = (t.status || '').toUpperCase() === 'CLAIMED' && t.route ? await workflowService.start(t.inboxId) : t
    await router.push(taskTarget(task) ?? taskLink(t))
  } catch (e) { showError(err(e)) } finally { busy.value = false }
}
// Info: the task's details and its workflow data, in a window
const infoOpen = ref(false)
const info = ref<WorkflowInboxTask | null>(null)
const infoData = ref<WorkflowInstanceData | null | undefined>(undefined)
function showInfo(t: WorkflowInboxTask) {
  info.value = t
  infoData.value = undefined
  infoOpen.value = true
  workflowService.getTaskData(t.inboxId).then((d) => (infoData.value = d)).catch(() => (infoData.value = null))
}

async function release(t: WorkflowInboxTask) {
  busy.value = true
  try {
    await workflowService.release(t.inboxId)
    await load()
  } catch (e) {
    notice.value = { bad: true, title: tr('The task could not be released'), detail: e instanceof Error ? e.message : '', failed: [] }
  } finally {
    busy.value = false
  }
}

async function load() {
  selected.value = []
  notice.value = null
  try {
    tasks.value = await workflowService.getMyInbox()
    // Open to me empty but tasks on my desk (on opening, or after claiming the last one): show Claimed by me (Ahmed, 20 Dec 2026)
    if (view.value === 'unclaimed' && !rows.value.some((r) => !r.t.isClaimedByMe) && rows.value.some((r) => r.t.isClaimedByMe)) view.value = 'mine'
    // nothing normal to work but approvals waiting: show Approval tasks
    if (view.value === 'unclaimed' && !rows.value.length && approvalRows.value.length) view.value = 'approval'
    void loadSummaries()
    workflowService.getMyDone().then((x) => (doneTasks.value = x)).catch(() => (doneTasks.value = []))
    outOfOfficeApi.covering().then((x) => (covering.value = x)).catch(() => (covering.value = []))
  } catch (e) {
    notice.value = { bad: true, title: tr('Unable to load the inbox'), detail: e instanceof Error ? e.message : '', failed: [] }
  }
}

onMounted(load)
</script>

<style scoped>
.ib-cover { display: flex; gap: 10px; align-items: flex-start; margin: 0 0 12px; padding: 10px 14px; border: 1px solid #f5c79f; border-radius: 10px; background: #fff4ea; color: #7a3d0a; font-size: 13px; line-height: 1.5; }
.ib-cover > .fa { color: #E87722; margin-top: 3px; }
.ib-for { display: inline-block; margin-top: 3px; padding: 1px 8px; border-radius: 999px; background: #fff0e3; color: #b5530d; font-size: 11px; font-weight: 700; }
.ib-claim { display: inline-flex; align-items: center; gap: 6px; padding: 3px 10px; border-radius: 999px; font-size: 12px; font-weight: 700; }
.ib-claim.is-claimed { background: #FDEFE3; color: #C25E12; }
.ib-claim.is-open { background: #EEF2F4; color: #5F7787; }
.fx-chip--ok { background: var(--fin-ok-50); color: var(--fin-ok); }
.fx-chip--bad { background: var(--fin-bad-50); color: var(--fin-bad); }
/* the claim notice: a white region with a teal accent (red when nothing was claimed) */
.ib-note { display: flex; align-items: center; gap: 14px; margin-block-end: 14px; padding: 14px 16px; border-radius: 14px; background: #FFF8F1;
  border: 1px solid #F6DCC4; border-inline-start: 4px solid #E87722; box-shadow: 0 8px 22px -16px rgba(11, 37, 51, .35); animation: ib-in .2s ease-out; }
.ib-note.is-bad { border-color: #F3C9C4; border-inline-start-color: #C43325; background: #FFF6F5; }
.ib-note-ic { flex: 0 0 auto; width: 38px; height: 38px; border-radius: 50%; display: grid; place-items: center; background: #E87722; color: #fff; font-size: 15px; }
.ib-note.is-bad .ib-note-ic { background: #FDECEA; color: #C43325; }
.ib-note-body { flex: 1; min-width: 0; display: flex; flex-direction: column; gap: 2px; }
.ib-note-body b { font-size: 14.5px; font-weight: 700; color: #0B2533; }
.ib-note-body > span { font-size: 13px; color: #5F7787; }
.ib-note-list { margin: 6px 0 0; padding-inline-start: 18px; font-size: 12.5px; color: #C43325; }
.ib-note .fx-btn .fa { margin-inline-end: 6px; }
.ib-note-x { flex: 0 0 auto; width: 30px; height: 30px; border: 0; border-radius: 8px; background: transparent; color: #8AA0AB; cursor: pointer; }
.ib-note-x:hover { background: #F2F6F7; color: #0B2533; }
@keyframes ib-in { from { opacity: 0; transform: translateY(-4px); } to { opacity: 1; transform: none; } }
.fx-chip--esc { margin-inline-start: 4px; background: #E6F2F2; color: #00636D; }
.ib-tiles { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 12px; margin-bottom: 12px; }
.ib-tile { text-align: start; padding: 12px 16px; border: 1px solid #e3e8ec; border-radius: 10px; background: #fff; cursor: pointer; }
.ib-tile small { display: block; font-size: 12.5px; color: #34495a; }
.ib-tile b { font-size: 24px; color: #1d2b36; }
.ib-tile.on { border: 2px solid var(--fin-teal-600, #0f7c86); background: #f2fafa; }
.ib-tile.bad b { color: #c0392b; }
.ib-bar { display: flex; flex-wrap: wrap; gap: 10px; align-items: center; margin-bottom: 12px; }
.ib-bar .fx-search { flex: 1; min-width: 260px; }
.ib-wf { display: flex; flex-wrap: wrap; gap: 6px; }
.ib-wf button { padding: 6px 12px; border: 1px solid #cfd8de; border-radius: 999px; background: #fff; color: #1d2b36; font-size: 13px; cursor: pointer; }
.ib-wf button.on { background: var(--fin-teal-600, #0f7c86); border-color: var(--fin-teal-600, #0f7c86); color: #fff; }
.ib-wtag { display: inline-block; margin-inline-start: 6px; padding: 1px 8px; border-radius: 999px; background: #e6f3f4; color: #0b5c64; font-size: 11px; font-weight: 700; }
.ib-step { display: inline-block; padding: 2px 10px; border-radius: 999px; background: #eef6f7; color: #0b5c64; font-weight: 600; font-size: 13px; }
.ib-me { color: #0b5c64; }
tr.ib-od td:first-child { box-shadow: inset 3px 0 #c0392b; }
@media (max-width: 900px) { .ib-tiles { grid-template-columns: repeat(2, minmax(0, 1fr)); } }
/* the Inbox views as tabs (Ahmed, 19 Dec 2026): a thin border, one rounded corner, grey that is darker on the open tab */
.ib-tabs { display: flex; flex-wrap: wrap; gap: 6px; margin: 4px 0 12px; border-block-end: 1px solid #d5dde5; }
.ib-tab { display: inline-flex; align-items: center; gap: 8px; padding: 9px 16px; margin-block-end: -1px; border: 1px solid #d5dde5; border-block-end: 0;
  border-start-start-radius: 10px; background: #f1f3f5; color: #34495e; font: inherit; font-size: 14px; font-weight: 500; cursor: pointer; }
.ib-tab:hover { background: #e7ebef; }
.ib-tab[aria-selected=true] { background: #dde3e9; color: #10223a; border-color: #c3ced8; }
.ib-tab em { font-style: normal; padding: 0 7px; border-radius: 999px; background: #fff; font-size: 11px; color: #34495e; }
.ib-tab em.bad { background: #fdecea; color: #c0392b; }
.ib-tab--ap { margin-inline-start: auto; }
.ib-what { display: block; margin-top: 3px; color: #10223a; font-size: 13px; }
.ib-gap { margin-inline-end: 6px; }
.ib-info { display: grid; grid-template-columns: 160px 1fr; gap: 8px 16px; margin: 0; padding: 16px 20px 6px; font-size: 14px; }
.ib-info dt { color: #5b6b7b; font-size: 13px; }
.ib-info dd { margin: 0; color: #10223a; }
.ib-info-note { margin: 8px 20px 0; padding: 8px 12px; border-radius: 8px; background: #f7f9fb; border: 1px solid #d6dee6; font-size: 13px; color: #34495e; }
.ib-info-h { margin: 14px 20px 8px; font-size: 14px; font-weight: 600; color: #2b4c7e; }
.ib-info-data { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 8px 14px; padding: 0 20px 16px; }
.ib-info-data div { display: flex; flex-direction: column; gap: 2px; padding: 8px 10px; border: 1px solid #e3e9ef; border-radius: 8px; }
.ib-info-data small { color: #5b6b7b; font-size: 12px; }
.ib-info-data b { font-weight: 600; font-size: 13.5px; color: #10223a; overflow-wrap: anywhere; }
.ib-info + .fx-cell-sub, .ib-info-h + .fx-cell-sub { padding: 0 20px 16px; }
.ib-why { display: flex; flex-direction: column; gap: 4px; padding: 14px 18px; }
.ib-approve { margin-inline-start: 6px; background: #e87722; border-color: #e87722; color: #fff; }
</style>
