<template>
  <div class="fx fc fs2 ap-page">
    <nav class="ap-crumb"><RouterLink to="/">{{ tr('Home') }}</RouterLink> › <RouterLink :to="{ name: 'workflow-inbox' }">{{ tr('Inbox') }}</RouterLink> › <b>{{ tr('Approval') }}</b></nav>
    <div v-if="loading" class="ap-card ap-body">{{ tr('Loading…') }}</div>
    <div v-else-if="a" class="ap-card">
      <!-- the generic approval screen (Ahmed, 19 Dec 2026, Previews 42b and 42c): one screen from the Inbox -->
      <header class="ap-head">
        <span class="ap-ico"><span class="fa fa-check-square-o" aria-hidden="true"></span></span>
        <div class="ap-ht">
          <small>{{ tr('Approval') }} · {{ tr(moduleName) }} · {{ tr(a.typeName) }}</small>
          <h1>{{ a.title }}</h1>
          <small>{{ tr('Asked by') }} {{ a.maker }} {{ tr('on') }} {{ when(a.askedAt) }} · {{ tr('sent to') }}
            <template v-if="a.assignedUser">{{ a.assignedUser }}</template><template v-else>{{ tr('the role') }} {{ a.assignedRole }}</template></small>
        </div>
        <RouterLink v-if="link" class="fx-btn fx-btn--sm" :to="link">{{ tr(a.detail.linkLabel || 'Open') }} <span class="fa fa-external-link" aria-hidden="true"></span></RouterLink>
      </header>

      <div class="ap-body">
        <div v-if="decided" class="ap-bar plain">
          <span>{{ a.outcome === 'REJECT' ? tr('Rejected') : a.outcome === 'RECALLED' ? tr('Recalled') : tr('Approved') }} {{ tr('by') }} {{ a.decidedBy }} · {{ a.decidedAt ? when(a.decidedAt) : '' }}</span>
        </div>
        <div v-else-if="a.isMaker" class="ap-bar warn"><span>{{ tr('You asked for this; another user approves it.') }}</span><span class="ap-sp"></span>
          <!-- the user who asked can take it back while it waits (21 Dec 2026) -->
          <button v-if="a.canRecall" type="button" class="fx-btn fx-btn--sm" :disabled="busy" @click="recall"><span class="fa fa-undo" aria-hidden="true"></span>{{ tr('Recall') }}</button></div>
        <div v-else-if="a.isClaimedByOther" class="ap-bar warn">
          <span>{{ tr('With') }} {{ a.claimedBy }} {{ tr('since') }} {{ a.claimedAt ? hour(a.claimedAt) : '' }}. {{ tr('Only they can decide while it is on their desk.') }}</span>
        </div>
        <div v-else-if="a.isClaimedByMe" class="ap-bar me">
          <span>{{ tr('With you since') }} {{ a.claimedAt ? hour(a.claimedAt) : '' }}.</span><span class="ap-sp"></span>
          <button type="button" class="fx-btn fx-btn--sm" :disabled="busy" @click="release">{{ tr('Release') }}</button>
        </div>
        <div v-else class="ap-bar plain">
          <span>{{ tr('Open to') }} <b>{{ a.assignedUser || a.assignedRole }}</b>. {{ tr('You can approve or reject now, or claim it to keep it on your desk.') }}</span>
          <span class="ap-sp"></span>
          <button type="button" class="fx-btn fx-btn--sm" :disabled="busy" @click="claim">{{ tr('Claim') }}</button>
        </div>

        <dl v-if="a.detail.facts.length" class="ap-facts">
          <div v-for="f in a.detail.facts" :key="f.label"><dt>{{ tr(f.label) }}</dt><dd>{{ f.value }}</dd></div>
        </dl>
        <ul v-if="a.detail.changes.length" class="ap-changes"><li v-for="c in a.detail.changes" :key="c">{{ c }}</li></ul>

        <!-- the approval document (Ahmed, 19 Dec 2026): needed by Going above a rule; Approve waits for it -->
        <div v-if="a.isDocumentNeeded || a.documentName" class="fc-field ap-f ap-doc">
          <span>{{ tr('Approval document') }}<b v-if="a.isDocumentNeeded && !decided && a.canDecide"> *</b></span>
          <div class="ap-docrow">
            <button v-if="a.documentName" type="button" class="fx-btn fx-btn--sm" @click="openDoc"><span class="fa fa-paperclip" aria-hidden="true"></span>{{ a.documentName }}</button>
            <span v-else class="ap-nodoc">{{ tr('No document attached yet.') }}</span>
            <label v-if="!decided && a.canDecide" class="fx-btn fx-btn--sm ap-pick"><span class="fa fa-upload" aria-hidden="true"></span>{{ tr(a.documentName ? 'Replace' : 'Attach the document') }}
              <input type="file" accept=".pdf,.png,.jpg,.jpeg,.doc,.docx" :disabled="busy" @change="attach"></label>
          </div>
          <small v-if="a.isDocumentNeeded && !decided && a.canDecide && !a.documentName">{{ tr('Attach the document that allows it (a bank letter, for example) before Approve.') }}</small>
        </div>

        <label v-if="!decided && a.canDecide" class="fc-field ap-f"><span>{{ tr('Comment') }}</span>
          <textarea v-model="comment" rows="2" maxlength="1000" class="fc-textarea" :placeholder="tr('Optional; required to reject')"></textarea></label>
      </div>

      <footer v-if="!decided" class="ap-foot">
        <small>{{ tr('After Approve or Reject you go back to the Inbox.') }}</small><span class="ap-sp"></span>
        <button type="button" class="fx-btn ap-reject" :disabled="busy || !a.canDecide" @click="decide(false)">{{ tr('Reject') }}</button>
        <button type="button" class="fx-btn fx-btn--primary ap-approve" :disabled="busy || !a.canDecide || (a.isDocumentNeeded && !a.documentName)" @click="decide(true)">{{ tr('Approve') }}</button>
      </footer>
    </div>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import '@/shared/styles/form-style.css'
