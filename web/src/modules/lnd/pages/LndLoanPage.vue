<template>
  <!-- One retail loan: its terms (copied from the product version at creation), its schedule and its status history. -->
  <div class="fx fc lnp">
    <div class="fx-head">
      <div>
        <nav class="fc-crumbs" :aria-label="tr('Breadcrumb')">
          <RouterLink to="/">{{ tr('Home') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink :to="{ name: 'lnd-workspace' }">{{ tr('Consumer Finance Workspace') }}</RouterLink><span aria-hidden="true">›</span>
          <template v-if="loan"><RouterLink :to="{ name: 'lnd-customer', params: { clientId: loan.clientId } }">{{ loan.clientName }}</RouterLink><span aria-hidden="true">›</span></template>
          <b>{{ loan?.loanNumber ?? '' }}</b>
        </nav>
        <!-- a step's working or view-only screen: the step's name comes first in the title (29 Nov 2026) -->
        <h1><template v-if="stepTitle && stepShown"><span class="lp-step">{{ tr(stepTitle) }}</span><span class="lp-sep" aria-hidden="true">·</span></template>{{ loan?.loanNumber ?? tr('Finance') }} <span v-if="loan" class="fx-chip" :class="CHIP[loan.statusCode] ?? 'fx-chip--teal'">{{ tr(STATUS[loan.statusCode] ?? loan.statusCode) }}</span>
          <!-- hardship (22 Dec 2026): an open case shows on the finance -->
          <span v-if="hardshipNow?.statusCode === 'OPEN'" class="lp-hs-chip"><span class="fa fa-life-ring" aria-hidden="true"></span>{{ tr('Hardship') }} · {{ tr('until') }} {{ formatDate(hardshipNow.toDate) }}</span></h1>
      </div>
      <div class="fx-actions">
        <!-- customer documents (9 Dec 2026) -->
        <template v-if="loan">
          <!-- the finance summary (13 Dec 2026): everything about the finance, once it has its schedule -->
          <RouterLink v-if="loan.installments.length && ['ACTIVE', 'CLOSED', 'WRITTEN_OFF'].includes(loan.statusCode)" :to="{ name: 'lnd-finance-summary', params: { loanId: loan.loanId } }" class="fx-btn fx-btn--teal">
            <span class="fa fa-bar-chart" aria-hidden="true"></span>{{ tr('Finance summary') }}</RouterLink>
          <RouterLink :to="{ name: 'lnd-document', params: { loanId: loan.loanId, kind: 'key-facts' } }" class="fx-btn"><span class="fa fa-file-text-o" aria-hidden="true"></span>{{ tr('Key facts') }}</RouterLink>
          <RouterLink v-if="loan.installments.length" :to="{ name: 'lnd-document', params: { loanId: loan.loanId, kind: 'statement' } }" class="fx-btn"><span class="fa fa-list-alt" aria-hidden="true"></span>{{ tr('Statement') }}</RouterLink>
          <RouterLink v-if="loan.statusCode === 'ACTIVE' && loan.isPrepaymentAllowed" :to="{ name: 'lnd-document', params: { loanId: loan.loanId, kind: 'payoff' } }" class="fx-btn"><span class="fa fa-calculator" aria-hidden="true"></span>{{ tr('Early settlement quote') }}</RouterLink>
          <!-- hardship (22 Dec 2026): only on an active finance with no case open or waiting -->
          <!-- cancel after delivery, goods returned (28 Dec 2026, RFP 4.F.8 / 4.G.7): approved in the Inbox -->
          <button v-if="loan.statusCode === 'ACTIVE' && cfCanCancel" type="button" class="fx-btn" @click="cfCancelPanel?.openAsk()"><span class="fa fa-undo" aria-hidden="true"></span>{{ tr('Cancel finance') }}</button>
          <button v-if="loan.statusCode === 'ACTIVE' && hardshipCanOpen" type="button" class="fx-btn" @click="hardshipPanel?.openAsk()"><span class="fa fa-life-ring" aria-hidden="true"></span>{{ tr('Hardship') }}</button>
          <!-- final clearance (RFP 5.C.5; 22 Dec 2026): asked for, approved in the Inbox, then the numbered letter prints -->
          <template v-if="loan.statusCode === 'CLOSED' && clearance">
            <RouterLink v-if="clearance.statusCode === 'CLEARED'" :to="{ name: 'lnd-document', params: { loanId: loan.loanId, kind: 'clearance' } }" class="fx-btn fx-btn--teal">
              <span class="fa fa-certificate" aria-hidden="true"></span>{{ tr('Clearance letter') }} · {{ clearance.clearanceNo }}</RouterLink>
            <span v-else-if="clearance.statusCode === 'PENDING'" class="cf-clr-wait"><span class="fa fa-inbox" aria-hidden="true"></span>{{ tr('Clearance') }}: {{ tr(clearance.waiting ?? '') }}</span>
            <template v-else-if="canEdit">
              <span v-if="clearance.rejectReason" class="cf-clr-wait" :title="clearance.rejectReason">{{ tr('Clearance rejected') }}: {{ clearance.rejectReason }}</span>
              <button type="button" class="fx-btn fx-btn--teal" :disabled="!clearance.canAsk" :title="clearance.cannotAskReason ? tr(clearance.cannotAskReason) : ''" @click="clearing = true">
                <span class="fa fa-certificate" aria-hidden="true"></span>{{ tr('Ask for clearance') }}</button>
            </template>
          </template>
        </template>
        <button v-if="loan && canEdit && loan.statusCode === 'APPROVED' && !loan.goods?.supplierApplicationId" type="button" class="fx-btn" @click="cancelling = true"><span class="fa fa-ban" aria-hidden="true"></span>{{ tr('Cancel finance') }}</button>
        <RouterLink :to="loan ? { name: 'lnd-customer', params: { clientId: loan.clientId } } : { name: 'lnd-workspace' }" class="fx-btn"><span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Back to customer') }}</RouterLink>
      </div>
    </div>

    <div v-if="!loan" class="fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading finance...') }}</div>
    <template v-else>
      <!-- consumer finance (Ahmed, 28 Nov 2026, the factoring standard): the steps strip; the step's screen only from the Inbox (to work on it)
           or from a completed step's View (view only) -->
      <CfStepsStrip v-if="loan.goods?.supplierApplicationId" :loan-id="loan.loanId" :version="stepVersion" :current="viewStep ?? (route.query.inboxId ? null : 'CF_NEW')" />
      <CfFinanceStep v-if="route.query.inboxId || viewStep" :loan="loan" :version="stepVersion" :view-step="viewStep" @changed="stepChanged" @step="stepTitle = $event" />
      <!-- in a workflow step the documents come right under it, so the step's papers are loaded there (Ahmed, 10 Dec 2026) -->
      <!-- the iScore inquiry before Credit (27 Dec 2026, RFP 7.A.1) -->
      <IscorePanel v-if="loan.goods?.supplierApplicationId && route.query.inboxId" :loan-id="loan.loanId" :status-code="loan.statusCode" @changed="stepChanged" />
      <LndLoanDocuments v-if="loan.goods?.supplierApplicationId && route.query.inboxId" :loan-id="loan.loanId" :version="stepVersion" @changed="stepChanged" />
      <!-- the finance (Ahmed, 27 Nov 2026): the same boxed layout as the steps; a box shows only once its part exists -->
      <section class="fx-card ln-card">
        <h3 class="ln-h"><button type="button" class="ln-tg" :aria-expanded="isOpen('finance')" @click="toggle('finance')"><span class="fa" :class="isOpen('finance') ? 'fa-chevron-down' : 'fa-chevron-right'" aria-hidden="true"></span><span class="fa fa-file-text-o" aria-hidden="true"></span>{{ tr('Finance') }}</button></h3>
        <div v-show="isOpen('finance')">
        <div class="cfl-grid">
          <!-- the terms split in two (Ahmed, 20 Dec 2026): the finance, then its interest and schedule -->
          <div class="ln-stack">
            <div class="cfl-box">
              <h3>{{ tr('Terms') }}</h3>
              <table class="cfl-rows"><tbody>
                <tr v-for="f in facts" :key="f[0]"><td class="cfl-l">{{ tr(f[0]) }}</td><td class="cfl-v">{{ f[1] }}</td></tr>
              </tbody></table>
            </div>
            <div class="cfl-box t-teal">
              <h3>{{ tr('Interest and schedule') }}</h3>
              <table class="cfl-rows"><tbody>
                <tr v-for="f in scheduleFacts" :key="f[0]"><td class="cfl-l">{{ tr(f[0]) }}</td><td class="cfl-v">{{ f[1] }}</td></tr>
              </tbody></table>
            </div>
          </div>
          <div v-if="loan.goods" class="cfl-box">
            <h3>{{ tr('Financed item') }}</h3>
            <table class="cfl-rows"><tbody>
              <tr><td class="cfl-l">{{ tr('Category') }}</td><td class="cfl-v">{{ tr(loan.goods.categoryName) }}</td></tr>
              <tr><td class="cfl-l">{{ tr('Item') }}</td><td class="cfl-v">{{ loan.goods.description }}<template v-if="loan.goods.brandModel"> · {{ loan.goods.brandModel }}</template></td></tr>
              <tr><td class="cfl-l">{{ tr('Supplier') }}</td><td class="cfl-v">{{ loan.goods.merchantName || '—' }}</td></tr>
              <tr><td class="cfl-l">{{ tr('Price') }}</td><td class="cfl-v">{{ money(loan.goods.priceAmount) }}</td></tr>
              <tr><td class="cfl-l">{{ tr('Down payment') }}</td><td class="cfl-v">{{ money(loan.goods.downPaymentAmount) }}<template v-if="loan.goods.supplierApplicationId">
                ({{ tr(loan.goods.downPaymentCollectorCode === 'COMPANY' ? 'us' : 'supplier') }})</template></td></tr>
              <template v-if="loan.goods.supplierApplicationId">
                <tr><td class="cfl-l">{{ tr('Commission') }}</td><td class="cfl-v">{{ loan.goods.supplierCommissionPct ?? 0 }}%</td></tr>
                <tr><td class="cfl-l">{{ tr('We pay after') }}</td><td class="cfl-v">{{ loan.goods.supplierPaymentDays }} {{ tr('days') }}</td></tr>
                <tr><td class="cfl-l">{{ tr('Delivers within') }}</td><td class="cfl-v">{{ loan.goods.supplierDeliveryDays }} {{ tr('days') }}</td></tr>
              </template>
            </tbody></table>
          </div>
          <!-- the supplier payment first, the charges under it (Ahmed, 14 Dec 2026) -->
          <div class="ln-stack">
            <div v-if="loan.supplierPayment" class="cfl-box">
              <h3>{{ tr('Supplier payment') }}</h3>
              <table class="cfl-rows"><tbody>
                <tr><td class="cfl-l">{{ tr('Net paid') }}</td><td class="cfl-v">{{ money(loan.supplierPayment.netAmount) }}</td></tr>
                <tr><td class="cfl-l">{{ tr('Commission') }}</td><td class="cfl-v">{{ money(loan.supplierPayment.commissionAmount) }}<template v-if="loan.supplierPayment.commissionReason"> · {{ loan.supplierPayment.commissionReason }}</template></td></tr>
                <tr><td class="cfl-l">{{ tr('Reference') }}</td><td class="cfl-v">{{ loan.supplierPayment.reference }}</td></tr>
                <tr><td class="cfl-l">{{ tr('Paid') }}</td><td class="cfl-v">{{ formatDateTime(loan.supplierPayment.paidAt) }} · {{ loan.supplierPayment.paidBy }}</td></tr>
                <tr v-if="loan.supplierPayment.glTranSetId"><td class="cfl-l">GL</td><td class="cfl-v">{{ loan.supplierPayment.glTranSetId }}</td></tr>
              </tbody></table>
            </div>
            <div class="cfl-box t-amber">
              <h3>{{ tr('Charges') }}<small v-if="loan.charges?.length">{{ tr('decided by Credit') }}</small></h3>
              <table class="cfl-rows"><tbody>
                <!-- the late fee belongs with the charges (Ahmed, 20 Dec 2026) -->
                <tr><td class="cfl-l">{{ tr('Late fee') }}</td><td class="cfl-v" colspan="2">{{ lateFee }}</td></tr>
                <tr v-for="c in loan.charges" :key="c.chargeCode"><td class="cfl-l">{{ tr(c.chargeName) }}</td><td class="cfl-v">{{ money(c.amount + c.taxAmount) }}</td>
                  <td class="cfl-h">{{ tr(c.timingCode === 'PAID_UPFRONT' ? 'Upfront' : 'Added to schedule') }}<template v-if="c.isOverridden"> · {{ tr('changed by Credit') }}</template></td></tr>
              </tbody></table>
            </div>
          </div>
          <div v-if="loan.claim" class="cfl-box">
            <h3>{{ tr('Upfront claim') }}<button v-if="loan.claim.statusCode !== 'NONE'" type="button" class="fx-btn fx-btn--sm" @click="claimShown = true"><span class="fa fa-flag-o" aria-hidden="true"></span>{{ tr('Open claim') }}</button></h3>
            <p v-if="loan.claim.statusCode === 'NONE'" class="cfl-note cfl-pad">{{ tr('Nothing is paid upfront.') }}</p>
            <table v-else class="cfl-rows"><tbody>
              <tr><td class="cfl-l">{{ tr('Status') }}</td><td class="cfl-v"><span class="fx-chip" :class="claimTone(loan.claim.statusCode)">{{ tr(CLAIM_LABELS[loan.claim.statusCode] ?? loan.claim.statusCode) }}</span></td></tr>
              <tr><td class="cfl-l">{{ tr('Claim') }}</td><td class="cfl-v">{{ money(loan.claim.totalAmount) }}</td></tr>
              <tr><td class="cfl-l">{{ tr('Charges') }} · {{ tr('Down payment') }}</td><td class="cfl-v">{{ money(loan.claim.chargesAmount) }} · {{ money(loan.claim.downPaymentAmount) }}</td></tr>
              <tr><td class="cfl-l">{{ tr('Paid') }}</td><td class="cfl-v">{{ money(loan.claim.paidAmount) }}</td></tr>
              <tr><td class="cfl-l">{{ tr('Outstanding') }}</td><td class="cfl-v">{{ money(loan.claim.outstandingAmount) }}</td></tr>
              <tr v-if="loan.claim.glTranSetId"><td class="cfl-l">GL</td><td class="cfl-v">{{ loan.claim.glTranSetId }}</td></tr>
            </tbody></table>
          </div>
          <div v-if="loan.delivery" class="cfl-box">
            <h3>{{ tr('Delivery') }}</h3>
            <table class="cfl-rows"><tbody>
              <tr><td class="cfl-l">{{ tr('Delivered on') }}</td><td class="cfl-v">{{ formatDate(loan.delivery.deliveryDate) }}</td></tr>
              <tr><td class="cfl-l">{{ tr('Delivery note') }}</td><td class="cfl-v">{{ loan.delivery.deliveryNoteNo }}</td></tr>
              <tr v-if="loan.delivery.serialNo"><td class="cfl-l">{{ tr('Serial / IMEI') }}</td><td class="cfl-v">{{ loan.delivery.serialNo }}</td></tr>
              <tr v-if="loan.delivery.supplierPaymentDueDate"><td class="cfl-l">{{ tr('Supplier paid by') }}</td><td class="cfl-v">{{ formatDate(loan.delivery.supplierPaymentDueDate) }}</td></tr>
              <tr v-if="loan.delivery.glTranSetId"><td class="cfl-l">GL</td><td class="cfl-v">{{ loan.delivery.glTranSetId }}</td></tr>
            </tbody></table>
          </div>
          <!-- the provision for doubtful finances booked on the finance (Ahmed, 23 Dec 2026), read only -->
          <div v-if="provision && (provision.last || provision.provisionAmount)" class="cfl-box t-brown">
            <h3>{{ tr('Provision') }}<button v-if="provision.history.length" type="button" class="fx-btn fx-btn--sm" @click="provisionShown = true"><span class="fa fa-history" aria-hidden="true"></span>{{ tr('History') }}</button></h3>
            <table class="cfl-rows"><tbody>
              <tr><td class="cfl-l">{{ tr('Provision booked') }}</td><td class="cfl-v"><span class="fs-val">{{ money(provision.provisionAmount) }}</span></td></tr>
              <template v-if="provision.last">
                <tr><td class="cfl-l">{{ tr('Stage') }} · {{ tr('Bucket') }}</td><td class="cfl-v">{{ tr('Stage') }} {{ provision.last.stageNo }} · {{ tr('bucket') }} {{ provision.last.bucketNo }} · {{ provision.last.ratePct }}%</td></tr>
                <tr><td class="cfl-l">{{ tr('Base') }}</td><td class="cfl-v">{{ money(provision.last.baseAmount) }}</td></tr>
                <tr><td class="cfl-l">{{ tr('Last run') }}</td><td class="cfl-v">{{ formatDate(provision.last.runDate) }} · {{ provision.last.daysLate }} {{ tr('days late') }}</td></tr>
              </template>
            </tbody></table>
          </div>
        </div>
        </div>
      </section>
      <!-- the finance's documents (e.g. the delivery note the customer signed) -->
      <IscorePanel v-if="loan.goods?.supplierApplicationId && !route.query.inboxId" :loan-id="loan.loanId" :status-code="loan.statusCode" @changed="stepChanged" />
      <LndLoanDocuments v-if="loan.goods?.supplierApplicationId && !route.query.inboxId" :loan-id="loan.loanId" :version="stepVersion" @changed="stepChanged" />
      <CfClaimDialog v-model:visible="claimShown" :loan-id="loan.loanId" :show-finance="false" />
      <Crm360Dialog v-model:visible="provisionShown" :title="tr('Provision history')" :subtitle="loan.loanNumber" icon="fa-history" :width="880">
        <table v-if="provision" class="fx-table lp-pv">
          <thead><tr><th>{{ tr('Run of') }}</th><th class="fx-r">{{ tr('Days late') }}</th><th>{{ tr('Stage') }}</th><th>{{ tr('Bucket') }}</th><th class="fx-r">{{ tr('Rate') }}</th>
            <th class="fx-r">{{ tr('Base') }}</th><th class="fx-r">{{ tr('Provision') }}</th><th class="fx-r">{{ tr('Change') }}</th></tr></thead>
          <tbody>
            <tr v-for="h in provision.history" :key="h.runDate"><td>{{ formatDate(h.runDate) }}<small v-if="!h.isMonthEnd" class="c3-muted"> · {{ tr('Run now') }}</small></td>
              <td class="fx-r">{{ h.daysLate }}</td><td>{{ h.stageNo }}</td><td>{{ h.bucketNo }}</td><td class="fx-r">{{ h.ratePct }}%</td><td class="fx-r">{{ money(h.baseAmount) }}</td>
              <td class="fx-r">{{ money(h.requiredAmount) }}</td><td class="fx-r">{{ money(h.changeAmount) }}</td></tr>
          </tbody>
        </table>
        <template #footer><button type="button" class="fx-btn" @click="provisionShown = false">{{ tr('Close') }}</button></template>
      </Crm360Dialog>

      <section v-if="payouts && !loan.goods?.supplierApplicationId" class="fx-card">
        <header class="c3-panel-head lp-head">
          <h3><button type="button" class="ln-tg" :aria-expanded="isOpen('payout')" @click="toggle('payout')"><span class="fa" :class="isOpen('payout') ? 'fa-chevron-down' : 'fa-chevron-right'" aria-hidden="true"></span><span class="fa fa-money" aria-hidden="true"></span>{{ tr('Payout') }}</button></h3>
          <button v-if="payouts.canRequest && loan.statusCode === 'APPROVED' && !waiting" type="button" class="fx-btn fx-btn--teal fx-btn--sm" @click="openRequest">
            <span class="fa fa-paper-plane" aria-hidden="true"></span>{{ tr('Ask for payout') }}
          </button>
        </header>
        <div v-show="isOpen('payout')">
        <p v-if="loan.statusCode === 'APPROVED' && payouts.preview.problem" class="c3-note lp-bad"><span class="fa fa-exclamation-triangle" aria-hidden="true"></span>{{ payouts.preview.problem }}</p>
        <p v-else-if="loan.statusCode === 'APPROVED'" class="c3-note"><span class="fa fa-info-circle" aria-hidden="true"></span>
          {{ tr('Paid out today:') }} {{ money(payouts.preview.principalAmount) }} − {{ tr('charges') }} {{ money(payouts.preview.chargesAmount) }} = <b>{{ money(payouts.preview.netPayoutAmount) }}</b>
          <template v-for="c in payouts.preview.charges" :key="c.chargeCode"> · {{ c.chargeName }} {{ money(c.amount) }}</template>
        </p>
        <div v-if="payouts.disbursements.length" class="fx-table-wrap">
          <table class="fx-table">
            <thead><tr><th>{{ tr('Asked') }}</th><th>{{ tr('Paid from') }}</th><th>{{ tr('Paid to') }}</th><th class="ln-num">{{ tr('Net paid') }}</th><th>{{ tr('Status') }}</th><th>{{ tr('GL') }}</th><th></th></tr></thead>
            <tbody>
              <tr v-for="d in payouts.disbursements" :key="d.disbursementId">
                <td>{{ d.requestedBy }}<br><small class="c3-muted">{{ formatDateTime(d.requestedAt) }}</small></td>
                <td>{{ d.paidFromAccount ?? d.paidFromAccountId }}</td>
                <td>{{ d.payeeName }}<br><small class="c3-muted">{{ tr(METHODS[d.payoutMethodCode] ?? d.payoutMethodCode) }}<template v-if="d.payeeAccount"> · {{ d.payeeAccount }}</template></small></td>
                <td class="ln-num">{{ money(d.netPayoutAmount) }}<br><small class="c3-muted">{{ tr('charges') }} {{ money(d.chargesAmount) }}</small></td>
                <td><span class="fx-chip" :class="PCHIP[d.statusCode]">{{ tr(PSTATUS[d.statusCode]) }}</span><template v-if="d.decidedBy"><br><small class="c3-muted">{{ d.decidedBy }} · {{ formatDateTime(d.decidedAt) }}</small></template></td>
                <td>{{ d.glTranSetId ?? '' }}</td>
                <td class="lp-actions">
                  <template v-if="d.statusCode === 'REQUESTED'">
                    <button v-if="d.canPay" type="button" class="fx-btn fx-btn--sm fx-btn--teal" :disabled="busy" @click="openDecision(d.disbursementId, 'pay')"><span class="fa fa-check" aria-hidden="true"></span>{{ tr('Pay') }}</button>
                    <button v-if="payouts.canPay && !mine(d)" type="button" class="fx-btn fx-btn--sm" :disabled="busy" @click="openDecision(d.disbursementId, 'reject')"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Reject') }}</button>
                    <button v-if="mine(d)" type="button" class="fx-btn fx-btn--sm" :disabled="busy" @click="withdraw(d.disbursementId)"><span class="fa fa-undo" aria-hidden="true"></span>{{ tr('Withdraw') }}</button>
                    <small v-if="d.payBlockedReason" class="c3-muted">{{ tr(d.payBlockedReason) }}</small>
                  </template>
                </td>
              </tr>
            </tbody>
          </table>
        </div>
        </div>
      </section>

      <!-- the customer's commercial papers (Decree 869/2021 Cl 4.5; 21 Dec 2026): recorded before the step the product names, handed back when paid -->
      <section v-if="papers?.isRequired && papers.expected > 0" class="fx-card">
        <header class="c3-panel-head lp-head">
          <h3><button type="button" class="ln-tg" :aria-expanded="isOpen('papers')" @click="toggle('papers')"><span class="fa" :class="isOpen('papers') ? 'fa-chevron-down' : 'fa-chevron-right'" aria-hidden="true"></span><span class="fa fa-files-o" aria-hidden="true"></span>{{ tr('Commercial papers') }}
            <small class="lp-pp-sub">{{ tr(papers.paperTypeLabel) }} · {{ papers.held }} {{ tr('of') }} {{ papers.expected }} {{ tr('received') }} · {{ tr('checked at') }} {{ tr(papers.checkStepLabel) }}</small></button></h3>
          <span>
            <button v-if="paperReady.length" type="button" class="fx-btn fx-btn--sm" :disabled="paperBusy" @click="handBack(paperReady.map((p) => p.paperId!))"><span class="fa fa-reply" aria-hidden="true"></span>{{ tr('Hand back') }} ({{ paperReady.length }})</button>
            <button v-if="papers.canEdit" type="button" class="fx-btn fx-btn--teal fx-btn--sm" :disabled="paperBusy" @click="savePapers"><span class="fa fa-check" aria-hidden="true"></span>{{ tr('Save papers') }}</button>
          </span>
        </header>
        <div v-show="isOpen('papers')" class="fx-table-wrap lp-pp">
          <table class="fx-table">
            <thead><tr><th>{{ tr('Instalment') }}</th><th>{{ tr('Due') }}</th><th class="ln-num">{{ tr('Amount') }}</th><th>{{ tr(papers.paperTypeCode === 'CHEQUE' ? 'Cheque no.' : 'Note no.') }}</th><th v-if="papers.paperTypeCode === 'CHEQUE'">{{ tr('Bank') }}</th><th>{{ tr('Status') }}</th><th></th></tr></thead>
            <tbody>
              <tr v-for="(p, i) in papers.papers" :key="p.installmentNo ?? 0">
                <td>{{ p.installmentNo ?? tr('Whole amount') }}</td>
                <td>{{ formatDate(p.dueDate) }}</td>
                <td class="ln-num">{{ money(p.amount) }}</td>
                <td><input v-if="papers.canEdit && p.statusCode !== 'RETURNED'" v-model="paperForm[i]!.paperNo" class="fx-search lp-pp-in" maxlength="50"><template v-else>{{ p.paperNo ?? '—' }}</template></td>
                <td v-if="papers.paperTypeCode === 'CHEQUE'"><input v-if="papers.canEdit && p.statusCode !== 'RETURNED'" v-model="paperForm[i]!.bankName" class="fx-search lp-pp-in" maxlength="100"><template v-else>{{ p.bankName ?? '—' }}</template></td>
                <td>
                  <span v-if="p.statusCode === 'RETURNED'" class="lp-pp-st grey">{{ tr('Handed back') }} {{ p.returnedDate ? formatDate(p.returnedDate) : '' }}</span>
                  <span v-else-if="p.canHandBack" class="lp-pp-st teal">{{ tr('Ready to hand back') }}</span>
                  <span v-else-if="p.statusCode === 'HELD'" class="lp-pp-st navy">{{ tr('Held') }}</span>
                  <span v-else class="lp-pp-st amber">{{ tr('Not received') }}</span>
                </td>
                <td><button v-if="p.canHandBack" type="button" class="fx-btn fx-btn--sm" :disabled="paperBusy" @click="handBack([p.paperId!])">{{ tr('Hand back') }}</button></td>
              </tr>
            </tbody>
          </table>
        </div>
      </section>

      <section v-if="receipts && ['ACTIVE', 'CLOSED', 'WRITTEN_OFF'].includes(loan.statusCode)" class="fx-card">
        <header class="c3-panel-head lp-head">
          <h3><button type="button" class="ln-tg" :aria-expanded="isOpen('payments')" @click="toggle('payments')"><span class="fa" :class="isOpen('payments') ? 'fa-chevron-down' : 'fa-chevron-right'" aria-hidden="true"></span><span class="fa fa-download" aria-hidden="true"></span>{{ tr('Payments') }}</button></h3>
          <!-- every payment goes through Pay Customer Dues (Ahmed, 15 Dec 2026); a written-off finance still records its recoveries here -->
          <button v-if="receipts.canReceive && receipts.writtenOffAmount !== null" type="button" class="fx-btn fx-btn--teal fx-btn--sm" @click="openReceive('RECEIPT')"><span class="fa fa-plus" aria-hidden="true"></span>{{ tr('Receive recovery') }}</button>
          <RouterLink v-else-if="loan.statusCode === 'ACTIVE'" class="fx-btn fx-btn--teal fx-btn--sm"
                      :to="{ name: 'collection-customer-payments', query: { clientId: loan.clientId, finLoanId: loan.loanId } }"><span class="fa fa-credit-card" aria-hidden="true"></span>{{ tr('Pay Customer Dues') }}</RouterLink>
        </header>
        <div v-show="isOpen('payments')">
        <p class="c3-note"><span class="fa fa-info-circle" aria-hidden="true"></span>
          <template v-if="receipts.writtenOffAmount !== null">
            {{ tr('Written off:') }} <b>{{ money(receipts.writtenOffAmount) }}</b> · {{ tr('Recovered:') }} <b>{{ money(receipts.recoveredAmount ?? 0) }}</b> ·
            {{ tr('Still to recover:') }} <b>{{ money(receipts.overdueToday) }}</b>
          </template>
          <template v-else>{{ tr('Due today:') }} <b>{{ money(receipts.overdueToday) }}</b></template>
          · {{ tr('Customer credit balance:') }} <b>{{ money(receipts.creditBalance) }}</b>
        </p>
        <!-- the customer's written notice to pay early (Decree 869/2021 Cl 10; 21 Dec 2026): Pay off and Pay and reschedule wait the notice days -->
        <div v-if="loan.statusCode === 'ACTIVE' && loan.goods" class="lp-notice">
          <span class="fa fa-envelope-o" aria-hidden="true"></span>
          <span>{{ tr('Written notice to pay early:') }} <b>{{ receipts.earlyPayNoticeDate ? formatDate(receipts.earlyPayNoticeDate) : tr('none') }}</b></span>
          <template v-if="receipts.canReceive">
            <input v-model="noticeDate" type="date" class="fx-search lp-notice-d" :max="receipts.today">
            <button type="button" class="fx-btn fx-btn--sm" :disabled="!noticeDate || noticeBusy" @click="saveNotice(noticeDate)">{{ tr('Record notice') }}</button>
            <button v-if="receipts.earlyPayNoticeDate" type="button" class="fx-btn fx-btn--sm" :disabled="noticeBusy" @click="saveNotice(null)">{{ tr('Clear') }}</button>
          </template>
        </div>
        <div v-if="receipts.receipts.length" class="fx-table-wrap">
          <table class="fx-table">
            <thead><tr><th>{{ tr('Receipt') }}</th><th>{{ tr('Value date') }}</th><th>{{ tr('From') }}</th><th class="ln-num">{{ tr('Received') }}</th><th class="ln-num">{{ tr('Applied') }}</th><th>{{ tr('GL') }}</th><th>{{ tr('By') }}</th><th></th></tr></thead>
            <tbody>
              <tr v-for="r in receipts.receipts" :key="r.repaymentTxnId">
                <td><b>{{ r.repaymentNumber }}</b></td><td>{{ formatDate(r.valueDate) }}</td><td>{{ r.sources }}</td>
                <td class="ln-num">{{ money(r.receiptAmount) }}</td><td class="ln-num">{{ money(r.allocatedAmount) }}</td><td>{{ r.glTranSetId ?? '' }}</td><td>{{ r.createdBy }}</td>
                <td>
                  <span v-if="r.statusCode === 'REVERSED'" class="fx-chip fx-chip--bad">{{ tr('Reversed') }}</span>
                  <button v-else-if="canReverse && r.statusCode === 'POSTED'" type="button" class="fx-btn fx-btn--sm" @click="openReverse(r.repaymentTxnId)"><span class="fa fa-undo" aria-hidden="true"></span>{{ tr('Reverse') }}</button>
                </td>
              </tr>
            </tbody>
          </table>
        </div>
        </div>
      </section>

      <LndHardshipPanel v-if="['ACTIVE', 'CLOSED', 'WRITTEN_OFF'].includes(loan.statusCode)" ref="hardshipPanel" :loan-id="loanId" :loan-number="loan.loanNumber"
                        :status-code="loan.statusCode" @state="hardshipState" @changed="reloadLoan" />
      <LndCfCancelPanel v-if="loan.goods?.supplierApplicationId && ['ACTIVE', 'CANCELLED'].includes(loan.statusCode)" ref="cfCancelPanel" :loan-id="loanId"
                        :loan-number="loan.loanNumber" @state="(v: boolean) => (cfCanCancel = v)" @changed="reloadLoan" />
      <LndWriteOffPanel v-if="loan.statusCode === 'ACTIVE' || loan.statusCode === 'WRITTEN_OFF'" ref="writeOffPanel" :loan-id="loanId" :client-id="loan.clientId" />

      <!-- shown once the schedule is built (a consumer finance builds it at Schedule and contract) -->
      <section v-if="loan.installments.length" class="fx-card">
        <header class="c3-panel-head"><h3><button type="button" class="ln-tg" :aria-expanded="isOpen('schedule')" @click="toggle('schedule')"><span class="fa" :class="isOpen('schedule') ? 'fa-chevron-down' : 'fa-chevron-right'" aria-hidden="true"></span><span class="fa fa-calendar" aria-hidden="true"></span>{{ tr('Schedule') }}</button></h3></header>
        <div v-show="isOpen('schedule')">
        <div class="fx-table-wrap">
          <table class="fx-table">
            <thead>
              <tr>
                <th>#</th><th>{{ tr('Due date') }}</th><th class="ln-num">{{ tr('Principal') }}</th><th class="ln-num">{{ tr('Interest') }}</th>
                <th class="ln-num">{{ tr('Charges') }}</th><th class="ln-num">{{ tr('Insurance') }}</th><th class="ln-num">{{ tr('Late fee') }}</th>
                <th class="ln-num">{{ tr('Due') }}</th><th class="ln-num">{{ tr('Paid') }}</th><th class="ln-num">{{ tr('Balance after') }}</th><th>{{ tr('Status') }}</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="i in loan.installments" :key="i.installmentNo">
                <td>{{ i.installmentNo }}</td><td>{{ formatDate(i.dueDate) }}<small v-if="i.interestDate && i.interestDate !== i.dueDate" class="lp-idate" :title="tr('Moved off a weekend or holiday; interest runs to this date')"><br>{{ tr('interest to') }} {{ formatDate(i.interestDate) }}</small></td>
                <td class="ln-num">{{ money(i.principalDue) }}</td><td class="ln-num">{{ money(i.interestDue) }}</td><td class="ln-num">{{ money(i.chargesDue) }}</td>
                <td class="ln-num">{{ money(i.insuranceDue) }}</td><td class="ln-num">{{ money(i.lateFeeDue) }}</td><td class="ln-num"><b>{{ money(i.totalDue) }}</b></td>
                <td class="ln-num">{{ money(i.totalPaid) }}</td><td class="ln-num">{{ money(i.closingPrincipal) }}</td>
                <td><span class="fx-chip" :class="i.statusCode === 'CANCELLED' ? 'fx-chip--plain' : i.statusCode === 'PAID' ? 'fx-chip--ok' : i.statusCode === 'PART_PAID' ? 'fx-chip--warn' : 'fx-chip--teal'">{{ tr(INST[i.statusCode] ?? i.statusCode) }}</span></td>
              </tr>
            </tbody>
            <tfoot>
              <tr><td colspan="2"><b>{{ tr('Total') }}</b></td><td class="ln-num"><b>{{ money(sum('principalDue')) }}</b></td><td class="ln-num"><b>{{ money(sum('interestDue')) }}</b></td>
                <td class="ln-num">{{ money(sum('chargesDue')) }}</td><td class="ln-num">{{ money(sum('insuranceDue')) }}</td><td class="ln-num">{{ money(sum('lateFeeDue')) }}</td>
                <td class="ln-num"><b>{{ money(sum('totalDue')) }}</b></td><td class="ln-num">{{ money(sum('totalPaid')) }}</td><td></td><td></td></tr>
            </tfoot>
          </table>
        </div>
        </div>
      </section>

      <section v-if="loan.events.length" class="fx-card">
        <header class="c3-panel-head"><h3><button type="button" class="ln-tg" :aria-expanded="isOpen('events')" @click="toggle('events')"><span class="fa" :class="isOpen('events') ? 'fa-chevron-down' : 'fa-chevron-right'" aria-hidden="true"></span><span class="fa fa-book" aria-hidden="true"></span>{{ tr('Finance events') }}</button></h3></header>
        <div v-show="isOpen('events')">
        <div class="fx-table-wrap">
          <table class="fx-table">
            <thead><tr><th>{{ tr('Date') }}</th><th>{{ tr('Event') }}</th><th class="ln-num">{{ tr('Amount') }}</th><th>{{ tr('GL') }}</th><th>{{ tr('Notes') }}</th></tr></thead>
            <tbody>
              <tr v-for="(e, n) in loan.events" :key="n">
                <td>{{ formatDate(e.eventDate) }}</td><td>{{ tr(EVENTS[e.eventCode] ?? e.eventCode) }}</td><td class="ln-num">{{ money(e.eventAmount) }}</td>
                <td>{{ e.glTranSetId ?? '' }}</td><td>{{ e.notes ?? '' }}</td>
              </tr>
            </tbody>
          </table>
        </div>
        </div>
      </section>

      <section class="fx-card">
        <header class="c3-panel-head"><h3><button type="button" class="ln-tg" :aria-expanded="isOpen('history')" @click="toggle('history')"><span class="fa" :class="isOpen('history') ? 'fa-chevron-down' : 'fa-chevron-right'" aria-hidden="true"></span><span class="fa fa-history" aria-hidden="true"></span>{{ tr('Status history') }}</button></h3></header>
        <div v-show="isOpen('history')">
        <div class="fx-table-wrap">
          <table class="fx-table">
            <thead><tr><th>{{ tr('When') }}</th><th>{{ tr('By') }}</th><th>{{ tr('From') }}</th><th>{{ tr('To') }}</th><th>{{ tr('Reason') }}</th></tr></thead>
            <tbody>
              <tr v-for="(h, n) in loan.history" :key="n">
                <td>{{ formatDateTime(h.at) }}</td><td>{{ h.by }}</td><td>{{ h.fromStatusCode ? tr(STATUS[h.fromStatusCode] ?? h.fromStatusCode) : '' }}</td>
                <td>{{ tr(STATUS[h.toStatusCode] ?? h.toStatusCode) }}</td><td>{{ h.reason ?? '' }}</td>
              </tr>
            </tbody>
          </table>
        </div>
        </div>
      </section>
    </template>

    <Crm360Dialog v-model:visible="requesting" :title="tr('Ask for Payout')" :subtitle="loan?.loanNumber ?? ''" icon="fa-paper-plane" :busy="busy" :width="640">
      <p class="c3-note"><span class="fa fa-info-circle" aria-hidden="true"></span>{{ tr('Another user pays it. Paying posts the GL and makes the finance active.') }}</p>
      <div class="c3-grid c3-grid--2">
        <label class="fc-field c3-wide" :class="pbad('paidFromAccountId')"><span>{{ tr('Paid from') }}<b> *</b></span>
          <select v-model="payout.paidFromAccountId" class="fx-select">
            <option v-for="a in payouts?.accounts ?? []" :key="a.accountId" :value="a.accountId" :disabled="!a.glAccountCode">{{ a.bankName }} · {{ a.accountRef }} · {{ a.accountNo }}{{ a.glAccountCode ? '' : ' (' + tr('no GL account') + ')' }}</option>
          </select>
        </label>
        <label class="fc-field" :class="pbad('payoutMethodCode')"><span>{{ tr('Paid by') }}<b> *</b></span>
          <select v-model="payout.payoutMethodCode" class="fx-select"><option v-for="(l, k) in METHODS" :key="k" :value="k">{{ tr(l) }}</option></select>
        </label>
        <label class="fc-field" :class="pbad('payeeName')"><span>{{ tr('Paid to') }}<b> *</b></span><input v-model="payout.payeeName" class="fx-search" maxlength="200"></label>
        <label class="fc-field c3-wide" :class="pbad('payeeAccount')"><span>{{ tr('Account, IBAN or wallet') }}</span><input v-model="payout.payeeAccount" class="fx-search" maxlength="100"></label>
      </div>
      <template #footer>
        <button type="button" class="fx-btn" :disabled="busy" @click="requesting = false"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Close') }}</button>
        <button type="button" class="fx-btn fx-btn--teal" :disabled="busy" @click="requestPayout"><span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-paper-plane'" aria-hidden="true"></span>{{ tr('Ask for payout') }}</button>
      </template>
    </Crm360Dialog>

    <Crm360Dialog v-model:visible="deciding" :title="tr(decision === 'pay' ? 'Pay Finance' : 'Reject Payout')" :subtitle="loan?.loanNumber ?? ''" :icon="decision === 'pay' ? 'fa-check-circle' : 'fa-times-circle'" :busy="busy" :width="520">
      <p v-if="decision === 'pay'" class="c3-note"><span class="fa fa-info-circle" aria-hidden="true"></span>{{ tr('Paying posts the GL today and makes the finance active. A payout on another day than planned rebuilds the schedule from today.') }}</p>
      <label class="fc-field" :class="pbad('notes')"><span>{{ tr(decision === 'pay' ? 'Notes' : 'Reason') }}<b v-if="decision === 'reject'"> *</b></span><input v-model="notes" class="fx-search" maxlength="1000"></label>
      <template #footer>
        <button type="button" class="fx-btn" :disabled="busy" @click="deciding = false"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Close') }}</button>
        <button type="button" class="fx-btn" :class="decision === 'pay' ? 'fx-btn--teal' : 'fx-btn--primary'" :disabled="busy" @click="decide">
          <span class="fa" :class="busy ? 'fa-spinner fa-spin' : decision === 'pay' ? 'fa-check' : 'fa-times'" aria-hidden="true"></span>{{ tr(decision === 'pay' ? 'Pay' : 'Reject') }}
        </button>
      </template>
    </Crm360Dialog>

    <Crm360Dialog v-model:visible="reversing" :title="tr('Reverse Receipt')" :subtitle="reversal?.repaymentNumber ?? ''" icon="fa-undo" :busy="busy" :width="760">
      <div v-if="!reversal" class="fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading...') }}</div>
      <template v-else>
        <p v-if="reversal.blocked" class="c3-note lp-bad"><span class="fa fa-exclamation-triangle" aria-hidden="true"></span>{{ reversal.blocked }}</p>
        <p class="c3-note"><span class="fa fa-info-circle" aria-hidden="true"></span>
          {{ tr(reversal.kind === 'RECOVERY' ? 'The recovery and its GL are reversed; the money no longer counts as recovered.' : 'The receipt and its GL are reversed, its sources are released, and the later receipts are applied again in order.') }}
          <template v-if="reversal.reopensLoan"> <b>{{ tr('The finance is due again and becomes active.') }}</b></template>
        </p>
        <div v-if="reversal.replayed.length" class="fx-table-wrap">
          <table class="fx-table">
            <thead><tr><th>{{ tr('Applied again') }}</th><th>{{ tr('Value date') }}</th><th class="ln-num">{{ tr('Received') }}</th><th class="ln-num">{{ tr('Applied before') }}</th><th class="ln-num">{{ tr('Applied after') }}</th><th class="ln-num">{{ tr('Credit kept after') }}</th></tr></thead>
            <tbody>
              <tr v-for="x in reversal.replayed" :key="x.repaymentTxnId">
                <td><b>{{ x.repaymentNumber }}</b></td><td>{{ formatDate(x.valueDate) }}</td><td class="ln-num">{{ money(x.receiptAmount) }}</td>
                <td class="ln-num">{{ money(x.allocatedBefore) }}</td><td class="ln-num">{{ money(x.allocatedAfter) }}</td><td class="ln-num">{{ money(x.creditKeptAfter) }}</td>
              </tr>
            </tbody>
          </table>
        </div>
        <label class="fc-field" :class="pbad('reason')"><span>{{ tr('Reason') }}<b> *</b></span><input v-model="reverseReason" class="fx-search" maxlength="500"></label>
      </template>
      <template #footer>
        <button type="button" class="fx-btn" :disabled="busy" @click="reversing = false"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Close') }}</button>
        <button type="button" class="fx-btn fx-btn--primary" :disabled="busy || !reversal || !!reversal.blocked" @click="reverse"><span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-undo'" aria-hidden="true"></span>{{ tr('Reverse') }}</button>
      </template>
    </Crm360Dialog>

    <Crm360Dialog v-model:visible="receiving" :title="tr(rmode === 'RECEIPT' ? 'Receive Payment' : 'Pay Early')" :subtitle="loan?.loanNumber ?? ''" icon="fa-download" :busy="busy" :width="900">
      <template v-if="rmode !== 'RECEIPT'">
        <div class="c3-grid c3-grid--2">
          <label class="fc-field"><span>{{ tr('What the customer pays') }}</span>
            <select v-model="rmode" class="fx-select"><option value="PREPAY">{{ tr('Part prepayment') }}</option><option value="SETTLE">{{ tr('Early settlement') }}</option></select>
          </label>
          <label v-if="rmode === 'PREPAY'" class="fc-field"><span>{{ tr('Principal paid early') }}<b> *</b></span><input v-model.number="principalEarly" type="number" min="0" step="any" class="fx-search"></label>
        </div>
        <div v-if="quote" class="lp-preview">
          <p v-if="quote.problem" class="c3-note lp-bad"><span class="fa fa-exclamation-triangle" aria-hidden="true"></span>{{ tr(quote.problem) }}</p>
          <p v-else class="c3-note"><span class="fa fa-info-circle" aria-hidden="true"></span>
            {{ tr('Today') }}:
            <template v-if="quote.duesAmount">{{ tr('due and unpaid') }} {{ money(quote.duesAmount) }} + </template>
            {{ tr('interest to date') }} {{ money(quote.interestToDate) }} + {{ tr('principal') }} {{ money(quote.principalAmount) }}
            + {{ tr('fee') }} {{ money(quote.feeAmount) }} ({{ quote.feePct }}%) = <b>{{ money(quote.totalAmount) }}</b>
            <template v-if="quote.kind === 'PREPAY'"> · {{ tr(quote.recalcCode === 'REDUCE_TERM' ? 'Shorter term, same instalment' : 'Lower instalment, same term') }}</template>
            <template v-else> · {{ tr('The finance closes.') }}</template>
          </p>
          <table v-if="!quote.problem && quote.newSchedule.length" class="fx-table">
            <thead><tr><th>#</th><th>{{ tr('Due date') }}</th><th class="ln-num">{{ tr('Principal') }}</th><th class="ln-num">{{ tr('Interest') }}</th><th class="ln-num">{{ tr('Instalment') }}</th><th class="ln-num">{{ tr('Balance after') }}</th></tr></thead>
            <tbody>
              <tr v-for="l in quote.newSchedule" :key="l.installmentNo">
                <td>{{ l.installmentNo }}</td><td>{{ formatDate(l.dueDate) }}</td><td class="ln-num">{{ money(l.principal) }}</td><td class="ln-num">{{ money(l.interest) }}</td>
                <td class="ln-num">{{ money(l.total) }}</td><td class="ln-num">{{ money(l.closingPrincipal) }}</td>
              </tr>
            </tbody>
          </table>
        </div>
      </template>
      <div class="c3-grid c3-grid--2">
        <label v-if="rmode === 'RECEIPT'" class="fc-field" :class="rbad('valueDate')"><span>{{ tr('Value date') }}<b> *</b></span><input v-model="rform.valueDate" type="date" class="fx-search" :max="receipts?.today"></label>
        <label class="fc-field"><span>{{ tr('Notes') }}</span><input v-model="rform.notes" class="fx-search" maxlength="1000"></label>
      </div>
      <div class="lp-sources" :class="rbad('sources')">
        <div v-for="(s, n) in rform.sources" :key="n" class="lp-source">
          <select v-model="s.sourceType" class="fx-select lp-type">
            <option value="BANK_DEPOSIT">{{ tr('Bank deposit') }}</option><option value="CHEQUE">{{ tr('Collected cheque') }}</option><option value="CREDIT_BALANCE">{{ tr('Credit balance') }}</option>
          </select>
          <template v-if="s.sourceType === 'BANK_DEPOSIT'">
            <select v-model="s.depositAccountId" class="fx-select"><option v-for="a in receipts?.depositAccounts ?? []" :key="a.accountId" :value="a.accountId" :disabled="!a.hasGlAccount">{{ a.label }}</option></select>
            <input v-model="s.reference" class="fx-search" :placeholder="tr('Bank reference')" maxlength="100">
            <input v-model.number="s.amount" type="number" min="0" step="any" class="fx-search lp-amount" :placeholder="tr('Amount')">
          </template>
          <select v-else-if="s.sourceType === 'CHEQUE'" v-model="s.chequeId" class="fx-select">
            <option v-for="c in receipts?.cheques ?? []" :key="c.chequeId" :value="c.chequeId">{{ c.chequeRef }} · {{ c.chequeNo }} · {{ formatDate(c.dueDate) }} · {{ money(c.chequeAmount) }}</option>
          </select>
          <input v-else v-model.number="s.amount" type="number" min="0" step="any" class="fx-search lp-amount" :placeholder="tr('Amount')">
          <button type="button" class="fx-btn fx-btn--sm" :aria-label="tr('Remove')" :disabled="rform.sources.length === 1" @click="rform.sources.splice(n, 1)"><span class="fa fa-trash" aria-hidden="true"></span></button>
        </div>
        <button type="button" class="fx-btn fx-btn--sm" @click="addSource"><span class="fa fa-plus" aria-hidden="true"></span>{{ tr('Add source') }}</button>
      </div>
      <div v-if="rpreview && rmode === 'RECEIPT'" class="lp-preview">
        <p class="c3-note"><span class="fa fa-info-circle" aria-hidden="true"></span>
          {{ tr('Received') }} <b>{{ money(rpreview.receiptAmount) }}</b> · {{ tr('applied') }} <b>{{ money(rpreview.allocatedAmount) }}</b> · {{ tr('kept as credit') }} <b>{{ money(rpreview.creditKeptAmount) }}</b>
        </p>
        <table class="fx-table">
          <thead><tr><th>#</th><th>{{ tr('Part') }}</th><th class="ln-num">{{ tr('Amount') }}</th></tr></thead>
          <tbody><tr v-for="(l, n) in rpreview.lines" :key="n"><td>{{ l.installmentNo || '' }}</td><td>{{ tr(PARTS[l.partCode] ?? l.partCode) }}</td><td class="ln-num">{{ money(l.amount) }}</td></tr></tbody>
        </table>
      </div>
      <template #footer>
        <button type="button" class="fx-btn" :disabled="busy" @click="receiving = false"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Close') }}</button>
        <template v-if="rmode === 'RECEIPT'">
          <button type="button" class="fx-btn" :disabled="busy" @click="previewReceipt"><span class="fa fa-table" aria-hidden="true"></span>{{ tr('Show allocation') }}</button>
        </template>
        <button v-else type="button" class="fx-btn" :disabled="busy" @click="getQuote"><span class="fa fa-calculator" aria-hidden="true"></span>{{ tr('Get quote') }}</button>
        <button type="button" class="fx-btn fx-btn--teal" :disabled="busy || (rmode === 'RECEIPT' ? !rpreview : !quote || !!quote.problem)" @click="receive"><span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-check'" aria-hidden="true"></span>{{ tr('Receive') }}</button>
      </template>
    </Crm360Dialog>

    <Crm360Dialog v-model:visible="clearing" :title="tr('Ask for clearance')" :subtitle="loan?.loanNumber ?? ''" icon="fa-certificate" :busy="busy" :width="520">
      <div class="cf-clr-dlg">
        <p>{{ tr('A second user checks that nothing is due and the commercial papers are handed back, then approves it in the Inbox. The clearance letter is numbered and printed after that.') }}</p>
        <ApproverPick v-model="clearApprover" type-code="LND_CLEARANCE" />
      </div>
      <template #footer>
        <button type="button" class="fx-btn" :disabled="busy" @click="clearing = false">{{ tr('Cancel') }}</button>
        <button type="button" class="fx-btn fx-btn--primary" :disabled="busy" @click="askClearance"><span class="fa fa-paper-plane" aria-hidden="true"></span>{{ tr('Send for approval') }}</button>
      </template>
    </Crm360Dialog>

    <Crm360Dialog v-model:visible="cancelling" :title="tr('Cancel Finance')" :subtitle="loan?.loanNumber ?? ''" icon="fa-ban" :busy="busy" :width="520">
      <p class="c3-note"><span class="fa fa-info-circle" aria-hidden="true"></span>{{ tr('A finance can be cancelled until it is paid out. Its schedule is kept for the record.') }}</p>
      <label class="fc-field" :class="{ 'c3-bad': !!errors.reason }"><span>{{ tr('Reason') }}<b> *</b></span><input v-model="reason" class="fx-search" maxlength="1000"></label>
      <template #footer>
        <button type="button" class="fx-btn" :disabled="busy" @click="cancelling = false"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Close') }}</button>
        <button type="button" class="fx-btn fx-btn--primary" :disabled="busy" @click="cancel"><span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-ban'" aria-hidden="true"></span>{{ tr('Cancel finance') }}</button>
      </template>
    </Crm360Dialog>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import { computed, onMounted, reactive, ref, watch } from 'vue'
import { frequencyText, SCHEDULE_TYPES, splitCode } from '../frequency'
import { ApiError } from '@/shared/api/http'
import { hasPermission } from '@/shared/auth/session'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { formatDate, formatDateTime } from '@/shared/format/datetime'
import { tr } from '@/shared/layout/language'
import Crm360Dialog from '@/modules/crm/components/Crm360Dialog.vue'
import '../components/cf-layout.css'
import '../components/cf-page.css'
import CfClaimDialog from '../components/CfClaimDialog.vue'
import CfFinanceStep from '../components/CfFinanceStep.vue'
import CfStepsStrip from '../components/CfStepsStrip.vue'
import { useRoute } from 'vue-router'
import LndLoanDocuments from '../components/LndLoanDocuments.vue'
import LndWriteOffPanel from '../components/LndWriteOffPanel.vue'
import LndCfCancelPanel from '../components/LndCfCancelPanel.vue'
import LndHardshipPanel from '../components/LndHardshipPanel.vue'
import IscorePanel from '@/modules/crm/components/IscorePanel.vue'
import { provisionsApi, type LoanProvision } from '../api/provisions.api'
import ApproverPick from '@/modules/wfe/components/ApproverPick.vue'
import { getUser } from '@/shared/auth/session'
import { CLAIM_LABELS, claimTone, loansApi, type Disbursement, type DisbursementPage, type Installment, type Loan, type PayoutRequest, type ReceiptPreview, type ReceiptSource, type ReceiptsPage, type ReversalPreview, type PrepaymentQuote, type Papers, type Clearance, type HardshipCase } from '../api/loans.api'

const props = defineProps<{ loanId: number }>()
const route = useRoute()
/** A completed step opened view only (?step=…&view=1). */
const viewStep = computed(() => (route.query.view && typeof route.query.step === 'string' ? route.query.step : null))
/**
 * The data sections fold (Ahmed, 28 Nov 2026): while a step's screen is shown (from the Inbox or a completed step's View) they start
 * folded so the step fills the page; otherwise they start open. Each opens or folds on its title.
 */
const folded = ref<Record<string, boolean>>({})
const stepShown = computed(() => !!route.query.inboxId || !!viewStep.value)
const stepTitle = ref<string | null>(null)
const isOpen = (key: string) => folded.value[key] ?? !stepShown.value
function toggle(key: string) {
  folded.value = { ...folded.value, [key]: !isOpen(key) }
}

const STATUS: Record<string, string> = { IN_APPROVAL: 'In approval', REJECTED: 'Rejected', APPROVED: 'Approved', ACTIVE: 'Active', CLOSED: 'Closed', CANCELLED: 'Cancelled', WRITTEN_OFF: 'Written off' }
const CHIP: Record<string, string> = { IN_APPROVAL: 'fx-chip--warn', REJECTED: 'fx-chip--bad', APPROVED: 'fx-chip--warn', ACTIVE: 'fx-chip--ok', CLOSED: 'fx-chip--teal', CANCELLED: 'fx-chip--bad', WRITTEN_OFF: 'fx-chip--bad' }
const INST: Record<string, string> = { DUE: 'Due', PART_PAID: 'Part paid', PAID: 'Paid', WRITTEN_OFF: 'Written off', CANCELLED: 'Cancelled' }
const egp = new Intl.NumberFormat('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
const money = (n: number) => egp.format(n)

const canEdit = hasPermission('LND.LOAN.EDIT')
const loan = ref<Loan | null>(null)
// the workflow step box reads again after the loan changed
const stepVersion = ref(0)
const claimShown = ref(false)
async function stepChanged() {
  await reloadLoan()
  stepVersion.value++
}
const writeOffPanel = ref<{ load: () => Promise<void> } | null>(null)
// hardship (22 Dec 2026): the panel tells the page whether a case is open and whether one can be asked for
const hardshipPanel = ref<{ openAsk: () => void } | null>(null)
// the provision booked on the finance and its runs (23 Dec 2026)
const provision = ref<LoanProvision | null>(null)
const provisionShown = ref(false)
watch(() => [loan.value?.loanId, loan.value?.statusCode], async ([id]) => {
  provision.value = null
  if (typeof id !== 'number') return
  try { provision.value = await provisionsApi.loan(id) } catch { provision.value = null }
}, { immediate: true })
const hardshipNow = ref<HardshipCase | null>(null)
const hardshipCanOpen = ref(false)
const cfCancelPanel = ref<{ openAsk: () => void; load: () => Promise<void> } | null>(null)
const cfCanCancel = ref(false)
function hardshipState(current: HardshipCase | null, canOpen: boolean) {
  hardshipNow.value = current
  hardshipCanOpen.value = canOpen
}

async function reloadLoan() {
  try {
    loan.value = await loansApi.get(props.loanId)
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  }
}

const facts = computed<[string, string][]>(() => {
  const l = loan.value
  if (!l) return []
  return [
    ['Customer', l.clientName],
    ['Product', `${l.productName} · ${tr('Version')} ${l.versionNo}`],
    ['Licence', tr('Consumer Finance')],
    // when the finance was requested (entered), and before the schedule the maturity it would have from today (Ahmed, 10 Dec 2026)
    ['Requested on', formatDate(l.createdAt)],
    ['Financed amount', `${tr('EGP')} ${money(l.principalAmount)}`],
    ...(l.lastEodDate ? [
      ['Days late', `${l.daysLate}${l.isNonAccrual ? ' · ' + tr('In non-accrual') : ''}${l.isWriteOffProposed ? ' · ' + tr('Proposed for write-off') : ''}`],
      ['Interest suspense', `${money(l.interestSuspenseAmount)} · ${tr('Late fee suspense')} ${money(l.lateFeeSuspenseAmount)}`],
      ['Last end of day', formatDate(l.lastEodDate)]
    ] as [string, string][] : [])
  ]
})

/** Interest and schedule (Ahmed, 20 Dec 2026): term, repayment, number of payments, rate, type, and the dates (expected until the schedule is built). */
const scheduleFacts = computed<[string, string][]>(() => {
  const l = loan.value
  if (!l) return []
  const scheduled = l.installmentCount > 0 && l.installments.length > 0
  const margin = l.rateMarginPct ? ` (${Math.round((l.annualRatePct - l.rateMarginPct) * 10000) / 10000}% ${l.rateMarginPct > 0 ? '+' : '−'} ${Math.abs(l.rateMarginPct)})` : ''
  // before the schedule: the number of payments the term and the repayment give
  const f = splitCode(l.repaymentFrequencyCode, 'MONTH')
  const every = f.n || 1
  const expected = f.unit === 'WEEK' ? Math.round((l.termMonths * 52) / 12 / every) : f.unit === 'YEAR' ? Math.ceil(l.termMonths / 12 / every) : Math.ceil(l.termMonths / every)
  return [
    ['Term', `${l.termMonths} ${tr('months')}`],
    ['Repayment', frequencyText(l.repaymentFrequencyCode, tr)],
    ['Number of payments', scheduled ? `${l.installmentCount} × ${money(l.installmentAmount)}` : String(expected)],
    ['Yearly rate', `${l.annualRatePct}%${margin}`],
    ['Schedule type', tr(SCHEDULE_TYPES[l.interestMethodCode] ?? l.interestMethodCode)],
    ...(scheduled ? [
      ['Total interest', money(l.totalInterestAmount)],
      ['Disbursement', formatDate(l.disbursementDate)],
      ['First instalment', formatDate(l.firstDueDate)],
      ['Maturity date', formatDate(l.maturityDate)]
    ] as [string, string][] : [
      ['Expected maturity date', `${formatDate(l.maturityDate)} · ${tr('final when the schedule is built on the delivery day')}`]
    ] as [string, string][])
  ]
})
const lateFee = computed(() => {
  const l = loan.value
  if (!l) return ''
  return l.lateFeeTypeCode === 'NONE' ? tr('None')
    : `${l.lateFeeTypeCode === 'FLAT' ? `${tr('EGP')} ${money(l.lateFeeFlatAmount ?? 0)}` : `${l.lateFeeRatePct}%${l.lateFeeTypeCode === 'PCT_DAILY' ? ' ' + tr('a day') : ''}`} · ${l.lateFeeGraceDays} ${tr('grace days')}`
})

// ---- payout
const METHODS: Record<string, string> = { BANK_TRANSFER: 'Bank transfer', CASH: 'Cash', MERCHANT: 'Paid to merchant', WALLET: 'E-wallet' }
const PSTATUS = { REQUESTED: 'Waiting', PAID: 'Paid', REJECTED: 'Rejected', WITHDRAWN: 'Withdrawn' } as const
const PCHIP = { REQUESTED: 'fx-chip--warn', PAID: 'fx-chip--ok', REJECTED: 'fx-chip--bad', WITHDRAWN: 'fx-chip--teal' } as const
const EVENTS: Record<string, string> = {
  DISBURSED: 'Paid out', RECEIPT: 'Payment received', ACCRUED: 'Interest accrued', LATE_FEE: 'Late fee', NON_ACCRUAL: 'Non-accrual',
  CURED: 'Cured', SUSPENSE_RELEASED: 'Suspense released', WRITE_OFF_PROPOSED: 'Proposed for write-off', WRITTEN_OFF: 'Written off', RECOVERY: 'Recovery',
  RECEIPT_REVERSED: 'Receipt reversed', RECOVERY_REVERSED: 'Recovery reversed', RECEIPT_REPLAYED: 'Receipt applied again',
  PREPAYMENT: 'Part prepayment', SETTLEMENT: 'Early settlement'
}
const me = (getUser()?.userName ?? '').toLowerCase()
const payouts = ref<DisbursementPage | null>(null)
const waiting = computed(() => payouts.value?.disbursements.some((d) => d.statusCode === 'REQUESTED') ?? false)
const mine = (d: Disbursement) => !!me && d.requestedBy.toLowerCase() === me
const requesting = ref(false)
const deciding = ref(false)
const decision = ref<'pay' | 'reject'>('pay')
const decidingId = ref(0)
const notes = ref('')
const payout = reactive<PayoutRequest>({ paidFromAccountId: null, payoutMethodCode: 'BANK_TRANSFER', payeeName: '', payeeAccount: null })
const perrors = ref<Record<string, string[]>>({})
const pbad = (f: string) => ({ 'c3-bad': !!perrors.value[f] })

function openRequest() {
  Object.assign(payout, { paidFromAccountId: payouts.value?.accounts.find((a) => a.glAccountCode)?.accountId ?? null, payoutMethodCode: 'BANK_TRANSFER',
    payeeName: loan.value?.clientName ?? '', payeeAccount: null })
  perrors.value = {}
  requesting.value = true
}
function openDecision(id: number, d: 'pay' | 'reject') {
  decidingId.value = id
  decision.value = d
  notes.value = ''
  perrors.value = {}
  deciding.value = true
}
async function payoutCall(action: () => Promise<DisbursementPage>, done: string, close: () => void) {
  busy.value = true
  perrors.value = {}
  try {
    payouts.value = await action()
    close()
    showSuccess(tr(done))
    loan.value = await loansApi.get(props.loanId)
  } catch (err) {
    if (err instanceof ApiError && err.problem?.errors) {
      perrors.value = err.problem.errors
      showError(Object.values(err.problem.errors).flat().map((m) => tr(m)).join('\n'))
    } else showError(err instanceof Error ? err.message : String(err))
  } finally {
    busy.value = false
  }
}
const requestPayout = () => payoutCall(() => loansApi.requestPayout(props.loanId, { ...payout, payeeAccount: payout.payeeAccount || null }),
  'Payout sent. Another user must pay it.', () => (requesting.value = false))
const decide = () => decision.value === 'pay'
  ? payoutCall(() => loansApi.pay(props.loanId, decidingId.value, notes.value || null), 'Finance paid out. It is now active.', () => (deciding.value = false))
  : payoutCall(() => loansApi.rejectPayout(props.loanId, decidingId.value, notes.value), 'Payout rejected.', () => (deciding.value = false))
const withdraw = (id: number) => payoutCall(() => loansApi.withdrawPayout(props.loanId, id), 'Payout withdrawn.', () => {})

// ---- receipts
const PARTS: Record<string, string> = { LATE_FEE: 'Late fee', CHARGES: 'Charges', INSURANCE: 'Insurance', INTEREST: 'Interest', PRINCIPAL: 'Principal', RECOVERY: 'Recovery' }
const receipts = ref<ReceiptsPage | null>(null)
// the customer's commercial papers (21 Dec 2026)
const papers = ref<Papers | null>(null)
const paperForm = ref<{ installmentNo: number | null; paperNo: string | null; bankName: string | null }[]>([])
const paperBusy = ref(false)
const paperReady = computed(() => (papers.value?.papers ?? []).filter((p) => p.canHandBack && p.paperId))
function setPapers(p: Papers) {
  papers.value = p
  paperForm.value = p.papers.map((x) => ({ installmentNo: x.installmentNo, paperNo: x.paperNo, bankName: x.bankName }))
}
async function savePapers() {
  paperBusy.value = true
  try {
    setPapers(await loansApi.savePapers(props.loanId, paperForm.value))
    showSuccess(tr('The papers are saved.'))
  } catch (e) {
    showError(e instanceof Error ? e.message : String(e))
  } finally {
    paperBusy.value = false
  }
}
async function handBack(ids: number[]) {
  paperBusy.value = true
  try {
    setPapers(await loansApi.returnPapers(props.loanId, ids))
    showSuccess(tr('The papers are handed back.'))
  } catch (e) {
    showError(e instanceof Error ? e.message : String(e))
  } finally {
    paperBusy.value = false
  }
}
// the customer's written notice to pay early (21 Dec 2026)
const noticeDate = ref('')
const noticeBusy = ref(false)
async function saveNotice(date: string | null) {
  noticeBusy.value = true
  try {
    receipts.value = await loansApi.earlyPayNotice(props.loanId, date)
    noticeDate.value = ''
    showSuccess(tr(date ? 'The written notice is recorded.' : 'The written notice is cleared.'))
  } catch (e) {
    showError(e instanceof Error ? e.message : String(e))
  } finally {
    noticeBusy.value = false
  }
}
const receiving = ref(false)
const canReverse = hasPermission('LND.RECEIPT.REVERSE')
const reversing = ref(false)
const reversal = ref<ReversalPreview | null>(null)
const reverseReason = ref('')

async function openReverse(txnId: number) {
  reversal.value = null
  reverseReason.value = ''
  perrors.value = {}
  reversing.value = true
  try {
    reversal.value = await loansApi.reversalPreview(props.loanId, txnId)
  } catch (err) {
    reversing.value = false
    showError(err instanceof Error ? err.message : String(err))
  }
}
async function reverse() {
  if (!reversal.value) return
  busy.value = true
  perrors.value = {}
  try {
    receipts.value = await loansApi.reverse(props.loanId, reversal.value.repaymentTxnId, reverseReason.value)
    reversing.value = false
    showSuccess(tr('Receipt reversed.'))
    loan.value = await loansApi.get(props.loanId)
    void writeOffPanel.value?.load()
  } catch (err) {
    if (err instanceof ApiError && err.problem?.errors) {
      perrors.value = err.problem.errors
      showError(Object.values(err.problem.errors).flat().map((m) => tr(m)).join('\n'))
    } else showError(err instanceof Error ? err.message : String(err))
  } finally {
    busy.value = false
  }
}
const rpreview = ref<ReceiptPreview | null>(null)
const rerrors = ref<Record<string, string[]>>({})
const rbad = (f: string) => ({ 'c3-bad': !!rerrors.value[f] })
const blankSource = (): ReceiptSource => ({ sourceType: 'BANK_DEPOSIT', depositAccountId: receipts.value?.depositAccounts.find((a) => a.hasGlAccount)?.accountId ?? null, chequeId: null, amount: null, reference: null })
const rform = reactive<{ valueDate: string; notes: string; sources: ReceiptSource[] }>({ valueDate: '', notes: '', sources: [] })
watch(() => JSON.stringify([rform.valueDate, rform.sources]), () => (rpreview.value = null))

const rmode = ref<'RECEIPT' | 'PREPAY' | 'SETTLE'>('RECEIPT')
const principalEarly = ref<number | null>(null)
const quote = ref<PrepaymentQuote | null>(null)
watch(() => [rmode.value, principalEarly.value], () => (quote.value = null))

async function getQuote() {
  if (rmode.value === 'RECEIPT') return
  busy.value = true
  try {
    quote.value = await loansApi.prepaymentQuote(props.loanId, rmode.value, rmode.value === 'PREPAY' ? principalEarly.value : null)
    const first = rform.sources[0]
    if (!quote.value.problem && rform.sources.length === 1 && first && !first.amount && first.sourceType !== 'CHEQUE') first.amount = quote.value.totalAmount
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  } finally {
    busy.value = false
  }
}

function openReceive(mode: 'RECEIPT' | 'PREPAY' | 'SETTLE') {
  rmode.value = mode
  principalEarly.value = null
  quote.value = null
  rform.valueDate = receipts.value?.today ?? ''
  rform.notes = ''
  rform.sources = [blankSource()]
  rpreview.value = null
  rerrors.value = {}
  receiving.value = true
}
const addSource = () => rform.sources.push(blankSource())
/** The money of the sources: a cheque counts its amount, the others what is entered. */
const sourcesTotal = () => rform.sources.reduce((a, s) => a + (s.sourceType === 'CHEQUE'
  ? receipts.value?.cheques.find((c) => c.chequeId === s.chequeId)?.chequeAmount ?? 0
  : Number(s.amount ?? 0)), 0)

async function previewReceipt() {
  try {
    rpreview.value = await loansApi.receiptPreview(props.loanId, rform.valueDate, sourcesTotal())
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  }
}
async function receive() {
  busy.value = true
  rerrors.value = {}
  try {
    receipts.value = rmode.value === 'RECEIPT'
      ? await loansApi.receive(props.loanId, { valueDate: rform.valueDate || null, sources: rform.sources, notes: rform.notes || null })
      : await loansApi.prepay(props.loanId, { kind: rmode.value, principalAmount: rmode.value === 'PREPAY' ? principalEarly.value : null, sources: rform.sources, notes: rform.notes || null })
    void writeOffPanel.value?.load()
    receiving.value = false
    showSuccess(tr(rmode.value === 'RECEIPT' ? 'Payment received.' : rmode.value === 'SETTLE' ? 'Finance settled.' : 'Prepayment received. The schedule is rebuilt.'))
    loan.value = await loansApi.get(props.loanId)
  } catch (err) {
    if (err instanceof ApiError && err.problem?.errors) {
      rerrors.value = err.problem.errors
      showError(Object.values(err.problem.errors).flat().map((m) => tr(m)).join('\n'))
    } else showError(err instanceof Error ? err.message : String(err))
  } finally {
    busy.value = false
  }
}

const sum = (k: keyof Installment) => (loan.value?.installments ?? []).reduce((a, i) => a + Number(i[k]), 0)

const cancelling = ref(false)
// final clearance (22 Dec 2026)
const clearance = ref<Clearance | null>(null)
const clearing = ref(false)
const clearApprover = ref<string | null>(null)
watch(() => loan.value?.statusCode, async (s) => {
  clearance.value = s === 'CLOSED' ? await loansApi.clearance(props.loanId).catch(() => null) : null
}, { immediate: true })
async function askClearance() {
  busy.value = true
  try {
    clearance.value = await loansApi.askClearance(props.loanId, clearApprover.value)
    clearing.value = false
    showSuccess(tr(clearance.value.statusCode === 'CLEARED' ? 'Finance cleared.' : 'Clearance sent to the Inbox for approval.'))
  } catch (e) { showError(e instanceof Error ? e.message : String(e)) } finally { busy.value = false }
}
const busy = ref(false)
const reason = ref('')
const errors = ref<Record<string, string[]>>({})

async function cancel() {
  if (!loan.value) return
  busy.value = true
  errors.value = {}
  try {
    loan.value = await loansApi.cancel(loan.value.loanId, reason.value, loan.value.rowVersion)
    cancelling.value = false
    showSuccess(tr('Finance cancelled.'))
  } catch (err) {
    if (err instanceof ApiError && err.problem?.errors) {
      errors.value = err.problem.errors
      showError(Object.values(err.problem.errors).flat().map((m) => tr(m)).join('\n'))
    } else showError(err instanceof Error ? err.message : String(err))
  } finally {
    busy.value = false
  }
}

onMounted(async () => {
  try {
    loan.value = await loansApi.get(props.loanId)
    payouts.value = await loansApi.payouts(props.loanId)
    receipts.value = await loansApi.receipts(props.loanId)
    setPapers(await loansApi.papers(props.loanId))
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  }
})
</script>

<style scoped>
@import '@/modules/crm/components/crm360.css';
.ln-facts { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 8px; padding: 12px; }
.ln-facts > div { display: flex; flex-direction: column; gap: 2px; padding: 8px 10px; border-radius: var(--fin-radius-sm); background: var(--fin-teal-50); }
.ln-facts small { color: var(--fin-muted); }
.ln-num { text-align: end; white-space: nowrap; }
h1 .fx-chip { vertical-align: middle; font-size: 12px; }
.lp-head { display: flex; justify-content: space-between; align-items: center; }
.lp-notice { display: flex; align-items: center; gap: 10px; flex-wrap: wrap; margin: 0 0 12px; padding: 8px 12px; border: 1px solid #cdd8ea; border-radius: 8px; background: #f7f9fb; color: #10223a; font-size: 14px; }
.lp-notice .fa { color: #2b4c7e; }
.lp-pp-sub { margin-inline-start: 10px; font-size: 12.5px; font-weight: 400; color: #5b6b7b; }
.lp-pp-in { min-height: 32px; max-width: 200px; }
.lp-pp-st { display: inline-block; padding: 2px 9px; border-radius: 11px; border: 1px solid; font-size: 12px; font-weight: 500; }
.lp-pp-st.navy { background: #e6edf7; border-color: #9fb0c3; color: #2b4c7e; }
.lp-pp-st.amber { background: #fff1e6; border-color: #f6c79f; color: #b4560c; }
.lp-pp-st.grey { background: #eef1f4; border-color: #cfd8e3; color: #5b6b7b; }
.lp-pp-st.teal { background: #e1f0f0; border-color: #9ccaca; color: #0f6e6e; }
.lp-notice-d { width: 170px; min-height: 34px; }
.lp-bad { background: var(--fin-bad-50); color: var(--fin-ink); }
.lp-actions { display: flex; gap: 6px; flex-wrap: wrap; align-items: center; }
.lp-sources { display: flex; flex-direction: column; gap: 8px; margin-top: 12px; }
.lp-source { display: flex; gap: 8px; align-items: center; flex-wrap: wrap; }
.lp-source > .fx-select, .lp-source > .fx-search { flex: 1; min-width: 160px; }
.lp-source > .lp-type { flex: 0 0 180px; }
.lp-source > .lp-amount { flex: 0 0 140px; }
.lp-preview { margin-top: 12px; }
.c3-grid--2 { grid-template-columns: repeat(2, minmax(0, 1fr)); }
@media (max-width: 900px) { .ln-facts { grid-template-columns: repeat(2, minmax(0, 1fr)); } }
.ln-card { padding: 14px 18px; }
.ln-h { display: flex; align-items: center; gap: 8px; margin: 0 0 8px; font-size: 14px; color: var(--fin-teal-700); }
.ln-sub { margin: 12px 0 6px; font-size: 11.5px; font-weight: 700; letter-spacing: .4px; text-transform: uppercase; color: var(--fin-muted); }
.ln-chips { display: flex; flex-wrap: wrap; align-items: center; gap: 6px; }
.ln-chips > span { padding: 4px 10px; border-radius: 999px; background: #f2f4f6; color: #34495a; font-size: 12.5px; }
.ln-chips b { color: var(--fin-ink); }
.ln-none { margin: 0; padding: 10px 16px 14px; color: var(--fin-muted); font-size: 13px; }
.ln-charges { margin-top: 12px; }
.ln-charges h4 { margin: 0 0 6px; font-size: 13px; color: var(--fin-muted); }
.ln-charge { display: flex; align-items: center; gap: 12px; padding: 4px 0; font-size: 13.5px; }
.ln-tg { display: inline-flex; align-items: center; gap: 8px; border: 0; background: none; padding: 0; font: inherit; font-weight: 700; color: inherit; cursor: pointer; }
.ln-tg .fa-chevron-down, .ln-tg .fa-chevron-right { width: 12px; font-size: 12px; color: #34495a; }
.lp-step { color: var(--fin-teal-700, #0b5c64); }
.lp-sep { margin: 0 10px; color: #34495a; font-weight: 400; }
.lp-idate { color: #9a4a08; font-size: 12px; }
.ln-stack { display: flex; flex-direction: column; gap: 16px; min-width: 0; }
.cf-clr-wait { display: inline-flex; gap: 6px; align-items: center; padding: 6px 10px; border: 1px solid #f6c79f; border-radius: 8px; background: #fff1e6; color: #b4560c; font-size: 13px; max-width: 360px; }
.lp-hs-chip { display: inline-flex; gap: 6px; align-items: center; margin-inline-start: 8px; padding: 2px 10px; border-radius: 12px; background: #fff1e6;
  border: 1px solid #f6c79f; color: #b4560c; font-size: 13px; font-weight: 400; vertical-align: middle; }
.cf-clr-dlg { display: grid; gap: 10px; padding: 14px 18px; }
</style>
