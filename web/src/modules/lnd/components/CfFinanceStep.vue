<template>
  <!-- CF_FINANCE (Ahmed, 26 Nov 2026): the step a consumer finance from a supplier is waiting at; the task holder works on it here.
       Credit approval decides each charge (upfront or added to the schedule) and approving creates the claim (27 Nov 2026; older finances
       create it at Charges and claim); Schedule and contract waits until the claim is paid, then builds the schedule. -->
  <section v-if="step" class="fx-card cfs">
    <header class="cfs-head">
      <span class="cfs-ic" aria-hidden="true"><span class="fa fa-random"></span></span>
      <h3>{{ tr(step.stepName) }}</h3>
      <p v-if="!step.isMine && view">— {{ tr('completed') }}</p>
      <p v-else-if="!step.isMine">— {{ tr('Waiting for') }} {{ tr(ROLE[step.stepCode] ?? 'the step holder') }}. {{ tr('Open it from the inbox to work on it.') }}</p>
      <span class="cfs-grow"></span>
      <CfRulesButton v-if="!rulesInBox" :loan-id="loan.loanId" :step="step.stepCode" :title="`${loan.loanNumber} · ${tr(step.stepName)}`" :choices="rulesChoices" />
    </header>
    <!-- a completed step opened view only (28 Nov 2026), the factoring strip with the GL tran sets it posted -->
    <p v-if="view" class="fc-viewonly" role="status"><span class="fa fa-eye" aria-hidden="true"></span>
      <span>{{ tr('View only: this step is completed. Nothing can be changed here.') }}</span>
      <span v-if="step.glTranSetIds?.length" class="fc-viewonly-gl">{{ tr('GL Tran Set ID') }}:
        <template v-for="g in step.glTranSetIds" :key="g"><b class="fc-ref">{{ g }}</b>
          <RouterLink class="fc-viewonly-open" :to="{ name: 'gl-journals', hash: `#tran=${encodeURIComponent(g)}` }" :title="tr('Open the GL journals of this tran set')">
            <span class="fa fa-external-link" aria-hidden="true"></span>{{ tr('View') }}</RouterLink></template></span>
      <span v-else class="fc-viewonly-gl fc-viewonly-none">{{ tr('No GL entries posted by this step') }}</span></p>

    <!-- the deal at a glance, for the step holder -->
    <div v-if="(step.isMine || view) && loan.goods" class="cfs-deal">
      <span>{{ tr('Customer') }} <b>{{ loan.clientName }}</b></span>
      <span>{{ tr('Supplier') }} <b>{{ loan.goods.merchantName }}</b></span>
      <span>{{ tr('Item') }} <b>{{ loan.goods.description }}<template v-if="loan.goods.brandModel"> · {{ loan.goods.brandModel }}</template></b></span>
      <span>{{ tr('Price') }} <b>{{ money(loan.goods.priceAmount) }}</b></span>
      <template v-if="!deciding">
        <span>{{ tr('Down payment') }} <b>{{ money(loan.goods.downPaymentAmount) }}</b> ({{ tr(loan.goods.downPaymentCollectorCode === 'COMPANY' ? 'us' : 'supplier') }})</span>
        <span>{{ tr('Financed') }} <b>{{ money(loan.goods.priceAmount - loan.goods.downPaymentAmount) }}</b></span>
        <span>{{ tr('Term') }} <b>{{ loan.termMonths }} {{ tr('months') }}</b></span>
      </template>
      <span>{{ tr('Commission') }} <b>{{ loan.goods.supplierCommissionPct ?? 0 }}%</b></span>
    </div>

    <!-- one layout for every step (Ahmed, 27 Nov 2026): the values in boxed groups on the left, the step's decision or money in one
         framed box on the right, the actions at the bottom -->

    <!-- Credit approval: every financial value is this finance's own copy and Credit can change any of them; what was entered shows on
         the right of each row, a changed one is highlighted -->
    <div v-if="deciding && t && o" class="cfl-cols">
      <fieldset class="cfl-stack cfs-fs" :disabled="view">
        <div class="cfl-box">
          <h3>{{ tr('Amount') }}<small>{{ tr('Changed values show what was requested') }}</small></h3>
          <table class="cfl-rows"><tbody>
            <tr :class="{ chg: ch('downPaymentAmount') }"><td class="cfl-l">{{ tr('Down payment') }} ({{ tr(loan.goods?.downPaymentCollectorCode === 'COMPANY' ? 'us' : 'supplier') }})</td>
              <td class="cfl-v"><input v-model.number="t.downPaymentAmount" type="number" min="0" step="any" class="fx-search" :class="{ chg: ch('downPaymentAmount') }" @input="downChanged"></td>
              <td class="cfl-h"><template v-if="ch('downPaymentAmount')">{{ tr('Requested') }} {{ money(o.downPaymentAmount) }}<template v-if="o.minDownPaymentAmount"> · </template></template><template v-if="o.minDownPaymentAmount">{{ tr('at least') }} {{ money(o.minDownPaymentAmount) }}</template></td></tr>
            <tr><td class="cfl-l">{{ tr('Financed') }}</td><td class="cfl-v">{{ money(o.priceAmount - (Number(t.downPaymentAmount) || 0)) }}</td><td class="cfl-h">{{ tr('price − down payment') }}</td></tr>
          </tbody></table>
        </div>
        <div class="cfl-box">
          <h3>{{ tr('Interest and schedule') }}</h3>
          <table class="cfl-rows"><tbody>
            <tr :class="{ chg: ch('annualRatePct') }"><td class="cfl-l">{{ tr('Yearly rate') }} (%)</td>
              <td class="cfl-v"><input v-model.number="t.annualRatePct" type="number" min="0" max="100" step="any" class="fx-search" :class="{ chg: ch('annualRatePct') }"></td>
              <td class="cfl-h">{{ tr('product') }} {{ step.productRatePct }}%<template v-if="marginNow"> · {{ tr('margin') }} {{ marginNow > 0 ? '+' : '' }}{{ marginNow }}</template></td></tr>
            <tr :class="{ chg: ch('dayCountCode') }"><td class="cfl-l">{{ tr('Day count') }}</td>
              <td class="cfl-v"><select v-model="t.dayCountCode" class="fx-select" :class="{ chg: ch('dayCountCode') }"><option v-for="x in o.options.dayCounts" :key="x.value" :value="x.value">{{ tr(x.label) }}</option></select></td>
              <td class="cfl-h"><template v-if="ch('dayCountCode')">{{ tr('Requested') }} {{ tr(lbl(o.options.dayCounts, o.dayCountCode)) }}</template></td></tr>
            <tr :class="{ chg: ch('interestMethodCode') }"><td class="cfl-l">{{ tr('Schedule type') }}</td>
              <td class="cfl-v"><select v-model="t.interestMethodCode" class="fx-select" :class="{ chg: ch('interestMethodCode') }"><option v-for="x in o.options.interestMethods" :key="x.value" :value="x.value">{{ tr(x.label) }}</option></select></td>
              <td class="cfl-h"><template v-if="ch('interestMethodCode')">{{ tr('Requested') }} {{ tr(lbl(o.options.interestMethods, o.interestMethodCode)) }}</template></td></tr>
            <tr :class="{ chg: ch('termMonths') }"><td class="cfl-l">{{ tr('Term (months)') }}</td>
              <td class="cfl-v"><input v-model.number="t.termMonths" type="number" min="1" max="120" class="fx-search" :class="{ chg: ch('termMonths') }"></td>
              <td class="cfl-h"><template v-if="ch('termMonths')">{{ tr('Requested') }} {{ o.termMonths }}</template></td></tr>
            <tr :class="{ chg: ch('repaymentFrequencyCode') }"><td class="cfl-l">{{ tr('Repay every') }}</td>
              <td class="cfl-v"><span class="cfl-pair">
                <input v-model.number="every.n" type="number" min="1" max="99" class="fx-search" :class="{ chg: ch('repaymentFrequencyCode') }" :aria-label="tr('Repay every')">
                <select v-model="every.unit" class="fx-select" :class="{ chg: ch('repaymentFrequencyCode') }" :aria-label="tr('Unit')"><option v-for="x in o.options.frequencies" :key="x.value" :value="x.value">{{ tr(x.label) }}</option></select>
              </span></td>
              <td class="cfl-h"><template v-if="ch('repaymentFrequencyCode')">{{ tr('Requested') }} {{ frequencyText(o.repaymentFrequencyCode, tr) }}</template></td></tr>
            <!-- the term and the frequency give the number of payments (Ahmed, 20 Dec 2026) -->
            <tr><td class="cfl-l">{{ tr('Number of payments') }}</td><td class="cfl-v"><b>{{ paymentCount }}</b></td><td class="cfl-h"></td></tr>
          </tbody></table>
        </div>
        <div class="cfl-box">
          <h3>{{ tr('Late fee and other') }}<button type="button" class="cfl-link" @click="moreOpen = !moreOpen">{{ tr(moreOpen ? 'Close' : 'Change') }}</button></h3>
          <table v-if="!moreOpen" class="cfl-rows"><tbody>
            <tr :class="{ chg: ch('lateFeeTypeCode') || ch('lateFeeRatePct') || ch('lateFeeFlatAmount') || ch('lateFeeBaseCode') || ch('lateFeeGraceDays') }">
              <td class="cfl-l">{{ tr('Late fee') }}</td><td class="cfl-v" colspan="2">{{ lateFeeText }}</td></tr>
            <tr :class="{ chg: ch('isInsuranceRequired') || ch('isPrepaymentAllowed') || ch('prepaymentFeePct') || ch('earlySettlementFeePct') || ch('earlyPaymentWindow') }">
              <td class="cfl-l">{{ tr('Insurance') }} · {{ tr('Pay & reschedule') }}</td><td class="cfl-v" colspan="2">{{ otherText }}</td></tr>
            <tr :class="{ chg: ch('paymentOrder') }"><td class="cfl-l">{{ tr('Payment order') }}</td>
              <td class="cfl-v" colspan="2">{{ t.paymentOrder.map((x) => tr(lbl(o!.options.paymentParts, x))).join(' › ') }}</td></tr>
          </tbody></table>
          <table v-else class="cfl-rows"><tbody>
            <tr :class="{ chg: ch('lateFeeTypeCode') }"><td class="cfl-l">{{ tr('Late fee type') }}</td>
              <td class="cfl-v"><select v-model="t.lateFeeTypeCode" class="fx-select" :class="{ chg: ch('lateFeeTypeCode') }"><option v-for="x in o.options.lateFeeTypes" :key="x.value" :value="x.value">{{ tr(x.label) }}</option></select></td>
              <td class="cfl-h"><template v-if="ch('lateFeeTypeCode')">{{ tr('Requested') }} {{ tr(lbl(o.options.lateFeeTypes, o.lateFeeTypeCode)) }}</template></td></tr>
            <tr v-if="t.lateFeeTypeCode === 'FLAT'" :class="{ chg: ch('lateFeeFlatAmount') }"><td class="cfl-l">{{ tr('Fee per late instalment') }}</td>
              <td class="cfl-v"><input v-model.number="t.lateFeeFlatAmount" type="number" min="0" step="any" class="fx-search" :class="{ chg: ch('lateFeeFlatAmount') }"></td>
              <td class="cfl-h"><template v-if="ch('lateFeeFlatAmount')">{{ tr('Requested') }} {{ o.lateFeeFlatAmount ?? '—' }}</template></td></tr>
            <template v-if="t.lateFeeTypeCode === 'PCT_ONCE' || t.lateFeeTypeCode === 'PCT_DAILY'">
              <tr :class="{ chg: ch('lateFeeRatePct') }"><td class="cfl-l">{{ tr('Late fee rate') }} (%)</td>
                <td class="cfl-v"><input v-model.number="t.lateFeeRatePct" type="number" min="0" max="100" step="any" class="fx-search" :class="{ chg: ch('lateFeeRatePct') }"></td>
                <td class="cfl-h"><template v-if="ch('lateFeeRatePct')">{{ tr('Requested') }} {{ o.lateFeeRatePct ?? '—' }}</template></td></tr>
              <tr :class="{ chg: ch('lateFeeBaseCode') }"><td class="cfl-l">{{ tr('Calculated on') }}</td>
                <td class="cfl-v"><select v-model="t.lateFeeBaseCode" class="fx-select" :class="{ chg: ch('lateFeeBaseCode') }"><option v-for="x in o.options.lateFeeBases" :key="x.value" :value="x.value">{{ tr(x.label) }}</option></select></td>
                <td class="cfl-h"><template v-if="ch('lateFeeBaseCode')">{{ tr('Requested') }} {{ tr(lbl(o.options.lateFeeBases, o.lateFeeBaseCode)) }}</template></td></tr>
            </template>
            <tr v-if="t.lateFeeTypeCode !== 'NONE'" :class="{ chg: ch('lateFeeGraceDays') }"><td class="cfl-l">{{ tr('Grace days') }}</td>
              <td class="cfl-v"><input v-model.number="t.lateFeeGraceDays" type="number" min="0" max="90" class="fx-search" :class="{ chg: ch('lateFeeGraceDays') }"></td>
              <td class="cfl-h"><template v-if="ch('lateFeeGraceDays')">{{ tr('Requested') }} {{ o.lateFeeTypeCode === 'NONE' ? '—' : o.lateFeeGraceDays }}</template></td></tr>
            <tr :class="{ chg: ch('isInsuranceRequired') }"><td class="cfl-l">{{ tr('Insurance required') }}</td>
              <td class="cfl-v"><select v-model="t.isInsuranceRequired" class="fx-select" :class="{ chg: ch('isInsuranceRequired') }"><option :value="false">{{ tr('No') }}</option><option :value="true">{{ tr('Yes') }}</option></select></td>
              <td class="cfl-h"><template v-if="ch('isInsuranceRequired')">{{ tr('Requested') }} {{ tr(o.isInsuranceRequired ? 'Yes' : 'No') }}</template></td></tr>
            <tr :class="{ chg: ch('isPrepaymentAllowed') }"><td class="cfl-l">{{ tr('Pay & reschedule') }}</td>
              <td class="cfl-v"><select v-model="t.isPrepaymentAllowed" class="fx-select" :class="{ chg: ch('isPrepaymentAllowed') }"><option :value="true">{{ tr('Allowed') }}</option><option :value="false">{{ tr('Not allowed') }}</option></select></td>
              <td class="cfl-h"><template v-if="ch('isPrepaymentAllowed')">{{ tr('Requested') }} {{ tr(o.isPrepaymentAllowed ? 'Allowed' : 'Not allowed') }}</template></td></tr>
            <template v-if="t.isPrepaymentAllowed">
              <tr :class="{ chg: ch('prepaymentFeePct') }"><td class="cfl-l">{{ tr('Pay & reschedule fee') }} (%)</td>
                <td class="cfl-v"><input v-model.number="t.prepaymentFeePct" type="number" min="0" max="100" step="any" class="fx-search" :class="{ chg: ch('prepaymentFeePct') }"></td>
                <td class="cfl-h"><template v-if="ch('prepaymentFeePct')">{{ tr('Requested') }} {{ o.prepaymentFeePct }}%</template></td></tr>
              <tr :class="{ chg: ch('earlySettlementFeePct') }"><td class="cfl-l">{{ tr('Early settlement fee') }} (%)</td>
                <td class="cfl-v"><input v-model.number="t.earlySettlementFeePct" type="number" min="0" max="100" step="any" class="fx-search" :class="{ chg: ch('earlySettlementFeePct') }"></td>
                <td class="cfl-h"><template v-if="ch('earlySettlementFeePct')">{{ tr('Requested') }} {{ o.earlySettlementFeePct }}%</template></td></tr>
            </template>
            <tr :class="{ chg: ch('earlyPaymentWindow') }"><td class="cfl-l">{{ tr('Early payment window') }}</td>
              <td class="cfl-v"><span class="cfl-pair">
                <input v-model.number="windowPart.n" type="number" min="0" max="999" class="fx-search" :class="{ chg: ch('earlyPaymentWindow') }" :aria-label="tr('Early payment window')">
                <select v-model="windowPart.unit" class="fx-select" :class="{ chg: ch('earlyPaymentWindow') }" :aria-label="tr('Unit')"><option v-for="x in o.options.windowUnits" :key="x.value" :value="x.value">{{ tr(x.label) }}</option></select>
              </span></td>
              <td class="cfl-h">{{ tr('before maturity') }}</td></tr>
            <tr :class="{ chg: ch('paymentOrder') }"><td class="cfl-l">{{ tr('Payment order') }}</td>
              <td class="cfl-v" colspan="2"><span class="cfs-order">
                <span v-for="(part, i) in t.paymentOrder" :key="part" class="cfs-part">
                  <button type="button" :disabled="i === 0" :aria-label="tr('Move up')" @click="moveOrder(i)"><span class="fa fa-angle-left" aria-hidden="true"></span></button>{{ tr(lbl(o.options.paymentParts, part)) }}
                </span></span></td></tr>
          </tbody></table>
        </div>
      </fieldset>
      <div class="cfl-stack">
        <div v-if="charges" class="cfl-key">
          <h3>{{ tr('Charges and insurance') }}<CfRulesButton :loan-id="loan.loanId" :step="step.stepCode" :title="`${loan.loanNumber} · ${tr(step.stepName)}`" :choices="rulesChoices" /></h3>
          <p v-if="charges.problem" class="cfl-note bad cfl-pad">{{ charges.problem }}</p>
          <fieldset v-else-if="charges.charges.length" class="cfs-fs" :disabled="view"><table class="cfl-rows"><tbody>
            <tr v-for="c in charges.charges" :key="c.chargeCode">
              <td>
                <div><b>{{ tr(c.chargeName) }}</b> <small class="cfs-basis">· {{ tr(c.basisText) || '—' }} · {{ tr('rule') }} {{ money(c.ruleAmount) }}</small></div>
                <div class="cfs-ch-row">
                  <input v-model.number="amounts[c.chargeCode]" type="number" min="0" step="any" class="fx-search cfs-amt" :class="{ chg: amountOf(c) !== c.ruleAmount }"
                         :aria-label="tr('Amount')" @input="touched.add(c.chargeCode)">
                  <span class="cfs-seg" role="group" :aria-label="tr('How paid')">
                    <button type="button" :class="{ on: timing(c) === UPFRONT }" @click="setTiming(c, UPFRONT)">{{ tr('Upfront') }}</button>
                    <button type="button" :class="{ on: timing(c) === FINANCED }" @click="setTiming(c, FINANCED)">{{ tr('Add to schedule') }}</button>
                  </span>
                  <small v-if="timing(c) !== c.defaultTimingCode || amountOf(c) !== c.ruleAmount" class="cfs-ovr">{{ tr('changed from the rule') }}</small>
                </div>
              </td>
            </tr>
          </tbody></table></fieldset>
          <p v-else class="cfl-note cfl-pad">{{ tr('The rule has no charges.') }}</p>
          <!-- the insurance premium (15 Dec 2026): an amount owed to the insurer, paid upfront with the claim or spread over the bills -->
          <fieldset v-if="!charges.problem && t?.isInsuranceRequired" class="cfs-fs" :disabled="view"><table class="cfl-rows"><tbody>
            <tr><td>
              <div><b>{{ tr('Life and disability insurance') }}</b> <small class="cfs-basis">· {{ tr('premium from the insurer') }} · {{ tr('the product requires insurance') }}</small></div>
              <div class="cfs-ch-row">
                <input v-model.number="t.insurancePremiumAmount" type="number" min="0" step="any" class="fx-search cfs-amt" :class="{ chg: ch('insurancePremiumAmount') }"
                       :placeholder="tr('Premium (EGP)')" :aria-label="tr('Insurance premium')">
                <span class="cfs-seg" role="group" :aria-label="tr('How paid')">
                  <button type="button" :class="{ on: t.insuranceTimingCode !== 'SPREAD' }" @click="t.insuranceTimingCode = 'UPFRONT'">{{ tr('Upfront claim') }}</button>
                  <button type="button" :class="{ on: t.insuranceTimingCode === 'SPREAD' }" @click="t.insuranceTimingCode = 'SPREAD'">{{ tr('Spread over bills') }}</button>
                </span>
              </div>
              <small v-if="fe.insurancePremiumAmount" class="cfl-err">{{ tr(fe.insurancePremiumAmount[0] ?? '') }}</small>
              <small v-if="t.insuranceTimingCode === 'SPREAD' && insurancePremium > 0" class="cfs-basis">{{ tr('About') }} {{ money(insurancePremium / (t.termMonths || 1)) }} {{ tr('on each bill, paid to the insurer as each bill is paid (230803)') }}</small>
            </td></tr>
          </tbody></table></fieldset>
          <div v-if="!charges.problem" class="cfl-tiles">
            <div class="cfl-tile"><small>{{ tr('Financed') }}</small><b>{{ money(totals.financed) }}</b></div>
            <div class="cfl-tile"><small>{{ tr('Added to schedule') }}</small><b>{{ money(totals.added) }}</b></div>
            <div class="cfl-tile hl"><small>{{ tr('Finance amount') }}</small><b>{{ money(totals.financed + totals.added) }}</b></div>
            <div class="cfl-tile hl"><small>{{ tr('Upfront claim') }}</small><b>{{ money(totals.upfront + insuranceNow + claimDown) }}</b></div>
          </div>
          <p v-if="step.claimAtCredit && !charges.problem && !view" class="cfl-note"><span class="fa fa-info-circle" aria-hidden="true"></span>
            <template v-if="totals.upfront + insuranceNow + claimDown > 0">{{ tr('Approve books the claim') }} {{ money(totals.upfront + insuranceNow + claimDown) }}<template v-if="totals.upfront"> ({{ tr('rule CF_CHARGES posts the upfront charges') }} {{ money(totals.upfront) }})</template><template v-if="insuranceNow"> ({{ tr('insurance') }} {{ money(insuranceNow) }} → 230803 {{ tr('Insurance payable, on payment') }})</template>.
              {{ tr('It is paid in Collection; the schedule step waits until it is paid.') }}</template>
            <template v-else>{{ tr('Nothing upfront: no claim, nothing posts on Approve.') }}</template>
            <template v-if="totals.added"> {{ tr('Charges added to the schedule post at Delivery as part of the finance.') }}</template>
          </p>
          <p v-if="changedCount" class="cfl-note">{{ changedCount }} {{ tr('values changed from what was entered') }}</p>
        </div>
        <!-- DBR at Credit approval (16 Dec 2026): from the customer's figures in CRM now; Recalculate after updating them -->
        <DbrBox v-if="step.stepCode === 'CF_CREDIT' && dbr" :check="dbr" :income="dbr.monthlyIncomeAmount" :others="dbr.otherLendersInstalmentsAmount ?? 0"
                :this-instalment="dbr.thisInstalment" :client-id="loan.clientId" @refresh="loadDbr" />
      </div>
    </div>

    <!-- Charges and claim (finances started before 27 Nov 2026): Credit's decision on the left, the claim on the right -->
    <div v-if="step.stepCode === 'CF_CHARGES' && (step.isMine || view)" class="cfl-cols">
      <div class="cfl-box">
        <h3>{{ tr('Charges') }}<small>{{ tr('decided by Credit') }}</small></h3>
        <p v-if="charges?.problem" class="cfl-note bad cfl-pad">{{ charges.problem }}</p>
        <table v-else class="cfl-rows"><tbody>
          <tr v-for="c in charges?.charges ?? []" :key="c.chargeCode"><td class="cfl-l">{{ tr(c.chargeName) }}</td>
            <td class="cfl-v">{{ money(c.amount + c.taxAmount) }}</td>
            <td class="cfl-h"><span class="fx-chip" :class="c.timingCode === UPFRONT ? 'fx-chip--warn' : 'fx-chip--teal'">{{ tr(c.timingCode === UPFRONT ? 'Upfront' : 'Added to schedule') }}</span></td></tr>
        </tbody></table>
      </div>
      <div class="cfl-key">
        <h3>{{ tr('Upfront claim') }}<CfRulesButton :loan-id="loan.loanId" :step="step.stepCode" :title="`${loan.loanNumber} · ${tr(step.stepName)}`" :choices="rulesChoices" /><button v-if="loan.claim && loan.claim.statusCode !== 'NONE'" type="button" class="fx-btn fx-btn--sm" @click="claimShown = true"><span class="fa fa-flag-o" aria-hidden="true"></span>{{ tr('Open claim') }}</button></h3>
        <template v-if="!loan.claim">
          <div class="cfl-tiles">
            <div class="cfl-tile"><small>{{ tr('Upfront charges') }}</small><b>{{ money(claimCharges) }}</b></div>
            <div class="cfl-tile"><small>{{ tr('Down payment we take') }}</small><b>{{ money(claimDown) }}</b></div>
            <div class="cfl-tile hl"><small>{{ tr('Claim') }}</small><b>{{ money(claimCharges + claimDown) }}</b></div>
          </div>
          <p v-if="!view" class="cfl-note"><button type="button" class="fx-btn fx-btn--teal fx-btn--sm" :disabled="busy" @click="createClaim">
            <span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-file-text-o'" aria-hidden="true"></span>{{ tr(claimCharges + claimDown ? 'Create claim' : 'Confirm nothing upfront') }}</button></p>
        </template>
        <p v-else-if="loan.claim.statusCode === 'NONE'" class="cfl-note cfl-pad">{{ tr('Nothing is paid upfront. Accept to go on to the schedule.') }}</p>
        <template v-else>
          <div class="cfl-tiles">
            <div class="cfl-tile"><small>{{ tr('Claim') }}</small><b>{{ money(loan.claim.totalAmount) }}</b></div>
            <div class="cfl-tile"><small>{{ tr('Status') }}</small><b>{{ tr(CLAIM_LABELS[loan.claim.statusCode] ?? loan.claim.statusCode) }}</b></div>
            <div class="cfl-tile"><small>{{ tr('Paid') }}</small><b>{{ money(loan.claim.paidAmount) }}</b></div>
            <div class="cfl-tile" :class="{ warn: loan.claim.outstandingAmount > 0 }"><small>{{ tr('Outstanding') }}</small><b>{{ money(loan.claim.outstandingAmount) }}</b></div>
          </div>
          <p v-if="loan.claim.outstandingAmount > 0" class="cfl-note">{{ tr('The claim is paid in Collection › Pay Customer Dues; accept once it is paid.') }}</p>
        </template>
      </div>
    </div>

    <!-- Schedule and contract: the finance to schedule on the left, the claim (paid first) on the right -->
    <div v-if="step.stepCode === 'CF_SCHEDULE'" class="cfl-cols">
      <div class="cfl-box">
        <h3>{{ tr('Schedule to build') }}<CfRulesButton :loan-id="loan.loanId" :step="step.stepCode" :title="`${loan.loanNumber} · ${tr(step.stepName)}`" :choices="rulesChoices" /></h3>
        <table class="cfl-rows"><tbody>
          <tr><td class="cfl-l">{{ tr('Finance amount') }}</td><td class="cfl-v">{{ money(loan.principalAmount) }}</td><td class="cfl-h">{{ tr('financed + charges added') }}</td></tr>
          <tr><td class="cfl-l">{{ tr('Term') }}</td><td class="cfl-v">{{ loan.termMonths }} {{ tr('months') }}</td><td class="cfl-h"></td></tr>
          <tr><td class="cfl-l">{{ tr('Yearly rate') }}</td><td class="cfl-v">{{ loan.annualRatePct }}%</td><td class="cfl-h"></td></tr>
          <tr><td class="cfl-l">{{ tr('Starts') }}</td><td class="cfl-v">{{ tr('today') }}</td><td class="cfl-h">{{ tr('dates move to the delivery day') }}</td></tr>
          <!-- a due date on a weekend or holiday (13 Dec 2026): only the day to pay moves; interest runs to the schedule's date -->
          <tr><td class="cfl-l">{{ tr('Due date on a holiday') }}</td>
            <td class="cfl-v"><select v-if="step.isMine" v-model="holidayRule" class="fx-select" :aria-label="tr('Due date on a holiday')">
              <option v-for="h in HOLIDAY_RULES" :key="h[0]" :value="h[0]">{{ tr(h[1]) }}</option></select>
              <template v-else>{{ tr(HOLIDAY_RULES.find((h) => h[0] === (loan.holidayRuleCode ?? 'MODIFIED_FORWARD'))?.[1] ?? '') }}</template></td>
            <td class="cfl-h">{{ tr('interest stays on the schedule date') }}</td></tr>
          <tr><td class="cfl-l">{{ tr('Schedule') }}</td>
            <td class="cfl-v" colspan="2">
              <template v-if="loan.installments.length">{{ loan.installments.length }} {{ tr('instalments of') }} {{ money(loan.installmentAmount) }} ·
                {{ formatDate(loan.installments[0]!.dueDate) }} {{ tr('to') }} {{ formatDate(loan.installments[loan.installments.length - 1]!.dueDate) }}
                <span v-if="moved" class="cfs-moved"> · {{ moved }} {{ tr(moved === 1 ? 'date moved off a holiday' : 'dates moved off a holiday') }}</span></template>
              <span v-else class="cfl-note bad">{{ tr('Not created yet') }}</span>
              <button v-if="step.isMine" type="button" class="fx-btn fx-btn--sm cfs-mk" :disabled="busy" @click="createSchedule">
                <span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-calendar'" aria-hidden="true"></span>{{ tr(loan.installments.length ? 'Create schedule again' : 'Create schedule') }}</button>
            </td></tr>
        </tbody></table>
      </div>
      <div v-if="loan.claim && loan.claim.statusCode !== 'NONE'" class="cfl-key">
        <h3>{{ tr('Upfront claim') }}<button type="button" class="fx-btn fx-btn--sm" @click="claimShown = true"><span class="fa fa-flag-o" aria-hidden="true"></span>{{ tr('Open claim') }}</button></h3>
        <div class="cfl-tiles">
          <div class="cfl-tile"><small>{{ tr('Claim') }}</small><b>{{ money(loan.claim.totalAmount) }}</b></div>
          <div class="cfl-tile"><small>{{ tr('Status') }}</small><b>{{ tr(CLAIM_LABELS[loan.claim.statusCode] ?? loan.claim.statusCode) }}</b></div>
          <div class="cfl-tile"><small>{{ tr('Paid') }}</small><b>{{ money(loan.claim.paidAmount) }}</b></div>
          <div class="cfl-tile" :class="{ warn: loan.claim.outstandingAmount > 0 }"><small>{{ tr('Outstanding') }}</small><b>{{ money(loan.claim.outstandingAmount) }}</b></div>
        </div>
        <p v-if="loan.claim.outstandingAmount > 0 && step.waitForClaim !== false" class="cfl-note bad">{{ tr('Accept waits until the claim is paid in Collection › Pay Customer Dues.') }}</p>
        <p v-else-if="loan.claim.outstandingAmount > 0" class="cfl-note">{{ tr('The claim is not paid yet; it stays a customer due in Collection › Pay Customer Dues.') }}</p>
      </div>
      <div v-else class="cfl-key">
        <h3>{{ tr('Upfront claim') }}</h3>
        <p class="cfl-note cfl-pad">{{ tr('Nothing upfront: no claim.') }}</p>
      </div>
    </div>
    <!-- the cost to the customer, as the key facts tell it (9 Dec 2026) -->
    <div v-if="step.stepCode === 'CF_SCHEDULE' && facts" class="cfs-cost">
      <h3>{{ tr('Cost to the customer') }}<small v-if="facts.isIndicative">{{ tr('indicative, from today') }}</small>
        <RouterLink :to="{ name: 'lnd-document', params: { loanId: loan.loanId, kind: 'key-facts' } }" class="fx-btn fx-btn--sm"><span class="fa fa-file-text-o" aria-hidden="true"></span>{{ tr('Key facts') }}</RouterLink></h3>
      <div class="cfl-tiles">
        <div class="cfl-tile"><small>{{ tr('Monthly instalment') }}</small><b>{{ money(facts.instalmentAmount) }}</b></div>
        <div class="cfl-tile"><small>{{ tr('Total interest') }}</small><b>{{ money(facts.totalInterestAmount) }}</b></div>
        <div class="cfl-tile"><small>{{ tr('Total fees') }}</small><b>{{ money(facts.totalFeesAmount) }}</b></div>
        <div class="cfl-tile"><small>{{ tr('Total you pay') }}</small><b>{{ money(facts.totalPayableAmount) }}</b></div>
        <div class="cfl-tile"><small>{{ tr('Flat rate') }}</small><b>{{ facts.flatRatePct }}%</b></div>
        <div class="cfl-tile hl"><small>{{ tr('Effective annual rate') }}</small><b>{{ facts.effectiveAnnualRatePct }}%</b></div>
      </div>
    </div>
    <CfClaimDialog v-model:visible="claimShown" :loan-id="loan.loanId" :show-finance="false" />

    <!-- Delivery and customer receipt: the delivery on the left, what Accept books on the right -->
    <div v-if="step.stepCode === 'CF_DELIVERY' && (step.isMine || view)" class="cfl-cols">
      <div class="cfl-box">
        <h3>{{ tr('Delivery') }}</h3>
        <table v-if="view" class="cfl-rows"><tbody>
          <tr><td class="cfl-l">{{ tr('Delivered on') }}</td><td class="cfl-v">{{ loan.delivery?.deliveryDate ?? '—' }}</td></tr>
          <tr><td class="cfl-l">{{ tr('Delivery note no.') }}</td><td class="cfl-v">{{ loan.delivery?.deliveryNoteNo ?? '—' }}</td></tr>
          <tr><td class="cfl-l">{{ tr('Serial / IMEI') }}</td><td class="cfl-v">{{ loan.delivery?.serialNo || '—' }}</td></tr>
          <tr><td class="cfl-l">{{ tr('Supplier paid by') }}</td><td class="cfl-v">{{ loan.delivery?.supplierPaymentDueDate ?? '—' }}</td></tr>
        </tbody></table>
        <table v-else class="cfl-rows"><tbody>
          <tr><td class="cfl-l">{{ tr('Delivered on') }} *</td><td class="cfl-v"><input v-model="delivery.deliveryDate" type="date" class="fx-search" :max="todayIso"><small v-if="fe.deliveryDate" class="cfl-err">{{ tr(fe.deliveryDate[0] ?? '') }}</small></td>
            <td class="cfl-h">{{ tr('not before the schedule step, not in the future') }}</td></tr>
          <tr><td class="cfl-l">{{ tr('Delivery note no.') }} *</td><td class="cfl-v"><input v-model="delivery.deliveryNoteNo" class="fx-search" maxlength="50"><small v-if="fe.deliveryNoteNo" class="cfl-err">{{ tr(fe.deliveryNoteNo[0] ?? '') }}</small></td><td class="cfl-h"></td></tr>
          <tr><td class="cfl-l">{{ tr('Serial / IMEI') }}</td><td class="cfl-v"><input v-model="delivery.serialNo" class="fx-search" maxlength="100"><small v-if="fe.serialNo" class="cfl-err">{{ tr(fe.serialNo[0] ?? '') }}</small></td><td class="cfl-h"></td></tr>
          <tr><td class="cfl-l">{{ tr('Delivery note (file)') }}</td><td class="cfl-v" colspan="2"><span class="c3-muted">{{ tr('Add the signed delivery note under Documents below.') }}</span></td></tr>
          <tr><td colspan="3"><label class="cfs-confirm"><input v-model="delivery.customerConfirmed" type="checkbox">{{ tr('The customer received the goods and confirms they match the contract') }}</label><small v-if="fe.customerConfirmed" class="cfl-err">{{ tr(fe.customerConfirmed[0] ?? '') }}</small></td></tr>
          <tr v-if="step.downPaymentProof"><td colspan="3"><label class="cfs-confirm"><input v-model="delivery.downPaymentReceived" type="checkbox">{{ tr('The supplier received the down payment from the customer') }} ({{ money(loan.goods?.downPaymentAmount ?? 0) }})</label>
            <span class="cfs-doc">{{ tr('Upload the receipt under Documents below, type Down payment receipt.') }}</span><small v-if="fe.downPaymentReceived" class="cfl-err">{{ tr(fe.downPaymentReceived[0] ?? '') }}</small></td></tr>
        </tbody></table>
      </div>
      <div class="cfl-key">
        <h3>{{ tr('On accept') }}<CfRulesButton :loan-id="loan.loanId" :step="step.stepCode" :title="`${loan.loanNumber} · ${tr(step.stepName)}`" :choices="rulesChoices" /></h3>
        <div class="cfl-tiles">
          <div class="cfl-tile hl"><small>{{ tr('Dr Finance') }}</small><b>{{ money(loan.principalAmount) }}</b></div>
          <div class="cfl-tile"><small>{{ tr('Cr Payable to the supplier') }}</small><b>{{ money(financedNow) }}</b></div>
          <div v-if="loan.principalAmount - financedNow > 0" class="cfl-tile"><small>{{ tr('Cr Charges not earned yet') }}</small><b>{{ money(loan.principalAmount - financedNow) }}</b></div>
          <div v-if="heldDown" class="cfl-tile"><small>{{ tr('Down payment held, now due to the supplier') }}</small><b>{{ money(heldDown) }}</b></div>
          <div class="cfl-tile"><small>{{ tr('Supplier paid by') }}</small><b>{{ supplierDue }}</b></div>
        </div>
        <p class="cfl-note"><span class="fa fa-info-circle" aria-hidden="true"></span>{{ tr('Status') }} {{ tr('Approved') }} → {{ tr('Active') }}; {{ tr('the schedule dates move to the delivery day (amounts unchanged)') }}.</p>
      </div>
    </div>

    <!-- Supplier payment: the payment on the left, what the supplier gets on the right -->
    <div v-if="step.stepCode === 'CF_SUPPLIER_PAYMENT' && (step.isMine || view) && step.supplierDue" class="cfl-cols">
      <div class="cfl-box t-teal">
        <h3>{{ tr('Payment') }}</h3>
        <table v-if="view" class="cfl-rows"><tbody>
          <tr><td class="cfl-l">{{ tr('Transfer reference') }}</td><td class="cfl-v">{{ loan.supplierPayment?.reference ?? '—' }}</td></tr>
          <tr><td class="cfl-l">{{ tr('Commission') }}</td><td class="cfl-v">{{ money(loan.supplierPayment?.commissionAmount ?? 0) }}<template v-if="loan.supplierPayment?.commissionReason"> · {{ loan.supplierPayment.commissionReason }}</template></td></tr>
          <tr><td class="cfl-l">{{ tr('Net paid') }}</td><td class="cfl-v">{{ money(loan.supplierPayment?.netAmount ?? 0) }}</td></tr>
          <tr><td class="cfl-l">{{ tr('Paid') }}</td><td class="cfl-v">{{ loan.supplierPayment?.paidBy ?? '' }}</td></tr>
        </tbody></table>
        <table v-else class="cfl-rows"><tbody>
          <tr><td class="cfl-l">{{ tr('Transfer reference') }} *</td><td class="cfl-v"><input v-model="sp.reference" class="fx-search" maxlength="100"><small v-if="fe.reference" class="cfl-err">{{ tr(fe.reference[0] ?? '') }}</small></td><td class="cfl-h"></td></tr>
          <tr :class="{ chg: commissionNow !== step.supplierDue.commissionAmount }"><td class="cfl-l">{{ tr('Commission') }}</td>
            <td class="cfl-v"><input v-model.number="sp.commissionAmount" type="number" min="0" step="any" class="fx-search" :class="{ chg: commissionNow !== step.supplierDue.commissionAmount }"><small v-if="fe.commissionAmount" class="cfl-err">{{ tr(fe.commissionAmount[0] ?? '') }}</small></td>
            <td class="cfl-h">{{ tr('agreed') }} {{ step.supplierDue.commissionPct }}% = {{ money(step.supplierDue.commissionAmount) }}</td></tr>
          <tr v-if="commissionNow !== step.supplierDue.commissionAmount"><td class="cfl-l">{{ tr('Why the commission changed') }} *</td>
            <td class="cfl-v" colspan="2"><input v-model="sp.commissionReason" class="fx-search" maxlength="500"><small v-if="fe.commissionReason" class="cfl-err">{{ tr(fe.commissionReason[0] ?? '') }}</small></td></tr>
        </tbody></table>
      </div>
      <div class="cfl-key">
        <h3>{{ tr('On accept') }}<CfRulesButton :loan-id="loan.loanId" :step="step.stepCode" :title="`${loan.loanNumber} · ${tr(step.stepName)}`"
          :choices="view ? null : { charges: [], down: null, bank: 0, commission: commissionNow }" /></h3>
        <div class="cfl-tiles">
          <div class="cfl-tile"><small>{{ tr('Due to the supplier') }} ({{ tr('Dr') }})</small><b>{{ money(step.supplierDue.payableAmount) }}</b></div>
          <div class="cfl-tile"><small>{{ tr('Commission income') }} ({{ tr('Cr') }})</small><b>{{ money(commissionNow) }}</b></div>
          <div class="cfl-tile hl"><small>{{ tr('Net paid to the supplier') }} ({{ tr('Cr') }})</small><b>{{ money(step.supplierDue.payableAmount - commissionNow) }}</b></div>
          <div class="cfl-tile"><small>{{ tr('Pay by') }}</small><b>{{ step.supplierDue.dueDate ?? '—' }}</b></div>
        </div>
      </div>
    </div>
    <!-- before money leaves: every line must be green (9 Dec 2026) -->
    <div v-if="step.stepCode === 'CF_SUPPLIER_PAYMENT' && step.checklist?.length && !view" class="cfs-check" :class="{ ok: checklistOk }">
      <h3><span class="fa" :class="checklistOk ? 'fa-check-circle' : 'fa-exclamation-circle'" aria-hidden="true"></span>{{ tr('Before the supplier is paid') }}
        <small>{{ step.checklist.filter((c) => c.ok).length }} / {{ step.checklist.length }}</small></h3>
      <ul>
        <li v-for="c in step.checklist" :key="c.code" :class="{ no: !c.ok }">
          <span class="fa" :class="c.ok ? 'fa-check' : 'fa-times'" aria-hidden="true"></span>
          <span>{{ tr(c.label) }}</span><small v-if="!c.ok && c.note">{{ tr(c.note) }}</small>
        </li>
      </ul>
    </div>
    <CfFundingSources v-if="step.stepCode === 'CF_SUPPLIER_PAYMENT' && step.funding && step.supplierDue && (step.isMine || view)" ref="fundingRef"
                      :loan-id="loan.loanId" :funding="step.funding" :net="step.supplierDue.payableAmount - commissionNow" :view="view"
                      :error="fe.sources?.[0] ?? null" />

    <!-- Supplier payment (RFP 4.G.6; 22 Dec 2026): the goods are delivered, so it is returned with its reason, never rejected; it stays ready to pay -->
    <div v-if="step.stepCode === 'CF_SUPPLIER_PAYMENT' && step.lastReturn" class="cfs-returned"><span class="fa fa-undo" aria-hidden="true"></span>{{ step.lastReturn }}</div>
    <div v-if="step.isMine" class="cfs-actions">
      <input v-model="comment" class="fx-search cfs-comment" maxlength="2000"
             :placeholder="tr(step.stepCode === 'CF_SUPPLIER_PAYMENT' ? 'Reason (required to return)' : 'Comment (required to reject)')" :aria-label="tr('Comment')">
        <button v-if="step.stepCode === 'CF_SUPPLIER_PAYMENT'" type="button" class="fx-btn" :disabled="busy" @click="complete('RETURN')"><span class="fa fa-undo" aria-hidden="true"></span>{{ tr('Return with reason') }}</button>
        <button v-else type="button" class="fx-btn fc-btn-reject" :disabled="busy" @click="complete('REJECT')"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Reject') }}</button>
        <button type="button" class="fx-btn fx-btn--primary" :disabled="busy || (step.stepCode === 'CF_SUPPLIER_PAYMENT' && !checklistOk) || (step.stepCode === 'CF_SCHEDULE' && !loan.installments.length)"
                :title="step.stepCode === 'CF_SUPPLIER_PAYMENT' && !checklistOk ? tr('Every line of the checklist must be met first.')
                  : step.stepCode === 'CF_SCHEDULE' && !loan.installments.length ? tr('Create the schedule first.') : undefined" @click="complete('ACCEPT')">
          <span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-check'" aria-hidden="true"></span>{{ tr(ACCEPT[step.stepCode] ?? 'Accept') }}
        </button>
    </div>
  </section>
