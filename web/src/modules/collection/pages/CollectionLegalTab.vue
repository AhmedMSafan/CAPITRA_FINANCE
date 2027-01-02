<template>
  <!-- The Legal tab (Ahmed, 18 Dec 2026, Preview 23): the case's fixed data once on top with its progress line; under it Next stage, Fees and
       Hearings on tabs. Each form is in its own card with its buttons in that card's footer; adding a fee or a hearing, moving the case,
       closing it and correcting its details open a pop-up. A closed case is read-only, with Send to legal again. -->
  <div class="lg2">
    <!-- not in legal yet -->
    <div v-if="!legal.case && legal.canSend" class="lg2-card">
      <div class="lg2-head"><div class="ic"><span class="fa fa-share" aria-hidden="true"></span></div>
        <div><h3>{{ tr('Send to legal') }}</h3><small>{{ tr('A Collections supervisor sends a finance to legal. It stays on the worklist with "In legal"; collectors can still log contacts.') }}</small></div>
      </div>
      <div class="lg2-body">
        <label class="lg2-f"><small>{{ tr('Case type') }} <b>*</b></small><span class="lg2-in"><span class="fa fa-folder-open-o" aria-hidden="true"></span>
          <select v-model="sf.caseType"><option value="">—</option><option v-for="o in legal.caseTypes" :key="o.code" :value="o.code">{{ o.name }}</option></select></span></label>
        <label class="lg2-f"><small>{{ tr('Lawyer') }} <b>*</b></small><span class="lg2-in"><span class="fa fa-user-circle-o" aria-hidden="true"></span>
          <select v-model="sf.lawyer"><option value="">—</option><option v-for="o in legal.lawyers" :key="o.code" :value="o.code">{{ o.name }}</option></select></span></label>
        <label class="lg2-f lg2-w"><small>{{ tr('Reason') }} <b>*</b></small><span class="lg2-in"><span class="fa fa-commenting-o" aria-hidden="true"></span><input v-model="sf.reason" maxlength="500"></span></label>
      </div>
      <div class="lg2-foot">
        <button type="button" class="lg2-btn p" :disabled="busy || !sendReady" @click="send"><span class="fa fa-gavel" aria-hidden="true"></span>{{ tr('Send to legal') }}</button>
      </div>
    </div>
    <div v-else-if="!legal.case" class="lg2-card"><div class="lg2-empty">{{ tr(closedFinance ? 'This finance is closed; it was never sent to legal.' : 'Not in legal. A Collections supervisor sends a finance to legal.') }}</div></div>

    <template v-else>
      <!-- the case: fixed data, shown once -->
      <div class="lg2-card">
        <div class="lg2-head"><div class="ic"><span class="fa fa-gavel" aria-hidden="true"></span></div>
          <div><h3>{{ tr('Legal case') }} {{ k.caseNumber ?? '' }}</h3><small>{{ k.caseTypeName }}<template v-if="k.courtName"> · {{ k.courtName }}</template></small></div>
          <div class="sp"></div>
          <span v-if="closed" class="lg2-st cl">{{ tr('Closed') }} {{ k.closedDate ? formatDate(k.closedDate) : '' }}<template v-if="k.closingReasonCode"> · {{ optionName(legal.closingReasons, k.closingReasonCode) }}</template></span>
          <button v-if="closed && legal.canSend" type="button" class="lg2-edit" @click="openSend"><span class="fa fa-gavel" aria-hidden="true"></span>{{ tr('Send to legal again') }}</button>
          <button v-if="editable" type="button" class="lg2-edit" @click="openDetails"><span class="fa fa-pencil" aria-hidden="true"></span>{{ tr('Edit case details') }}</button>
        </div>
        <div class="lg2-steps">
          <div v-for="(g, i) in legal.stages" :key="g.code" :class="closed || i < at ? 'd' : i === at ? 'n' : ''"><i></i>{{ tr(g.name) }}</div>
        </div>
        <div class="lg2-facts">
          <div><small>{{ tr('Case type') }}</small><span>{{ k.caseTypeName }}</span></div>
          <div><small>{{ tr('Lawyer') }}</small><span>{{ k.lawyerName }}</span></div>
          <div><small>{{ tr('Sent to legal') }}</small><span>{{ formatDate(k.sentDate) }} · {{ k.sentByName }}</span></div>
          <div><small>{{ tr('Reason') }}</small><span>{{ k.reason || '—' }}</span></div>
          <div><small>{{ tr('Case number') }}</small><span>{{ k.caseNumber || '—' }}</span></div>
          <div><small>{{ tr('Court') }}</small><span>{{ k.courtName || '—' }}</span></div>
          <div><small>{{ tr('Filed') }}</small><span>{{ k.filedDate ? formatDate(k.filedDate) : '—' }}</span></div>
          <div><small>{{ tr('Amount claimed') }}</small><span>{{ k.amountClaimed == null ? '—' : formatAmount(k.amountClaimed) }}</span></div>
          <div><small>{{ tr('Hearings') }}</small><span>{{ k.hearings.length }} {{ tr('held') }}<template v-if="k.nextHearingDate && !closed"> · {{ tr('next') }}
            <span :class="hearingPast ? 'lg2-red' : ''">{{ formatDate(k.nextHearingDate) }}</span></template></span></div>
          <div v-if="k.judgmentDate || k.judgmentResultCode"><small>{{ tr('Judgment') }}</small>
            <span>{{ k.judgmentResultCode ? optionName(legal.results, k.judgmentResultCode) : '—' }}<template v-if="k.judgmentDate"> · {{ formatDate(k.judgmentDate) }}</template><template v-if="k.amountAwarded != null"> · {{ formatAmount(k.amountAwarded) }}</template></span></div>
          <div v-if="k.enforcementDate || k.amountRecovered != null"><small>{{ tr('Enforcement') }}</small>
            <span>{{ k.enforcementDate ? `${tr('from')} ${formatDate(k.enforcementDate)}` : '—' }}<template v-if="k.amountRecovered != null"> · {{ tr('recovered') }} {{ formatAmount(k.amountRecovered) }}</template></span></div>
        </div>
      </div>

      <!-- Next stage · Fees · Hearings -->
      <div class="lg2-card">
        <div class="lg2-tabs" role="tablist">
          <button v-if="editable" type="button" role="tab" :class="{ on: sub === 'stage' }" @click="sub = 'stage'"><span class="fa fa-flag-o" aria-hidden="true"></span>{{ tr('Next stage') }}</button>
          <button type="button" role="tab" :class="{ on: sub === 'fees' }" @click="sub = 'fees'"><span class="fa fa-money" aria-hidden="true"></span>{{ tr('Fees') }} · {{ k.fees.length }}</button>
          <button type="button" role="tab" :class="{ on: sub === 'hearings' }" @click="sub = 'hearings'"><span class="fa fa-calendar" aria-hidden="true"></span>{{ tr('Hearings') }} · {{ k.hearings.length }}</button>
        </div>

        <template v-if="sub === 'stage' && editable">
          <div class="lg2-body">
            <div class="lg2-note lg2-w"><span class="fa fa-info-circle" aria-hidden="true"></span> {{ stageNote }}</div>
            <template v-for="f in ownFields" :key="f.key">
              <label class="lg2-f"><small>{{ tr(f.label) }} <b v-if="f.required">*</b></small><span class="lg2-in"><span class="fa" :class="f.icon" aria-hidden="true"></span>
                <select v-if="f.kind === 'select'" v-model="own[f.key]"><option value="">—</option><option v-for="o in f.options?.() ?? []" :key="o.code" :value="o.code">{{ tr(o.name) }}</option></select>
                <input v-else-if="f.kind === 'date'" v-model="own[f.key]" type="date" :max="f.past ? today : undefined">
                <input v-else v-model.number="own[f.key]" type="number" min="0" step="0.01"></span></label>
            </template>
          </div>
          <div class="lg2-foot">
            <small v-if="ownFields.length">{{ tr('Saves this stage only') }}</small><small v-else></small>
            <template v-if="ownFields.length">
              <button type="button" class="lg2-btn" :disabled="!ownDirty" @click="resetOwn">{{ tr('Cancel') }}</button>
              <button type="button" class="lg2-btn p" :disabled="busy || !ownDirty || ownMissing" @click="saveOwn"><span class="fa fa-check" aria-hidden="true"></span>{{ tr(SAVE_LABEL[k.stageCode] ?? 'Save') }}</button>
            </template>
            <button v-if="nextStage" type="button" class="lg2-btn b" @click="openMove">{{ tr('Move to') }} {{ tr(nextStage.name) }} <span class="fa fa-arrow-right" aria-hidden="true"></span></button>
            <button type="button" class="lg2-btn" @click="openClose">{{ tr('Close the case…') }}</button>
          </div>
        </template>

        <template v-else-if="sub === 'fees'">
          <div v-if="editable" class="lg2-bar"><button type="button" class="lg2-btn p" @click="openFee"><span class="fa fa-plus" aria-hidden="true"></span>{{ tr('Add fee') }}</button></div>
          <table class="lg2-t">
            <thead><tr><th>{{ tr('Date') }}</th><th>{{ tr('Fee description') }}</th><th class="r">{{ tr('Amount') }}</th><th>{{ tr('Charged to') }}</th><th>{{ tr('Customer') }}</th><th>{{ tr('Lawyer') }}</th><th></th></tr></thead>
            <tbody>
              <tr v-for="f in k.fees" :key="f.feeId" :class="{ rev: f.reversalStatusCode === 'REVERSED' }">
                <td>{{ formatDate(f.feeDate) }}</td>
                <td>{{ f.feeName }}
                  <span v-if="f.reversalStatusCode === 'REVERSED'" class="lg2-chip c2" :title="f.reversalReason ?? ''">{{ tr('Reversed') }}</span>
                  <span v-else-if="f.reversalStatusCode === 'PENDING'" class="lg2-chip c1" :title="f.reversalReason ?? ''">{{ tr('Reversal waiting for approval') }}</span></td>
                <td class="r">{{ formatAmount(f.amount) }}</td>
                <td><span class="lg2-chip" :class="f.chargedToCode === 'CUSTOMER' ? 'c1' : 'c2'">{{ tr(f.chargedToCode === 'CUSTOMER' ? 'Customer' : 'Our expense') }}</span></td>
                <td>{{ feeStatus(f) }}</td>
                <td>{{ lawyerStatus(f) }}</td>
                <!-- a fee is reversed while nothing of it is paid, by the customer or to the lawyer (22 Dec 2026) -->
                <td class="r"><button v-if="canReverseFee(f)" type="button" class="lg2-btn sm" @click="openReverseFee(f)"><span class="fa fa-undo" aria-hidden="true"></span>{{ tr('Reverse') }}</button></td>
              </tr>
              <tr v-if="!k.fees.length"><td colspan="7" class="lg2-empty">{{ tr('No fees yet') }}</td></tr>
              <tr v-else class="tot"><td>{{ tr('Total') }}</td><td></td><td class="r">{{ formatAmount(k.fees.filter((f) => f.reversalStatusCode !== 'REVERSED').reduce((t, f) => t + f.amount, 0)) }}</td><td></td><td></td><td></td><td></td></tr>
            </tbody>
          </table>
        </template>

        <template v-else>
          <div v-if="editable" class="lg2-bar"><button type="button" class="lg2-btn p" @click="openHearing"><span class="fa fa-plus" aria-hidden="true"></span>{{ tr('Add hearing') }}</button></div>
          <table class="lg2-t">
            <thead><tr><th>{{ tr('Date') }}</th><th>{{ tr('What happened') }}</th><th>{{ tr('Next hearing') }}</th></tr></thead>
            <tbody>
              <tr v-for="h in k.hearings" :key="h.hearingId"><td>{{ formatDate(h.hearingDate) }}</td><td>{{ h.outcome }}</td><td>{{ h.nextHearingDate ? formatDate(h.nextHearingDate) : '' }}</td></tr>
              <tr v-if="upcoming"><td>{{ formatDate(upcoming) }}</td><td class="lg2-faint">— {{ tr('upcoming') }} —</td><td></td></tr>
              <tr v-if="!k.hearings.length && !upcoming"><td colspan="3" class="lg2-empty">{{ tr('No hearings yet') }}</td></tr>
            </tbody>
          </table>
        </template>
      </div>
    </template>

    <!-- pop-ups -->
    <Teleport to="body">
      <div v-if="pop" class="lg2-veil" @click.self="pop = null">
        <div class="lg2-card lg2-pop" role="dialog" aria-modal="true">
          <div class="lg2-head"><div class="ic"><span class="fa" :class="popIcon" aria-hidden="true"></span></div>
            <div><h3>{{ popTitle }}</h3><small>{{ k?.caseNumber ? `${tr('Case')} ${k.caseNumber} · ` : '' }}{{ loanNumber }}</small></div>
          </div>
          <div class="lg2-body">
            <template v-if="pop === 'fee'">
              <label class="lg2-f"><small>{{ tr('Date') }}</small><span class="lg2-in"><span class="fa fa-calendar" aria-hidden="true"></span><input v-model="pf.feeDate" type="date" :max="today"></span></label>
              <label class="lg2-f"><small>{{ tr('Fee description') }} <b>*</b></small><span class="lg2-in"><span class="fa fa-file-text-o" aria-hidden="true"></span><input v-model="pf.feeName" maxlength="200"></span></label>
              <label class="lg2-f"><small>{{ tr('Amount') }} <b>*</b></small><span class="lg2-in"><span class="fa fa-money" aria-hidden="true"></span><input v-model.number="pf.amount" type="number" min="0" step="0.01"></span></label>
              <label class="lg2-f"><small>{{ tr('Charged to') }} <b>*</b></small><span class="lg2-in"><span class="fa fa-user" aria-hidden="true"></span>
                <select v-model="pf.chargedTo"><option value="CUSTOMER">{{ tr('Customer') }}</option><option value="COMPANY">{{ tr('Our expense') }}</option></select></span></label>
              <div class="lg2-note lg2-w">{{ tr(pf.chargedTo === 'CUSTOMER' ? 'Customer: it becomes a due the customer pays in Pay Customer Dues.' : 'Our expense: posted as our legal expense, payable to the lawyer.') }}</div>
              <div class="lg2-w"><ApproverPick v-model="pf.approver" type-code="COL_LEGAL_FEE" /></div>
            </template>
            <template v-else-if="pop === 'reverseFee'">
              <div class="lg2-note lg2-w">{{ revFee?.feeName }} · {{ formatAmount(revFee?.amount ?? 0) }}. {{ tr('On approval the fee\'s GL entry is reversed and the fee is no longer due.') }}</div>
              <label class="lg2-f lg2-w"><small>{{ tr('Reason') }} <b>*</b></small><span class="lg2-in"><span class="fa fa-commenting-o" aria-hidden="true"></span><input v-model="revWhy" maxlength="500"></span></label>
              <div class="lg2-w"><ApproverPick v-model="revApprover" type-code="COL_LEGAL_FEE_REVERSE" /></div>
            </template>
            <template v-else-if="pop === 'hearing'">
              <label class="lg2-f"><small>{{ tr('Date') }} <b>*</b></small><span class="lg2-in"><span class="fa fa-calendar" aria-hidden="true"></span><input v-model="ph.date" type="date"></span></label>
              <label class="lg2-f"><small>{{ tr('Next hearing') }}</small><span class="lg2-in"><span class="fa fa-calendar-plus-o" aria-hidden="true"></span><input v-model="ph.next" type="date"></span></label>
              <label class="lg2-f lg2-w"><small>{{ tr('What happened') }} <b>*</b></small><span class="lg2-in"><span class="fa fa-commenting-o" aria-hidden="true"></span><input v-model="ph.outcome" maxlength="500"></span></label>
            </template>
            <template v-else-if="pop === 'send'">
              <label class="lg2-f"><small>{{ tr('Case type') }} <b>*</b></small><span class="lg2-in"><span class="fa fa-folder-open-o" aria-hidden="true"></span>
                <select v-model="sf.caseType"><option value="">—</option><option v-for="o in legal.caseTypes" :key="o.code" :value="o.code">{{ o.name }}</option></select></span></label>
              <label class="lg2-f"><small>{{ tr('Lawyer') }} <b>*</b></small><span class="lg2-in"><span class="fa fa-user-circle-o" aria-hidden="true"></span>
                <select v-model="sf.lawyer"><option value="">—</option><option v-for="o in legal.lawyers" :key="o.code" :value="o.code">{{ o.name }}</option></select></span></label>
              <label class="lg2-f lg2-w"><small>{{ tr('Reason') }} <b>*</b></small><span class="lg2-in"><span class="fa fa-commenting-o" aria-hidden="true"></span><input v-model="sf.reason" maxlength="500"></span></label>
            </template>
            <template v-else>
              <!-- details, move, close: case fields -->
              <div v-if="pop === 'close'" class="lg2-note lg2-w">{{ tr('Closing finishes the legal case: it becomes read-only and "In legal" goes off the worklist.') }}</div>
              <template v-for="f in popFields" :key="f.key">
                <label class="lg2-f"><small>{{ tr(f.label) }} <b v-if="f.required">*</b></small><span class="lg2-in"><span class="fa" :class="f.icon" aria-hidden="true"></span>
                  <select v-if="f.kind === 'select'" v-model="pc[f.key]"><option value="">—</option><option v-for="o in f.options?.() ?? []" :key="o.code" :value="o.code">{{ tr(o.name) }}</option></select>
                  <input v-else-if="f.kind === 'date'" v-model="pc[f.key]" type="date" :max="f.past ? today : undefined">
                  <input v-else-if="f.kind === 'amount'" v-model.number="pc[f.key]" type="number" min="0" step="0.01">
                  <input v-else v-model="pc[f.key]" maxlength="200"></span></label>
              </template>
            </template>
          </div>
          <div class="lg2-foot">
            <button type="button" class="lg2-btn" @click="pop = null">{{ tr('Cancel') }}</button>
            <button type="button" class="lg2-btn p" :class="{ danger: pop === 'close' }" :disabled="busy || !popReady" @click="popSave"><span class="fa fa-check" aria-hidden="true"></span>{{ popOk }}</button>
          </div>
        </div>
      </div>
    </Teleport>
  </div>
