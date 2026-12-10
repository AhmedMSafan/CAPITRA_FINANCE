<template>
  <!-- Treasury > Bank Limits (agreed with Ahmed, 5 Nov 2026; simplified 10 Dec 2026): the banks as buttons, one row per facility (its
       tranche › sublimit rows when opened), exact amounts, bars for used (teal) and reserved (orange). What can be drawn at a node is the
       smallest of what is free there and above it. The row clicked opens below the table: movements, details, bank rules. -->
  <div class="fx fc trs">
    <div class="fx-head">
      <div>
        <nav class="fc-crumbs" :aria-label="tr('Breadcrumb')">
          <RouterLink to="/">{{ tr('Home') }}</RouterLink><span aria-hidden="true">›</span>
          <span>{{ tr('Treasury') }}</span><span aria-hidden="true">›</span>
          <b>{{ tr('Bank Limits') }}</b>
        </nav>
        <h1>{{ tr('Bank Limits') }}</h1>
        <p class="trs-lead">{{ tr("Each bank's facilities as a tree: facility, released tranches, and the sublimits that fund our business lines.") }}</p>
      </div>
      <div class="fx-actions">
        <button type="button" class="fx-btn" @click="openManual(5)"><span class="fa fa-question-circle" aria-hidden="true"></span>{{ tr('Help') }}</button>
        <button type="button" class="fx-btn" :disabled="loading" @click="load"><span class="fa" :class="loading ? 'fa-spinner fa-spin' : 'fa-refresh'" aria-hidden="true"></span>{{ tr('Refresh') }}</button>
        <button v-if="canEdit" type="button" class="fx-btn fx-btn--teal" :disabled="!banks.length" @click="openFacility(null)">
          <span class="fa fa-plus" aria-hidden="true"></span>{{ tr('New Facility') }}</button>
      </div>
    </div>

    <!-- simplified (Ahmed, 10 Dec 2026): three totals, the banks as buttons, one row per facility with exact amounts, details under the table -->
    <div class="trs-kpis">
      <div v-for="k in kpis" :key="k.label" class="fx-card trs-kpi">
        <span class="trs-k">{{ tr(k.label) }}</span>
        <b>{{ k.value }}</b>
        <small>{{ k.note }}</small>
      </div>
    </div>

    <div class="trs-banks" role="tablist" :aria-label="tr('Banks')">
      <button v-for="b in banks" :key="b.bankId" type="button" role="tab" class="trs-bank" :class="{ on: b.bankId === bankId }" :aria-selected="b.bankId === bankId" @click="pickBank(b)">
        {{ b.bankName }}<span>{{ money(b.available) }} {{ tr('free') }}</span>
      </button>
      <div v-if="!banks.length && !loading" class="fx-empty">{{ tr('No bank facilities yet.') }}</div>
    </div>

    <section class="fx-card trs-table">
      <div class="trs-row trs-row--head" aria-hidden="true">
        <span></span><span>{{ tr('Facility') }}</span><span class="trs-hide">{{ tr('Used') }}</span><span class="num trs-hide">{{ tr('Limit') }}</span><span class="num">{{ tr('Available') }}</span>
      </div>
      <div v-for="r in rows" :key="r.key" class="trs-row" :class="{ on: r.key === selKey, kid: r.level > 0 }">
        <button v-if="r.hasKids" type="button" class="trs-caret" :aria-expanded="r.open" :aria-label="(r.open ? tr('Collapse') : tr('Expand')) + ' ' + r.name" @click="toggle(r.key)">
          <span class="fa" :class="r.open ? 'fa-chevron-down' : 'fa-chevron-right'" aria-hidden="true"></span></button>
        <span v-else></span>
        <button type="button" class="trs-pick" :aria-pressed="r.key === selKey" @click="selKey = selKey === r.key ? '' : r.key">
          <span class="trs-name">
            <b>{{ r.name }}<span v-if="r.status !== 'ACTIVE'" class="fx-chip" :class="statusChip(r.status)">{{ tr(label(r.status)) }}</span>
              <span v-if="r.rules" class="trs-rulecount">{{ r.rules }} {{ tr('bank rules') }}</span></b>
            <small>{{ r.sub }}</small>
          </span>
          <span class="trs-use trs-hide">
            <span class="trs-bar"><span class="o" :style="{ width: pct(r.out, r.approved) + '%' }"></span><span class="r" :style="{ width: pct(r.res, r.approved) + '%' }"></span></span>
            <small>{{ formatAmount(r.out) }} {{ tr('used') }}<template v-if="r.res"> · {{ formatAmount(r.res) }} {{ tr('reserved') }}</template></small>
          </span>
          <span class="num trs-hide">{{ formatAmount(r.approved) }}</span>
          <span class="num trs-avail" :class="r.availCls">{{ r.status === 'DRAFT' ? tr('Not released') : formatAmount(r.avail) }}</span>
        </button>
      </div>
      <div v-if="bank && !bank.facilities.length" class="fx-empty">{{ tr('This bank has no open facility.') }}</div>
      <small v-if="rows.length && !sel" class="trs-hint"><span class="fa fa-hand-pointer-o" aria-hidden="true"></span> {{ tr('Click a row to see its movements, details and bank rules.') }}</small>
    </section>

    <!-- the row clicked: movements, details, bank rules -->
    <section v-if="sel" class="fx-card trs-drawer">
      <header class="trs-drawer-head">
        <div><span class="trs-k">{{ tr(sel.kind) }}</span><h2>{{ sel.name }}</h2><small class="trs-muted">{{ sel.sub }}</small></div>
        <button type="button" class="fx-btn fx-btn--sm" :aria-label="tr('Close')" @click="selKey = ''"><span class="fa fa-times" aria-hidden="true"></span></button>
      </header>
      <div class="fc-tabs" role="tablist">
        <button v-for="t in drawerTabs" :key="t.key" type="button" role="tab" class="fc-tab" :aria-selected="tab === t.key" @click="tab = t.key">
          {{ tr(t.label) }}<small v-if="t.count !== null" class="trs-count">{{ t.count }}</small></button>
      </div>

      <!-- the line's transactions, simply (Ahmed, 10 Dec 2026): balance before, amount, balance after; holds for unpaid payments are not listed -->
      <div v-if="tab === 'moves'" class="fx-table-wrap">
        <div v-if="movesLoading" class="trs-muted"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span> {{ tr('Loading...') }}</div>
        <table v-else-if="moveRows.length" class="fx-table trs-mtable">
          <thead><tr><th>{{ tr('Date') }}</th><th>{{ tr('Transaction') }}</th><th>{{ tr('Finance') }}</th>
            <th class="fx-r">{{ tr('Available before') }}</th><th class="fx-r">{{ tr('Amount') }}</th><th class="fx-r">{{ tr('Available after') }}</th></tr></thead>
          <tbody>
            <tr v-for="m in moveRows" :key="m.movementId">
              <td class="trs-nw">{{ formatDate(m.movementDate) }}</td>
              <td><b>{{ tr(m.what) }}</b></td>
              <td><RouterLink v-if="m.loanId" :to="{ name: 'lnd-loan', params: { loanId: m.loanId } }">{{ m.reference }}</RouterLink><template v-else>{{ m.reference ?? '—' }}</template></td>
              <td class="fx-r trs-nw">{{ formatAmount(m.before) }}</td>
              <td class="fx-r trs-nw"><b>{{ m.amount > 0 ? '+' : '' }}{{ formatAmount(m.amount) }}</b></td>
              <td class="fx-r trs-nw"><b>{{ formatAmount(m.after) }}</b></td>
            </tr>
          </tbody>
        </table>
        <div v-else class="trs-muted">{{ tr('No transactions yet.') }}</div>
      </div>

      <div v-else-if="tab === 'details'">
        <dl class="trs-facts">
          <div v-for="f in sel.facts" :key="f.k"><dt>{{ tr(f.k) }}</dt><dd>{{ f.v }}</dd></div>
        </dl>
        <!-- the facility's tranches and their sublimits, always listed here (Ahmed, 10 Dec 2026) -->
        <div v-if="sel.facility && !sel.tranche" class="fx-table-wrap trs-tlist">
          <table class="fx-table">
            <thead><tr><th>{{ tr('Tranche') }} › {{ tr('Sublimit') }}</th><th>{{ tr('Status') }}</th><th>{{ tr('Released') }}</th><th>{{ tr('Matures') }}</th>
              <th class="fx-r">{{ tr('Limit') }}</th><th class="fx-r">{{ tr('Used') }}</th><th class="fx-r">{{ tr('Available') }}</th><th v-if="canEdit"></th></tr></thead>
            <tbody>
              <template v-for="t in sel.facility.tranches" :key="t.trancheId">
                <tr class="trs-trow">
                  <td><b>{{ t.trancheName }}</b></td><td>{{ tr(label(t.statusCode)) }}</td>
                  <td class="trs-nw">{{ t.releasedDate ? formatDate(t.releasedDate) : '—' }}</td><td class="trs-nw">{{ t.maturityDate ? formatDate(t.maturityDate) : '—' }}</td>
                  <td class="fx-r trs-nw">{{ formatAmount(t.trancheAmount) }}</td><td class="fx-r trs-nw">{{ formatAmount(t.outstanding) }}</td>
                  <td class="fx-r trs-nw"><b>{{ t.statusCode === 'DRAFT' ? tr('Not released') : formatAmount(t.available) }}</b></td>
                  <td v-if="canEdit" class="fx-r trs-nw">
                    <button type="button" class="fx-btn fx-btn--sm" @click="openTranche(sel.facility!, t)"><span class="fa fa-pencil" aria-hidden="true"></span>{{ tr('Edit') }}</button>
                    <button type="button" class="fx-btn fx-btn--sm" @click="openSublimit(t, null)"><span class="fa fa-plus" aria-hidden="true"></span>{{ tr('Sublimit') }}</button></td>
                </tr>
                <tr v-for="sl in t.sublimits" :key="sl.sublimitId">
                  <td class="trs-subname">› {{ sl.sublimitName }}<small>{{ lineNames(sl) }}</small></td><td>{{ tr(label(sl.statusCode)) }}</td><td></td><td></td>
                  <td class="fx-r trs-nw">{{ formatAmount(sl.limitAmount) }}</td><td class="fx-r trs-nw">{{ formatAmount(sl.outstanding) }}</td>
                  <td class="fx-r trs-nw">{{ formatAmount(sl.available) }}</td>
                  <td v-if="canEdit" class="fx-r"><button type="button" class="fx-btn fx-btn--sm" @click="openSublimit(t, sl)"><span class="fa fa-pencil" aria-hidden="true"></span>{{ tr('Edit') }}</button></td>
                </tr>
              </template>
              <tr v-if="!sel.facility.tranches.length"><td :colspan="canEdit ? 8 : 7" class="trs-muted">{{ tr('No tranche yet: add one with + Tranche.') }}</td></tr>
            </tbody>
          </table>
        </div>
        <div v-if="canEdit" class="trs-side-btns">
          <button v-if="!sel.tranche" type="button" class="fx-btn" @click="openFacility(sel.facility)"><span class="fa fa-pencil" aria-hidden="true"></span>{{ tr('Edit facility') }}</button>
          <button v-if="sel.tranche" type="button" class="fx-btn" @click="openTranche(sel.facility!, sel.tranche)"><span class="fa fa-pencil" aria-hidden="true"></span>{{ tr('Edit tranche') }}</button>
          <button v-if="sel.sublimit && sel.tranche" type="button" class="fx-btn" @click="openSublimit(sel.tranche, sel.sublimit)"><span class="fa fa-pencil" aria-hidden="true"></span>{{ tr('Edit sublimit') }}</button>
          <button v-if="!sel.tranche && sel.facility" type="button" class="fx-btn" @click="openTranche(sel.facility, null)"><span class="fa fa-plus" aria-hidden="true"></span>{{ tr('Tranche') }}</button>
          <button v-if="sel.tranche" type="button" class="fx-btn" @click="openSublimit(sel.tranche, null)"><span class="fa fa-plus" aria-hidden="true"></span>{{ tr('Sublimit') }}</button>
        </div>
      </div>

      <div v-else class="trs-rules">
        <div v-for="u in sel.rules" :key="u.ruleId" class="trs-rule">
          <div class="trs-rule-top">
            <span class="trs-rule-subject">{{ u.subjectLabel }}</span>
            <span class="fx-chip fx-chip--plain" :class="ruleChip(u.ruleTypeCode)">{{ tr(ruleName(u.ruleTypeCode)) }}</span>
          </div>
          <small class="trs-muted">{{ ruleLimit(u) }} · {{ tr('on breach:') }} {{ tr(actionName(u.breachActionCode)) }}</small>
          <small v-if="u.highest" :class="'trs-lvl-' + u.highest.level">
            {{ tr('Highest now:') }} {{ u.highest.subjectName }} {{ u.highest.pct !== null ? u.highest.pct + '%' : money(u.highest.exposure) }}</small>
          <div class="trs-rule-foot">
            <span v-if="u.statusCode === 'PENDING'" class="fx-chip fx-chip--warn">{{ tr('Waiting for verification') }}</span>
            <span v-else class="trs-muted">{{ tr('Verified by') }} {{ u.verifiedBy }}</span>
            <span class="trs-rule-btns">
              <button v-if="u.statusCode === 'PENDING' && canVerify" type="button" class="fx-btn fx-btn--sm fx-btn--teal" :disabled="busy || !u.canVerify"
                      :title="u.verifyBlockedReason ? tr(u.verifyBlockedReason) : ''" @click="verify(u)"><span class="fa fa-check" aria-hidden="true"></span>{{ tr('Verify') }}</button>
              <button v-if="canEdit" type="button" class="fx-btn fx-btn--sm" :disabled="busy" @click="openRule(u)"><span class="fa fa-pencil" aria-hidden="true"></span>{{ tr('Edit') }}</button>
              <button v-if="canEdit" type="button" class="fx-btn fx-btn--sm" :disabled="busy" @click="openDeactivate(u)"><span class="fa fa-ban" aria-hidden="true"></span>{{ tr('Stop') }}</button>
            </span>
          </div>
        </div>
        <div v-if="!sel.rules.length" class="trs-muted">{{ tr('No rules for this facility yet.') }}</div>
        <div v-if="canEdit" class="trs-side-btns"><button type="button" class="fx-btn" @click="openRule(null)"><span class="fa fa-plus" aria-hidden="true"></span>{{ tr('Rule') }}</button></div>
      </div>
    </section>

    <TrsFacilityDialog v-model:visible="dlg.facility" :facility="editFacility" :bank-id="bankId" :banks="banks" :types="options?.facilityTypes ?? []" @saved="load" />
    <TrsTrancheDialog v-model:visible="dlg.tranche" :facility="ctxFacility" :tranche="editTranche" @saved="load" />
    <TrsSublimitDialog v-model:visible="dlg.sublimit" :tranche="ctxTranche" :sublimit="editSublimit" :lines="options?.businessLines ?? []" @saved="load" />
    <TrsRuleDialog v-if="options" v-model:visible="dlg.rule" :bank="bank" :rule="editRule" :options="options" :facility-id="sel?.facility?.facilityId ?? null" @saved="load" />

    <Crm360Dialog v-model:visible="dlg.stop" :title="tr('Stop Bank Rule')" :subtitle="editRule?.subjectLabel ?? ''" icon="fa-ban" :busy="busy" :width="520">
      <label class="fc-field"><span>{{ tr('Reason') }}<b> *</b></span><input v-model="stopReason" class="fx-search" maxlength="1000"></label>
      <template #footer>
        <button type="button" class="fx-btn" :disabled="busy" @click="dlg.stop = false"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Cancel') }}</button>
        <button type="button" class="fx-btn" :disabled="busy || !stopReason.trim()" @click="deactivate"><span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-ban'" aria-hidden="true"></span>{{ tr('Stop Rule') }}</button>
      </template>
    </Crm360Dialog>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import { computed, onMounted, reactive, ref, watch } from 'vue'