</template>

<script setup lang="ts">
import { formatDate, todayIso as localToday } from '@/shared/format/datetime'
import { computed, reactive, ref, watch } from 'vue'
import { frequencyText, joinCode, splitCode, windowText } from '../frequency'
import { useRoute, useRouter } from 'vue-router'
import { askConfirm, showError, showSuccess } from '@/shared/feedback/feedback'
import { tr } from '@/shared/layout/language'
import './cf-layout.css'
import { ApiError } from '@/shared/api/http'
import CfClaimDialog from './CfClaimDialog.vue'
import CfFundingSources from './CfFundingSources.vue'
import CfRulesButton from './CfRulesButton.vue'
import DbrBox from './DbrBox.vue'
import { CLAIM_LABELS, loansApi, type CfCharge, type CfCreditDecision, type CfStep, type CfTerms, type Disclosure, type IncomeCheck, type Loan } from '../api/loans.api'

const props = defineProps<{ loan: Loan; version: number; viewStep?: string | null }>()
const emit = defineEmits<{ changed: []; step: [name: string | null] }>()
const route = useRoute()
const router = useRouter()

const UPFRONT = 'PAID_UPFRONT'
const FINANCED = 'FINANCE_WITH_PRINCIPAL'
const ACCEPT: Record<string, string> = { CF_CREDIT: 'Approve', CF_SCHEDULE: 'Accept', CF_DELIVERY: 'Accept and book', CF_SUPPLIER_PAYMENT: 'Pay the supplier' }
const ROLE: Record<string, string> = {
  CF_CREDIT: 'Credit (CREDIT_OFFICER)', CF_CHARGES: 'Operations (OPERATIONS_OFFICER)', CF_SCHEDULE: 'Operations (OPERATIONS_OFFICER)',
  CF_DELIVERY: 'Operations (OPERATIONS_OFFICER)', CF_SUPPLIER_PAYMENT: 'Treasury (TREASURY_OFFICER)',
}

