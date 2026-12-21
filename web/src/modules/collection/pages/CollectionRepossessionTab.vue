<template>
  <!-- Repossession of the goods of a consumer finance (Collections Phase 3 C, agreed with Ahmed, 18 Dec 2026): a supervisor opens it with a
       reason and a second user approves (End of Day then stops interest and late fees); the goods taken back are recorded; their sale settles
       the finance in full: Dr the bank, Dr Finance Resale Losses for a shortfall / Cr the finance's receivables; a surplus goes to the customer's
       account or to our income, as the product says. The sale waits for a second user's approval. -->
  <div class="lg2">
    <div v-if="!v" class="lg2-card"><div class="lg2-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span></div></div>
    <template v-else-if="!r">
      <div class="lg2-card">
        <div class="lg2-head"><div class="ic"><span class="fa fa-truck" aria-hidden="true"></span></div>
          <div><h3>{{ tr('No repossession') }}</h3><small>{{ v.goods }} · {{ v.supplier }}</small></div>
          <span class="sp"></span>
          <button v-if="v.canOpen" type="button" class="lg2-btn b" @click="pop = 'open'"><span class="fa fa-truck" aria-hidden="true"></span>{{ tr('Open a repossession') }}</button>
        </div>
        <div class="lg2-empty">{{ tr('When the customer will not pay, the goods can be taken back and sold; the sale settles the finance in full.') }}</div>
      </div>
    </template>
    <template v-else>
      <div class="lg2-card">
        <div class="lg2-head"><div class="ic"><span class="fa fa-truck" aria-hidden="true"></span></div>
          <div><h3>{{ tr('Repossession') }} · {{ v.goods }}</h3><small>{{ tr('Opened') }} {{ formatDate(r.openedDate) }} · {{ r.openedByName }} · {{ r.reason }}</small></div>
          <span class="sp"></span><span class="lg2-st">{{ tr(STATUS[r.statusCode]) }}</span>
          <!-- a reversal after approval (22 Dec 2026): the repossession not sold, or the sale -->
          <button v-if="r.canReverse" type="button" class="lg2-btn" @click="openReverse"><span class="fa fa-undo" aria-hidden="true"></span>{{ tr(r.statusCode === 'SOLD' ? 'Reverse the sale' : 'Reverse') }}</button></div>
        <div v-if="r.reversalStatusCode === 'PENDING'" class="lg2-foot">
          <small><span class="fa fa-inbox" aria-hidden="true"></span> {{ tr(r.reversalKindCode === 'SALE' ? 'Reversal of the sale waiting for approval in the Inbox' : 'Reversal waiting for approval in the Inbox') }} · {{ r.reversalRequestedBy }} · {{ r.reversalReason }}</small>
        </div>
        <div class="lg2-steps">
          <div v-for="(s, i) in STEPS" :key="s" :class="i < stepNo ? 'd' : i === stepNo ? 'n' : ''"><i></i>{{ tr(s) }}</div>
        </div>
        <div class="lg2-facts">
          <div><small>{{ tr('Goods price') }}</small><span>{{ v.goodsPrice == null ? '—' : formatAmount(v.goodsPrice) }} · {{ tr('bought') }} {{ formatDate(v.boughtOn) }}</span></div>
          <div><small>{{ tr('Approved by') }}</small><span>{{ r.decidedByName || '—' }}</span></div>
          <div><small>{{ tr('Owed when repossessed') }}</small><span>{{ r.owedAtRepossession == null ? '—' : formatAmount(r.owedAtRepossession) }}</span></div>
          <div><small>{{ tr('Taken back') }}</small><span>{{ r.takenDate ? formatDate(r.takenDate) : '—' }}</span></div>
          <div><small>{{ tr('Stored at') }}</small><span>{{ r.storage || '—' }}</span></div>
          <div><small>{{ tr('Condition') }}</small><span>{{ r.conditionCode ? tr(CONDITIONS[r.conditionCode] ?? r.conditionCode) : '—' }}</span></div>
          <div><small>{{ tr('Estimated value') }}</small><span>{{ r.estimatedValue == null ? '—' : formatAmount(r.estimatedValue) }}</span></div>
          <div v-if="r.salePrice != null"><small>{{ tr('Sold') }}</small><span>{{ formatAmount(r.salePrice) }} · {{ r.buyer }}</span></div>
          <div v-if="r.statusCode === 'SOLD' && (r.resaleLoss ?? 0) > 0"><small>{{ tr('Resale loss') }}</small><span class="rp-o">{{ formatAmount(r.resaleLoss ?? 0) }}</span></div>
          <div v-if="r.statusCode === 'SOLD' && (r.surplus ?? 0) > 0"><small>{{ tr(r.saleSurplusRule === 'INCOME' ? 'Surplus, kept as our income' : 'Surplus, returned to the customer') }}</small><span class="rp-o">{{ formatAmount(r.surplus ?? 0) }}</span></div>
          <div v-if="r.glTranSetId"><small>{{ tr('GL') }}</small><span class="rp-gl">{{ r.glTranSetId }}</span></div>
        </div>
        <div v-if="r.statusCode === 'PENDING'" class="lg2-foot">
          <small><span class="fa fa-inbox" aria-hidden="true"></span> {{ tr('Waiting for approval in the Inbox. Interest and late fees stop from the approval.') }}</small>
        </div>
      </div>

      <!-- the next step's own fields -->
      <div v-if="r.statusCode === 'APPROVED' && v.canWork" class="lg2-card">
        <div class="lg2-head"><div class="ic"><span class="fa fa-cube" aria-hidden="true"></span></div><div><h3>{{ tr('Goods taken back') }}</h3><small>{{ tr('Where the goods are now and what they are worth') }}</small></div></div>
        <div class="lg2-body">
          <label class="lg2-f"><small>{{ tr('Date taken back') }} <b>*</b></small><span class="lg2-in"><span class="fa fa-calendar" aria-hidden="true"></span><input v-model="t.takenDate" type="date" :min="r.openedDate" :max="v.today"></span></label>
          <label class="lg2-f"><small>{{ tr('Stored at') }} <b>*</b></small><span class="lg2-in"><span class="fa fa-home" aria-hidden="true"></span><input v-model="t.storage" maxlength="200"></span></label>
          <label class="lg2-f"><small>{{ tr('Condition') }} <b>*</b></small><span class="lg2-in"><span class="fa fa-wrench" aria-hidden="true"></span>
            <select v-model="t.conditionCode"><option value="">—</option><option v-for="(n, c) in CONDITIONS" :key="c" :value="c">{{ tr(n) }}</option></select></span></label>
          <label class="lg2-f"><small>{{ tr('Estimated value') }} <b>*</b></small><span class="lg2-in"><span class="fa fa-money" aria-hidden="true"></span><input v-model.number="t.estimatedValue" type="number" min="0" step="0.01"></span>
            <span v-if="v.goodsPrice != null" class="rp-hint">{{ tr('Goods price was') }} {{ formatAmount(v.goodsPrice) }}</span></label>
        </div>
        <div class="lg2-foot"><button type="button" class="lg2-btn p" :disabled="!t.takenDate || !t.storage || !t.conditionCode || !t.estimatedValue" @click="taken">
          <span class="fa fa-check" aria-hidden="true"></span>{{ tr('Save · goods taken back') }}</button></div>
      </div>

      <!-- the sale entered, waiting for a second user -->
      <div v-if="r.saleStatusCode === 'PENDING'" class="lg2-card">
        <div class="lg2-head"><div class="ic"><span class="fa fa-tags" aria-hidden="true"></span></div><div><h3>{{ tr('Sale waiting for approval') }}</h3>
          <small>{{ tr('Entered by') }} {{ r.saleByName }} · {{ r.saleDate ? formatDate(r.saleDate) : '' }}</small></div></div>
        <div class="lg2-facts">
          <div><small>{{ tr('Buyer') }}</small><span>{{ r.buyer }}</span></div>
          <div><small>{{ tr('Sale price') }}</small><span>{{ formatAmount(r.salePrice ?? 0) }}</span></div>
          <div><small>{{ tr('Received in our account') }}</small><span>{{ r.bankAccount }}</span></div>
          <div><small>{{ tr('Owed when repossessed') }}</small><span>{{ formatAmount(owed) }}</span></div>
          <div v-if="pendingLoss > 0"><small>{{ tr('Resale loss') }}</small><span class="rp-o">{{ formatAmount(pendingLoss) }}</span></div>
          <div v-if="pendingSurplus > 0"><small>{{ tr(r.saleSurplusRule === 'INCOME' ? 'Surplus, kept as our income' : 'Surplus, returned to the customer') }}</small><span class="rp-o">{{ formatAmount(pendingSurplus) }}</span></div>
        </div>
        <div class="lg2-foot"><small><span class="fa fa-inbox" aria-hidden="true"></span> {{ tr('Waiting for approval in the Inbox. Approving posts the GL, moves the bank account and closes the finance as settled.') }}</small></div>
      </div>

      <div v-if="r.statusCode === 'TAKEN' && v.canWork && r.saleStatusCode !== 'PENDING'" class="lg2-card">
        <div class="lg2-head"><div class="ic"><span class="fa fa-tags" aria-hidden="true"></span></div><div><h3>{{ tr('Sell the goods') }}</h3>
          <small>{{ tr('The sale settles the finance in full and closes it') }}</small></div></div>
        <div class="lg2-body">
          <label class="lg2-f"><small>{{ tr('Sale date') }} <b>*</b></small><span class="lg2-in"><span class="fa fa-calendar" aria-hidden="true"></span><input v-model="s.saleDate" type="date" :min="r.takenDate ?? r.openedDate" :max="v.today"></span></label>
          <label class="lg2-f"><small>{{ tr('Buyer') }} <b>*</b></small><span class="lg2-in"><span class="fa fa-user" aria-hidden="true"></span><input v-model="s.buyer" maxlength="200"></span></label>
          <label class="lg2-f"><small>{{ tr('Sale price') }} <b>*</b></small><span class="lg2-in"><span class="fa fa-money" aria-hidden="true"></span><input v-model.number="s.salePrice" type="number" min="0" step="0.01"></span>
            <span v-if="v.goodsPrice != null" class="rp-hint">{{ tr('Goods price was') }} {{ formatAmount(v.goodsPrice) }}<template v-if="r.estimatedValue != null"> · {{ tr('estimated value') }} {{ formatAmount(r.estimatedValue) }}</template></span></label>
          <label class="lg2-f"><small>{{ tr('Received in our account') }} <b>*</b></small><span class="lg2-in"><span class="fa fa-university" aria-hidden="true"></span>
            <select v-model="s.accountId"><option :value="null">—</option><option v-for="a in v.accounts" :key="a.accountId" :value="a.accountId">{{ a.label }}</option></select></span></label>
          <!-- a sale above what is owed (18 Dec 2026): the product's default, changeable on this deal -->
          <div class="lg2-f lg2-w"><small>{{ tr('If sold for more than owed') }}</small>
            <div class="rp-opts">
              <label v-for="o in SURPLUS" :key="o.code" :class="{ on: s.surplusRule === o.code }"><input v-model="s.surplusRule" type="radio" :value="o.code">
                <span><b>{{ tr(o.name) }}</b><small v-if="o.code === r.surplusRule">{{ tr('the product\'s default') }}</small></span></label>
            </div></div>
          <div v-if="price > 0" class="lg2-w rp-res">
            <div class="rp-line"><span>{{ tr('Owed when repossessed') }}</span><b>{{ formatAmount(owed) }}</b></div>
            <div class="rp-line"><span>{{ tr('Sale price') }}</span><b>{{ formatAmount(price) }}</b></div>
            <div v-if="loss > 0" class="rp-line rp-tot"><span>{{ tr('Resale loss') }}</span><b>{{ formatAmount(loss) }}</b></div>
            <div v-else-if="surplus > 0" class="rp-line rp-tot"><span>{{ tr(s.surplusRule === 'CUSTOMER' ? 'Surplus, returned to the customer' : 'Surplus, kept as our income') }}</span><b>{{ formatAmount(surplus) }}</b></div>
            <div class="rp-gl-box">
              <div><span>{{ tr('Dr') }} {{ account?.glCode ?? '…' }} {{ tr('our bank account') }}</span><b>{{ formatAmount(price) }}</b></div>
              <div v-if="loss > 0"><span>{{ tr('Dr') }} {{ tr('Finance Resale Losses') }}</span><b>{{ formatAmount(loss) }}</b></div>
              <div><span>{{ tr('Cr') }} {{ tr('the finance\'s receivables (principal, interest, late fees)') }}</span><b>{{ formatAmount(owed) }}</b></div>
              <div v-if="surplus > 0"><span>{{ tr('Cr') }} {{ s.surplusRule === 'CUSTOMER' ? '230104 ' + tr('Customer Unallocated Receipts') : tr('Resale surplus income') }}</span><b>{{ formatAmount(surplus) }}</b></div>
            </div>
          </div>
        </div>
        <div class="lg2-w"><ApproverPick v-model="saleApprover" type-code="COL_REPOSSESSION_SALE" /></div>
        <div class="lg2-foot"><small>{{ tr('Goes to the Inbox for approval when Collection Settings ask for it; the finance then closes as settled.') }}</small>
          <button type="button" class="lg2-btn p" :disabled="!s.saleDate || !s.buyer || price <= 0 || s.accountId == null" @click="sell">
            <span class="fa fa-check" aria-hidden="true"></span>{{ tr('Save the sale') }}</button></div>
      </div>
    </template>

    <Teleport to="body">
      <div v-if="pop === 'reverse' && r" class="lg2-veil" @click.self="pop = null">
        <div class="lg2-card lg2-pop" role="dialog" :aria-label="tr('Reverse')">
          <div class="lg2-head"><div class="ic"><span class="fa fa-undo" aria-hidden="true"></span></div>
            <div><h3>{{ tr(r.statusCode === 'SOLD' ? 'Reverse the sale' : 'Reverse the repossession') }}</h3><small>{{ v?.goods }}</small></div></div>
          <div class="lg2-body"><label class="lg2-f lg2-w"><small>{{ tr('Reason') }} <b>*</b></small><span class="lg2-in"><span class="fa fa-commenting-o" aria-hidden="true"></span><input v-model="revReason" maxlength="500"></span></label>
            <div class="lg2-w"><ApproverPick v-model="revApprover" :type-code="r.statusCode === 'SOLD' ? 'COL_REPOSSESSION_SALE_REVERSE' : 'COL_REPOSSESSION_REVERSE'" /></div>
            <div class="lg2-note lg2-w">{{ tr(r.statusCode === 'SOLD'
              ? 'On approval the sale\'s GL is reversed, the money leaves the bank account and the finance is active again. The goods stay taken back.'
              : 'On approval the repossession stops and End of Day runs the finance again.') }}</div></div>
          <div class="lg2-foot"><button type="button" class="lg2-btn" @click="pop = null">{{ tr('Cancel') }}</button>
            <button type="button" class="lg2-btn p" :disabled="!revReason.trim()" @click="reverseIt"><span class="fa fa-undo" aria-hidden="true"></span>{{ tr('Reverse') }}</button></div>
        </div>
      </div>
      <div v-if="pop === 'open'" class="lg2-veil" @click.self="pop = null">
        <div class="lg2-card lg2-pop" role="dialog" :aria-label="tr('Open a repossession')">
          <div class="lg2-head"><div class="ic"><span class="fa fa-truck" aria-hidden="true"></span></div><div><h3>{{ tr('Open a repossession') }}</h3><small>{{ v?.goods }}</small></div></div>
          <div class="lg2-body"><label class="lg2-f lg2-w"><small>{{ tr('Reason') }} <b>*</b></small><span class="lg2-in"><span class="fa fa-commenting-o" aria-hidden="true"></span><input v-model="reason" maxlength="500"></span></label>
            <div class="lg2-w"><ApproverPick v-model="openApprover" type-code="COL_REPOSSESSION" /></div>
            <div class="lg2-note lg2-w">{{ tr('Goes to the Inbox for approval when Collection Settings ask for it. From the approval, End of Day stops interest and late fees on the finance.') }}</div></div>
          <div class="lg2-foot"><button type="button" class="lg2-btn" @click="pop = null">{{ tr('Cancel') }}</button>
            <button type="button" class="lg2-btn p" :disabled="!reason.trim()" @click="openIt"><span class="fa fa-check" aria-hidden="true"></span>{{ tr('Open the repossession') }}</button></div>
        </div>
      </div>
    </Teleport>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue'