import { hasPermission } from '@/shared/auth/session'
import { showError } from '@/shared/feedback/feedback'
import { formatDate } from '@/shared/format/datetime'
import { formatAmount } from '@/shared/format/money'
import { tr } from '@/shared/layout/language'
import Crm360Dialog from '@/modules/crm/components/Crm360Dialog.vue'
import {
  trsLimitsApi, type TrsBankNode, type TrsBankRule, type TrsFacilityNode, type TrsLimitsOptions, type TrsSublimitMovement, type TrsSublimitNode,
  type TrsTrancheNode
} from '../api/trsLimits.api'
import TrsFacilityDialog from '../components/TrsFacilityDialog.vue'
import TrsRuleDialog from '../components/TrsRuleDialog.vue'
import TrsSublimitDialog from '../components/TrsSublimitDialog.vue'
import TrsTrancheDialog from '../components/TrsTrancheDialog.vue'
import { label, money, openManual, pct, save, statusChip } from '../components/trs'

const canEdit = hasPermission('TRS.EDIT')
const canVerify = hasPermission('TRS.VERIFY')

const banks = ref<TrsBankNode[]>([])
const options = ref<TrsLimitsOptions | null>(null)
const loading = ref(false)
const busy = ref(false)
const bankId = ref<number | null>(null)
const selKey = ref('')
const open = ref<Record<string, boolean>>({})
const tab = ref<'moves' | 'details' | 'rules'>('moves')