import { computed, onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import { approvalApi, type ApprovalScreen } from '../services/approvalService'
import { tr } from '@/shared/layout/language'
import { askConfirm, showError, showSuccess } from '@/shared/feedback/feedback'

const props = defineProps<{ inboxId: string | number }>()
const router = useRouter()
const a = ref<ApprovalScreen | null>(null)
const loading = ref(true)
const busy = ref(false)
const comment = ref('')

const MODULES: Record<string, string> = { TRS: 'Treasury', COL: 'Collection', LND: 'Consumer Finance', CRM: 'CRM', ADM: 'Administration', FCT: 'Factoring' }
const moduleName = computed(() => MODULES[a.value?.moduleCode ?? ''] ?? a.value?.moduleCode ?? '')
const decided = computed(() => !!a.value && !['OPEN', 'CLAIMED', 'IN_PROGRESS'].includes(a.value.status))
const link = computed(() => {
  const d = a.value?.detail
  if (!d?.linkRoute) return null
  return { name: d.linkRoute, params: d.linkParams ?? {}, query: d.linkQuery ? Object.fromEntries(new URLSearchParams(d.linkQuery)) : {} }
})
const when = (v: string) => new Date(v).toLocaleString('en-GB', { day: '2-digit', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit' })
const hour = (v: string) => new Date(v).toLocaleTimeString('en-GB', { hour: '2-digit', minute: '2-digit' })
const msg = (e: unknown) => (e instanceof Error ? e.message : String(e))

async function load() {
  loading.value = true
  try { a.value = await approvalApi.screen(Number(props.inboxId)) } catch (e) { showError(msg(e)) } finally { loading.value = false }
}
async function claim() {
  busy.value = true
  try { await approvalApi.claim(Number(props.inboxId)); await load() } catch (e) { showError(msg(e)) } finally { busy.value = false }
}
async function release() {
  busy.value = true
  try { await approvalApi.release(Number(props.inboxId)); await load() } catch (e) { showError(msg(e)) } finally { busy.value = false }
}
async function attach(e: Event) {
  const input = e.target as HTMLInputElement
  const file = input.files?.[0]
  input.value = ''
  if (!file) return
  busy.value = true
  try { await approvalApi.attach(Number(props.inboxId), file); showSuccess(tr('Document attached.')); await load() } catch (err) { showError(msg(err)) } finally { busy.value = false }
}
async function openDoc() {
  try { window.open(URL.createObjectURL(await approvalApi.document(Number(props.inboxId))), '_blank') } catch (err) { showError(msg(err)) }
}
async function recall() {
  if (!await askConfirm(tr('Recall this request? It is taken out of the Inbox and nothing changes.'), { ok: tr('Recall') })) return
  busy.value = true
  try {
    const r = await approvalApi.recall(Number(props.inboxId))
    showSuccess(tr(r.message))
    await load()
  } catch (e) { showError(msg(e)) } finally { busy.value = false }
}
async function decide(approve: boolean) {
  if (!approve && !comment.value.trim()) { showError(tr('Write why you reject it.')); return }
  busy.value = true
  try {
    const r = await approvalApi.decide(Number(props.inboxId), approve, comment.value.trim() || null)
    showSuccess(tr(r.message))
    await router.push({ name: 'workflow-inbox' })
  } catch (e) { showError(msg(e)) } finally { busy.value = false }
}
onMounted(load)
</script>

<style scoped>
.ap-page { padding: 18px 24px; }
.ap-head .fx-btn { white-space: nowrap; }
.ap-crumb { color: #5b6b7b; font-size: 13px; margin-bottom: 10px; }
.ap-crumb a { color: #5b6b7b; text-decoration: none; }
.ap-crumb b { color: #b4560c; font-weight: 600; }
.ap-card { background: #fff; border: 1px solid #e3e8ee; border-radius: 10px; }
.ap-head { display: flex; gap: 14px; align-items: flex-start; padding: 16px 20px; border-bottom: 1px solid #eef1f4; }
.ap-ico { width: 40px; height: 40px; border-radius: 10px; background: #e8eef6; color: #2b4c7e; display: flex; align-items: center; justify-content: center; font-size: 18px; }
.ap-ht { flex: 1; }
.ap-ht small { display: block; color: #5b6b7b; font-size: 12.5px; }
.ap-ht h1 { margin: 2px 0; font-size: 19px; font-weight: 600; color: #10223a; }
.ap-body { padding: 16px 20px; }
.ap-bar { display: flex; align-items: center; gap: 12px; padding: 10px 14px; border-radius: 8px; margin-bottom: 14px; }
.ap-bar.plain { background: #f1f3f5; border: 1px solid #d5dde5; color: #34495e; }
.ap-bar.me { background: #e3f1f1; border: 1px solid #b9dcdc; color: #0f6e6e; }
.ap-bar.warn { background: #fff1e6; border: 1px solid #f6c79f; color: #b4560c; }
.ap-bar b { font-weight: 600; }
.ap-sp { flex: 1; }
.ap-facts { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 12px 20px; margin: 0 0 12px; }
.ap-facts dt { color: #5b6b7b; font-size: 12.5px; }
.ap-facts dd { margin: 2px 0 0; color: #10223a; }
.ap-changes { margin: 0 0 12px; padding: 10px 14px 10px 30px; background: #f8fafb; border: 1px solid #e3e8ee; border-radius: 8px; }
.ap-f { display: flex; flex-direction: column; margin-top: 6px; }
.ap-f textarea { width: 100%; min-height: 64px; font: inherit; resize: vertical; }
.ap-facts dd { font-size: 15px; }
.ap-doc { margin-bottom: 14px; }
.ap-docrow { display: flex; align-items: center; gap: 10px; flex-wrap: wrap; }
.ap-nodoc { color: #7a8794; font-size: 14px; }
.ap-pick { position: relative; overflow: hidden; }
.ap-pick input { position: absolute; inset: 0; opacity: 0; cursor: pointer; }
.ap-foot { display: flex; align-items: center; gap: 8px; padding: 12px 20px; border-top: 1px solid #eef1f4; }
.ap-foot small { color: #5b6b7b; }
.fx .fx-btn.ap-approve { background: #e87722; border-color: #e87722; color: #fff; font-weight: 500; }
.fx .fx-btn.ap-approve:hover:not(:disabled) { background: #d0661a; border-color: #d0661a; }
.fx .fx-btn.ap-reject { color: #c0392b !important; border-color: #e8b4ae; }
@media (max-width: 900px) { .ap-facts { grid-template-columns: repeat(2, minmax(0, 1fr)); } }
</style>