</template>

<script setup lang="ts">
import { computed, reactive, ref, watch } from 'vue'
import { tr } from '@/shared/layout/language'
import { formatDate } from '@/shared/format/datetime'
import { formatAmount } from '@/shared/format/money'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { collectionsApi, type ColLegal, type ColLegalCase, type ColLegalFee, type ColLegalUpdate, type ColOption } from '../api/collections.api'
import ApproverPick from '@/modules/wfe/components/ApproverPick.vue'

const props = defineProps<{ loanId: number; loanNumber: string; legal: ColLegal; today: string; closedFinance?: boolean }>()
const emit = defineEmits<{ changed: [legal: ColLegal] }>()

const busy = ref(false)
const k = computed(() => props.legal.case as ColLegalCase)
const closed = computed(() => k.value?.stageCode === 'CLOSED')
/** a Collections supervisor, while the case is open */
const editable = computed(() => props.legal.canEdit && !!k.value && !closed.value)
const at = computed(() => props.legal.stages.findIndex((g) => g.code === k.value?.stageCode))
const nextStage = computed(() => {
  const n = props.legal.stages[at.value + 1]
  return n && n.code !== 'CLOSED' ? n : null
})
const stageName = (code: string) => props.legal.stages.find((g) => g.code === code)?.name ?? code
const optionName = (list: ColOption[], code: string) => tr(list.find((o) => o.code === code)?.name ?? code)
const hearingPast = computed(() => !!k.value?.nextHearingDate && k.value.nextHearingDate < props.today)
const upcoming = computed(() => {
  const c = k.value
  return c?.nextHearingDate && !c.hearings.some((h) => h.hearingDate === c.nextHearingDate) ? c.nextHearingDate : null
})
const sub = ref<'stage' | 'fees' | 'hearings'>('stage')
watch(editable, (e) => { if (!e && sub.value === 'stage') sub.value = 'fees' }, { immediate: true })