async function load() {
  loading.value = true
  try {
    const [limits, opts] = await Promise.all([trsLimitsApi.get(), options.value ? Promise.resolve(options.value) : trsLimitsApi.options()])
    banks.value = limits.banks
    options.value = opts
    if (!banks.value.some((b) => b.bankId === bankId.value)) bankId.value = banks.value[0]?.bankId ?? null
    if (!rows.value.some((r) => r.key === selKey.value)) selKey.value = ''
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  } finally {
    loading.value = false
  }
}
onMounted(load)

const bank = computed(() => banks.value.find((b) => b.bankId === bankId.value) ?? null)

function pickBank(b: TrsBankNode) {
  bankId.value = b.bankId
  selKey.value = ''
}

// ------------------------------------------------------------------ KPIs

const kpis = computed(() => {
  const fs = banks.value.flatMap((b) => b.facilities)
  const sum = (f: (x: TrsFacilityNode) => number) => fs.reduce((a, x) => a + f(x), 0)
  const approved = sum((x) => x.approvedLimit)
  const out = sum((x) => x.outstanding)
  const notReleased = sum((x) => x.notReleased)
  const used = out + sum((x) => x.reserved)
  return [
    { label: 'Total limits', value: money(approved), note: `${banks.value.length} ${tr('banks')} · ${fs.length} ${tr('facilities')}` },
    { label: 'Used', value: money(used), note: `${Math.round(pct(used, approved) * 10) / 10}% ${tr('drawn or reserved')}` },
    { label: 'Available', value: money(sum((x) => x.available)),
      note: notReleased > 0 ? `${tr('excludes')} ${money(notReleased)} ${tr('not yet released')}` : tr('all limits released') }
  ]
})