const step = ref<CfStep | null>(null)
/** Schedule and contract: the cost to the customer (key facts). */
const facts = ref<Disclosure | null>(null)
// the page title shows the step's name (29 Nov 2026)
watch(() => step.value?.stepName ?? null, (n) => emit('step', n), { immediate: true })
/** Rules and GL sits in the box it explains (Ahmed, 27 Nov 2026); someone viewing a step that is not theirs sees it in the title line. */
const rulesInBox = computed(() => !!step.value && (step.value.isMine || step.value.viewOnly || step.value.stepCode === 'CF_SCHEDULE')
  && ['CF_CREDIT', 'CF_CHARGES', 'CF_SCHEDULE', 'CF_DELIVERY', 'CF_SUPPLIER_PAYMENT'].includes(step.value.stepCode))
/** What Credit has on the screen, for Rules and GL (not saved until Approve). */
const rulesChoices = computed(() => (deciding.value && charges.value ? {
  charges: charges.value.charges.map((c) => ({ code: c.chargeCode, timing: timing(c), amount: amountOf(c) })),
  down: t.value ? Number(t.value.downPaymentAmount) || 0 : null
} : null))
/** Late fee and other: one summary line each until Change opens the fields. */
const moreOpen = ref(false)
const lateFeeText = computed(() => {
  const x = t.value
  if (!x) return ''
  if (x.lateFeeTypeCode === 'NONE') return tr('None')
  const what = x.lateFeeTypeCode === 'FLAT' ? money(Number(x.lateFeeFlatAmount) || 0) : `${x.lateFeeRatePct ?? 0}%`
  return `${tr(lbl(o.value?.options.lateFeeTypes ?? [], x.lateFeeTypeCode))} · ${what} · ${x.lateFeeGraceDays} ${tr('grace days')}`
})
const otherText = computed(() => {
  const x = t.value
  if (!x) return ''
  return `${tr(x.isInsuranceRequired ? 'Yes' : 'No')} · ${tr(x.isPrepaymentAllowed ? 'Allowed' : 'Not allowed')}`
    + (x.isPrepaymentAllowed ? ` (${tr('fees')} ${x.prepaymentFeePct}% / ${x.earlySettlementFeePct}%)` : '')
    + (windowText(x.earlyPaymentWindow, tr) ? ` · ${tr('Early payment window')} ${windowText(x.earlyPaymentWindow, tr)}` : '')
})
const claimShown = ref(false)
const comment = ref('')
const busy = ref(false)
const timings = ref<Record<string, string>>({})
const amounts = ref<Record<string, number | string>>({})
/** Credit's values (t) and what was entered (o). */
const t = ref<CfTerms | null>(null)
const o = computed(() => step.value?.terms ?? null)
const touched = new Set<string>()
const todayIso = localToday()
const delivery = reactive({ deliveryDate: todayIso as string | null, deliveryNoteNo: '', serialNo: '', customerConfirmed: false, downPaymentReceived: false })
const financedNow = computed(() => (props.loan.goods ? props.loan.goods.priceAmount - props.loan.goods.downPaymentAmount : props.loan.principalAmount))
const heldDown = computed(() => (props.loan.claim?.statusCode === 'PAID' ? props.loan.claim.downPaymentAmount : 0))
const supplierDue = computed(() => {
  if (!delivery.deliveryDate) return '—'
  const d = new Date(`${delivery.deliveryDate}T00:00:00Z`)
  d.setUTCDate(d.getUTCDate() + (props.loan.goods?.supplierPaymentDays ?? 0))
  return d.toISOString().slice(0, 10)
})
const sp = reactive({ bankAccountId: null as number | null, reference: '', commissionAmount: null as number | string | null, commissionReason: '' })
const commissionNow = computed(() => {
  const v = sp.commissionAmount
  return v === null || v === '' || Number.isNaN(Number(v)) ? step.value?.supplierDue?.commissionAmount ?? 0 : Math.round(Number(v) * 100) / 100
})
const inboxId = () => (route.query.inboxId ? Number(route.query.inboxId) : null)
// the commission box starts with the agreed commission (Ahmed, 19 Dec 2026): the value used is always shown
watch(() => step.value?.supplierDue?.commissionAmount, (v) => {
  if (v != null && (sp.commissionAmount === null || sp.commissionAmount === '')) sp.commissionAmount = v
}, { immediate: true })
const money = (n: number) => new Intl.NumberFormat('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 }).format(n)

const charges = computed(() => step.value?.charges ?? null)
/** Credit decides on its own task; later steps only show the decision. */
const deciding = computed(() => step.value?.stepCode === 'CF_CREDIT' && (step.value.isMine || step.value.viewOnly))
/** A completed step opened view only. */
const view = computed(() => !!step.value?.viewOnly)
/** Supplier payment: every line of the checklist is met (no checklist: nothing to wait for). */
const checklistOk = computed(() => (step.value?.checklist ?? []).every((c) => c.ok))
const fundingRef = ref<InstanceType<typeof CfFundingSources> | null>(null)
// the split chosen on the screen (own capital / bank lines), for the Rules and GL popup
const timing = (c: CfCharge) => timings.value[c.chargeCode] ?? c.timingCode
/** The amount Credit typed (an empty box counts as the rule's amount); the tax follows it. */
const amountOf = (c: CfCharge) => {
  const v = amounts.value[c.chargeCode]
  return v === undefined || v === '' || Number.isNaN(Number(v)) ? c.amount : Math.round(Number(v) * 100) / 100
}
const taxOf = (c: CfCharge) => (c.amount ? Math.round((amountOf(c) * c.taxAmount) / c.amount * 100) / 100 : 0)
// "repay every N unit" and the early payment window, kept as N_UNIT in the terms (15 Dec 2026)
const every = reactive({ n: 1 as number | null, unit: 'MONTH' })
const windowPart = reactive({ n: null as number | null, unit: 'MONTH' })
watch(every, () => { if (t.value) t.value.repaymentFrequencyCode = joinCode(every.n, every.unit) })
watch(windowPart, () => { if (t.value) t.value.earlyPaymentWindow = joinCode(windowPart.n, windowPart.unit) || null })
watch(t, (v) => {
  if (!v) return
  Object.assign(every, splitCode(v.repaymentFrequencyCode, 'MONTH'))
  Object.assign(windowPart, splitCode(v.earlyPaymentWindow, 'MONTH'))
})
const lbl = (list: { value: string; label: string }[], v: string) => list.find((x) => x.value === v)?.label ?? v
const TERM_KEYS = ['downPaymentAmount', 'termMonths', 'repaymentFrequencyCode', 'interestMethodCode', 'annualRatePct', 'dayCountCode', 'lateFeeTypeCode',
  'lateFeeRatePct', 'lateFeeFlatAmount', 'lateFeeBaseCode', 'lateFeeGraceDays', 'paymentOrder', 'isInsuranceRequired', 'isPrepaymentAllowed',
  'prepaymentFeePct', 'earlySettlementFeePct', 'earlyPaymentWindow', 'insurancePremiumAmount', 'insuranceTimingCode'] as const
type TermKey = typeof TERM_KEYS[number]
/** A value Credit changed from what was entered. */
/** payments the term and the repayment frequency give: 12 months every month = 12 */
const paymentCount = computed(() => {
  const months = Number(t.value?.termMonths) || 0
  const n = Number(every.n) || 1
  if (!months) return '—'
  return every.unit === 'WEEK' ? Math.round((months * 52) / 12 / n) : every.unit === 'YEAR' ? Math.ceil(months / 12 / n) : every.unit === 'DAY' ? Math.round((months * 365) / 12 / n) : Math.ceil(months / n)
})
const ch = (k: TermKey) => !!t.value && !!o.value && JSON.stringify(t.value[k] ?? null) !== JSON.stringify(o.value[k] ?? null)
const changedCount = computed(() => TERM_KEYS.filter((k) => ch(k)).length
  + (charges.value?.charges ?? []).filter((c) => timing(c) !== c.defaultTimingCode || amountOf(c) !== c.ruleAmount).length)
const marginNow = computed(() => (t.value && step.value?.productRatePct != null ? Math.round(((Number(t.value.annualRatePct) || 0) - step.value.productRatePct) * 10000) / 10000 : 0))
function moveOrder(i: number) {
  if (!t.value || i < 1) return
  const list = [...t.value.paymentOrder]
  const up = list[i]!
  list[i] = list[i - 1]!
  list[i - 1] = up
  t.value.paymentOrder = list
}
// a new down payment changes the financed amount, so the charges are worked out again (amounts Credit typed stay)
let downTimer: ReturnType<typeof setTimeout> | undefined
function downChanged() {
  clearTimeout(downTimer)
  downTimer = setTimeout(async () => {
    if (!t.value) return
    try {
      const fresh = await loansApi.cfStep(props.loan.loanId, inboxId(), Number(t.value.downPaymentAmount) || 0)
      if (step.value && fresh) step.value = { ...step.value, charges: fresh.charges }
      for (const c of fresh?.charges?.charges ?? []) if (!touched.has(c.chargeCode)) amounts.value[c.chargeCode] = c.amount
    } catch {
      // the check on Approve says what is wrong
    }
  }, 400)
}
function setTiming(c: CfCharge, t: string) {
  timings.value = { ...timings.value, [c.chargeCode]: t }
}
const totals = computed(() => {
  const list = charges.value?.charges ?? []
  const of = (t: string) => list.filter((c) => (deciding.value ? timing(c) : c.timingCode) === t)
    .reduce((s, c) => s + (deciding.value ? amountOf(c) + taxOf(c) : c.amount + c.taxAmount), 0)
  return { financed: charges.value?.financedAmount ?? 0, added: of(FINANCED), upfront: of(UPFRONT) }
})
const claimCharges = computed(() => (charges.value?.charges ?? []).filter((c) => c.timingCode === UPFRONT).reduce((s, c) => s + c.amount + c.taxAmount, 0))
/** The insurance premium Credit entered, when the finance needs insurance (15 Dec 2026). */
const insurancePremium = computed(() => (t.value?.isInsuranceRequired ? Number(t.value.insurancePremiumAmount) || 0 : 0))
/** What of it goes into the upfront claim: none when Credit spreads it over the bills. */
const insuranceNow = computed(() => (t.value?.insuranceTimingCode === 'SPREAD' ? 0 : insurancePremium.value))
const claimDown = computed(() => (props.loan.goods?.downPaymentCollectorCode === 'COMPANY' ? props.loan.goods.downPaymentAmount : 0))

const message = (err: unknown) => (err instanceof Error ? err.message : String(err))
// a missing or wrong field shows in red under the field (29 Nov 2026); only an error with no field on the screen pops up
const fe = ref<Record<string, string[]>>({})
const FIELDS = ['deliveryDate', 'deliveryNoteNo', 'serialNo', 'customerConfirmed', 'downPaymentReceived', 'bankAccountId', 'reference', 'commissionAmount', 'commissionReason', 'sources', 'insurancePremiumAmount']

/** Credit's decision as it stands on the screen: the charges and the values changed from what was entered. */
function creditDecision(): CfCreditDecision {
  const list = charges.value?.charges ?? []
  return {
    chargeTimings: Object.fromEntries(list.map((c) => [c.chargeCode, timing(c)])),
    chargeAmounts: Object.fromEntries(list.map((c) => [c.chargeCode, amountOf(c)])),
    rateMarginPct: null,
    terms: t.value ? Object.fromEntries(TERM_KEYS.filter((k) => ch(k)).map((k) => [k, t.value![k]])) as CfCreditDecision['terms'] : null
  }
}

// DBR at Credit approval (16 Dec 2026): worked out again, a moment after Credit changes a value, with this finance's instalment from them
const dbr = ref<IncomeCheck | null>(null)
async function loadDbr() {
  try {
    dbr.value = deciding.value ? await loansApi.cfDbr(props.loan.loanId, creditDecision()) : await loansApi.incomeCheck(props.loan.clientId, props.loan.loanId)
  } catch (err) {
    showError(message(err))
  }
}
let dbrTimer: ReturnType<typeof setTimeout> | undefined
watch([t, timings, amounts], () => {
  if (step.value?.stepCode !== 'CF_CREDIT' || !deciding.value) return
  clearTimeout(dbrTimer)
  dbrTimer = setTimeout(() => { void loadDbr() }, 500)
}, { deep: true })

async function load() {
  try {
    step.value = await loansApi.cfStep(props.loan.loanId, props.viewStep ? null : inboxId(), undefined, props.viewStep ?? null)
    timings.value = {}
    touched.clear()
    amounts.value = Object.fromEntries((step.value?.charges?.charges ?? []).map((c) => [c.chargeCode, c.amount]))
    t.value = step.value?.terms ? { ...step.value.terms, paymentOrder: [...step.value.terms.paymentOrder] } : null
    moreOpen.value = !!step.value?.viewOnly
    facts.value = step.value?.stepCode === 'CF_SCHEDULE' ? await loansApi.disclosure(props.loan.loanId).catch(() => null) : null
    if (step.value?.stepCode === 'CF_CREDIT') await loadDbr()
  } catch (err) {
    showError(message(err))
  }
}

// Schedule and contract: the holiday rule and its own Create schedule button, apart from Accept (13 Dec 2026)
const HOLIDAY_RULES: [string, string][] = [['MODIFIED_FORWARD', 'Next business day (same month)'], ['FORWARD', 'Next business day'],
  ['BACKWARD', 'Business day before'], ['NONE', 'Keep the date']]
const holidayRule = ref(props.loan.holidayRuleCode ?? 'MODIFIED_FORWARD')
const moved = computed(() => props.loan.installments.filter((i) => i.interestDate && i.interestDate !== i.dueDate).length)
async function createSchedule() {
  if (!step.value?.inboxId) return
  busy.value = true
  try {
    await loansApi.createCfSchedule(props.loan.loanId, step.value.inboxId, holidayRule.value)
    showSuccess(tr('Schedule created.'))
    emit('changed')
  } catch (err) {
    showError(message(err))
  } finally {
    busy.value = false
  }
}

async function createClaim() {
  if (!step.value?.inboxId) return
  busy.value = true
  try {
    await loansApi.createCfClaim(props.loan.loanId, step.value.inboxId)
    showSuccess(tr(claimCharges.value + claimDown.value ? 'Claim created.' : 'Nothing is paid upfront.'))
    emit('changed')
  } catch (err) {
    showError(message(err))
  } finally {
    busy.value = false
  }
}

async function complete(action: 'ACCEPT' | 'REJECT' | 'RETURN', bannedConfirmed = false) {
  if (!step.value?.inboxId) return
  if (action !== 'ACCEPT' && !comment.value.trim()) {
    showError(tr(action === 'RETURN' ? 'Write why the payment is returned.' : 'Write why the finance is rejected.'))
    return
  }
  busy.value = true
  fe.value = {}
  try {
    const decision = deciding.value && action === 'ACCEPT' ? creditDecision() : undefined
    const deliveryBody = step.value.stepCode === 'CF_DELIVERY' && action === 'ACCEPT'
      ? { deliveryDate: delivery.deliveryDate, deliveryNoteNo: delivery.deliveryNoteNo.trim() || null, serialNo: delivery.serialNo.trim() || null, customerConfirmed: delivery.customerConfirmed,
          downPaymentReceived: delivery.downPaymentReceived }
      : undefined
    const paymentBody = step.value.stepCode === 'CF_SUPPLIER_PAYMENT' && action === 'ACCEPT'
      ? { bankAccountId: null, reference: sp.reference.trim() || null, commissionAmount: commissionNow.value, commissionReason: sp.commissionReason.trim() || null,
          sources: fundingRef.value?.lines() ?? [] }
      : undefined
    await loansApi.completeCfStep(props.loan.loanId, step.value.inboxId, action, comment.value.trim() || null, decision, deliveryBody, paymentBody, bannedConfirmed)
    showSuccess(tr(action === 'ACCEPT' ? 'Step accepted.' : action === 'RETURN' ? 'Payment returned with its reason. It stays ready to pay.' : 'Finance rejected.'))
    comment.value = ''
    // the task is done: back to the user's Inbox, as after every workflow step (Ahmed, 10 Dec 2026)
    await router.push({ name: 'workflow-inbox' })
  } catch (err) {
    const errors = err instanceof ApiError ? err.problem?.errors : undefined
    // the item mentions a banned good (22 Dec 2026): Credit confirms to continue
    const warning = errors?.bannedConfirmed?.[0]
    if (warning) {
      busy.value = false
      if (await askConfirm(tr(warning), { ok: tr('Continue'), cancel: tr('Go back') })) await complete(action, true)
      return
    }
    if (errors) {
      fe.value = errors
      const other = Object.entries(errors).filter(([k]) => !FIELDS.includes(k)).flatMap(([, m]) => m)
      if (other.length) showError(other.map((m) => tr(m)).join('\n'))
    } else showError(message(err))
    // a bank rule override saved for a second user's approval: show it waiting
    if (step.value?.stepCode === 'CF_SUPPLIER_PAYMENT' && action === 'ACCEPT') await load()
  } finally {
    busy.value = false
  }
}

watch(() => [props.loan.loanId, props.version, route.query.inboxId, props.viewStep], load, { immediate: true })
</script>

<style scoped>
.cfl-pair { display: flex; gap: 6px; width: 100%; }
.cfl-pair .fx-search.fx-search { width: 70px; flex: none; }
.cfl-pair .fx-select.fx-select { flex: 1 1 auto; width: auto; min-width: 0; }
.cfs { padding: 0 18px 16px; border: 1px solid #8ea4c2; overflow: hidden; }
/* the step's title on a navy bar (Ahmed, 19 Dec 2026, Preview 49b) */
.cfs-head { display: flex; gap: 10px; align-items: center; flex-wrap: wrap; margin: 0 -18px 12px; padding: 10px 18px; background: #2b4c7e; color: #fff; }
.cfs-head h3 { margin: 0; font-size: 16px; font-weight: 600; color: #fff; }
.cfs-head p { margin: 0; color: #dfe7f2; font-size: 13.5px; }
.cfs-head p:empty { display: none; }
.cfs-deal { display: flex; flex-wrap: wrap; gap: 6px; margin-top: 10px; }
.cfs-deal > span { padding: 4px 12px; border-radius: 999px; background: #eef3fa; border: 1px solid #b9c8dc; color: #34495e; font-size: 13px; }
.cfs-deal b { color: var(--fin-ink); }
.cfs-terms { margin-top: 10px; }
.cfs-grow { flex: 1; }
.cfs-confirm { display: flex; align-items: center; gap: 8px; margin-top: 10px; font-size: 13.5px; }
.cfs-confirm input { width: 16px; height: 16px; }
.cfs-list { margin: 0; padding-inline-start: 18px; font-size: 13px; line-height: 1.7; }
.cfs-doc { display: block; padding-top: 8px; color: var(--fin-muted); }
.cfs-sub { margin: 10px 0 6px; font-size: 11.5px; font-weight: 700; letter-spacing: .4px; text-transform: uppercase; color: var(--fin-muted); }
.cfs-grid { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 8px 14px; }
.cfs-grid .fc-field small { color: var(--fin-muted); font-size: 11.5px; }
.cfs-order { display: inline-flex; flex-wrap: wrap; align-items: center; gap: 6px; margin-top: 10px; font-size: 12.5px; }
.cfs-part { display: inline-flex; align-items: center; gap: 4px; padding: 3px 10px 3px 4px; border: 1px solid var(--fin-line); border-radius: 999px; }
.cfs-part button { border: 0; background: none; padding: 0 4px; cursor: pointer; color: var(--fin-teal-700); }
.cfs-part button:disabled { color: #c5ccd3; cursor: default; }
@media (max-width: 900px) { .cfs-grid { grid-template-columns: repeat(2, minmax(0, 1fr)); } }
.cfs-rate { display: flex; flex-wrap: wrap; align-items: center; gap: 12px; margin-top: 10px; font-size: 13px; }
.cfs-rate label { display: inline-flex; align-items: center; gap: 6px; font-weight: 700; color: #5b6b78; font-size: 12.5px; }
.cfs-rate input { width: 90px; height: 30px; text-align: end; }
.cfs-eff { padding: 3px 12px; border-radius: 999px; background: var(--fin-teal-50); color: var(--fin-teal-700); }
.cfs .cfs-amt { flex: none; width: 120px; max-width: 120px; height: 32px; text-align: end; }
.cfs-ch-row { display: flex; flex-wrap: wrap; align-items: center; gap: 10px; margin-top: 6px; }
.cfs-seg button { white-space: nowrap; }
.cfs-cost { margin-top: 14px; }
.cfs-cost h3 { display: flex; align-items: center; gap: 10px; margin: 0 0 8px; font-size: 14.5px; }
.cfs-cost h3 small { font-weight: 400; color: #34495a; font-size: 13px; }
.cfs-cost h3 .fx-btn { margin-inline-start: auto; }
.cfs-check { margin-top: 14px; border: 1px solid #c49a6c; border-radius: 9px; background: #fff; overflow: hidden; }
.cfs-check:not(.ok) { border-color: #e0a59d; }
.cfs-check h3 { display: flex; align-items: center; gap: 8px; margin: 0; padding: 10px 14px; font-size: 14.5px; font-weight: 600; color: #7a4510; background: #f5e9dc; border-bottom: 1px solid #e0c3a2; }
.cfs-check:not(.ok) h3 { color: #c0392b; background: #fdecea; border-bottom-color: #f2b8b0; }
.cfs-check h3 .fa { color: inherit; }
.cfs-check h3 small { margin-inline-start: auto; font-size: 13px; font-weight: 600; color: inherit; }
.cfs-check ul { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 6px 18px; margin: 0; padding: 12px 16px; list-style: none; }
.cfs-check li { display: flex; flex-wrap: wrap; align-items: baseline; gap: 4px 8px; font-size: 14px; color: #10223a; }
.cfs-check li .fa-check { color: #9a5b13; }
.cfs-check li .fa-times { color: #c0392b; }
.cfs-check li small { flex-basis: 100%; padding-inline-start: 22px; font-size: 13px; color: #7a2a20; }
@media (max-width: 900px) { .cfs-check ul { grid-template-columns: minmax(0, 1fr); } }
.cfs-rule { margin-inline-start: 6px; white-space: nowrap; }
/* every row on one centred line; amount and timing centred in their columns */
.cfs :deep(.fx-table) th, .cfs :deep(.fx-table) td { vertical-align: middle; }
.cfs .cfs-c { text-align: center; white-space: nowrap; }
.cfs .cfs-c > * { vertical-align: middle; }
.cfs-deal { align-items: center; }
.chg { border-color: #d39b2a !important; background: #fffaf0 !important; }
.cfs-ic { display: grid; place-items: center; width: 32px; height: 32px; border-radius: 8px; background: rgba(255, 255, 255, .16); color: #fff; flex: none; }
.cfs-box { margin-top: 12px; padding-top: 10px; border-top: 1px solid #f0f2f4; }
.cfs-box h4 { margin: 0 0 6px; font-size: 13px; color: var(--fin-muted); }
.cfs-box p { margin: 6px 0; font-size: 13px; }
.cfs-sum { color: #34495a; }
.cfs-bad { color: var(--fin-danger, #b42318); }
.cfs-ovr { color: #b06a00; font-weight: 600; white-space: nowrap; }
.cfs-basis { color: #34495a; font-size: 12.5px; }
.cfs-fixed { font-size: 12.5px; color: #0f6e6e; font-weight: 700; border: 1px solid #bfe0dc; border-radius: 8px; padding: 6px 10px; background: #f0faf8; white-space: nowrap; }
.cfs-seg { display: inline-flex; border: 1px solid var(--fin-line); border-radius: 8px; overflow: hidden; }
.cfs-seg button { padding: 5px 10px; border: 0; background: #fff; color: #34495a; font: 600 12px/1 inherit; cursor: pointer; }
.cfs-seg button.on { background: var(--fin-teal-600); color: #fff; }
.cfs-pay { display: flex; flex-wrap: wrap; align-items: flex-end; gap: 10px; }
.cfs-pay .fc-field { min-width: 180px; }
.cfs-note { margin: 12px 0 0; font-size: 13px; color: #34495a; }
.cfs-note .fa { color: var(--fin-teal-700); margin-inline-end: 6px; }
.fc-viewonly { display: flex; align-items: center; flex-wrap: wrap; gap: 10px; margin: 12px 0; padding: 10px 14px; border-radius: 8px; background: var(--fin-teal-50);
  color: var(--fin-ink); font-weight: 600; }
.fc-viewonly .fa { color: var(--fin-teal-600); }
.fc-viewonly-open { display: inline-flex; align-items: center; gap: 5px; padding: 3px 10px; border: 1px solid var(--fin-teal-600, #0f7c86); border-radius: 6px;
  background: #fff; font-size: 12.5px; font-weight: 600; color: var(--fin-teal-700, #0b5c64); text-decoration: none; }
.fc-viewonly-open:hover { background: var(--fin-teal-600, #0f7c86); color: #fff; }
.fc-viewonly-open:hover .fa { color: #fff; }
.fc-viewonly-gl { display: inline-flex; flex-wrap: wrap; align-items: center; gap: 6px; margin-inline-start: auto; }
.fc-viewonly-none { color: #34495a; font-weight: 400; }
.fc-ref { color: var(--fin-teal-700, #0b5c64); }
.cfs-fs { margin: 0; padding: 0; border: 0; min-width: 0; }
.cfs-actions { display: flex; gap: 8px; align-items: center; margin-top: 12px; }
.cfs-mk { margin-inline-start: 10px; }
.cfs-moved { color: #9a4a08; font-weight: 600; }
.cfs-comment { flex: 1; min-width: 0; height: 36px; }
.cfs-returned { display: flex; gap: 8px; align-items: center; margin: 10px 0 0; padding: 8px 12px; border: 1px solid #f6c79f; border-radius: 8px; background: #fff1e6; color: #b4560c; font-size: 13px; }
</style>
