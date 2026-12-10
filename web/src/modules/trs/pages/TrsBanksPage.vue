<template>
  <!-- Treasury > Banks (agreed with Ahmed, 10 Dec 2026). A bank has facilities; a facility has tranches, and a tranche is the loan. Each bank
       has three GL accounts (principal, accrued interest payable, interest expense) and our current accounts at it; the totals are read from
       the GL. The bank's default rate is a base rate from Admin + margin %; a facility can override it. -->
  <div class="fx fc tb">
    <div class="fx-head">
      <div>
        <nav class="fc-crumbs" :aria-label="tr('Breadcrumb')">
          <RouterLink to="/">{{ tr('Home') }}</RouterLink><span aria-hidden="true">›</span>
          <span>{{ tr('Treasury') }}</span><span aria-hidden="true">›</span>
          <b>{{ tr('Banks') }}</b>
        </nav>
        <h1>{{ tr('Banks') }}</h1>
      </div>
      <div class="fx-actions">
        <button type="button" class="fx-btn" :disabled="loading" @click="loadAll"><span class="fa" :class="loading ? 'fa-spinner fa-spin' : 'fa-refresh'" aria-hidden="true"></span>{{ tr('Refresh') }}</button>
      </div>
    </div>

    <div class="tb-layout">
      <aside class="fx-card tb-list" :aria-label="tr('Banks')">
        <button v-if="canEdit && options" type="button" class="fx-btn fx-btn--teal tb-add" @click="openBank(false)"><span class="fa fa-plus" aria-hidden="true"></span>{{ tr('New bank') }}</button>
        <button v-for="b in banks" :key="b.bankId" type="button" class="tb-bank" :class="{ on: b.bankId === bankId, off: !b.isActive }" :aria-pressed="b.bankId === bankId" @click="pick(b.bankId)">
          <b>{{ b.bankName }}</b>
          <small>{{ b.bankCode }} · {{ b.facilities }} {{ b.facilities === 1 ? tr('facility') : tr('facilities') }} · {{ tr('due') }} {{ money(b.totalDue) }}<template v-if="!b.isActive"> · {{ tr('Inactive') }}</template></small>
        </button>
        <div v-if="!banks.length && !loading" class="fx-empty">{{ tr('No banks yet.') }}</div>
      </aside>

      <section v-if="bank" class="fx-card tb-main">
        <header class="tb-head">
          <span class="tb-logo" aria-hidden="true">{{ initials }}</span>
          <div>
            <h2>{{ bank.bankNameEn }}</h2>
            <small>{{ bank.bankCode }}<template v-if="bank.cbeCode"> · {{ tr('CBE code') }} {{ bank.cbeCode }}</template><template v-if="bank.swiftBic"> · SWIFT {{ bank.swiftBic }}</template>
              · <span class="fx-chip" :class="kycChip">{{ kycText }}</span></small>
          </div>
          <div class="tb-head-btns">
            <button v-if="canEdit" type="button" class="fx-btn fx-btn--sm" @click="openBank(true)"><span class="fa fa-pencil" aria-hidden="true"></span>{{ tr('Edit') }}</button>
          </div>
        </header>

        <!-- the bank's loan account, read from its GL accounts -->
        <div class="tb-kpis">
          <div class="tb-kpi"><small>{{ tr('Principal outstanding') }}</small><b>{{ formatAmount(bank.principal.balance) }}</b><span>{{ glLabel(bank.principal) }}</span></div>
          <div class="tb-kpi"><small>{{ tr('Interest payable') }}</small><b>{{ formatAmount(bank.interestPayable.balance) }}</b><span>{{ glLabel(bank.interestPayable) }}</span></div>
          <div class="tb-kpi due"><small>{{ tr('Total due') }}</small><b>{{ formatAmount(bank.totalDue) }}</b><span>{{ tr('principal + interest payable') }}</span></div>
          <div class="tb-kpi"><small>{{ tr('Interest expense this year') }}</small><b>{{ formatAmount(bank.interestExpenseYtd.balance) }}</b><span>{{ glLabel(bank.interestExpenseYtd) }}</span></div>
        </div>

        <div class="fc-tabs" role="tablist">
          <button type="button" role="tab" class="fc-tab" :aria-selected="tab === 'setup'" @click="tab = 'setup'">{{ tr('Setup') }}</button>
          <button type="button" role="tab" class="fc-tab" :aria-selected="tab === 'facilities'" @click="tab = 'facilities'">
            {{ tr('Facilities and tranches') }}<em>{{ bank.facilities.length }}</em></button>
        </div>

        <template v-if="tab === 'setup'">
          <div class="tb-sec">
            <h3><span class="fa fa-percent" aria-hidden="true"></span>{{ tr('Default rate') }} <small>· {{ tr('new facilities start from it and can override it') }}</small></h3>
            <dl class="tb-facts">
              <div><dt>{{ tr('Rate type') }}</dt><dd>{{ bank.rateTypeCode === 'FIXED' ? tr('Fixed') : tr('Floating') }}</dd></div>
              <div><dt>{{ tr('Rate') }}</dt><dd>{{ bank.rateText }}</dd></div>
              <div><dt>{{ tr('All-in rate today') }}</dt><dd><b>{{ bank.allInTodayPct === null ? '—' : bank.allInTodayPct.toFixed(2) + '%' }}</b></dd></div>
              <div><dt>{{ tr('Day basis') }}</dt><dd>{{ dayBasis(bank.interestDayBasisCode) }}</dd></div>
              <div><dt>{{ tr('Interest paid') }}</dt><dd>{{ bank.interestPaymentCode ? tr(payments[bank.interestPaymentCode] ?? label(bank.interestPaymentCode)) : '—' }}</dd></div>
            </dl>
            <p class="tb-hint">{{ tr('Interest is worked out every day with the base rate in force that day plus the margin.') }}</p>
          </div>

          <div class="tb-sec tb-split">
            <div>
              <h3><span class="fa fa-book" aria-hidden="true"></span>{{ tr('GL accounts of this bank') }}</h3>
              <table class="fx-table">
                <thead><tr><th>{{ tr('Account') }}</th><th>GL</th><th class="fx-r">{{ tr('Balance') }}</th></tr></thead>
                <tbody>
                  <tr v-for="g in glRows" :key="g.what">
                    <td>{{ g.gl.name ?? tr('Not set') }}<br><small class="tb-muted">{{ tr(g.what) }}</small></td>
                    <td class="tb-code">{{ g.gl.code ?? '—' }}</td>
                    <td class="fx-r">{{ formatAmount(g.gl.balance) }}</td>
                  </tr>
                </tbody>
              </table>
              <button v-if="canEdit && !hasGl" type="button" class="fx-btn fx-btn--sm tb-mt" @click="openGl"><span class="fa fa-plus" aria-hidden="true"></span>{{ tr('Create its GL accounts') }}</button>
            </div>
            <div>
              <h3><span class="fa fa-university" aria-hidden="true"></span>{{ tr('Our current accounts at this bank') }}</h3>
              <table class="fx-table">
                <thead><tr><th>{{ tr('Account') }}</th><th>{{ tr('Currency') }}</th><th>GL</th><th class="fx-r">{{ tr('Balance') }}</th></tr></thead>
                <tbody>
                  <tr v-for="a in bank.accounts" :key="a.accountId" :class="{ 'tb-off': !a.isActive }">
                    <td>
                      <button v-if="canEdit" type="button" class="tb-link" @click="openAccount(a)">{{ a.glName ?? a.accountNo }}</button>
                      <template v-else>{{ a.glName ?? a.accountNo }}</template>
                      <br><small class="tb-muted">{{ tr('No.') }} {{ a.accountNo }} · {{ tr(label(a.accountTypeCode)) }}<template v-if="!a.isActive"> · {{ tr('Inactive') }}</template></small>
                    </td>
                    <td>{{ a.currencyCode }}</td>
                    <td class="tb-code">{{ a.glCode ?? '—' }}</td>
                    <td class="fx-r">{{ formatAmount(a.balance) }}</td>
                  </tr>
                  <tr v-if="!bank.accounts.length"><td colspan="4" class="tb-muted">{{ tr('No current accounts yet.') }}</td></tr>
                </tbody>
              </table>
              <button v-if="canEdit" type="button" class="fx-btn fx-btn--sm tb-mt" @click="openAccount(null)"><span class="fa fa-plus" aria-hidden="true"></span>{{ tr('Current account') }}</button>
            </div>
          </div>

          <div class="tb-sec">
            <h3><span class="fa fa-user-circle-o" aria-hidden="true"></span>{{ tr('Relationship and compliance') }}</h3>
            <dl class="tb-facts">
              <div><dt>{{ tr('Relationship manager') }}</dt><dd>{{ bank.relationshipManagerName ?? '—' }}</dd></div>
              <div><dt>{{ tr('Email') }}</dt><dd>{{ bank.relationshipManagerEmail ?? '—' }}</dd></div>
              <div><dt>{{ tr('Phone') }}</dt><dd>{{ bank.relationshipManagerPhone ?? '—' }}</dd></div>
              <div><dt>{{ tr('KYC status') }}</dt><dd>{{ kycText }}</dd></div>
              <div><dt>{{ tr('KYC reviewed') }}</dt><dd>{{ bank.kycReviewDate ? formatDate(bank.kycReviewDate) : '—' }}</dd></div>
              <div><dt>{{ tr('KYC expires') }}</dt><dd>{{ bank.kycExpiryDate ? formatDate(bank.kycExpiryDate) : '—' }}</dd></div>
            </dl>
          </div>
        </template>

        <div v-else class="tb-sec">
          <div class="fx-table-wrap">
            <table class="fx-table">
              <thead><tr><th>{{ tr('Facility › Tranche (the loan)') }}</th><th>{{ tr('Rate') }}</th><th>{{ tr('Received') }}</th><th>{{ tr('Matures') }}</th>
                <th class="fx-r">{{ tr('Amount') }}</th><th class="fx-r">{{ tr('Repaid') }}</th><th class="fx-r">{{ tr('Outstanding') }}</th></tr></thead>
              <tbody>
                <template v-for="f in bank.facilities" :key="f.facilityId">
                  <tr class="tb-frow">
                    <td><b>{{ f.facilityRef }}</b><span v-if="f.facilityStatus !== 'ACTIVE'" class="fx-chip fx-chip--plain tb-ml">{{ tr(label(f.facilityStatus)) }}</span>
                      <br><small class="tb-muted">{{ tr('Limit') }} {{ formatAmount(f.approvedLimit) }} · {{ tr('free') }} {{ formatAmount(f.free) }}</small></td>
                    <td>{{ f.rateText }}<small v-if="!f.isBankRateUsed" class="tb-over"> ({{ tr('overridden') }})</small></td>
                    <td></td><td class="tb-nw">{{ formatDate(f.maturityDate) }}</td><td></td><td></td>
                    <td class="fx-r"><b>{{ formatAmount(f.outstanding) }}</b></td>
                  </tr>
                  <tr v-for="t in f.tranches" :key="t.trancheId">
                    <td class="tb-indent">{{ t.trancheName }}<span v-if="t.statusCode !== 'ACTIVE'" class="fx-chip fx-chip--plain tb-ml">{{ t.statusCode === 'DRAFT' ? tr('Not received') : tr(label(t.statusCode)) }}</span></td>
                    <td class="tb-muted">{{ tr('as the facility') }}</td>
                    <td class="tb-nw">{{ t.releasedDate ? formatDate(t.releasedDate) : '—' }}</td>
                    <td class="tb-nw">{{ t.maturityDate ? formatDate(t.maturityDate) : '—' }}</td>
                    <td class="fx-r">{{ formatAmount(t.amount) }}</td>
                    <td class="fx-r">{{ formatAmount(t.repaid) }}</td>
                    <td class="fx-r">{{ formatAmount(t.outstanding) }}</td>
                  </tr>
                  <tr v-if="!f.tranches.length"><td colspan="7" class="tb-indent tb-muted">{{ tr('No tranches yet.') }}</td></tr>
                </template>
                <tr v-if="!bank.facilities.length"><td colspan="7" class="tb-muted">{{ tr('This bank has no facilities yet.') }}</td></tr>
              </tbody>
            </table>
          </div>
          <p class="tb-hint">{{ tr('Each tranche is a loan: paid into our current account, repaid with its interest.') }}
            {{ tr('Facilities and tranches are added and changed in') }} <RouterLink :to="{ name: 'trs-bank-limits' }">{{ tr('Treasury › Bank Limits') }}</RouterLink>.</p>
        </div>
      </section>
      <section v-else-if="!loading" class="fx-card tb-main fx-empty">{{ tr('Choose a bank.') }}</section>
    </div>

    <TrsBankDialog v-if="options" v-model:visible="dlg.bank" :bank="editBank" :options="options" @saved="afterBankSaved" />
    <TrsBankAccountDialog v-if="options && bank" v-model:visible="dlg.account" :bank-id="bank.bankId" :bank-name="bank.bankNameEn" :account="editAccount"
                          :options="options" @saved="loadBank" />

    <Crm360Dialog v-model:visible="dlg.gl" :title="tr('Create its GL accounts')" :subtitle="bank?.bankNameEn ?? ''" icon="fa-book" :busy="busy" :width="620">
      <label class="fc-field"><span>{{ tr("The bank's name in the account names") }}<b> *</b></span><input v-model="glName" class="fx-search" maxlength="60"></label>
      <p class="tb-hint">{{ tr('These three accounts are added, with the next free codes:') }}</p>
      <ul class="tb-gl-list">
        <li>2201xx · Bank Loan - {{ glName || '…' }} - Principal</li>
        <li>2101xx · Accrued Interest Payable - {{ glName || '…' }}</li>
        <li>5101xx · Interest Expense - {{ glName || '…' }}</li>
      </ul>
      <template #footer>
        <button type="button" class="fx-btn" :disabled="busy" @click="dlg.gl = false"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Cancel') }}</button>
        <button type="button" class="fx-btn fx-btn--teal" :disabled="busy || !glName.trim()" @click="createGl"><span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-check'" aria-hidden="true"></span>{{ tr('Create') }}</button>
      </template>
    </Crm360Dialog>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import { computed, onMounted, reactive, ref } from 'vue'