// ------------------------------------------------------------------ tree

type Row = {
  key: string; level: number; name: string; sub: string; status: string; icon: string; approved: number; out: number; res: number; avail: number
  availCls: string; hasKids: boolean; open: boolean; rules: number
}

const rulesFor = (f: TrsFacilityNode) => (bank.value?.rules ?? []).filter((r) => r.facilityId === null || r.facilityId === f.facilityId)
const lineNames = (s: TrsSublimitNode) =>
  s.businessLines.length ? s.businessLines.map((v) => tr(options.value?.businessLines.find((o) => o.value === v)?.label ?? label(v))).join(', ') : tr('all business lines')
const facilitySub = (f: TrsFacilityNode) => {
  const rate = f.interestRateType === 'FIXED' ? `${tr('fixed')} ${f.allInRatePct ?? '—'}%`
    : `${f.baseRateCode ?? tr('base')} + ${((f.marginBps ?? 0) / 100).toFixed(2)}%${f.allInRatePct ? ` (${f.allInRatePct}%)` : ''}`
  const type = options.value?.facilityTypes.find((o) => o.value === f.facilityTypeCode)?.label ?? label(f.facilityTypeCode)
  return `${tr(type)} · ${f.currencyCode} · ${rate} · ${formatDate(f.startDate)} ${tr('to')} ${formatDate(f.maturityDate)}`
}
const trancheSub = (t: TrsTrancheNode) =>
  t.statusCode === 'DRAFT' ? tr('Released by the bank on request')
    : `${t.releasedDate ? tr('Released') + ' ' + formatDate(t.releasedDate) : tr('Released')}${t.maturityDate ? ' · ' + tr('matures') + ' ' + formatDate(t.maturityDate) : ''}`