function feeStatus(f: ColLegalFee): string {
  if (f.chargedToCode !== 'CUSTOMER') return '—'
  if (f.paidAmount >= f.amount) return tr('Paid by the customer')
  if (f.paidAmount > 0) return `${tr('Part paid')} · ${formatAmount(f.paidAmount)}`
  return tr('Due from the customer')
}

// what Treasury has paid the lawyer of the fee (Transaction Posting › Legal fees to lawyer, 18 Dec 2026)
function lawyerStatus(f: ColLegalFee): string {
  const paid = f.lawyerPaidAmount ?? 0
  if (paid >= f.amount) return tr('Paid to the lawyer')
  if (paid > 0) return `${tr('Part paid')} · ${formatAmount(paid)}`
  return tr('Due to the lawyer')
}

// ---------------------------------------------------------------- the case's fields
type Key = 'caseTypeCode' | 'lawyerCode' | 'caseNumber' | 'courtName' | 'filedDate' | 'amountClaimed' | 'nextHearingDate' | 'judgmentDate'
  | 'judgmentResultCode' | 'amountAwarded' | 'enforcementDate' | 'amountRecovered' | 'closingReasonCode'
type Field = { key: Key; label: string; icon: string; kind?: 'text' | 'date' | 'amount' | 'select'; options?: () => ColOption[]; past?: boolean; required?: boolean }
const withCurrent = (list: ColOption[], code: string, name: string) => (list.some((o) => o.code === code) ? list : [{ code, name }, ...list])
const F: Record<Key, Field> = {
  caseTypeCode: { key: 'caseTypeCode', label: 'Case type', icon: 'fa-folder-open-o', kind: 'select', required: true,
    options: () => withCurrent(props.legal.caseTypes, k.value.caseTypeCode, k.value.caseTypeName) },
  lawyerCode: { key: 'lawyerCode', label: 'Lawyer', icon: 'fa-user-circle-o', kind: 'select', required: true,
    options: () => withCurrent(props.legal.lawyers, k.value.lawyerCode, k.value.lawyerName) },
  caseNumber: { key: 'caseNumber', label: 'Case number', icon: 'fa-hashtag' },
  courtName: { key: 'courtName', label: 'Court', icon: 'fa-university' },
  filedDate: { key: 'filedDate', label: 'Filed date', icon: 'fa-calendar-check-o', kind: 'date', past: true },
  amountClaimed: { key: 'amountClaimed', label: 'Amount claimed', icon: 'fa-money', kind: 'amount' },
  nextHearingDate: { key: 'nextHearingDate', label: 'Next hearing', icon: 'fa-calendar', kind: 'date' },
  judgmentDate: { key: 'judgmentDate', label: 'Judgment date', icon: 'fa-calendar-check-o', kind: 'date', past: true, required: true },
  judgmentResultCode: { key: 'judgmentResultCode', label: 'Result', icon: 'fa-flag-checkered', kind: 'select', required: true, options: () => props.legal.results },
  amountAwarded: { key: 'amountAwarded', label: 'Amount awarded', icon: 'fa-money', kind: 'amount' },
  enforcementDate: { key: 'enforcementDate', label: 'Enforcement start date', icon: 'fa-calendar-check-o', kind: 'date', past: true },
  amountRecovered: { key: 'amountRecovered', label: 'Amount recovered so far', icon: 'fa-money', kind: 'amount' },
  closingReasonCode: { key: 'closingReasonCode', label: 'Closing reason', icon: 'fa-flag', kind: 'select', required: true, options: () => props.legal.closingReasons }
}
/** what each stage records */
const STAGE: Record<string, Key[]> = {
  PREPARING: [], FILED: ['caseNumber', 'courtName', 'filedDate', 'amountClaimed'], IN_COURT: ['nextHearingDate'],
  JUDGMENT: ['judgmentDate', 'judgmentResultCode', 'amountAwarded'], ENFORCEMENT: ['enforcementDate', 'amountRecovered'], CLOSED: ['closingReasonCode']
}
const AMOUNTS: Key[] = ['amountClaimed', 'amountAwarded', 'amountRecovered']
/** the stage's own Save button */
const SAVE_LABEL: Record<string, string> = { IN_COURT: 'Save next hearing', JUDGMENT: 'Save judgment', ENFORCEMENT: 'Save enforcement' }
type Values = Record<Key, string | number | null>
const valuesOf = (c: ColLegalCase): Values => ({
  caseTypeCode: c.caseTypeCode, lawyerCode: c.lawyerCode, caseNumber: c.caseNumber ?? '', courtName: c.courtName ?? '', filedDate: c.filedDate ?? '',
  amountClaimed: c.amountClaimed, nextHearingDate: c.nextHearingDate ?? '', judgmentDate: c.judgmentDate ?? '', judgmentResultCode: c.judgmentResultCode ?? '',
  amountAwarded: c.amountAwarded, enforcementDate: c.enforcementDate ?? '', amountRecovered: c.amountRecovered, closingReasonCode: c.closingReasonCode ?? ''
})
const text = (v: string | number | null | undefined) => String(v ?? '').trim()
const amount = (v: string | number | null | undefined) => (v == null || text(v) === '' ? null : Number(v))
const same = (a: Values, b: Partial<Values>, keys: Key[]) => keys.every((x) => (AMOUNTS.includes(x) ? amount(a[x]) === amount(b[x]) : text(a[x]) === text(b[x])))