import { hasPermission } from '@/shared/auth/session'
import { showError } from '@/shared/feedback/feedback'
import { formatDate } from '@/shared/format/datetime'
import { formatAmount } from '@/shared/format/money'
import { tr } from '@/shared/layout/language'
import Crm360Dialog from '@/modules/crm/components/Crm360Dialog.vue'
import { trsBanksApi, type TrsBankCurrentAccount, type TrsBankDetail, type TrsBankListItem, type TrsBanksOptions, type TrsGlBalance } from '../api/trsBanks.api'
import TrsBankAccountDialog from '../components/TrsBankAccountDialog.vue'
import TrsBankDialog from '../components/TrsBankDialog.vue'
import { label, money, save } from '../components/trs'

const canEdit = hasPermission('TRS.EDIT')
const banks = ref<TrsBankListItem[]>([])
const bank = ref<TrsBankDetail | null>(null)
const options = ref<TrsBanksOptions | null>(null)
const bankId = ref<number | null>(null)
const loading = ref(false)
const busy = ref(false)
const tab = ref<'setup' | 'facilities'>('setup')
const dlg = reactive({ bank: false, account: false, gl: false })
const editBank = ref<TrsBankDetail | null>(null)
const editAccount = ref<TrsBankCurrentAccount | null>(null)
const glName = ref('')