const sublimitSub = (s: TrsSublimitNode) => `${tr('Scope')}: ${lineNames(s)} · ${s.poolTypeCode === 'DEDICATED' ? tr('dedicated pool') : tr('shared cap')}`
const availCls = (avail: number, own: number) => (avail < own ? 'is-capped' : 'is-free')

// one row per facility; open it for its tranche › sublimit rows. A facility with one tranche and one sublimit has no rows under it.
const single = (f: TrsFacilityNode) => f.tranches.length === 1 && f.tranches[0]!.sublimits.length <= 1
const rows = computed<Row[]>(() => {
  const list: Row[] = []
  for (const f of bank.value?.facilities ?? []) {
    const fk = `f${f.facilityId}`
    const kids = !single(f) && f.tranches.length > 0
    const fOpen = kids && !!open.value[fk]
    const one = single(f) ? f.tranches[0] : undefined
    list.push({ key: fk, level: 0, name: f.facilityRef, sub: facilitySub(f) + (one ? ` · ${one.trancheName}${one.sublimits[0] ? ' › ' + one.sublimits[0].sublimitName : ''}` : ''),
      status: f.facilityStatus, icon: 'fa-university', approved: f.approvedLimit, out: f.outstanding, res: f.reserved, avail: f.available,
      availCls: availCls(f.available, f.approvedLimit - f.outstanding - f.reserved), hasKids: kids, open: fOpen, rules: rulesFor(f).length })
    if (!fOpen) continue
    for (const t of f.tranches) {
      if (!t.sublimits.length)
        list.push({ key: `t${t.trancheId}`, level: 1, name: t.trancheName, sub: trancheSub(t), status: t.statusCode, icon: 'fa-th-large', approved: t.trancheAmount,
          out: t.outstanding, res: t.reserved, avail: t.available, availCls: availCls(t.available, t.trancheAmount - t.outstanding - t.reserved),
          hasKids: false, open: false, rules: 0 })
      for (const sl of t.sublimits)
        list.push({ key: `s${sl.sublimitId}`, level: 1, name: `${t.trancheName} › ${sl.sublimitName}`, sub: sublimitSub(sl),
          status: sl.statusCode !== 'ACTIVE' ? sl.statusCode : t.statusCode, icon: 'fa-sitemap', approved: sl.limitAmount, out: sl.outstanding, res: sl.reserved,
          avail: sl.available, availCls: availCls(sl.available, sl.limitAmount - sl.outstanding - sl.reserved), hasKids: false, open: false, rules: 0 })
    }
  }
  return list
})

function toggle(key: string) {
  open.value = { ...open.value, [key]: !open.value[key] }
}

// ------------------------------------------------------------------ selected node

type Sel = {
  kind: string; name: string; sub: string; approved: number; out: number; res: number; facts: { k: string; v: string }[]
  facility: TrsFacilityNode | null; tranche: TrsTrancheNode | null; sublimit: TrsSublimitNode | null; rules: TrsBankRule[]
}