/** the whole case to send, from the saved case with the changed values over it */
function update(stageCode: string, changes: Partial<Values>): ColLegalUpdate {
  const v = { ...valuesOf(k.value), ...changes }
  const t = (x: Key) => text(v[x]) || null
  return {
    stageCode, caseTypeCode: text(v.caseTypeCode), lawyerCode: text(v.lawyerCode), caseNumber: t('caseNumber'), courtName: t('courtName'), filedDate: t('filedDate'),
    amountClaimed: amount(v.amountClaimed), nextHearingDate: t('nextHearingDate'), judgmentDate: t('judgmentDate'), judgmentResultCode: t('judgmentResultCode'),
    amountAwarded: amount(v.amountAwarded), enforcementDate: t('enforcementDate'), amountRecovered: amount(v.amountRecovered),
    closingReasonCode: stageCode === 'CLOSED' ? t('closingReasonCode') : null
  }
}
async function call(run: () => Promise<ColLegal>, done: string): Promise<boolean> {
  busy.value = true
  try {
    const r = await run()
    emit('changed', r)
    // a fee waiting for approval in the Inbox says so (20 Dec 2026)
    showSuccess(r.notice ? r.notice : tr(done))
    return true
  } catch (e) {
    showError(e instanceof Error ? e.message : String(e))
    return false
  } finally {
    busy.value = false
  }
}