async function loadAll() {
  loading.value = true
  try {
    const [list, opts] = await Promise.all([trsBanksApi.list(), trsBanksApi.options()])
    banks.value = list
    options.value = opts
    if (!list.some((b) => b.bankId === bankId.value)) bankId.value = list[0]?.bankId ?? null
    await loadBank()
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  } finally {
    loading.value = false
  }
}
onMounted(loadAll)

async function loadBank() {
  if (bankId.value === null) { bank.value = null; return }
  try {
    bank.value = await trsBanksApi.get(bankId.value)
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  }
}

async function pick(id: number) {
  bankId.value = id
  await loadBank()
}

function openBank(edit: boolean) {
  editBank.value = edit ? bank.value : null
  dlg.bank = true
}

async function afterBankSaved(id: number) {
  bankId.value = id
  await loadAll()
}

function openAccount(a: TrsBankCurrentAccount | null) {
  editAccount.value = a
  dlg.account = true
}

// the bank's name in its GL account names: NBE, CIB, Banque Misr
function openGl() {
  const code = bank.value?.bankCode ?? ''
  glName.value = code.length <= 4 ? code : code.toLowerCase().split('_').map((w) => w.charAt(0).toUpperCase() + w.slice(1)).join(' ')
  dlg.gl = true
}