// the movements of the row clicked: a sublimit's, or all of a facility's sublimits
const moves = ref<TrsSublimitMovement[]>([])
const movesLoading = ref(false)
async function loadMoves(ids: number[]) {
  moves.value = []
  if (!ids.length) return
  movesLoading.value = true
  try {
    moves.value = (await Promise.all(ids.map((id) => trsLimitsApi.movements(id)))).flat()
      .sort((a, b) => (a.movementDate < b.movementDate ? 1 : a.movementDate > b.movementDate ? -1 : b.movementId - a.movementId))
  } catch { moves.value = [] } finally { movesLoading.value = false }
}

const sel = computed<Sel | null>(() => {
  const key = selKey.value
  for (const f of bank.value?.facilities ?? []) {
    const base = (approved: number, out: number, res: number, avail: number, status: string) => [
      { k: 'Approved', v: formatAmount(approved) }, { k: 'Outstanding', v: formatAmount(out) }, { k: 'Reserved', v: formatAmount(res) },
      { k: 'Available', v: status === 'DRAFT' ? tr('Not released') : formatAmount(avail) }, { k: 'Status', v: tr(label(status)) },
      { k: 'Bank', v: bank.value?.bankName ?? '' }]
    if (key === `f${f.facilityId}`)
      return { kind: 'Facility', name: f.facilityRef, sub: facilitySub(f), approved: f.approvedLimit, out: f.outstanding, res: f.reserved,
        facts: [...base(f.approvedLimit, f.outstanding, f.reserved, f.available, f.facilityStatus),
          { k: 'Not Released', v: formatAmount(f.notReleased) }, { k: 'Revolving', v: f.isRevolving ? tr('Yes') : tr('No') }],
        facility: f, tranche: null, sublimit: null, rules: rulesFor(f) }
    for (const t of f.tranches) {
      if (key === `t${t.trancheId}`)
        return { kind: 'Tranche', name: t.trancheName, sub: `${f.facilityRef} · ${trancheSub(t)}`, approved: t.trancheAmount, out: t.outstanding, res: t.reserved,
          facts: base(t.trancheAmount, t.outstanding, t.reserved, t.available, t.statusCode), facility: f, tranche: t, sublimit: null, rules: rulesFor(f) }
      for (const s of t.sublimits)
        if (key === `s${s.sublimitId}`)
          return { kind: 'Sublimit', name: s.sublimitName, sub: `${f.facilityRef} › ${t.trancheName} · ${sublimitSub(s)}`, approved: s.limitAmount,
            out: s.outstanding, res: s.reserved, facts: base(s.limitAmount, s.outstanding, s.reserved, s.available, s.statusCode),
            facility: f, tranche: t, sublimit: s, rules: rulesFor(f) }
    }
  }
  return null
})

const ruleName = (c: string) => options.value?.ruleTypes.find((o) => o.value === c)?.label ?? label(c)
const actionName = (c: string) => options.value?.breachActions.find((o) => o.value === c)?.label ?? label(c)
const ruleChip = (c: string) => (c === 'CONCENTRATION' ? 'fx-chip--teal' : c === 'EXCLUDE' ? 'fx-chip--bad' : '')
function ruleLimit(u: TrsBankRule): string {
  const scope = u.facilityRef ? ` · ${tr('only')} ${u.facilityRef}` : ''
  if (u.ruleTypeCode === 'EXCLUDE') return tr('Not financed by this bank') + scope
  if (u.ruleTypeCode === 'MAX_TENOR') return `${tr('At most')} ${u.maxTenorDays} ${tr('days')}${scope}`
  const basis = u.basisCode === 'FACILITY_LIMIT' ? tr('of the facility limit') : tr('of the funded pool')
  const lim = u.limitPct !== null ? `${u.limitPct}% ${basis}` : money(u.limitAmount)
  const warn = u.warningPct !== null ? ` · ${tr('warn at')} ${u.warningPct}%` : ''
  return `${tr('At most')} ${lim}${warn}${scope}`
}

// ------------------------------------------------------------------ dialogs

const dlg = reactive({ facility: false, tranche: false, sublimit: false, rule: false, stop: false })
const editFacility = ref<TrsFacilityNode | null>(null)
const ctxFacility = ref<TrsFacilityNode | null>(null)
const editTranche = ref<TrsTrancheNode | null>(null)
const ctxTranche = ref<TrsTrancheNode | null>(null)
const editSublimit = ref<TrsSublimitNode | null>(null)
const editRule = ref<TrsBankRule | null>(null)
const stopReason = ref('')

function openFacility(f: TrsFacilityNode | null) {
  editFacility.value = f
  dlg.facility = true
}
function openTranche(f: TrsFacilityNode, t: TrsTrancheNode | null) {
  ctxFacility.value = f
  editTranche.value = t
  dlg.tranche = true
}
function openSublimit(t: TrsTrancheNode, s: TrsSublimitNode | null) {
  ctxTranche.value = t
  editSublimit.value = s
  dlg.sublimit = true
}
function openRule(r: TrsBankRule | null) {
  editRule.value = r
  dlg.rule = true
}
function openDeactivate(r: TrsBankRule) {
  editRule.value = r
  stopReason.value = ''
  dlg.stop = true
}