// ---------------------------------------------------------------- Next stage: the current stage's own fields
// (Filed's facts, the case number and court, are the case's details: Edit case details)
const ownFields = computed(() => (k.value?.stageCode === 'FILED' ? [] : (STAGE[k.value?.stageCode ?? ''] ?? []).filter((x) => x !== 'closingReasonCode').map((x) => F[x])))
const own = reactive<Values>({} as Values)
const resetOwn = () => { if (k.value) Object.assign(own, valuesOf(k.value)) }
watch(() => props.legal.case, resetOwn, { immediate: true })
const ownDirty = computed(() => !!k.value && !same(valuesOf(k.value), own, ownFields.value.map((f) => f.key)))
const ownMissing = computed(() => ownFields.value.some((f) => f.required && text(own[f.key]) === ''))
const stageNote = computed(() => {
  const s = tr(stageName(k.value.stageCode))
  const n = nextStage.value ? tr(nextStage.value.name) : ''
  return ownFields.value.length
    ? `${tr('The case is at')} ${s}. ${tr('Keep its details up to date')}${n ? `; ${tr('move it to')} ${n} ${tr('or close it when that happens.')}` : `; ${tr('close it when it ends.')}`}`
    : `${tr('The case is at')} ${s}.${n ? ` ${tr('Move it to')} ${n} ${tr('when that happens.')}` : ''}`
})
const saveOwn = () => call(() => collectionsApi.updateLegal(props.loanId, k.value.legalCaseId, update(k.value.stageCode, { ...own })), 'Saved.')
/** unsaved changes, for leaving the page */
defineExpose({ dirty: ownDirty })