import { tr } from '@/shared/layout/language'
import { formatAmount } from '@/shared/format/money'
import { formatDate } from '@/shared/format/datetime'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { phase3Api, type ColRepossessionView } from '../api/phase3.api'
import { messageOf } from './collection'
import ApproverPick from '@/modules/wfe/components/ApproverPick.vue'

const props = defineProps<{ loanId: number }>()
const STATUS: Record<string, string> = { PENDING: 'Waiting for approval', APPROVED: 'Approved', TAKEN: 'Goods taken back', SOLD: 'Sold · finance settled', REJECTED: 'Rejected' }
const STEPS = ['Opened', 'Approved', 'Goods taken back', 'Sold']
const CONDITIONS: Record<string, string> = { GOOD: 'Good', USED: 'Used', DAMAGED: 'Damaged' }
const v = ref<ColRepossessionView | null>(null)
const r = computed(() => v.value?.repossession ?? null)
const stepNo = computed(() => ({ PENDING: 0, APPROVED: 1, TAKEN: 2, SOLD: 4, REJECTED: 0 })[r.value?.statusCode ?? 'PENDING'])
const pop = ref<'open' | 'reverse' | null>(null)
const revReason = ref('')
const revApprover = ref<string | null>(null)
const reason = ref('')
const openApprover = ref<string | null>(null)
const saleApprover = ref<string | null>(null)
const t = reactive({ takenDate: '', storage: '', conditionCode: '', estimatedValue: null as number | null })
const s = reactive({ saleDate: '', buyer: '', salePrice: null as number | null, accountId: null as number | null, surplusRule: 'CUSTOMER' as 'CUSTOMER' | 'INCOME' })
const SURPLUS = [{ code: 'CUSTOMER', name: 'Return it to the customer' }, { code: 'INCOME', name: 'Keep it as our income' }] as const
const price = computed(() => Number(s.salePrice) || 0)
const owed = computed(() => r.value?.owedAtRepossession ?? 0)
const loss = computed(() => Math.max(0, Math.round((owed.value - price.value) * 100) / 100))
const surplus = computed(() => Math.max(0, Math.round((price.value - owed.value) * 100) / 100))
const pendingLoss = computed(() => Math.max(0, Math.round((owed.value - (r.value?.salePrice ?? 0)) * 100) / 100))
const pendingSurplus = computed(() => Math.max(0, Math.round(((r.value?.salePrice ?? 0) - owed.value) * 100) / 100))
const account = computed(() => v.value?.accounts.find((a) => a.accountId === s.accountId) ?? null)
async function run(f: () => Promise<ColRepossessionView>) { try { v.value = await f(); pop.value = null } catch (e) { showError(messageOf(e)) } }
const openIt = () => run(() => phase3Api.openRepossession(props.loanId, reason.value.trim(), openApprover.value))
const taken = () => run(() => phase3Api.goodsTaken(props.loanId, { takenDate: t.takenDate, storage: t.storage, conditionCode: t.conditionCode, estimatedValue: Number(t.estimatedValue) }))
const sell = () => run(() => phase3Api.sale(props.loanId, { saleDate: s.saleDate, buyer: s.buyer, salePrice: price.value, accountId: s.accountId!, surplusRule: s.surplusRule, pickedApprover: saleApprover.value }))
function openReverse() { revReason.value = ''; revApprover.value = null; pop.value = 'reverse' }
async function reverseIt() {
  await run(() => phase3Api.reverseRepossession(props.loanId, revReason.value.trim(), revApprover.value))
  if (pop.value === null) showSuccess(tr(r.value?.reversalStatusCode === 'PENDING' ? 'Reversal sent to the Inbox for approval.' : 'Reversed.'))
}
onMounted(async () => { await run(() => phase3Api.repossession(props.loanId)); s.surplusRule = r.value?.surplusRule ?? 'CUSTOMER' })
defineExpose({ fill: (x: Partial<typeof s>) => Object.assign(s, x) })
</script>