async function verify(r: TrsBankRule) {
  busy.value = true
  await save(() => trsLimitsApi.verifyRule(r.ruleId), 'Rule verified. It is checked from now on.', load)
  busy.value = false
}
async function deactivate() {
  if (!editRule.value) return
  busy.value = true
  await save(() => trsLimitsApi.deactivateRule(editRule.value!.ruleId, stopReason.value.trim()), 'Rule stopped.', () => {
    dlg.stop = false
    void load()
  })
  busy.value = false
}
// the transactions that change what is drawn on the line, as the available balance before and after (limit minus drawn): a drawdown
// takes from it, a repayment gives back (Ahmed, 10 Dec 2026). Shown oldest first, like a statement.
const MOVE_WORDS: Record<string, string> = { OPENING: 'Already used when set up in CAPITRA', DRAWDOWN: 'Drawdown', REPAYMENT: 'Repayment' }
const moveRows = computed(() => {
  const limit = sel.value?.approved ?? 0
  // the first line is the limit itself: from zero to the full limit
  const first = moves.value.length ? moves.value[moves.value.length - 1]! : null
  const rows: (TrsSublimitMovement & { what: string; before: number; amount: number; after: number })[] = first
    ? [{ ...first, movementId: -1, loanId: null, reference: null, what: 'Opening balance', before: 0, amount: limit, after: limit }] : []
  let bal = limit
  for (const m of [...moves.value].reverse().filter((x) => x.outstandingChange !== 0)) {
    const before = bal
    bal -= m.outstandingChange
    rows.push({ ...m, what: MOVE_WORDS[m.movementTypeCode] ?? label(m.movementTypeCode), before, amount: -m.outstandingChange, after: bal })
  }
  // oldest first, like a statement: the opening balance is the first line
  return rows
})
const moveIds = computed(() => {
  const x = sel.value
  if (!x) return []
  if (x.sublimit) return [x.sublimit.sublimitId]
  if (x.tranche) return x.tranche.sublimits.map((s) => s.sublimitId)
  return x.facility?.tranches.flatMap((t) => t.sublimits.map((s) => s.sublimitId)) ?? []
})
watch(() => moveIds.value.join(','), () => { void loadMoves(moveIds.value) }, { immediate: true })
const drawerTabs = computed(() => [
  { key: 'moves' as const, label: 'Transactions', count: moveRows.value.length },
  { key: 'details' as const, label: 'Details', count: null },
  { key: 'rules' as const, label: 'Bank rules', count: sel.value?.rules.length ?? 0 }
])
</script>

<style scoped>
.trs { display: flex; flex-direction: column; gap: 16px; }
.trs-lead { margin: 4px 0 0; color: var(--fin-muted); font-size: var(--fs-sm); }
.trs-k { font-size: var(--fs-xs); font-weight: 700; color: var(--fin-muted); text-transform: uppercase; letter-spacing: .03em; }
.trs-muted { color: var(--fin-muted); font-size: var(--fs-xs); }
.num { text-align: end; font-variant-numeric: tabular-nums; white-space: nowrap; }

.trs-kpis { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 12px; }
.trs-kpi { display: flex; flex-direction: column; gap: 4px; padding: 14px 16px; }
.trs-kpi b { font-size: 22px; font-variant-numeric: tabular-nums; color: var(--fin-ink); }
.trs-kpi small { color: var(--fin-muted); font-size: var(--fs-xs); }

.trs-banks { display: flex; flex-wrap: wrap; gap: 8px; }
.trs-bank { appearance: none; font: inherit; font-weight: 700; font-size: 14px; padding: 8px 14px; border-radius: 999px; cursor: pointer;
  border: 1px solid var(--fin-line); background: var(--fin-surface); color: var(--fin-ink); }