// ---------------------------------------------------------------- pop-ups
type Pop = 'fee' | 'hearing' | 'send' | 'details' | 'move' | 'close' | 'reverseFee'
const pop = ref<Pop | null>(null)
const pf = reactive({ feeDate: '', feeName: '', amount: null as number | null, chargedTo: 'CUSTOMER', approver: null as string | null })
const ph = reactive({ date: '', next: '', outcome: '' })
const sf = reactive({ caseType: '', lawyer: '', reason: '' })
const pc = reactive<Values>({} as Values)
const popFields = ref<Field[]>([])
const sendReady = computed(() => !!sf.caseType && !!sf.lawyer && !!sf.reason.trim())

// reverse a fee (22 Dec 2026)
const revFee = ref<ColLegalFee | null>(null)
const revWhy = ref('')
const revApprover = ref<string | null>(null)
const canReverseFee = (f: ColLegalFee) => props.legal.canEdit && !f.reversalStatusCode && !!f.glTranSetId && f.paidAmount === 0 && (f.lawyerPaidAmount ?? 0) === 0
function openReverseFee(f: ColLegalFee) { revFee.value = f; revWhy.value = ''; revApprover.value = null; pop.value = 'reverseFee' }
function openFee() { Object.assign(pf, { feeDate: props.today, feeName: '', amount: null, chargedTo: 'CUSTOMER', approver: null }); pop.value = 'fee' }
function openHearing() { Object.assign(ph, { date: '', next: '', outcome: '' }); pop.value = 'hearing' }
function openSend() { Object.assign(sf, { caseType: '', lawyer: '', reason: '' }); pop.value = 'send' }
function openCase(p: Pop, keys: Key[]) {
  Object.assign(pc, valuesOf(k.value))
  popFields.value = keys.map((x) => F[x])
  pop.value = p
}
/** Edit case details: what the case has recorded so far, without moving it */
function openDetails() {
  const done = props.legal.stages.slice(0, at.value + 1).flatMap((g) => STAGE[g.code] ?? []).filter((x) => x !== 'nextHearingDate')
  openCase('details', ['caseTypeCode', 'lawyerCode', ...new Set(['caseNumber', 'courtName', 'filedDate', 'amountClaimed', ...done] as Key[])])
}
const openMove = () => nextStage.value && openCase('move', STAGE[nextStage.value.code] ?? [])
const openClose = () => openCase('close', ['closingReasonCode'])