async function createGl() {
  if (!bank.value) return
  busy.value = true
  await save(() => trsBanksApi.createGl(bank.value!.bankId, glName.value.trim()), 'GL accounts created.', () => { dlg.gl = false })
  busy.value = false
  await loadAll()
}

// NBE, CIB, BM (Banque Misr)
const initials = computed(() => {
  const words = (bank.value?.bankCode ?? '').split('_').filter(Boolean)
  return (words.length === 1 ? words[0]!.slice(0, 4) : words.map((w) => w.charAt(0)).join('').slice(0, 3)) || '—'
})
const hasGl = computed(() => !!(bank.value && (bank.value.principal.code || bank.value.interestPayable.code || bank.value.interestExpenseYtd.code)))
const glLabel = (g: TrsGlBalance) => (g.code ? `GL ${g.code} ${g.name ?? ''}` : tr('GL account not set'))
const glRows = computed(() => bank.value
  ? [{ what: 'Liability · tranches received, not repaid yet', gl: bank.value.principal },
      { what: 'Liability · interest owed, not paid yet', gl: bank.value.interestPayable },
      { what: 'P&L · cost of the bank\'s money, this year', gl: bank.value.interestExpenseYtd }]
  : [])
const payments: Record<string, string> = { MONTHLY: 'Monthly', QUARTERLY: 'Quarterly', SEMI_ANNUAL: 'Every six months', AT_MATURITY: 'At maturity' }
const dayBasis = (c: string) => ({ ACTUAL_365: 'Actual / 365', ACTUAL_360: 'Actual / 360', THIRTY_360: '30 / 360' } as Record<string, string>)[c] ?? c