.trs-bank span { margin-inline-start: 8px; font-weight: 500; color: #34495a; }
.trs-bank:hover { border-color: var(--fin-teal-600); }
.trs-bank.on { background: var(--fin-teal-600); border-color: var(--fin-teal-600); color: #fff; }
.trs-bank.on span { color: #dff3ef; }

.trs-bar { display: flex; height: 8px; width: 100%; border-radius: 999px; overflow: hidden; background: #e7edf1; }
.trs-bar .o { background: var(--fin-teal-600); }
.trs-bar .r { background: var(--fin-orange); }

.trs-table { padding: 0; overflow: hidden; }
.trs-row { display: grid; grid-template-columns: 36px minmax(0, 1fr); align-items: center; border-block-end: 1px solid var(--fin-line-soft); }
.trs-row--head { grid-template-columns: 36px minmax(0, 2.2fr) minmax(0, 1.6fr) 150px 150px; gap: 14px; padding: 10px 16px 10px 0; background: #FAFCFC;
  border-block-end: 1px solid var(--fin-line); font-size: var(--fs-xs); font-weight: 700; color: #34495a; text-transform: uppercase; letter-spacing: .03em; }
.trs-row.on { background: var(--fin-teal-50); }
.trs-row.kid { background: #fbfcfd; }
.trs-row.kid .trs-name { padding-inline-start: 22px; }
.trs-caret { width: 32px; height: 32px; border: 0; background: none; cursor: pointer; color: #34495a; border-radius: 6px; }
.trs-caret:hover { background: var(--fin-teal-50); color: var(--fin-teal-600); }
.trs-pick { appearance: none; border: 0; background: none; text-align: start; font: inherit; color: var(--fin-ink); cursor: pointer; display: grid;
  grid-template-columns: minmax(0, 2.2fr) minmax(0, 1.6fr) 150px 150px; gap: 14px; align-items: center; width: 100%; min-height: 54px; padding: 8px 16px 8px 0; }
.trs-name { display: flex; flex-direction: column; gap: 3px; min-width: 0; }
.trs-name b { display: flex; align-items: center; flex-wrap: wrap; gap: 8px; font-size: 15px; }
.trs-name small { color: #34495a; font-size: 12.5px; }
.trs-rulecount { font-size: 11.5px; font-weight: 600; color: var(--fin-teal-700); }
.trs-use { display: flex; flex-direction: column; gap: 5px; }
.trs-use small { color: #34495a; font-size: 12.5px; }
.trs-avail { font-weight: 700; }
.trs-avail.is-free { color: var(--fin-ok); }
.trs-avail.is-capped { color: var(--fin-warn); }
.trs-hint { display: block; padding: 10px 16px; color: #34495a; font-size: 13px; }

.trs-drawer { display: flex; flex-direction: column; gap: 10px; padding: 16px 18px; border: 2px solid var(--fin-teal-600); }
.trs-drawer-head { display: flex; justify-content: space-between; align-items: flex-start; gap: 10px; }
.trs-drawer h2 { margin: 2px 0; font-size: var(--fs-lg); color: var(--fin-ink); }
.trs-count { margin-inline-start: 6px; padding: 0 7px; border-radius: 999px; background: #eef1f4; color: var(--fin-ink); font-weight: 700; }
.trs-facts { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 10px 16px; margin: 0; }
.trs-facts dt { font-size: var(--fs-xs); font-weight: 700; color: var(--fin-muted); }
.trs-facts dd { margin: 3px 0 0; font-variant-numeric: tabular-nums; }
.trs-moves { margin-top: 14px; }
.trs-mtable td { vertical-align: top; }
.trs-tlist { margin-block: 12px; }
.trs-trow td { background: #f6f9fa; }
.trs-subname { padding-inline-start: 22px !important; }
.trs-subname small { display: block; color: #34495a; font-size: 12px; }
.trs-mnote { display: block; color: #34495a; font-size: 12.5px; }
.trs-nw { white-space: nowrap; }
.trs-mhelp { margin: 10px 0 0; color: #34495a; font-size: 13px; }
.trs-move { display: flex; justify-content: space-between; gap: 10px; padding: 8px 0; border-bottom: 1px dashed var(--fin-line); font-size: 13px; }
.trs-move > div:first-child { display: flex; flex-direction: column; gap: 2px; }
.trs-move-amt { display: flex; flex-direction: column; align-items: flex-end; gap: 2px; white-space: nowrap; font-weight: 600; }
.trs-rules-head { display: flex; align-items: center; justify-content: space-between; margin-block-end: 4px; }
.trs-rule { display: flex; flex-direction: column; gap: 4px; padding: 10px 0; border-block-start: 1px solid var(--fin-line-soft); }
.trs-rule-top { display: flex; align-items: center; justify-content: space-between; gap: 8px; }
.trs-rule-subject { font-weight: 600; }
.trs-lvl-OK { color: var(--fin-ok); font-size: var(--fs-xs); }
.trs-lvl-WARN { color: var(--fin-warn); font-size: var(--fs-xs); font-weight: 700; }
.trs-lvl-BREACH { color: var(--fin-bad); font-size: var(--fs-xs); font-weight: 700; }
.trs-rule-foot { display: flex; align-items: center; justify-content: space-between; gap: 8px; flex-wrap: wrap; font-size: var(--fs-xs); }
.trs-rule-btns { display: flex; gap: 6px; }
.trs-side-btns { display: flex; flex-wrap: wrap; gap: 8px; }

@media (max-width: 900px) {
  .trs-kpis { grid-template-columns: minmax(0, 1fr); }
  .trs-pick, .trs-row--head { grid-template-columns: minmax(0, 1fr) 120px; }
  .trs-hide { display: none; }
  .trs-facts { grid-template-columns: repeat(2, minmax(0, 1fr)); }
}
@media (max-width: 760px) { .trs-cols { grid-template-columns: minmax(0, 1fr) 100px; } .trs-hide { display: none; } .trs-kpis { grid-template-columns: 1fr; } }
</style>