<style scoped>
.rp-hint { color: #5b6b7b; font-size: 12.5px; margin-top: 4px; }
.rp-gl { color: #0f6e6e; font-weight: 600; }
.rp-o { color: #b4560c; font-weight: 600; }
.rp-opts { display: flex; gap: 10px; flex-wrap: wrap; }
.rp-opts label { display: flex; gap: 8px; align-items: flex-start; border: 1px solid #d5dde6; border-radius: 8px; padding: 8px 12px; cursor: pointer; font-size: 14px; }
.rp-opts label.on { border-color: var(--cl-navy); background: #f3f6fa; }
.rp-opts small { display: block; color: #5b6b7a; font-size: 12px; }
.rp-res { border: 1px solid #e3e8ec; border-radius: 10px; padding: 10px 14px; display: grid; gap: 4px; }
.rp-line { display: flex; justify-content: space-between; font-size: 14px; }
.rp-tot { border-top: 1px solid #e3e8ec; padding-top: 6px; font-weight: 600; color: #b4560c; }
.rp-gl-box { background: #f6faf9; border: 1px solid #d6ebe6; border-radius: 8px; padding: 8px 12px; font-size: 13px; margin-top: 6px; display: grid; gap: 2px; }
.rp-gl-box div { display: flex; justify-content: space-between; gap: 10px; }
</style>