const popTitle = computed(() => ({
  fee: tr('Add a legal fee'), hearing: tr('Add a hearing'), send: tr('Send to legal again'), details: tr('Edit case details'),
  move: `${tr('Move to')} ${tr(nextStage.value?.name ?? '')}`, close: tr('Close the case'), reverseFee: tr('Reverse the legal fee')
})[pop.value ?? 'fee'])
const popIcon = computed(() => ({ fee: 'fa-money', hearing: 'fa-calendar', send: 'fa-gavel', details: 'fa-pencil', move: 'fa-arrow-right', close: 'fa-flag', reverseFee: 'fa-undo' })[pop.value ?? 'fee'])
const popOk = computed(() => ({
  fee: tr('Add fee'), hearing: tr('Add hearing'), send: tr('Send to legal'), details: tr('Save'),
  move: `${tr('Move to')} ${tr(nextStage.value?.name ?? '')}`, close: tr('Close the case'), reverseFee: tr('Reverse')
})[pop.value ?? 'fee'])
const popReady = computed(() => {
  if (pop.value === 'fee') return !!pf.feeName.trim() && !!pf.amount && pf.amount > 0
  if (pop.value === 'reverseFee') return !!revWhy.value.trim()
  if (pop.value === 'hearing') return !!ph.date && !!ph.outcome.trim()
  if (pop.value === 'send') return sendReady.value
  // what the stage the case goes to needs: the judgment's date and result at Judgment, the reason to close; case type and lawyer always
  const target = pop.value === 'move' ? nextStage.value?.code : pop.value === 'close' ? 'CLOSED' : k.value?.stageCode
  const need: Key[] = target === 'JUDGMENT' ? ['judgmentDate', 'judgmentResultCode'] : target === 'CLOSED' ? ['closingReasonCode'] : []
  if (pop.value === 'details') need.push('caseTypeCode', 'lawyerCode')
  return popFields.value.every((f) => !need.includes(f.key) || text(pc[f.key]) !== '')
})

