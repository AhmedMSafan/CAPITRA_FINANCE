<template>
  <!-- Treasury > Banks (agreed with Ahmed, 10 Dec 2026). A bank has facilities; a facility has tranches, and a tranche is the loan. Each bank
       has three GL accounts (principal, accrued interest payable, interest expense) and our current accounts at it; the totals are read from
       the GL. The bank's default rate is a base rate from Admin + margin %; a facility can override it. -->
  <div class="fx fc fs2 tb">
    <div class="fx-head">
      <div>
        <nav class="fc-crumbs" :aria-label="tr('Breadcrumb')">
          <RouterLink to="/">{{ tr('Home') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink to="/trs">{{ tr('Treasury') }}</RouterLink><span aria-hidden="true">›</span>
          <b>{{ tr('Banks') }}</b>
        </nav>
        <h1>{{ tr('Banks') }}</h1>
      </div>
      <div class="fx-actions">
        <button type="button" class="fx-btn" :disabled="loading" @click="refreshAll"><span class="fa" :class="loading ? 'fa-spinner fa-spin' : 'fa-refresh'" aria-hidden="true"></span>{{ tr('Refresh') }}</button>
      </div>
    </div>

    <div class="tb-layout">
      <aside class="fx-card tb-list" :aria-label="tr('Banks')">
        <button v-if="canEdit && options" type="button" class="fx-btn fx-btn--teal tb-add" @click="openBank(false)"><span class="fa fa-plus" aria-hidden="true"></span>{{ tr('New bank') }}</button>
        <!-- one list of banks (25 Dec 2026): the banks we work with first; all banks in Egypt (for cheques and refunds) on the second choice -->
        <div class="tb-show" role="tablist">
          <button type="button" role="tab" :aria-selected="!showAll" @click="showAll = false">{{ tr('We work with') }} <em>{{ banks.filter((b) => b.isWorkingWith).length }}</em></button>
          <button type="button" role="tab" :aria-selected="showAll" @click="showAll = true">{{ tr('All banks') }} <em>{{ banks.length }}</em></button>
        </div>
        <button v-for="b in shownBanks" :key="b.bankId" type="button" class="tb-bank" :class="{ on: b.bankId === bankId, off: !b.isActive }" :aria-pressed="b.bankId === bankId" @click="pick(b.bankId)">
          <b>{{ b.bankName }}</b>
          <small>{{ b.bankCode }} · {{ b.facilities }} {{ b.facilities === 1 ? tr('facility') : tr('facilities') }} · {{ tr('due') }} {{ money(b.totalDue) }}<template v-if="!b.isActive"> · {{ tr('Inactive') }}</template><template v-if="!b.isWorkingWith"> · {{ tr('Not working with') }}</template></small>
        </button>
        <div v-if="!shownBanks.length && !loading" class="fx-empty">{{ tr('No banks yet.') }}</div>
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
          <div class="tb-kpi k1"><small>{{ tr('Principal outstanding') }}</small><b>{{ formatAmount(bank.principal.balance) }}</b><span>{{ glLabel(bank.principal) }}</span></div>
          <div class="tb-kpi k2"><small>{{ tr('Interest payable') }}</small><b>{{ formatAmount(bank.interestPayable.balance) }}</b><span>{{ glLabel(bank.interestPayable) }}</span></div>
          <div class="tb-kpi k3"><small>{{ tr('Total due') }}</small><b>{{ formatAmount(bank.totalDue) }}</b><span>{{ tr('principal + interest payable') }}</span></div>
          <div class="tb-kpi k4"><small>{{ tr('Interest expense this year') }}</small><b>{{ formatAmount(bank.interestExpenseYtd.balance) }}</b><span>{{ glLabel(bank.interestExpenseYtd) }}</span></div>
        </div>

        <div class="fc-tabs" role="tablist">
          <button type="button" role="tab" class="fc-tab" :aria-selected="tab === 'setup'" @click="tab = 'setup'">{{ tr('Setup') }}</button>
          <button type="button" role="tab" class="fc-tab" :aria-selected="tab === 'facilities'" @click="tab = 'facilities'">
            {{ tr('Facilities and tranches') }}<em>{{ bank.facilities.length }}</em></button>
          <button type="button" role="tab" class="fc-tab" :aria-selected="tab === 'rules'" @click="tab = 'rules'">
            {{ tr('Rules') }}<em>{{ rules.length }}</em><em v-if="toVerify" class="tb-em-o">{{ toVerify }} {{ tr('to verify') }}</em></button>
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

          <!-- the bank's accounts as two tabs, each the full width (Ahmed, 19 Dec 2026) -->
          <div class="tb-sec">
            <div class="fc-tabs tb-subtabs" role="tablist">
              <button type="button" role="tab" class="fc-tab" :aria-selected="acctTab === 'current'" @click="acctTab = 'current'">
                <span class="fa fa-university" aria-hidden="true"></span>{{ tr('Our current accounts') }}<em>{{ bank.accounts.length }}</em></button>
              <button type="button" role="tab" class="fc-tab" :aria-selected="acctTab === 'gl'" @click="acctTab = 'gl'">
                <span class="fa fa-book" aria-hidden="true"></span>{{ tr('GL accounts of this bank') }}<em>{{ glRows.length }}</em></button>
            </div>
            <div v-if="acctTab === 'current'" class="fx-table-wrap">
              <table class="fx-table tb-acc">
                <thead><tr><th>{{ tr('Account no.') }}</th><th>{{ tr('Description') }}</th><th>{{ tr('Currency') }}</th><th>{{ tr('Opened') }}</th>
                  <th>GL</th><th class="fx-r">{{ tr('Balance') }}</th><th>{{ tr('Status') }}</th><th></th></tr></thead>
                <tbody>
                  <tr v-for="a in bank.accounts" :key="a.accountId" :class="{ 'tb-off': !a.isActive }">
                    <!-- the IBAN behind a small IBAN tag, shown on hover, so each account fits on one line (Ahmed, 19 Dec 2026) -->
                    <td class="tb-nw">{{ a.accountNo }} · {{ tr(label(a.accountTypeCode)) }}
                      <span v-if="a.iban" class="tb-iban" tabindex="0" :aria-label="'IBAN ' + a.iban">IBAN<span class="tb-iban-tip" role="tooltip">{{ a.iban }}</span></span></td>
                    <td>{{ a.purposeEn ?? '—' }}</td>
                    <td>{{ a.currencyCode }}</td>
                    <td class="tb-nw">{{ a.openingDate ? formatDate(a.openingDate) : '—' }}</td>
                    <td class="tb-nw"><span class="tb-code" :title="a.glName ?? undefined">{{ a.glCode ?? '—' }}</span></td>
                    <td class="fx-r tb-nw">{{ formatAmount(a.balance) }}</td>
                    <td><span class="tb-pill" :class="a.isActive ? 'ok' : 'plain'">{{ tr(a.isActive ? 'Active' : 'Inactive') }}</span></td>
                    <td class="fx-r tb-nw">
                      <button v-if="canEdit" type="button" class="fx-btn fx-btn--sm" :title="tr('Edit')" :aria-label="tr('Edit')" @click="openAccount(a)"><span class="fa fa-pencil" aria-hidden="true"></span></button>
                      <button type="button" class="fx-btn fx-btn--sm" :title="tr('History')" :aria-label="tr('History')" @click="openHistory(a)"><span class="fa fa-history" aria-hidden="true"></span></button></td>
                  </tr>
                  <tr v-if="!bank.accounts.length"><td colspan="8" class="tb-muted">{{ tr('No current accounts yet.') }}</td></tr>
                </tbody>
              </table>
              <button v-if="canEdit" type="button" class="fx-btn fx-btn--sm tb-mt" @click="openAccount(null)"><span class="fa fa-plus" aria-hidden="true"></span>{{ tr('Current account') }}</button>
            </div>
            <div v-else class="fx-table-wrap">
              <table class="fx-table">
                <thead><tr><th>{{ tr('Account') }}</th><th>GL</th><th class="fx-r">{{ tr('Balance') }}</th></tr></thead>
                <tbody>
                  <tr v-for="g in glRows" :key="g.what">
                    <td>{{ g.gl.name ?? tr('Not set') }}</td>
                    <td class="tb-code">{{ g.gl.code ?? '—' }}</td>
                    <td class="fx-r">{{ formatAmount(g.gl.balance) }}</td>
                  </tr>
                </tbody>
              </table>
              <button v-if="canEdit && !hasGl" type="button" class="fx-btn fx-btn--sm tb-mt" @click="openGl"><span class="fa fa-plus" aria-hidden="true"></span>{{ tr('Create its GL accounts') }}</button>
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

        <!-- facilities and tranches (agreed with Ahmed, 10 Dec 2026, tranches-preview-v4): a box per facility with its 4 figures; its tranches
             below, indented. A tranche is the loan: Requested (Edit, Activate) or Received (locked, with its GL transaction set). -->
        <div v-else-if="tab === 'facilities'" class="tb-sec">
          <div class="tb-ftop"><h3>{{ tr('Facilities and tranches') }}</h3>
            <button v-if="canEdit" type="button" class="fx-btn fx-btn--teal tb-push" @click="openFacility(null)"><span class="fa fa-plus" aria-hidden="true"></span>{{ tr('New facility') }}</button></div>
          <div v-for="f in bank.facilities" :key="f.facilityId" class="tb-fac">
            <div class="tb-fh">
              <span class="tb-ficon" aria-hidden="true"><span class="fa fa-university"></span></span>
              <div><span class="tb-kind">{{ tr('Facility') }}</span><br><b>{{ f.facilityRef }}</b><br><small>{{ facilityLine(f) }}</small>
                <br><small>{{ tr('Paid from') }}: <template v-if="f.paymentAccountName">{{ f.paymentAccountName }}</template><b v-else class="tb-missing">{{ tr('no account set: Edit facility') }}</b>
                  <span v-if="f.isLocked" class="tb-lockt"><span class="fa fa-lock" aria-hidden="true"></span> {{ tr('used: account and rules locked') }}</span></small></div>
              <span class="tb-pill" :class="f.facilityStatus === 'ACTIVE' ? 'ok' : 'plain'">{{ tr(label(f.facilityStatus)) }}</span>
              <div class="tb-push tb-btns">
                <button v-if="canEdit && nodeOf(f.facilityId)" type="button" class="fx-btn fx-btn--sm" @click="openFacility(f.facilityId)"><span class="fa fa-pencil" aria-hidden="true"></span>{{ tr('Edit facility') }}</button>
              </div>
            </div>
            <!-- a new limit or a change waiting for another user (Ahmed, 19 Dec 2026) -->
            <div v-if="f.approvalStatusCode === 'NEW' || f.pendingChanges?.length" class="tb-pend">
              <span class="fa fa-hourglass-half" aria-hidden="true"></span>
              <div><b>{{ f.approvalStatusCode === 'NEW' ? tr('New limit waiting for approval') : tr('Change waiting for approval') }}</b>
                <small> · {{ tr('saved by') }} {{ f.pendingBy ?? '—' }}<template v-if="f.approvalStatusCode === 'NEW'"> · {{ tr('it cannot pay or receive a tranche until approved') }}</template>
                  <template v-else> · {{ tr('the approved values stay in force until then') }}</template></small>
                <ul v-if="f.pendingChanges?.length"><li v-for="c in f.pendingChanges" :key="c">{{ c }}</li></ul></div>
              <div class="tb-push tb-with">{{ tr('In the Inbox') }}<template v-if="f.approvalWith"> · {{ tr('with') }} {{ f.approvalWith }}</template></div>
              <CancelChange type="TRS_LIMIT" :entity="f.facilityId" @done="afterCancel" />
            </div>
            <div class="tb-nums">
              <div class="n1"><small>{{ tr('Limit') }}</small><b>{{ formatAmount(f.approvedLimit) }}</b></div>
              <div class="n2"><small>{{ tr('Tranches received') }}</small><b>{{ formatAmount(f.received) }}</b></div>
              <!-- what the received money did (Ahmed, 20 Dec 2026): used for payments and left to use -->
              <div class="n6"><small>{{ tr('Used for payments') }}</small><b>{{ formatAmount(f.used) }}</b></div>
              <div class="n7"><small>{{ tr('Left to use') }}</small><b>{{ formatAmount(f.available) }}</b></div>
              <div class="n3"><small>{{ tr('Still free to request') }}</small><b>{{ formatAmount(f.free) }}</b></div>
              <!-- what we pay back: principal and interest due (was Outstanding, principal only) -->
              <div class="n4"><small>{{ tr('Due to the bank') }}</small><b>{{ formatAmount(f.outstanding + interestOf(f)) }}</b>
                <span class="tb-feeline">{{ tr('principal') }} {{ formatAmount(f.outstanding) }} · {{ tr('interest') }} {{ formatAmount(interestOf(f)) }}</span></div>
              <div class="n5"><small>{{ tr('Limit fee due') }}</small><b>{{ formatAmount(f.feeDue) }}</b>
                <span class="tb-feeline">{{ f.limitFeePct ? `${f.limitFeePct.toFixed(2)}% ${tr('a year on the')} ${tr(f.limitFeeBaseCode === 'UNUSED' ? 'unused part' : 'total limit')}` : tr('No limit fee') }}
                  <button v-if="f.limitFeePct || f.feeDue" type="button" class="tb-link" @click="openFees(f)">{{ tr('Fees') }}</button></span></div>
            </div>
            <!-- the business lines' shares of the limit (Ahmed, 19 Dec 2026): rule, share, used and what is left -->
            <div v-if="f.lines?.length" class="tb-lines fx-table-wrap">
              <table class="fx-table">
                <thead><tr><th>{{ tr('Business line') }}</th><th class="fx-r">{{ tr('Rule') }}</th><th class="fx-r">{{ tr('Limit') }}</th>
                  <th class="fx-r">{{ tr('Used') }}</th><th>{{ tr('Use') }}</th><th class="fx-r">{{ tr('Left') }}</th><th>{{ tr('Payment above the limit') }}</th></tr></thead>
                <tbody>
                  <tr v-for="l in f.lines" :key="l.businessLineCode">
                    <td>{{ tr(l.businessLineName) }}<small v-if="l.statusCode === 'PENDING'" class="tb-wait">{{ tr('to verify') }}</small></td>
                    <td class="fx-r">{{ l.rulePct }}%</td><td class="fx-r">{{ formatAmount(l.ruleAmount) }}</td><td class="fx-r">{{ formatAmount(l.used) }}</td>
                    <td><span class="tb-ubar"><span :style="{ width: Math.min(100, l.ruleAmount ? (l.used / l.ruleAmount) * 100 : 0) + '%' }"></span></span>
                      {{ l.ruleAmount ? Math.round((l.used / l.ruleAmount) * 100) : 0 }}%</td>
                    <td class="fx-r"><b>{{ formatAmount(l.available) }}</b></td>
                    <td>{{ tr(l.breachActionCode === 'OVERRIDE' ? 'Allowed with approval' : 'Not allowed') }}</td>
                  </tr>
                </tbody>
              </table>
            </div>
            <div class="tb-trs">
              <div class="tb-trs-h"><span class="fa fa-level-down" aria-hidden="true"></span>{{ tr('Tranches of this facility') }} ({{ f.tranches.length }})
                <button v-if="canEdit && nodeOf(f.facilityId)" type="button" class="fx-btn fx-btn--sm fx-btn--teal tb-push" @click="openTranche(f.facilityId, null)"><span class="fa fa-plus" aria-hidden="true"></span>{{ tr('New tranche') }}</button></div>
              <div v-for="t in f.tranches" :key="t.trancheId" class="tb-tr" :class="{ req: t.statusCode === 'DRAFT', closed: t.statusCode === 'CLOSED' }">
                <div><b>{{ t.trancheName }}</b><small>{{ t.accountName ? tr('Into') + ' ' + t.accountName : tr('No current account chosen') }}</small></div>
                <div><span class="tb-pill" :class="t.statusCode === 'ACTIVE' ? 'ok' : t.statusCode === 'DRAFT' ? 'wait' : 'plain'">{{ trancheStatus(t.statusCode) }}</span></div>
                <div><small>{{ tr('Received · matures') }}</small>{{ t.releasedDate ? formatDate(t.releasedDate) : '—' }} · {{ t.maturityDate ? formatDate(t.maturityDate) : '—' }}</div>
                <div class="fx-r"><small>{{ tr('Amount') }}</small>{{ formatAmount(t.amount) }}</div>
                <div class="fx-r"><small>{{ tr('Used · available') }}</small><template v-if="t.statusCode === 'ACTIVE'">{{ formatAmount(t.used) }} · <b>{{ formatAmount(t.available) }}</b></template><template v-else>—</template></div>
                <div class="fx-r"><small>{{ tr('Due to the bank') }}</small><b v-if="t.statusCode !== 'DRAFT'">{{ formatAmount(t.outstanding + t.interestAccrued) }}</b><template v-else>—</template>
                  <small v-if="t.statusCode !== 'DRAFT'" class="tb-int">{{ tr('principal') }} {{ formatAmount(t.outstanding) }} · {{ tr('interest') }} {{ formatAmount(t.interestAccrued) }}</small></div>
                <div v-if="t.pendingActionCode" class="tb-btns tb-tpend">
                  <span class="tb-wait">{{ t.pendingActionCode === 'REVERSE' ? tr('Reversal waiting for approval') : tr('Activation waiting for approval') }}
                    <template v-if="t.pendingDate"> · {{ tr('received') }} {{ formatDate(t.pendingDate) }}</template> · {{ t.pendingBy }}</span>
                  <span v-if="t.approvalWith" class="tb-muted">{{ tr('with') }} {{ t.approvalWith }}</span>
                </div>
                <div v-else class="tb-btns">
                  <button v-if="t.statusCode !== 'DRAFT'" type="button" class="fx-btn fx-btn--sm" @click="openInterest(f, t)"><span class="fa fa-line-chart" aria-hidden="true"></span>{{ tr('Interest') }}</button>
                  <template v-if="t.statusCode === 'DRAFT' && canEdit && nodeOf(f.facilityId)">
                    <button type="button" class="fx-btn fx-btn--sm" @click="openTranche(f.facilityId, t.trancheId)"><span class="fa fa-pencil" aria-hidden="true"></span>{{ tr('Edit') }}</button>
                    <button v-if="f.approvalStatusCode === 'APPROVED'" type="button" class="fx-btn fx-btn--sm tb-go" @click="openActivate(f, t)"><span class="fa fa-check" aria-hidden="true"></span>{{ tr('Activate') }}</button>
                  </template>
                  <template v-else-if="t.glTranSetId">
                    <span class="tb-lock"><span class="fa fa-lock" aria-hidden="true"></span> {{ t.glTranSetId }}</span>
                    <button v-if="canEdit && !t.isUsed" type="button" class="fx-btn fx-btn--sm" @click="openReverse(f, t)"><span class="fa fa-undo" aria-hidden="true"></span>{{ tr('Reverse') }}</button>
                  </template>
                  <span v-else-if="t.statusCode === 'ACTIVE'" class="tb-lock"><span class="fa fa-lock" aria-hidden="true"></span></span>
                </div>
              </div>
            </div>
          </div>
          <div v-if="!bank.facilities.length" class="tb-noneyet">{{ tr('This bank has no facilities yet.') }}</div>
        </div>

        <!-- bank rules (agreed with Ahmed, 11 Dec 2026, rules-preview): the conditions the bank puts on its money, checked at every payment
             funded from it; a saved rule is To verify until another user verifies it; only Active rules are checked -->
        <div v-else class="tb-sec">
          <div class="tb-ftop"><h3>{{ tr('Bank rules') }}</h3>
            <small class="tb-rsub">· {{ tr('conditions') }} {{ bank.bankNameEn }} {{ tr('puts on its money, checked at every payment funded from it') }}</small>
            <button v-if="canEdit && limitOptions" type="button" class="fx-btn fx-btn--teal" @click="openRule(null)"><span class="fa fa-plus" aria-hidden="true"></span>{{ tr('New rule') }}</button></div>
          <div class="fx-table-wrap">
            <table class="fx-table tb-rules">
              <thead><tr><th>{{ tr('Rule') }}</th><th>{{ tr('Applies to') }}</th><th>{{ tr('Limit') }}</th><th>{{ tr('Payment above the rule') }}</th><th>{{ tr('Status') }}</th><th></th></tr></thead>
              <tbody>
                <tr v-for="r in rules" :key="r.ruleId">
                  <td><span class="tb-rchip" :class="'rt-' + r.ruleTypeCode.toLowerCase()">{{ tr(RULE_NAMES[r.ruleTypeCode] ?? r.ruleTypeCode) }}</span>
                    <b class="tb-rsubj">{{ r.subjectLabel }}</b><small v-if="r.notes" class="tb-muted">{{ r.notes }}</small></td>
                  <td>{{ r.facilityRef ?? tr('Every facility of the bank') }}</td>
                  <td>{{ ruleLimit(r) }}<small v-if="r.warningPct != null" class="tb-muted"><br>{{ tr('warn at') }} {{ r.warningPct }}%</small></td>
                  <td><b :class="'ra-' + r.breachActionCode.toLowerCase()">{{ tr(ACTION_NAMES[r.breachActionCode] ?? r.breachActionCode) }}</b></td>
                  <td><span class="tb-rchip" :class="'rs-' + r.statusCode.toLowerCase()">{{ tr(STATUS_NAMES[r.statusCode] ?? r.statusCode) }}</span>
                    <small v-if="r.statusCode === 'ACTIVE' && r.verifiedBy" class="tb-muted"><br>{{ tr('verified by') }} {{ r.verifiedBy }} · {{ formatDate(r.verifiedAt) }}</small>
                    <small v-else-if="r.statusCode === 'PENDING'" class="tb-muted"><br>{{ tr('saved by') }} {{ r.changedBy }} · {{ formatDate(r.changedAt) }}</small></td>
                  <td class="fx-r"><div class="tb-racts">
                    <small v-if="r.statusCode === 'PENDING' && r.verifyBlockedReason" class="tb-wait">{{ r.verifyBlockedReason }}</small>
                    <CancelChange v-if="r.statusCode === 'PENDING'" type="TRS_BANK_RULE" :entity="r.ruleId" @done="afterCancel" />
                    <button v-if="canEdit && limitOptions" type="button" class="fx-btn fx-btn--sm" @click="openRule(r)"><span class="fa fa-pencil" aria-hidden="true"></span>{{ tr('Edit') }}</button>
                    <button v-if="canEdit && r.statusCode === 'ACTIVE'" type="button" class="fx-btn fx-btn--sm" @click="openStop(r)">{{ tr('Deactivate') }}</button>
                  </div></td>
                </tr>
              </tbody>
            </table>
          </div>
          <div v-if="!rules.length" class="tb-noneyet">{{ tr('This bank has no rules yet.') }}</div>
        </div>
      </section>
      <section v-else-if="!loading" class="fx-card tb-main fx-empty">{{ tr('Choose a bank.') }}</section>
    </div>

    <TrsBankDialog v-if="options" v-model:visible="dlg.bank" :bank="editBank" :options="options" @saved="afterBankSaved" />
    <TrsBankAccountDialog v-if="options && bank" v-model:visible="dlg.account" :bank-id="bank.bankId" :bank-name="bank.bankNameEn" :account="editAccount"
                          :options="options" @saved="refreshAll" />

    <TrsFacilityDialog v-model:visible="dlg.facility" :facility="editFacility" :bank-id="bankId" :banks="bankChoices" :types="limitOptions?.facilityTypes ?? []" :options="limitOptions"
                       :bank-rates="bank ? { [bank.bankId]: bank.rateText } : {}" @saved="afterFacilitySaved" />
    <TrsTrancheDialog v-model:visible="dlg.tranche" :facility="ctxFacility" :tranche="editTranche" @saved="afterFacilitySaved" />
    <TrsRuleDialog v-if="limitOptions" v-model:visible="dlg.rule" :bank="ruleBank" :rule="editRule" :options="limitOptions" :facility-id="null" @saved="refreshAll" />
    <Crm360Dialog v-model:visible="dlg.stop" :title="tr('Deactivate rule')" :subtitle="editRule?.subjectLabel ?? ''" icon="fa-ban" :busy="busy" :width="520">
      <label class="fc-field tb-stop"><span>{{ tr('Why does the rule no longer apply?') }}<b> *</b></span><textarea v-model="stopReason" class="fx-search" rows="3" maxlength="500"></textarea></label>
      <template #footer>
        <button type="button" class="fx-btn" :disabled="busy" @click="dlg.stop = false"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Cancel') }}</button>
        <button type="button" class="fx-btn fx-btn--teal" :disabled="busy || !stopReason.trim()" @click="stopRule"><span class="fa fa-ban" aria-hidden="true"></span>{{ tr('Deactivate') }}</button>
      </template>
    </Crm360Dialog>

    <!-- Activate tranche (agreed with Ahmed, 10 Dec 2026): the day it was received and the current account; shows the GL entry it posts -->
    <Crm360Dialog v-model:visible="dlg.activate" :title="tr('Activate') + ' ' + (act.tranche?.trancheName ?? '')"
                  :subtitle="(act.facility?.facilityRef ?? '') + ' · ' + tr('once activated the tranche cannot be edited')" icon="fa-check" :busy="busy" :width="680">
      <div class="c3-grid tb-2">
        <div class="fc-field"><span>{{ tr('Amount') }}</span><span class="fs-val">{{ formatAmount(act.tranche?.amount ?? 0) }}</span></div>
        <label class="fc-field"><span>{{ tr('Received on') }}<b> *</b></span><input v-model="act.receivedDate" type="date" class="fx-search"></label>
        <label class="fc-field c3-wide"><span>{{ tr('Paid into current account') }}<b> *</b></span>
          <select v-model.number="act.accountId" class="fx-select" :disabled="!!act.facility?.paymentAccountId"><option :value="null">—</option>
            <option v-for="a in activeAccounts" :key="a.accountId" :value="a.accountId" :title="a.purposeEn ?? undefined">{{ a.glName ?? '' }} · {{ tr('No.') }} {{ a.accountNo }}{{ a.glCode ? ' · GL ' + a.glCode : '' }}</option></select></label>
      </div>
      <div class="tb-je fx-table-wrap">
        <table class="fx-table">
          <thead><tr><th>{{ tr('GL entry posted') }}</th><th>{{ tr('Account') }}</th><th class="fx-r">{{ tr('Debit') }}</th><th class="fx-r">{{ tr('Credit') }}</th></tr></thead>
          <tbody>
            <tr><td>{{ tr('Our account increases') }}</td><td>{{ actAccount ? (actAccount.glCode ?? '—') + ' ' + (actAccount.glName ?? '') : '—' }}</td>
              <td class="fx-r">{{ formatAmount(act.tranche?.amount ?? 0) }}</td><td></td></tr>
            <tr><td>{{ tr('We owe') }} {{ bank?.bankCode }}</td><td>{{ bank?.principal.code ?? '—' }} {{ bank?.principal.name ?? '' }}</td>
              <td></td><td class="fx-r">{{ formatAmount(act.tranche?.amount ?? 0) }}</td></tr>
          </tbody>
        </table>
      </div>
      <ApproverPick v-if="dlg.activate" v-model="act.approver" type-code="TRS_TRANCHE_ACTIVATE" />
      <template #footer>
        <button type="button" class="fx-btn" :disabled="busy" @click="dlg.activate = false"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Cancel') }}</button>
        <button type="button" class="fx-btn tb-go" :disabled="busy || !act.accountId || !act.receivedDate" @click="activate">
          <span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-check'" aria-hidden="true"></span>{{ tr('Activate and post') }}</button>
      </template>
    </Crm360Dialog>

    <!-- a facility's limit fee, day by day (11 Dec 2026): accrued by the night batch -->
    <Crm360Dialog v-model:visible="dlg.fees" :title="tr('Limit fee') + ' · ' + (act.facility?.facilityRef ?? '')" icon="fa-percent" :width="980">
      <div v-if="interestLoading" class="tb-muted"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span> {{ tr('Loading...') }}</div>
      <div v-else class="fx-table-wrap tb-hist">
        <table class="fx-table">
          <thead><tr><th>{{ tr('Date') }}</th><th>{{ tr('Worked on') }}</th><th class="fx-r">{{ tr('Base') }}</th><th class="fx-r">%</th><th class="fx-r">{{ tr('Fee') }}</th>
            <th class="fx-r">{{ tr('Total so far') }}</th><th>{{ tr('Transaction set') }}</th></tr></thead>
          <tbody>
            <tr v-for="(a, i) in feeRows" :key="i">
              <td class="tb-nw">{{ formatDate(a.date) }}</td><td>{{ tr(a.feeBaseCode === 'UNUSED' ? 'Unused part' : 'Total limit') }}</td>
              <td class="fx-r tb-nw">{{ formatAmount(a.baseAmount) }}</td><td class="fx-r tb-nw">{{ a.feePct.toFixed(2) }}%</td><td class="fx-r tb-nw">{{ formatAmount(a.fee) }}</td>
              <td class="fx-r tb-nw"><b>{{ formatAmount(a.total) }}</b></td><td class="tb-nw">{{ a.glTranSetId ?? '—' }}</td>
            </tr>
            <tr v-if="!feeRows.length"><td colspan="7" class="tb-muted">{{ tr('No limit fee accrued yet. The night batch accrues it every day.') }}</td></tr>
          </tbody>
        </table>
      </div>
    </Crm360Dialog>

    <!-- a tranche's interest, day by day (11 Dec 2026): accrued by the night batch -->
    <Crm360Dialog v-model:visible="dlg.interest" :title="tr('Interest') + ' · ' + (act.tranche?.trancheName ?? '')" :subtitle="act.facility?.facilityRef ?? ''"
                  icon="fa-line-chart" :width="980">
      <div v-if="interestLoading" class="tb-muted"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span> {{ tr('Loading...') }}</div>
      <div v-else class="fx-table-wrap tb-hist">
        <table class="fx-table">
          <thead><tr><th>{{ tr('Date') }}</th><th class="fx-r">{{ tr('Outstanding') }}</th><th class="fx-r">{{ tr('Rate') }}</th><th class="fx-r">{{ tr('Interest') }}</th>
            <th class="fx-r">{{ tr('Total so far') }}</th><th>{{ tr('Transaction set') }}</th></tr></thead>
          <tbody>
            <tr v-for="(a, i) in interestRows" :key="i">
              <td class="tb-nw">{{ formatDate(a.date) }}</td><td class="fx-r tb-nw">{{ formatAmount(a.outstanding) }}</td>
              <td class="fx-r tb-nw">{{ a.ratePct.toFixed(2) }}%</td><td class="fx-r tb-nw">{{ formatAmount(a.interest) }}</td>
              <td class="fx-r tb-nw"><b>{{ formatAmount(a.total) }}</b></td><td class="tb-nw">{{ a.glTranSetId ?? '—' }}</td>
            </tr>
            <tr v-if="!interestRows.length"><td colspan="6" class="tb-muted">{{ tr('No interest accrued yet. The night batch accrues it every day.') }}</td></tr>
          </tbody>
        </table>
      </div>
    </Crm360Dialog>

    <!-- Reverse an activation (agreed with Ahmed, 10 Dec 2026): only while the tranche's money is not used; posts the opposite entry -->
    <Crm360Dialog v-model:visible="dlg.reverse" :title="tr('Reverse') + ' ' + (act.tranche?.trancheName ?? '')"
                  :subtitle="(act.facility?.facilityRef ?? '') + ' · ' + tr('the tranche goes back to Requested')" icon="fa-undo" :busy="busy" :width="680">
      <div class="tb-je fx-table-wrap">
        <table class="fx-table">
          <thead><tr><th>{{ tr('GL entry posted') }}</th><th>{{ tr('Account') }}</th><th class="fx-r">{{ tr('Debit') }}</th><th class="fx-r">{{ tr('Credit') }}</th></tr></thead>
          <tbody>
            <tr><td>{{ tr('We owe') }} {{ bank?.bankCode }} {{ tr('less') }}</td><td>{{ bank?.principal.code ?? '—' }} {{ bank?.principal.name ?? '' }}</td>
              <td class="fx-r">{{ formatAmount(act.tranche?.amount ?? 0) }}</td><td></td></tr>
            <tr><td>{{ tr('Our account decreases') }}</td><td>{{ reverseAccount ? (reverseAccount.glCode ?? '—') + ' ' + (reverseAccount.glName ?? '') : '—' }}</td>
              <td></td><td class="fx-r">{{ formatAmount(act.tranche?.amount ?? 0) }}</td></tr>
          </tbody>
        </table>
      </div>
      <ApproverPick v-if="dlg.reverse" v-model="act.approver" type-code="TRS_TRANCHE_REVERSE" />
      <template #footer>
        <button type="button" class="fx-btn" :disabled="busy" @click="dlg.reverse = false"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Cancel') }}</button>
        <button type="button" class="fx-btn tb-rev" :disabled="busy" @click="reverse">
          <span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-undo'" aria-hidden="true"></span>{{ tr('Reverse and post') }}</button>
      </template>
    </Crm360Dialog>

    <!-- a current account's history (Ahmed, 10-11 Dec 2026): its own movements (not its shared GL account's), opening balance first, then each with the balance before and after -->
    <Crm360Dialog v-model:visible="dlg.history" :title="tr('Transaction history')" :subtitle="historyTitle" icon="fa-history" :width="980">
      <div v-if="historyLoading" class="tb-muted"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span> {{ tr('Loading...') }}</div>
      <div v-else class="fx-table-wrap tb-hist">
        <table class="fx-table">
          <thead><tr><th>{{ tr('Date') }}</th><th>{{ tr('Transaction set') }}</th><th>{{ tr('Description') }}</th>
            <th class="fx-r">{{ tr('Balance before') }}</th><th class="fx-r">{{ tr('Amount') }}</th><th class="fx-r">{{ tr('Balance after') }}</th></tr></thead>
          <tbody>
            <tr class="tb-open"><td>—</td><td>—</td><td><b>{{ tr('Opening balance') }}</b></td><td class="fx-r">—</td><td class="fx-r">—</td><td class="fx-r"><b>{{ formatAmount(history?.opening ?? 0) }}</b></td></tr>
            <tr v-for="(m, i) in historyRows" :key="i">
              <td class="tb-nw">{{ formatDate(m.date) }}</td><td class="tb-nw">{{ m.journalNo }}</td><td>{{ m.description ?? '—' }}</td>
              <td class="fx-r tb-nw">{{ formatAmount(m.before) }}</td>
              <td class="fx-r tb-nw" :class="m.amount < 0 ? 'tb-out' : 'tb-in'"><b>{{ m.amount > 0 ? '+' : '' }}{{ formatAmount(m.amount) }}</b></td>
              <td class="fx-r tb-nw"><b>{{ formatAmount(m.after) }}</b></td>
            </tr>
            <tr v-if="!historyRows.length"><td colspan="6" class="tb-muted">{{ tr('No transactions yet.') }}</td></tr>
          </tbody>
        </table>
      </div>
    </Crm360Dialog>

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
import { useRoute } from 'vue-router'
import ApproverPick from '@/modules/wfe/components/ApproverPick.vue'
import { hasPermission } from '@/shared/auth/session'
import { showError } from '@/shared/feedback/feedback'
import { formatDate, todayIso } from '@/shared/format/datetime'
import { formatAmount } from '@/shared/format/money'
import { tr } from '@/shared/layout/language'
import Crm360Dialog from '@/modules/crm/components/Crm360Dialog.vue'
import {
  trsBanksApi, type TrsAccountHistory, type TrsBankCurrentAccount, type TrsBankDetail, type TrsBankFacilityRow, type TrsBankListItem, type TrsBankTrancheRow, type TrsTrancheAccrual, type TrsFeeAccrual, type TrsBanksOptions,
  type TrsGlBalance
} from '../api/trsBanks.api'
import { trsLimitsApi, type TrsBankRule, type TrsFacilityNode, type TrsLimitsOptions, type TrsTrancheNode } from '../api/trsLimits.api'
import TrsBankAccountDialog from '../components/TrsBankAccountDialog.vue'
import TrsBankDialog from '../components/TrsBankDialog.vue'
import TrsFacilityDialog from '../components/TrsFacilityDialog.vue'
import TrsTrancheDialog from '../components/TrsTrancheDialog.vue'
import TrsRuleDialog from '../components/TrsRuleDialog.vue'
import CancelChange from '@/modules/wfe/components/CancelChange.vue'
import { label, money, save } from '../components/trs'
import '@/shared/styles/form-style.css'


const canEdit = hasPermission('TRS.EDIT')
const banks = ref<TrsBankListItem[]>([])
const showAll = ref(false)
const shownBanks = computed(() => showAll.value ? banks.value : banks.value.filter((b) => b.isWorkingWith || b.bankId === bankId.value))
const bank = ref<TrsBankDetail | null>(null)
const options = ref<TrsBanksOptions | null>(null)
const bankId = ref<number | null>(null)
const loading = ref(false)
const busy = ref(false)
const route = useRoute()
const tab = ref<'setup' | 'facilities' | 'rules'>('setup')
const dlg = reactive({ rule: false, stop: false, bank: false, account: false, gl: false, facility: false, tranche: false, history: false, activate: false, reverse: false, interest: false, fees: false })
const editBank = ref<TrsBankDetail | null>(null)
const editAccount = ref<TrsBankCurrentAccount | null>(null)
const glName = ref('')

async function loadAll() {
  loading.value = true
  try {
    const [list, opts] = await Promise.all([trsBanksApi.list(), trsBanksApi.options()])
    banks.value = list
    options.value = opts
    // a link from an approval opens that bank (?bank=)
    const asked = Number(route.query.bank)
    if (asked && list.some((b) => b.bankId === asked)) { bankId.value = asked; tab.value = 'facilities' }
    if (!list.some((b) => b.bankId === bankId.value)) bankId.value = (list.find((b) => b.isWorkingWith) ?? list[0])?.bankId ?? null
    await loadBank()
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  } finally {
    loading.value = false
  }
}
onMounted(loadAll)

// ------------------------------------------------------------------ facilities and tranches: added and edited with the Bank Limits windows

const limitNodes = ref<TrsFacilityNode[]>([])
const limitOptions = ref<TrsLimitsOptions | null>(null)
const editFacility = ref<TrsFacilityNode | null>(null)
const ctxFacility = ref<TrsFacilityNode | null>(null)
const editTranche = ref<TrsTrancheNode | null>(null)
async function loadLimits() {
  try {
    const [limits, opts] = await Promise.all([trsLimitsApi.get(), limitOptions.value ? Promise.resolve(limitOptions.value) : trsLimitsApi.options()])
    limitNodes.value = limits.banks.flatMap((b) => b.facilities)
    limitOptions.value = opts
  } catch { limitNodes.value = [] }
}
onMounted(loadLimits)
const nodeOf = (facilityId: number) => limitNodes.value.find((x) => x.facilityId === facilityId) ?? null
const bankChoices = computed(() => banks.value.filter((b) => b.isWorkingWith).map((b) => ({ bankId: b.bankId, bankName: b.bankName })))
// the facility and tranche windows take the facility fresh from the server each time they open (22 Dec 2026)
async function openFacility(facilityId: number | null) {
  if (facilityId !== null) await loadLimits()
  editFacility.value = facilityId === null ? null : nodeOf(facilityId)
  dlg.facility = true
}
async function openTranche(facilityId: number, trancheId: number | null) {
  await loadLimits()
  ctxFacility.value = nodeOf(facilityId)
  editTranche.value = trancheId === null ? null : ctxFacility.value?.tranches.find((t) => t.trancheId === trancheId) ?? null
  dlg.tranche = true
}
// one full reload after any change on this page and for Refresh (22 Dec 2026): the banks, the bank shown with its rules, the facilities
async function refreshAll() { await Promise.all([loadAll(), loadLimits()]) }
const afterCancel = refreshAll
const afterFacilitySaved = refreshAll
const facilityTypeName = (code: string) => limitOptions.value?.facilityTypes.find((o) => o.value === code)?.label ?? label(code)
const facilityLine = (f: TrsBankFacilityRow) =>
  `${tr(facilityTypeName(f.facilityTypeCode))} · ${f.rateText} · ${formatDate(f.startDate)} ${tr('to')} ${formatDate(f.maturityDate)}`
// ------------------------------------------------------------------ activate a tranche: posts Dr current account / Cr the bank's principal

const act = reactive<{ facility: TrsBankFacilityRow | null; tranche: TrsBankTrancheRow | null; receivedDate: string; accountId: number | null; approver: string | null }>(
  { facility: null, tranche: null, receivedDate: '', accountId: null, approver: null })
const activeAccounts = computed(() => (bank.value?.accounts ?? []).filter((a) => a.isActive))
const actAccount = computed(() => activeAccounts.value.find((a) => a.accountId === act.accountId) ?? null)
function openActivate(f: TrsBankFacilityRow, t: TrsBankTrancheRow) {
  act.facility = f
  act.tranche = t
  act.receivedDate = todayIso()
  act.approver = null
  // a tranche is received into the limit's account (Ahmed, 19 Dec 2026)
  act.accountId = f.paymentAccountId ?? t.accountId ?? (activeAccounts.value.length === 1 ? activeAccounts.value[0]!.accountId : null)
  dlg.activate = true
}
async function activate() {
  if (!act.tranche || !act.accountId) return
  busy.value = true
  let ts = ''
  const ok = await save(async () => { ts = await trsBanksApi.activateTranche(act.tranche!.trancheId, { receivedDate: act.receivedDate, accountId: act.accountId!, pickedApprover: act.approver }) },
    () => (ts ? 'Tranche activated and posted.' : 'Activation saved. It posts when another user approves it.'), () => { dlg.activate = false })
  busy.value = false
  if (ok) await afterFacilitySaved()
}
const reverseAccount = computed(() => (bank.value?.accounts ?? []).find((a) => a.accountId === act.tranche?.accountId) ?? null)
function openReverse(f: TrsBankFacilityRow, t: TrsBankTrancheRow) {
  act.facility = f
  act.tranche = t
  dlg.reverse = true
}
async function reverse() {
  if (!act.tranche) return
  busy.value = true
  let ts = ''
  const ok = await save(async () => { ts = await trsBanksApi.reverseTranche(act.tranche!.trancheId, act.approver) },
    () => (ts ? 'Tranche reversed and posted.' : 'Reversal saved. It posts when another user approves it.'), () => { dlg.reverse = false })
  busy.value = false
  if (ok) await afterFacilitySaved()
}
// ------------------------------------------------------------------ a tranche's interest, day by day

const accruals = ref<TrsTrancheAccrual[]>([])
const interestLoading = ref(false)
async function openInterest(f: TrsBankFacilityRow, t: TrsBankTrancheRow) {
  act.facility = f
  act.tranche = t
  accruals.value = []
  dlg.interest = true
  interestLoading.value = true
  try {
    accruals.value = await trsBanksApi.accruals(t.trancheId)
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  } finally {
    interestLoading.value = false
  }
}
const feeList = ref<TrsFeeAccrual[]>([])
async function openFees(f: TrsBankFacilityRow) {
  act.facility = f
  feeList.value = []
  dlg.fees = true
  interestLoading.value = true
  try {
    feeList.value = await trsBanksApi.fees(f.facilityId)
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  } finally {
    interestLoading.value = false
  }
}
const feeRows = computed(() => {
  let total = 0
  return feeList.value.map((a) => {
    total += a.fee
    return { ...a, total }
  })
})
const interestRows = computed(() => {
  let total = 0
  return accruals.value.map((a) => {
    total += a.interest
    return { ...a, total }
  })
})
const trancheStatus = (c: string) => (c === 'ACTIVE' ? tr('Active') : c === 'DRAFT' ? tr('Requested') : tr(label(c)))

// ------------------------------------------------------------------ a current account's history

const history = ref<TrsAccountHistory | null>(null)
const historyLoading = ref(false)
const historyTitle = ref('')
async function openHistory(a: TrsBankCurrentAccount) {
  if (!bank.value) return
  historyTitle.value = `${a.glName ?? a.accountNo}${a.glCode ? ' · GL ' + a.glCode : ''}`
  history.value = null
  dlg.history = true
  historyLoading.value = true
  try {
    history.value = await trsBanksApi.history(bank.value.bankId, a.accountId)
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  } finally {
    historyLoading.value = false
  }
}
const historyRows = computed(() => {
  let bal = history.value?.opening ?? 0
  return (history.value?.moves ?? []).map((m) => {
    const before = bal
    bal += m.amount
    return { ...m, before, after: bal }
  })
})

async function loadBank() {
  if (bankId.value === null) { bank.value = null; rules.value = []; return }
  try {
    const id = bankId.value
    const [b, r] = await Promise.all([trsBanksApi.get(id), trsLimitsApi.bankRules(id)])
    bank.value = b
    rules.value = r
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  }
}

// ------------------------------------------------------------------ bank rules (11 Dec 2026): added, edited and verified with the Bank Limits windows

const rules = ref<TrsBankRule[]>([])
const acctTab = ref<'current' | 'gl'>('current')
const editRule = ref<TrsBankRule | null>(null)
const stopReason = ref('')
const toVerify = computed(() => rules.value.filter((r) => r.statusCode === 'PENDING').length)
const ruleBank = computed(() => bank.value
  ? { bankId: bank.value.bankId, bankName: bank.value.bankNameEn, facilities: bank.value.facilities.map((f) => ({ facilityId: f.facilityId, facilityRef: f.facilityRef })) }
  : null)
const RULE_NAMES: Record<string, string> = { EXCLUDE: 'Exclude', CONCENTRATION: 'Maximum share', MAX_TENOR: 'Maximum invoice tenor' }
/** the interest due on a limit: what its tranches have accrued and not paid */
const interestOf = (f: { tranches: { interestAccrued: number }[] }) => f.tranches.reduce((n, t) => n + (t.interestAccrued || 0), 0)
const ACTION_NAMES: Record<string, string> = { BLOCK: 'Not allowed', OVERRIDE: 'Allowed with approval' }
const STATUS_NAMES: Record<string, string> = { ACTIVE: 'Active', PENDING: 'To verify', INACTIVE: 'Inactive' }
const BASIS_NAMES: Record<string, string> = { FUNDED_POOL: 'of the funded pool', FACILITY_LIMIT: 'of the facility limit' }
function ruleLimit(r: TrsBankRule): string {
  if (r.ruleTypeCode === 'MAX_TENOR') return r.maxTenorDays != null ? `${r.maxTenorDays} ${tr('days')}` : '—'
  if (r.ruleTypeCode === 'EXCLUDE') return '—'
  if (r.limitPct != null) return `${r.limitPct}% ${tr(BASIS_NAMES[r.basisCode] ?? '')}`
  return r.limitAmount != null ? formatAmount(r.limitAmount) : '—'
}
function openRule(r: TrsBankRule | null) {
  editRule.value = r
  dlg.rule = true
}
function openStop(r: TrsBankRule) {
  editRule.value = r
  stopReason.value = ''
  dlg.stop = true
}
async function stopRule() {
  if (!editRule.value) return
  busy.value = true
  await save(() => trsLimitsApi.deactivateRule(editRule.value!.ruleId, stopReason.value.trim()), 'Rule deactivated.', () => {
    dlg.stop = false
    void refreshAll()
  })
  busy.value = false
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
      { what: 'Liability · interest due, not paid yet', gl: bank.value.interestPayable },
      { what: 'P&L · cost of the bank\'s money, this year', gl: bank.value.interestExpenseYtd },
      { what: 'Liability · limit fees due, not paid yet', gl: bank.value.feesPayable },
      // Asset · our current accounts at this bank: their own balances, by GL (the GL itself may hold other banks' accounts too)
      ...[...new Set(bank.value.accounts.map((x) => x.glCode).filter((c): c is string => !!c))].map((code) => {
        const mine = bank.value!.accounts.filter((x) => x.glCode === code)
        return { what: 'Asset · current accounts ' + code, gl: { code, name: tr('Current accounts at this bank'), balance: mine.reduce((t, x) => t + x.balance, 0) } }
      })]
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
/* bank rules (rules-preview) */
.fc-tab em.tb-em-o { background: #fff1e6; color: #b4570e; }
/* tab headers easy to see (Ahmed, 19 Dec 2026): a thin border, one rounded corner, grey that gets darker on the open tab */
.tb-main .fc-tabs { gap: 6px; padding: 10px 14px 0; border-block-end: 1px solid #d5dde5; }
.tb-main .fc-tab { padding: 9px 16px; margin-block-end: -1px; border: 1px solid #d5dde5; border-block-end: 0; border-start-start-radius: 10px;
  background: #f1f3f5; color: #34495e; font-weight: 500; }
.tb-main .fc-tab:hover { background: #e7ebef; }
.tb-main .fc-tab[aria-selected=true] { background: #dde3e9; color: #10223a; border-color: #c3ced8; border-block-end: 0; }
.tb-main .fc-tab .fa { color: #5b6b7b; }
.tb-subtabs { padding-inline: 0 !important; margin-bottom: 12px; }
.tb-acc td, .tb-acc th { white-space: normal; vertical-align: middle; }
.tb-main .tb-sec .fx-table th { text-transform: none; letter-spacing: 0; font-weight: 500; color: #5b6b7b; }
.tb-sub { display: block; color: #5b6b7b; font-size: 12px; }
.tb-acc td { white-space: nowrap; }
.tb-iban { position: relative; display: inline-block; margin-inline-start: 6px; padding: 0 6px; border: 1px solid #c3ced8; border-radius: 6px;
  background: #f1f3f5; color: #2b4c7e; font-size: 11px; cursor: default; }
.tb-iban-tip { display: none; position: absolute; inset-inline-start: 0; top: calc(100% + 6px); z-index: 5; padding: 6px 10px; border: 1px solid #d5dde5;
  border-radius: 8px; background: #fff; color: #10223a; font-size: 13px; white-space: nowrap; box-shadow: 0 6px 18px rgba(16, 34, 58, .12); }
.tb-iban:hover .tb-iban-tip, .tb-iban:focus .tb-iban-tip { display: block; }
.tb-rsub { color: #2b3d4f; margin-inline-end: auto; }
.tb-rchip { display: inline-block; border-radius: 999px; padding: 3px 10px; font-weight: 700; font-size: 12.5px; white-space: nowrap; }
.rt-concentration { background: #eef4ff; color: #1d5bbf; } .rt-exclude { background: #fdecea; color: #b4231a; } .rt-max_tenor { background: #f3eefc; color: #5b3fb0; }
.rs-active { background: #e7f6ef; color: #146b43; } .rs-pending { background: #fff1e6; color: #b4570e; } .rs-inactive { background: #eef1f4; color: #5d6b78; }
.ra-block { color: #b4231a; } .ra-override { color: #b4570e; } .ra-warn { color: #1d5bbf; }
.tb-rsubj { display: block; margin-top: 6px; }
.tb-rules td { vertical-align: top; }
.tb-racts { display: flex; gap: 6px; justify-content: flex-end; flex-wrap: wrap; }
.tb-green { background: #146b43 !important; border-color: #146b43 !important; color: #fff !important; }
.tb-stop { display: block; padding: 14px 18px; }
.tb { --tb-ink: #10223a; --tb-ink2: #2b3d4f; }
.tb-layout { display: grid; grid-template-columns: 260px minmax(0, 1fr); gap: 16px; align-items: start; }
.tb-list { padding: 8px; }
.tb-add { width: 100%; justify-content: center; margin-bottom: 8px; }
.tb-bank { display: block; width: 100%; text-align: start; border: 1px solid var(--fin-line); background: #fff; border-radius: 10px; padding: 10px 12px; margin-bottom: 8px; cursor: pointer; color: var(--tb-ink); font: inherit; }
.tb-bank b { display: block; font-size: 14.5px; }
.tb-bank small { color: var(--tb-ink2); }
.tb-bank.on { border-color: var(--fin-teal-600); background: var(--fin-teal-50); box-shadow: inset 4px 0 0 var(--fin-teal-600); }
.tb-bank.off b { text-decoration: line-through; }
.tb-show { display: flex; gap: 6px; margin-bottom: 10px; }
.tb-show button { flex: 1; appearance: none; border: 1px solid #9fb0c3; background: #fff; border-radius: 8px; padding: 7px 8px; font: inherit; font-size: 13.5px; color: #10223a; cursor: pointer; }
.tb-show button[aria-selected=true] { background: #2b4c7e; border-color: #2b4c7e; color: #fff; }
.tb-show em { font-style: normal; font-weight: 600; margin-inline-start: 4px; }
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
/* the four figures (Ahmed, 10 Dec 2026): green stays the main colour; blue, green, orange and purple mark the figures */
.tb-kpi.k1, .tb-nums .n1 { border-top: 4px solid #1d5bbf; background: #eef4ff; }
.tb-kpi.k1 b, .tb-nums .n1 b { color: #1d5bbf; }
.tb-kpi.k2, .tb-nums .n2 { border-top: 4px solid #0f6e6e; background: #e7f6ef; }
.tb-kpi.k2 b, .tb-nums .n2 b { color: #0f6e6e; }
.tb-kpi.k3, .tb-nums .n3 { border-top: 4px solid #e87722; background: #fff1e6; }
.tb-kpi.k3 b, .tb-nums .n3 b { color: #b4520b; }
.tb-kpi.k4, .tb-nums .n4 { border-top: 4px solid #5b5bd6; background: #eeeefc; }
.tb-kpi.k4 b, .tb-nums .n4 b { color: #4646b8; }
.tb-ftop { display: flex; align-items: center; gap: 10px; margin-bottom: 12px; }
.tb-ftop h3 { margin: 0; }
.tb-push { margin-inline-start: auto; }
.tb-btns { display: flex; gap: 6px; }
.tb-fac { border: 1px solid var(--fin-line); border-radius: 14px; overflow: hidden; margin-bottom: 22px; background: #fff; box-shadow: 0 2px 8px rgba(16, 34, 58, .06); }
.tb-fh { display: flex; align-items: center; gap: 14px; padding: 14px 18px; border-bottom: 1px solid var(--fin-line); }
.tb-ficon { width: 40px; height: 40px; border-radius: 10px; background: #e3f3f1; color: #0f6e6e; display: grid; place-items: center; font-size: 18px; flex: none; }
.tb-kind { font-size: 11px; font-weight: 800; letter-spacing: .06em; color: #0f6e6e; text-transform: uppercase; }
.tb-trs { background: #f6f8fa; border-top: 1px solid var(--fin-line); padding: 12px 18px 16px; }
.tb-trs-h { display: flex; align-items: center; gap: 8px; margin-bottom: 8px; font-weight: 800; color: var(--tb-ink2); font-size: 12.5px; text-transform: uppercase; letter-spacing: .05em; }
.tb-trs-h .fx-btn { text-transform: none; letter-spacing: 0; }
.tb-tr { display: grid; grid-template-columns: 1.4fr .8fr 1.6fr 1fr 1.3fr 1fr auto; gap: 12px; align-items: center; background: #fff; border: 1px solid var(--fin-line);
  border-inline-start: 4px solid #0f6e6e; border-radius: 10px; padding: 10px 14px; margin: 0 0 8px 22px; position: relative; color: var(--tb-ink); }
.tb-tr::before { content: ""; position: absolute; inset-inline-start: -18px; top: 50%; width: 14px; border-top: 2px solid #c3d2da; }
.tb-tr.req { border-inline-start-color: #e8a15c; }
.tb-tr.closed { border-inline-start-color: #9aa8b2; }
.tb-tr small { display: block; color: var(--tb-ink2); font-size: 11.5px; }
.tb-nums .n6 { border-top: 4px solid #2b4c7e; background: #e6edf7; }
.tb-nums .n6 b { color: #2b4c7e; }
.tb-nums .n7 { border-top: 4px solid #0f6e6e; background: #e1f0f0; }
.tb-nums .n7 b { color: #0f6e6e; }
.tb-nums .n5 { border-top: 4px solid #8a6d00; background: #fdf8e6; }
.tb-nums .n5 b { color: #7a5c00; }
.tb-feeline { display: block; font-size: 11.5px; color: #2b3d4f; margin-top: 2px; }
.tb-int { display: block; margin-top: 2px; }
.tb-lock { color: var(--tb-ink2); font-size: 12px; white-space: nowrap; }
.tb-rev { background: #b4231a !important; border-color: #b4231a !important; color: #fff !important; }
.tb-go { background: #146b43 !important; border-color: #146b43 !important; color: #fff !important; }
.tb-2 { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 12px 14px; }
.tb-2 .c3-wide { grid-column: 1 / -1; }
.tb-je { margin-top: 14px; border: 1px solid var(--fin-line); border-radius: 10px; }
@media (max-width: 900px) { .tb-tr { grid-template-columns: 1fr 1fr; margin-inline-start: 0; } .tb-tr::before { display: none; } }
.tb-fh b { font-size: 17px; color: var(--tb-ink); }
.tb-missing { color: #b4560c; font-weight: 500; }
.tb-pend { display: flex; gap: 12px; align-items: flex-start; margin: 0 14px 12px; padding: 10px 14px; border: 1px solid #f6c79f; background: #fff1e6;
  color: #b4560c; border-radius: 8px; }
.tb-pend b { font-weight: 600; }
.tb-pend small { color: #8a4a12; }
.tb-pend ul { margin: 6px 0 0; padding-inline-start: 18px; color: #10223a; font-size: 13px; }
.tb-tpend { flex-wrap: wrap; justify-content: flex-end; }
.tb-with { color: #8a4a12; font-size: 13px; white-space: nowrap; }
.tb-lockt { color: #b4560c; margin-inline-start: 8px; }
.tb-lines { margin: 12px 0 8px 22px; }
.tb-lines .fx-table td, .tb-lines .fx-table th { padding: 7px 10px; }
.tb-lines .fx-table th { text-transform: none; letter-spacing: 0; font-weight: 500; color: #5b6b7b; }
.tb-wait { display: inline-block; margin-inline-start: 8px; padding: 1px 8px; border-radius: 10px; background: #fff1e6; color: #b4560c; font-size: 11.5px; }
.tb-ubar { display: inline-block; width: 90px; height: 6px; border-radius: 4px; background: #eef1f4; overflow: hidden; vertical-align: middle; margin-inline-end: 6px; }
.tb-ubar span { display: block; height: 100%; background: #0f6e6e; }
.tb-fh small { color: var(--tb-ink2); }
.tb-nums { display: grid; grid-template-columns: repeat(7, minmax(0, 1fr)); border-bottom: 1px solid var(--fin-line); }
.tb-nums div { padding: 10px 12px; border-inline-end: 1px solid var(--fin-line); min-width: 0; }
.tb-nums div:last-child { border-inline-end: 0; }
.tb-nums small { color: var(--tb-ink2); font-size: 12px; }
.tb-nums b { display: block; font-size: 15.5px; font-variant-numeric: tabular-nums; }
.tb-pill { display: inline-block; padding: 2px 9px; border-radius: 99px; font-size: 12px; font-weight: 700; white-space: nowrap; }
.tb-pill.ok { background: #dff3e8; color: #146b43; }
.tb-pill.wait { background: #fff1e6; color: #8a3a0a; }
.tb-pill.plain { background: #eef2f4; color: #2b3d4f; }
.tb-noneyet { padding: 14px 16px; color: var(--tb-ink2); }
.tb-hist { max-height: 60vh; overflow: auto; }
.tb-open { background: #f6f9fa; }
.tb-in { color: #146b43; }
.tb-out { color: #b4231a; }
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