const kycText = computed(() => {
  const b = bank.value
  if (!b) return ''
  if (b.kycStatus === 'CURRENT') return b.kycExpiryDate ? `${tr('KYC valid to')} ${formatDate(b.kycExpiryDate)}` : tr('KYC valid')
  return `${tr('KYC')} ${tr(label(b.kycStatus)).toLowerCase()}`
})
const kycChip = computed(() => ({ CURRENT: 'fx-chip--ok', EXPIRING: 'fx-chip--warn', PENDING: 'fx-chip--warn' } as Record<string, string>)[bank.value?.kycStatus ?? ''] ?? 'fx-chip--bad')
</script>

<style scoped>
.tb { --tb-ink: #10223a; --tb-ink2: #2b3d4f; }
.tb-layout { display: grid; grid-template-columns: 260px minmax(0, 1fr); gap: 16px; align-items: start; }
.tb-list { padding: 8px; }
.tb-add { width: 100%; justify-content: center; margin-bottom: 8px; }
.tb-bank { display: block; width: 100%; text-align: start; border: 1px solid var(--fin-line); background: #fff; border-radius: 10px; padding: 10px 12px; margin-bottom: 8px; cursor: pointer; color: var(--tb-ink); font: inherit; }
.tb-bank b { display: block; font-size: 14.5px; }
.tb-bank small { color: var(--tb-ink2); }
.tb-bank.on { border-color: var(--fin-teal-600); background: var(--fin-teal-50); box-shadow: inset 4px 0 0 var(--fin-teal-600); }
.tb-bank.off b { text-decoration: line-through; }
.tb-main { padding: 0; overflow: hidden; }
.tb-head { display: flex; align-items: center; gap: 14px; padding: 16px 18px; border-bottom: 1px solid var(--fin-line); }
.tb-head h2 { margin: 0; font-size: 20px; color: var(--tb-ink); }
.tb-head small { color: var(--tb-ink2); }
.tb-head-btns { margin-inline-start: auto; display: flex; gap: 8px; }
.tb-logo { width: 46px; height: 46px; border-radius: 12px; background: var(--fin-teal-600); color: #fff; display: grid; place-items: center; font-weight: 800; flex: none; }
.tb-kpis { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); border-bottom: 1px solid var(--fin-line); }
.tb-kpi { padding: 14px 18px; border-inline-end: 1px solid var(--fin-line); min-width: 0; }
.tb-kpi:last-child { border-inline-end: 0; }
.tb-kpi small { color: var(--tb-ink2); font-size: 12.5px; }
.tb-kpi b { display: block; font-size: 20px; margin-top: 3px; font-variant-numeric: tabular-nums; color: var(--tb-ink); }
.tb-kpi span { font-size: 12px; color: var(--tb-ink2); }
.tb-kpi.due { background: #f6fbfa; }
.tb-kpi.due b { color: var(--fin-teal-700); }
.tb-sec { padding: 16px 18px; border-bottom: 1px solid var(--fin-line-soft); }
.tb-sec:last-child { border-bottom: 0; }
.tb-sec h3 { margin: 0 0 12px; font-size: 15px; display: flex; align-items: center; gap: 8px; color: var(--tb-ink); }
.tb-sec h3 .fa { color: var(--fin-teal-600); }
.tb-sec h3 small { font-weight: 500; color: var(--tb-ink2); }
.tb-facts { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 12px 16px; margin: 0; }
.tb-facts dt { font-size: 12.5px; font-weight: 700; color: var(--tb-ink2); }
.tb-facts dd { margin: 3px 0 0; color: var(--tb-ink); }
.tb-split { display: grid; grid-template-columns: 1fr 1fr; gap: 20px; }
.tb-hint { font-size: 12.5px; color: var(--tb-ink2); margin: 10px 0 0; }
.tb-muted { color: var(--tb-ink2); }
.tb-code { font-family: ui-monospace, monospace; font-weight: 700; }
.tb-mt { margin-top: 10px; }
.tb-ml { margin-inline-start: 6px; }
.tb-nw { white-space: nowrap; }
.tb-frow { background: #f6f9fa; }
.tb-indent { padding-inline-start: 28px !important; }
.tb-over { color: #8a3a0a; }
.tb-off { opacity: .7; }
.tb-link { border: 0; background: none; padding: 0; font: inherit; color: var(--fin-teal-700); font-weight: 600; cursor: pointer; text-align: start; }
.tb-link:hover { text-decoration: underline; }
.tb-gl-list { margin: 6px 0 0; padding-inline-start: 20px; color: var(--tb-ink); line-height: 1.8; }
@media (max-width: 900px) {
  .tb-layout, .tb-split { grid-template-columns: 1fr; }
  .tb-kpis { grid-template-columns: 1fr 1fr; }
  .tb-facts { grid-template-columns: 1fr 1fr; }
}
</style>