async function popSave() {
  const id = k.value?.legalCaseId
  let ok = false
  if (pop.value === 'reverseFee' && revFee.value) {
    const f = revFee.value
    ok = await call(() => collectionsApi.reverseFee(props.loanId, f.feeId, revWhy.value.trim(), revApprover.value), 'Legal fee reversed.')
  } else if (pop.value === 'fee' && id) ok = await call(() => collectionsApi.addFee(props.loanId, id, pf.feeDate || null, pf.feeName.trim(), Number(pf.amount), pf.chargedTo, pf.approver), 'Fee added.')
  else if (pop.value === 'hearing' && id) ok = await call(() => collectionsApi.addHearing(props.loanId, id, ph.date, ph.outcome.trim(), ph.next || null), 'Hearing added.')
  else if (pop.value === 'send') ok = await send()
  else if (pop.value === 'details' && id) ok = await call(() => collectionsApi.updateLegal(props.loanId, id, update(k.value.stageCode, { ...pc })), 'Case details saved.')
  else if (pop.value === 'move' && id && nextStage.value) {
    const to = nextStage.value
    ok = await call(() => collectionsApi.updateLegal(props.loanId, id, update(to.code, { ...pc })), `${tr('Moved to')} ${tr(to.name)}.`)
  } else if (pop.value === 'close' && id) ok = await call(() => collectionsApi.updateLegal(props.loanId, id, update('CLOSED', { ...pc })), 'Legal case closed.')
  if (ok) pop.value = null
}
const send = () => call(() => collectionsApi.sendToLegal(props.loanId, sf.caseType, sf.lawyer, sf.reason.trim()), 'Sent to legal.')
  .then((ok) => { if (ok) { sub.value = 'stage'; Object.assign(sf, { caseType: '', lawyer: '', reason: '' }) } return ok })
</script>

<style scoped>
/* a reversed fee (22 Dec 2026): greyed out, not in the total */
.lg2-t tr.rev td { color: #8a97a5; }
.lg2-btn.sm { padding: 4px 10px; font-size: 13px; }
</style>
