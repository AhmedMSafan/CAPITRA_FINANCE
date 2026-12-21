<template>
  <!-- Administration > Product Catalog > a product's Consumer Finance Terms (its row action, for products of business line Consumer Finance;
       Consumer Finance). Ahmed, 27 Nov 2026: one set of terms, no versions and no limits. An admin changes them and sends the change;
       another admin approves it and it applies to new finances from then on (each finance keeps its own copy). Every approved change
       is in the audit trail. -->
  <div class="fx fc">
    <div class="fx-head">
      <div>
        <nav class="fc-crumbs" :aria-label="tr('Breadcrumb')">
          <RouterLink to="/">{{ tr('Home') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink :to="{ name: 'adm-home' }">{{ tr('Administration') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink :to="{ name: 'adm-products' }">{{ tr('Business Lines') }}</RouterLink><span aria-hidden="true">›</span>
          <template v-if="product"><RouterLink :to="lineLink">{{ tr(LINES[product.businessLineCode] ?? product.businessLineCode) }}</RouterLink><span aria-hidden="true">›</span></template>
          <b>{{ product?.productNameEn ?? tr('Consumer Finance Terms') }}</b>
        </nav>
        <h1 v-if="!product">{{ tr('Consumer Finance Terms') }}</h1>
      </div>
    </div>

    <div v-if="loading && !data" class="fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading products...') }}</div>

    <section v-else-if="data && !product" class="fx-card lt-none">
      <span class="fa fa-cube" aria-hidden="true"></span>
      <b>{{ tr('This product has no lending terms.') }}</b>
      <p>{{ tr('Consumer finance terms are set for products of business line Consumer Finance.') }}</p>
      <RouterLink :to="{ name: 'adm-products' }" class="fx-btn fx-btn--teal"><span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Back to Products') }}</RouterLink>
    </section>

    <div v-else-if="data" class="lt-layout">
      <section v-if="product" class="fx-card lt-main">
        <!-- one header (Ahmed, 20 Dec 2026, Preview 53): the product, its state and the last approval, the actions on the right -->
        <header class="lt-hbar">
          <span class="lt-hbar-ic" aria-hidden="true"><span class="fa fa-cube"></span></span>
          <div class="lt-hbar-t">
            <h1>{{ product.productNameEn }}<span v-if="version?.isInForce && !editable" class="lt-force"><span class="fa fa-circle" aria-hidden="true"></span> {{ tr('In force') }}</span></h1>
            <small>{{ product.productCode }} · {{ tr(LINES[product.businessLineCode] ?? '') }}<template v-if="!product.isActive"> · {{ tr('Inactive') }}</template>
              <template v-if="version?.decidedBy && !editable"> · {{ tr('last change approved by') }} {{ version.decidedBy }}, {{ formatDateTime(version.decidedAt) }}</template></small>
          </div>
          <span class="lt-hbar-sp"></span>
          <button type="button" class="lt-bb" @click="showAudit = true"><span class="fa fa-history" aria-hidden="true"></span>{{ tr('Audit trail') }} {{ audit.length }}</button>
          <RouterLink :to="lineLink" class="lt-bb"><span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Back to Products') }}</RouterLink>
          <button v-if="data.canEdit && !openVersion" type="button" class="lt-bb pri" :disabled="busy" @click="createDraft"><span class="fa fa-pencil" aria-hidden="true"></span>{{ tr('Edit terms') }}</button>
        </header>

        <!-- a change in preparation or waiting for approval: what it changes, and its actions -->
        <div v-if="openVersion" class="lt-ban" :class="{ 'lt-ban--wait': openVersion.statusCode === 'PENDING' }">
          <span class="fx-chip" :class="openVersion.statusCode === 'PENDING' ? 'fx-chip--warn' : 'fx-chip--teal'">
            {{ tr(openVersion.statusCode === 'PENDING' ? 'Waiting for approval' : 'Editing · not in force yet') }}</span>
          <span class="lt-ban-txt">
            <template v-for="(c, i) in openVersion.changes" :key="c.field"><template v-if="i"> · </template>{{ tr(c.field) }} <b>{{ c.oldValue }} → {{ c.newValue }}</b></template>
            <template v-if="!openVersion.changes.length">{{ tr('Nothing changed yet.') }}</template>
            <template v-if="openVersion.requestedBy"> · {{ tr('asked by') }} {{ openVersion.requestedBy }} {{ formatDateTime(openVersion.requestedAt) }}</template>
          </span>
          <template v-if="openVersion.statusCode === 'PENDING'">
            <button v-if="mine && data.canEdit" type="button" class="fx-btn fx-btn--sm" :disabled="busy" @click="takeBack"><span class="fa fa-undo" aria-hidden="true"></span>{{ tr('Take back') }}</button>
            <template v-if="openVersion.canApprove">
              <button type="button" class="fx-btn fx-btn--sm" :disabled="busy" @click="openDecision('reject')"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Reject') }}</button>
              <button type="button" class="fx-btn fx-btn--teal fx-btn--sm" :disabled="busy" @click="openDecision('approve')"><span class="fa fa-check" aria-hidden="true"></span>{{ tr('Approve') }}</button>
            </template>
          </template>
        </div>
        <p v-if="openVersion?.approveBlockedReason" class="c3-muted lt-gap0">{{ tr(openVersion.approveBlockedReason) }}</p>

        <article v-if="version" class="lt-version">
          <header v-if="editable || version.statusCode !== 'APPROVED'" class="lt-version-head">
            <h3><span v-if="version.statusCode !== 'APPROVED'" class="fa fa-pencil-square-o lt-edit-ic" aria-hidden="true"></span>{{ tr(version.statusCode === 'APPROVED' ? 'Consumer finance terms' : version.statusCode === 'PENDING' ? 'New version (waiting for approval)' : 'New version (needs approval)') }}
              <span v-if="version.isInForce" class="fx-chip fx-chip--ok">{{ tr('In force') }}</span></h3>
            <small v-if="!editable && version.decidedBy" class="c3-muted">{{ tr('Last change approved by') }} {{ version.decidedBy }} {{ formatDateTime(version.decidedAt) }}</small>
          </header>

          <!-- view (Ahmed, 20 Dec 2026, Preview 53): the values as text in four coloured cards, nothing looks like a box to type in -->
          <div v-if="!editable" class="ltv">
            <section class="cfl-box">
              <h3>{{ tr('Repayment and schedule') }}</h3>
              <table class="cfl-rows"><tbody>
                <tr><td class="cfl-l">{{ tr('Repay every') }}</td><td class="cfl-v">{{ every.n }} {{ tr(label(data.options.frequencies, every.unit)).toLowerCase() }}</td></tr>
                <tr><td class="cfl-l">{{ tr('Schedule type') }}</td><td class="cfl-v">{{ tr(label(data.options.interestMethods, form.interestMethodCode)) }}</td></tr>
                <tr><td class="cfl-l">{{ tr('Yearly rate') }}</td><td class="cfl-v">{{ form.annualRatePct }}%</td></tr>
                <tr><td class="cfl-l">{{ tr('Day count') }}</td><td class="cfl-v">{{ tr(label(data.options.dayCounts, form.dayCountCode)) }}</td></tr>
                <tr><td class="cfl-l">{{ tr('Amount and term') }}</td><td class="cfl-v">{{ tr('No limits: set on each finance') }}</td></tr>
              </tbody></table>
            </section>
            <section class="cfl-box t-amber">
              <h3>{{ tr('Payment order and insurance') }}</h3>
              <table class="cfl-rows"><tbody>
                <tr><td class="cfl-l">{{ tr('A payment goes to') }}</td><td class="cfl-v"><span class="ltv-order">
                  <span v-for="(part, i) in form.paymentOrder" :key="part" class="ltv-o"><i>{{ i + 1 }}</i>{{ tr(label(data.options.paymentParts, part)) }}</span></span></td></tr>
                <tr><td class="cfl-l">{{ tr('Life and disability insurance') }}</td><td class="cfl-v"><span class="ltv-b">{{ tr(form.isInsuranceRequired ? 'Required' : 'Not required') }}</span></td></tr>
                <tr><td class="cfl-l">{{ tr('Commercial papers') }}</td><td class="cfl-v"><span class="ltv-b">{{ tr(form.isPapersRequired ? 'Required' : 'Not required') }}</span>
                  <template v-if="form.isPapersRequired"> · {{ tr(label(data.options.paperTypes, form.paperTypeCode)) }}, {{ tr(label(data.options.paperCounts, form.paperCountCode)).toLowerCase() }}
                    · {{ tr('checked at') }} {{ tr(label(data.options.paperSteps, form.papersCheckStepCode)) }}
                    <template v-if="form.isPaperReturnOnPayment"> · {{ tr('handed back when paid') }}</template>
                    <template v-if="form.isPaperReturnAtClearance"> · {{ tr('all handed back at clearance') }}</template></template></td></tr>
              </tbody></table>
            </section>
            <section class="cfl-box t-brown">
              <h3>{{ tr('Late fee') }}</h3>
              <table class="cfl-rows"><tbody>
                <tr><td class="cfl-l">{{ tr('Late fee type') }}</td><td class="cfl-v">{{ tr(label(data.options.lateFeeTypes, form.lateFeeTypeCode)) }}</td></tr>
                <tr v-if="form.lateFeeTypeCode === 'FLAT'"><td class="cfl-l">{{ tr('Fee per late instalment') }}</td><td class="cfl-v">{{ form.lateFeeFlatAmount }} {{ tr('EGP') }}</td></tr>
                <template v-if="form.lateFeeTypeCode === 'PCT_ONCE' || form.lateFeeTypeCode === 'PCT_DAILY'">
                  <tr><td class="cfl-l">{{ tr(form.lateFeeTypeCode === 'PCT_DAILY' ? 'Yearly rate' : 'Rate') }}</td><td class="cfl-v">{{ form.lateFeeRatePct }}%</td></tr>
                  <tr><td class="cfl-l">{{ tr('Calculated on') }}</td><td class="cfl-v">{{ tr(label(data.options.lateFeeBases, form.lateFeeBaseCode ?? '')) }}</td></tr>
                </template>
                <tr v-if="form.lateFeeTypeCode !== 'NONE'"><td class="cfl-l">{{ tr('Grace days') }}</td><td class="cfl-v">{{ form.lateFeeGraceDays }} · {{ tr('no fee within them; after them, from day 1 · no cap') }}</td></tr>
              </tbody></table>
            </section>
            <section class="cfl-box t-teal">
              <h3>{{ tr('Pay and reschedule, and Pay off') }}</h3>
              <table class="cfl-rows"><tbody>
                <tr><td class="cfl-l">{{ tr('Pay and reschedule') }}</td><td class="cfl-v"><span class="ltv-b">{{ tr(form.isPrepaymentAllowed ? 'Allowed' : 'Not allowed') }}</span>
                  <template v-if="form.isPrepaymentAllowed"> · {{ tr('fee') }} {{ form.prepaymentFeePct ?? 0 }}%</template></td></tr>
                <tr><td class="cfl-l">{{ tr('Early settlement fee') }}</td><td class="cfl-v">{{ form.earlySettlementFeePct ?? 0 }}%</td></tr>
                <tr><td class="cfl-l">{{ tr('Early payment window') }}</td><td class="cfl-v">{{ windowPart.n ? `${windowPart.n} ${tr(label(data.options.windowUnits, windowPart.unit)).toLowerCase()}` : '—' }} · {{ tr('before maturity, no fee inside it') }}</td></tr>
                <tr><td class="cfl-l">{{ tr('Repossessed goods sold for more than due') }}</td><td class="cfl-v">{{ tr(form.resaleSurplusCode === 'INCOME' ? 'Keep the surplus as our income' : 'Return the surplus to the customer') }}</td></tr>
              </tbody></table>
            </section>
          </div>

          <!-- edit: four headed cards (Ahmed, 15 Dec 2026, Preview 4) in the form style and the same colours; every label has a hover help -->
          <fieldset v-else class="lt-form fx fs2" :disabled="busy">
            <div class="lt-cards">
              <section class="lt-card ">
                <header class="lt-ch"><span class="lt-ic fa fa-calendar" aria-hidden="true"></span><h4>{{ tr('Repayment & schedule') }}</h4></header>
                <div class="lt-cb">
                  <label class="fc-field" :class="bad('repaymentFrequencyCode')"><span :title="help('Repay every')">{{ tr('Repay every') }}<b> *</b></span>
                    <span class="lt-pair">
                      <input v-model.number="every.n" type="number" min="1" max="99" class="fx-search" :aria-label="tr('Number')">
                      <select v-model="every.unit" class="fx-select" :aria-label="tr('Unit')"><option v-for="o in data.options.frequencies" :key="o.value" :value="o.value">{{ tr(o.label) }}</option></select>
                    </span>
                  </label>
                  <div class="fc-field lt-rel" :class="bad('interestMethodCode')">
                    <span><span :title="help('Schedule type')">{{ tr('Schedule type') }}</span><b> *</b>
                      <button type="button" class="lt-help fa fa-question" :aria-label="tr('Sample schedule')" :title="tr('Sample schedule')" :aria-expanded="sampleOpen" @click="sampleOpen = !sampleOpen"></button></span>
                    <select v-model="form.interestMethodCode" class="fx-select" :aria-label="tr('Schedule type')"><option v-for="o in data.options.interestMethods" :key="o.value" :value="o.value">{{ tr(o.label) }}</option></select>
                    <!-- a sample schedule of the type: 10,000 over 6 months at the yearly rate -->
                    <div v-if="sampleOpen" class="lt-pop" role="dialog" :aria-label="tr('Sample schedule')">
                      <button type="button" class="lt-x fa fa-times" :aria-label="tr('Close')" @click="sampleOpen = false"></button>
                      <h5>{{ tr(SCHEDULE_TYPES[sampleType] ?? sampleType) }}</h5>
                      <small>{{ tr('Sample: 10,000 over 6 months at') }} {{ sampleRate }}% {{ tr('a year.') }} {{ tr(SAMPLE_TEXT[sampleType] ?? '') }}</small>
                      <div class="lt-tabs">
                        <button v-for="(t, k) in SCHEDULE_TYPES" :key="k" type="button" :class="{ on: k === sampleType }" @click="sampleType = k">{{ tr(t) }}</button>
                      </div>
                      <table>
                        <thead><tr><th>#</th><th>{{ tr('Principal') }}</th><th>{{ tr('Interest') }}</th><th>{{ tr('Instalment') }}</th><th></th></tr></thead>
                        <tbody>
                          <tr v-for="l in sample" :key="l.no"><td>{{ l.no }}</td><td>{{ amt(l.principal) }}</td><td>{{ amt(l.interest) }}</td><td><b>{{ amt(l.principal + l.interest) }}</b></td>
                            <td><span class="lt-bar" :style="{ width: `${(120 * (l.principal + l.interest)) / sampleMax}px` }"><i class="p" :style="{ flex: l.principal }"></i><i class="i" :style="{ flex: l.interest }"></i></span></td></tr>
                        </tbody>
                      </table>
                      <div class="lt-leg"><span><i class="p"></i>{{ tr('Principal') }}</span><span><i class="i"></i>{{ tr('Interest') }}</span></div>
                    </div>
                  </div>
                  <label class="fc-field" :class="bad('annualRatePct')"><span :title="help('Yearly rate')">{{ tr('Yearly rate') }} (%)<b> *</b></span><input v-model.number="form.annualRatePct" type="number" min="0" max="100" step="any" class="fx-search"></label>
                  <label class="fc-field" :class="bad('dayCountCode')"><span :title="help('Day count')">{{ tr('Day count') }}<b> *</b></span>
                    <select v-model="form.dayCountCode" class="fx-select"><option v-for="o in data.options.dayCounts" :key="o.value" :value="o.value">{{ tr(o.label) }}</option></select>
                  </label>
                  <p class="c3-muted lt-full">{{ tr('No amount or term limits: set on each finance.') }}</p>
                </div>
              </section>

              <section class="lt-card t-amber">
                <header class="lt-ch"><span class="lt-ic fa fa-list-ol" aria-hidden="true"></span><h4>{{ tr('Payment order & insurance') }}</h4></header>
                <div class="lt-cb">
                  <ol class="lt-order lt-full" :class="bad('paymentOrder')" :title="help('Payment order')">
                    <li v-for="(part, i) in form.paymentOrder" :key="part">
                      <span class="lt-n">{{ i + 1 }}</span><span>{{ tr(label(data.options.paymentParts, part)) }}</span>
                      <span v-if="editable" class="lt-move">
                        <button type="button" class="fx-btn fx-btn--sm" :disabled="i === 0" :aria-label="tr('Move up')" @click="move(i, -1)"><span class="fa fa-arrow-up" aria-hidden="true"></span></button>
                        <button type="button" class="fx-btn fx-btn--sm" :disabled="i === form.paymentOrder.length - 1" :aria-label="tr('Move down')" @click="move(i, 1)"><span class="fa fa-arrow-down" aria-hidden="true"></span></button>
                      </span>
                    </li>
                  </ol>
                  <label class="fc-field lt-check lt-full"><input v-model="form.isInsuranceRequired" type="checkbox"><span :title="help('Life and disability insurance required')">{{ tr('Life and disability insurance required') }}</span></label>
                  <!-- commercial papers (Decree 869/2021 Cl 4.5; 21 Dec 2026) -->
                  <label class="fc-field lt-check lt-full"><input v-model="form.isPapersRequired" type="checkbox"><span>{{ tr('Commercial papers required') }}</span></label>
                  <template v-if="form.isPapersRequired">
                    <label class="fc-field" :class="bad('paperTypeCode')"><span>{{ tr('Paper type') }}</span>
                      <select v-model="form.paperTypeCode" class="fx-select"><option v-for="o in data.options.paperTypes" :key="o.value" :value="o.value">{{ tr(o.label) }}</option></select></label>
                    <label class="fc-field" :class="bad('paperCountCode')"><span>{{ tr('How many') }}</span>
                      <select v-model="form.paperCountCode" class="fx-select"><option v-for="o in data.options.paperCounts" :key="o.value" :value="o.value">{{ tr(o.label) }}</option></select></label>
                    <label class="fc-field lt-full" :class="bad('papersCheckStepCode')"><span>{{ tr('Checked at') }}</span>
                      <select v-model="form.papersCheckStepCode" class="fx-select"><option v-for="o in data.options.paperSteps" :key="o.value" :value="o.value">{{ tr(o.label) }}</option></select></label>
                    <label class="fc-field lt-check"><input v-model="form.isPaperReturnOnPayment" type="checkbox"><span>{{ tr('Hand back when the instalment is paid') }}</span></label>
                    <label class="fc-field lt-check"><input v-model="form.isPaperReturnAtClearance" type="checkbox"><span>{{ tr('Hand back all at final clearance') }}</span></label>
                  </template>
                </div>
              </section>

              <section class="lt-card t-brown">
                <header class="lt-ch"><span class="lt-ic fa fa-clock-o" aria-hidden="true"></span><h4>{{ tr('Late fee') }}</h4></header>
                <div class="lt-cb">
                  <label class="fc-field" :class="bad('lateFeeTypeCode')"><span :title="help('Late fee type')">{{ tr('Late fee type') }}<b> *</b></span>
                    <select v-model="form.lateFeeTypeCode" class="fx-select"><option v-for="o in data.options.lateFeeTypes" :key="o.value" :value="o.value">{{ tr(o.label) }}</option></select>
                  </label>
                  <label v-if="form.lateFeeTypeCode !== 'NONE'" class="fc-field" :class="bad('lateFeeGraceDays')"><span :title="help('Grace days')">{{ tr('Grace days') }}<b> *</b></span><input v-model.number="form.lateFeeGraceDays" type="number" min="0" max="90" class="fx-search"></label>
                  <label v-if="form.lateFeeTypeCode === 'FLAT'" class="fc-field" :class="bad('lateFeeFlatAmount')"><span :title="help('Fee per late instalment')">{{ tr('Fee per late instalment') }} ({{ tr('EGP') }})<b> *</b></span><input v-model.number="form.lateFeeFlatAmount" type="number" min="0" step="any" class="fx-search"></label>
                  <template v-if="form.lateFeeTypeCode === 'PCT_ONCE' || form.lateFeeTypeCode === 'PCT_DAILY'">
                    <label class="fc-field" :class="bad('lateFeeRatePct')"><span :title="help(form.lateFeeTypeCode === 'PCT_DAILY' ? 'Late fee yearly rate' : 'Late fee rate')">{{ tr(form.lateFeeTypeCode === 'PCT_DAILY' ? 'Yearly rate' : 'Rate') }} (%)<b> *</b></span><input v-model.number="form.lateFeeRatePct" type="number" min="0" max="100" step="any" class="fx-search"></label>
                    <label class="fc-field" :class="bad('lateFeeBaseCode')"><span :title="help('Calculated on')">{{ tr('Calculated on') }}<b> *</b></span>
                      <select v-model="form.lateFeeBaseCode" class="fx-select"><option v-for="o in data.options.lateFeeBases" :key="o.value" :value="o.value">{{ tr(o.label) }}</option></select>
                    </label>
                  </template>
                  <p class="c3-muted lt-full">{{ tr('No fee within the grace days; after them, charged from day 1. No cap.') }}</p>
                </div>
              </section>

              <section class="lt-card t-teal">
                <header class="lt-ch"><span class="lt-ic fa fa-refresh" aria-hidden="true"></span><h4>{{ tr('Pay & reschedule and Pay off') }}</h4></header>
                <div class="lt-cb">
                  <label class="fc-field lt-check lt-full"><input v-model="form.isPrepaymentAllowed" type="checkbox"><span :title="help('Pay & reschedule allowed')">{{ tr('Pay & reschedule allowed') }}</span></label>
                  <label v-if="form.isPrepaymentAllowed" class="fc-field" :class="bad('prepaymentFeePct')"><span :title="help('Pay & reschedule fee')">{{ tr('Pay & reschedule fee') }} (%)</span><input v-model.number="form.prepaymentFeePct" type="number" min="0" max="100" step="any" class="fx-search"></label>
                  <label class="fc-field" :class="bad('earlySettlementFeePct')"><span :title="help('Early settlement fee')">{{ tr('Early settlement fee') }} (%)</span><input v-model.number="form.earlySettlementFeePct" type="number" min="0" max="100" step="any" class="fx-search"></label>
                  <label class="fc-field lt-full" :class="bad('earlyPaymentWindow')"><span :title="help('Early payment window')">{{ tr('Early payment window') }}</span>
                    <span class="lt-pair lt-half">
                      <input v-model.number="windowPart.n" type="number" min="0" max="999" class="fx-search" :aria-label="tr('Number')">
                      <select v-model="windowPart.unit" class="fx-select" :aria-label="tr('Unit')"><option v-for="o in data.options.windowUnits" :key="o.value" :value="o.value">{{ tr(o.label) }}</option></select>
                    </span>
                  </label>
                  <p class="c3-muted lt-full">{{ tr('Before maturity: inside it, no fee.') }}</p>
                  <label class="fc-field lt-full"><span :title="help('Resale surplus')">{{ tr('Repossessed goods sold for more than owed') }}</span>
                    <select v-model="form.resaleSurplusCode" class="fx-select"><option value="CUSTOMER">{{ tr('Return the surplus to the customer') }}</option>
                      <option value="INCOME">{{ tr('Keep the surplus as our income') }}</option></select></label>
                </div>
              </section>
            </div>

            <label v-if="editable" class="fc-field lt-reason" :class="bad('changeReason')"><span :title="help('What this change is and why')">{{ tr('What this change is and why') }}<b> *</b></span><input v-model="form.changeReason" class="fx-search" maxlength="1000"></label>
          </fieldset>

          <footer v-if="editable" class="lt-actions">
            <button type="button" class="fx-btn" :disabled="busy" @click="discard"><span class="fa fa-trash" aria-hidden="true"></span>{{ tr('Discard change') }}</button>
            <button type="button" class="fx-btn" :disabled="busy" @click="save(false)"><span class="fa fa-save" aria-hidden="true"></span>{{ tr('Save') }}</button>
            <button type="button" class="fx-btn fx-btn--primary" :disabled="busy" @click="save(true)"><span class="fa fa-paper-plane" aria-hidden="true"></span>{{ tr('Save and send for approval') }}</button>
          </footer>
        </article>
      </section>

    </div>

    <!-- every approved change: field, old and new value, who asked and who approved -->
    <Crm360Dialog v-model:visible="showAudit" :title="tr('Audit trail')" :subtitle="product?.productNameEn ?? ''" icon="fa-history" :width="1000">
        <div class="fx-table-wrap">
          <table class="fx-table">
            <thead><tr><th>{{ tr('When') }}</th><th>{{ tr('Field') }}</th><th>{{ tr('Old') }} → {{ tr('New') }}</th><th>{{ tr('Why') }}</th><th>{{ tr('Asked by') }}</th><th>{{ tr('Approved by') }}</th></tr></thead>
            <tbody>
              <tr v-for="(a, i) in audit" :key="i">
                <td>{{ formatDateTime(a.at) }}</td><td>{{ tr(a.field) }}</td><td><b>{{ a.oldValue }}</b> → <b>{{ a.newValue }}</b></td>
                <td>{{ a.reason || '—' }}</td><td>{{ a.askedBy || '—' }}</td><td>{{ a.approvedBy || '—' }}</td>
              </tr>
            </tbody>
          </table>
          <div v-if="!audit.length" class="fx-empty"><span class="fa fa-history" aria-hidden="true"></span>{{ tr('No changes yet.') }}</div>
        </div>
      <template #footer>
        <button type="button" class="fx-btn" @click="showAudit = false"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Close') }}</button>
      </template>
    </Crm360Dialog>

    <Crm360Dialog v-model:visible="deciding" :title="tr(decision === 'approve' ? 'Approve change' : 'Reject change')" :subtitle="product?.productNameEn ?? ''"
                  :icon="decision === 'approve' ? 'fa-check-circle' : 'fa-times-circle'" :busy="busy" :width="520">
      <p v-if="decision === 'approve'" class="c3-note"><span class="fa fa-info-circle" aria-hidden="true"></span>{{ tr('Once approved, new finances take these terms; finances already created keep theirs.') }}</p>
      <label class="fc-field" :class="bad('notes')"><span>{{ tr(decision === 'approve' ? 'Notes' : 'Reason') }}<b v-if="decision === 'reject'"> *</b></span><input v-model="notes" class="fx-search" maxlength="1000"></label>
      <template #footer>
        <button type="button" class="fx-btn" :disabled="busy" @click="deciding = false"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Cancel') }}</button>
        <button type="button" class="fx-btn" :class="decision === 'approve' ? 'fx-btn--teal' : 'fx-btn--primary'" :disabled="busy" @click="decide">
          <span class="fa" :class="busy ? 'fa-spinner fa-spin' : decision === 'approve' ? 'fa-check' : 'fa-times'" aria-hidden="true"></span>{{ tr(decision === 'approve' ? 'Approve' : 'Reject') }}
        </button>
      </template>
    </Crm360Dialog>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import { computed, onMounted, reactive, ref, watch } from 'vue'
import { SCHEDULE_TYPES, joinCode, splitCode } from '@/modules/lnd/frequency'
import { ApiError } from '@/shared/api/http'
import { getUser } from '@/shared/auth/session'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { formatDateTime } from '@/shared/format/datetime'
import '@/modules/lnd/components/cf-layout.css'
import '@/shared/styles/form-style.css'
import { tr } from '@/shared/layout/language'
import Crm360Dialog from '@/modules/crm/components/Crm360Dialog.vue'
import { lendingProductsApi, type LendingProductsPage, type LendingVersion, type LendingVersionSave, type Option } from '../api/lendingProducts.api'

const LINES: Record<string, string> = { CONSUMER_FINANCE: 'Consumer Finance' }
// back to the product's business line
const lineLink = computed(() => (product.value ? { name: 'adm-products-line', params: { line: product.value.businessLineCode } } : { name: 'adm-products' }))
const me = (getUser()?.userName ?? '').toLowerCase()

const props = defineProps<{ lendingProductId: number }>()
const data = ref<LendingProductsPage | null>(null)
const loading = ref(false)
const busy = ref(false)
const productId = ref<number | null>(null)
const versionId = ref<number | null>(null)
const errors = ref<Record<string, string[]>>({})
const bad = (f: string) => ({ 'c3-bad': !!errors.value[f] })

const product = computed(() => data.value?.products.find((p) => p.productId === productId.value) ?? null)
const version = computed(() => product.value?.versions.find((v) => v.productVersionId === versionId.value) ?? null)
const openVersion = computed(() => product.value?.versions.find((v) => v.statusCode === 'DRAFT' || v.statusCode === 'PENDING') ?? null)
const editable = computed(() => !!data.value?.canEdit && version.value?.statusCode === 'DRAFT')
const mine = computed(() => !!me && (openVersion.value?.requestedBy ?? '').toLowerCase() === me)
const label = (list: Option[], value: string) => list.find((o) => o.value === value)?.label ?? value
/** The audit trail: each approved change's fields, newest first. */
const audit = computed(() => (product.value?.versions ?? []).filter((v) => v.statusCode === 'APPROVED')
  .flatMap((v) => v.changes.map((c) => ({ ...c, at: v.decidedAt ?? v.requestedAt, reason: v.changeReason, askedBy: v.requestedBy ?? v.createdBy, approvedBy: v.decidedBy }))))

const form = reactive<Omit<LendingVersionSave, 'rowVersion'>>({
  repaymentFrequencyCode: '1_MONTH',
  interestMethodCode: 'DECLINING', annualRatePct: null, dayCountCode: 'ACT_365', lateFeeGraceDays: null, lateFeeTypeCode: 'NONE', lateFeeRatePct: null,
  lateFeeFlatAmount: null, lateFeeBaseCode: 'OVERDUE_INSTALMENT', paymentOrder: [], isInsuranceRequired: false, isPrepaymentAllowed: true,
  prepaymentRecalcCode: 'REDUCE_INSTALMENT', prepaymentFeePct: 0, earlySettlementFeePct: 0, earlyPaymentWindow: null, resaleSurplusCode: 'CUSTOMER',
  isPapersRequired: false, paperTypeCode: 'CHEQUE', paperCountCode: 'PER_INSTALMENT', papersCheckStepCode: 'CF_DELIVERY', isPaperReturnOnPayment: true,
  isPaperReturnAtClearance: true, changeReason: null
})
// "repay every N unit" and the early payment window, kept as N_UNIT in the form (15 Dec 2026)
const every = reactive({ n: 1 as number | null, unit: 'MONTH' })
const windowPart = reactive({ n: null as number | null, unit: 'MONTH' })
watch(every, () => { form.repaymentFrequencyCode = joinCode(every.n, every.unit) })
watch(windowPart, () => { form.earlyPaymentWindow = joinCode(windowPart.n, windowPart.unit) || null })

// hover help on every label (15 Dec 2026)
const HELP: Record<string, string> = {
  'Resale surplus': 'Repossessed goods sold for more than the finance owed: the surplus goes to the customer\'s account, or to our income. The default of each sale; the sale can change it.',
  'Repay every': 'How often the customer pays: every N weeks, months or years.',
  'Schedule type': 'How each instalment splits into principal and interest. Click ? for a sample.',
  'Yearly rate': 'The contract interest rate a year. A finance keeps the rate it was opened with.',
  'Day count': 'The days in a year used to work out daily interest: 365 or 360.',
  'Payment order': 'A payment clears the oldest instalment first, in this order within it.',
  'Life and disability insurance required': 'Every finance of this product must have life and disability cover.',
  'Late fee type': 'How the late fee is worked out: a fixed amount or a percentage once, or a yearly rate accrued every day late.',
  'Grace days': 'Days after the due date with no fee. Once they pass, the fee counts from day 1.',
  'Fee per late instalment': 'The amount charged once on each late instalment.',
  'Late fee rate': 'The percentage charged once on each late instalment.',
  'Late fee yearly rate': 'The yearly rate charged for each day the bill is late.',
  'Calculated on': 'What the late fee percentage applies to: the whole bill, its unpaid part, or its unpaid principal.',
  'Pay & reschedule allowed': 'The customer may pay extra to reduce the principal and start a new schedule.',
  'Pay & reschedule fee': 'Percentage of the extra principal paid; none inside the early payment window.',
  'Early settlement fee': 'Percentage of the principal left, charged on Pay off; none inside the early payment window.',
  'Early payment window': 'A period before maturity: payments inside it are not early, so no fee is charged.',
  'What this change is and why': 'Shown to the approver and kept in the audit trail.',
}
const help = (k: string) => tr(HELP[k] ?? '')

// the sample schedule behind the ? of Schedule type: 10,000 over 6 months at the yearly rate entered (22% when empty)
const SAMPLE_TEXT: Record<string, string> = {
  DECLINING: 'The instalment stays the same; interest falls as the principal is paid.',
  FLAT: 'The same principal and the same interest every time; interest is on the original amount.',
  EQUAL_PRINCIPAL: 'The same principal every time; interest is on the balance, so the instalment falls.',
}
const sampleOpen = ref(false)
const sampleType = ref('DECLINING')
const sampleRate = computed(() => (form.annualRatePct && form.annualRatePct > 0 ? form.annualRatePct : 22))
const r2 = (x: number) => Math.round(x * 100) / 100
const sample = computed(() => {
  const amount = 10000
  const n = 6
  const rate = sampleRate.value / 100
  const r = rate / 12
  const out: { no: number; principal: number; interest: number }[] = []
  let balance = amount
  for (let k = 1; k <= n; k++) {
    const last = k === n
    let principal: number
    let interest: number
    if (sampleType.value === 'FLAT') {
      principal = last ? balance : r2(amount / n)
      interest = r2((amount * rate * n) / 12 / n)
    } else if (sampleType.value === 'EQUAL_PRINCIPAL') {
      interest = r2(balance * r)
      principal = last ? balance : r2(amount / n)
    } else {
      const pay = r === 0 ? amount / n : (amount * r) / (1 - Math.pow(1 + r, -n))
      interest = r2(balance * r)
      principal = last ? balance : r2(pay - interest)
    }
    out.push({ no: k, principal: r2(principal), interest })
    balance = r2(balance - principal)
  }
  return out
})
const sampleMax = computed(() => Math.max(...sample.value.map((l) => l.principal + l.interest)))
const amt = (x: number) => x.toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
watch(() => form.interestMethodCode, (v) => { sampleType.value = v || 'DECLINING' }, { immediate: true })

function fill(v: LendingVersion | null) {
  errors.value = {}
  if (!v) return
  Object.assign(form, {
    repaymentFrequencyCode: v.repaymentFrequencyCode, interestMethodCode: v.interestMethodCode, annualRatePct: v.annualRatePct, dayCountCode: v.dayCountCode,
    lateFeeGraceDays: v.lateFeeGraceDays, lateFeeTypeCode: v.lateFeeTypeCode, lateFeeRatePct: v.lateFeeRatePct, lateFeeFlatAmount: v.lateFeeFlatAmount,
    lateFeeBaseCode: v.lateFeeBaseCode, paymentOrder: [...v.paymentOrder], isInsuranceRequired: v.isInsuranceRequired,
    isPrepaymentAllowed: v.isPrepaymentAllowed, prepaymentRecalcCode: v.prepaymentRecalcCode, prepaymentFeePct: v.prepaymentFeePct,
    earlySettlementFeePct: v.earlySettlementFeePct, earlyPaymentWindow: v.earlyPaymentWindow, resaleSurplusCode: v.resaleSurplusCode ?? 'CUSTOMER',
    isPapersRequired: v.isPapersRequired, paperTypeCode: v.paperTypeCode, paperCountCode: v.paperCountCode, papersCheckStepCode: v.papersCheckStepCode,
    isPaperReturnOnPayment: v.isPaperReturnOnPayment, isPaperReturnAtClearance: v.isPaperReturnAtClearance,
    changeReason: v.changeReason
  })
  Object.assign(every, splitCode(v.repaymentFrequencyCode, 'MONTH'))
  Object.assign(windowPart, splitCode(v.earlyPaymentWindow, 'MONTH'))
}

/** The terms shown when a product opens: the change in preparation, else the terms in force, else the latest. */
function selectProduct(id: number) {
  productId.value = id
  const p = data.value?.products.find((x) => x.productId === id)
  const v = p?.versions.find((x) => x.statusCode === 'DRAFT' || x.statusCode === 'PENDING') ?? p?.versions.find((x) => x.isInForce) ?? p?.versions[0] ?? null
  versionId.value = v?.productVersionId ?? null
  fill(v)
}
function move(i: number, by: number) {
  const list = form.paymentOrder
  const j = i + by
  if (j < 0 || j >= list.length) return
  const a = list[i]!
  list[i] = list[j]!
  list[j] = a
}

async function run(action: () => Promise<LendingProductsPage>, done: string, after?: () => void) {
  busy.value = true
  try {
    data.value = await action()
    after?.()
    showSuccess(tr(done))
    return true
  } catch (err) {
    if (err instanceof ApiError && err.problem?.errors) {
      errors.value = err.problem.errors
      showError(Object.values(err.problem.errors).flat().map((m) => tr(m)).join('\n'))
    } else showError(err instanceof Error ? err.message : String(err))
    return false
  } finally {
    busy.value = false
  }
}
/** After a change the same product stays open, on the version in preparation if there is one. */
function reopen() {
  if (productId.value !== null) selectProduct(productId.value)
}

const createDraft = () => run(() => lendingProductsApi.createDraft(productId.value!), 'Change the terms below, then send them for approval.', reopen)
async function save(send: boolean) {
  const v = version.value!
  const ok = await run(() => lendingProductsApi.save(v.productVersionId, { ...form, rowVersion: v.rowVersion }), 'Change saved.', reopen)
  if (ok && send) await run(() => lendingProductsApi.submit(v.productVersionId), 'Change sent for approval. Another admin must approve it.', reopen)
}
const discard = () => run(() => lendingProductsApi.discard(version.value!.productVersionId), 'Change discarded.', reopen)
const takeBack = () => run(() => lendingProductsApi.takeBack(openVersion.value!.productVersionId), 'Change taken back.', reopen)

const deciding = ref(false)
const showAudit = ref(false)
const decision = ref<'approve' | 'reject'>('approve')
const notes = ref('')
function openDecision(d: 'approve' | 'reject') {
  decision.value = d
  notes.value = ''
  errors.value = {}
  deciding.value = true
}
const decide = () => {
  const id = openVersion.value!.productVersionId
  return decision.value === 'approve'
    ? run(() => lendingProductsApi.approve(id, notes.value || null), 'Change approved: new finances take these terms.', () => { deciding.value = false; reopen() })
    : run(() => lendingProductsApi.reject(id, notes.value), 'Change rejected.', () => { deciding.value = false; reopen() })
}

async function load() {
  loading.value = true
  try {
    data.value = await lendingProductsApi.get()
    if (data.value.products.some((p) => p.productId === props.lendingProductId)) selectProduct(props.lendingProductId)
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  } finally {
    loading.value = false
  }
}
onMounted(load)
</script>

<style scoped>
@import '@/modules/crm/components/crm360.css';
.lt-layout { display: block; }
.lt-products { display: flex; flex-direction: column; gap: 8px; padding: 12px; }
.lt-product { display: flex; flex-direction: column; align-items: flex-start; gap: 4px; padding: 10px 12px; border: 1px solid var(--fin-line); border-radius: var(--fin-radius-sm);
  background: transparent; text-align: start; cursor: pointer; color: var(--fin-ink); }
.lt-product small { color: var(--fin-muted); }
.lt-product--on { border-color: var(--fin-teal, #0f766e); background: var(--fin-teal-50); }
.lt-main { display: flex; flex-direction: column; gap: 16px; padding: 0; background: none; border: 0; box-shadow: none; }
.lt-hbar { flex: none; overflow: visible; display: flex; align-items: center; flex-wrap: wrap; gap: 12px 16px; padding: 14px 20px; border-radius: 10px; background: #2b4c7e; color: #fff; }
.lt-hbar-ic { display: grid; place-items: center; width: 44px; height: 44px; border-radius: 10px; background: rgba(255, 255, 255, .16); font-size: 20px; }
.lt-hbar-t h1 { display: flex; align-items: center; gap: 10px; margin: 0; font-size: 22px; font-weight: 600; color: #fff; }
.lt-hbar-t small { display: block; margin-top: 2px; color: #c9d6e8; font-size: 13px; }
.lt-force { display: inline-flex; align-items: center; gap: 5px; padding: 3px 10px; border-radius: 12px; background: #fff; color: #2b4c7e; font-size: 12.5px; font-weight: 600; }
.lt-force .fa { font-size: 8px; }
.lt-hbar-sp { flex: 1; }
.lt-bb { display: inline-flex; align-items: center; gap: 7px; padding: 8px 14px; border: 1px solid rgba(255, 255, 255, .55); border-radius: 8px; background: transparent; color: #fff; font: inherit; font-size: 14px; text-decoration: none; cursor: pointer; }
.lt-bb:hover { background: rgba(255, 255, 255, .1); }
.lt-bb.pri { background: #e87722; border-color: #e87722; font-weight: 500; }
.lt-bb.pri:hover { background: #d0661a; }
.ltv { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 16px; align-items: stretch; }
.ltv .cfl-rows td.cfl-l { width: 42%; }
.ltv .cfl-rows td.cfl-v { font-weight: 500; }
.ltv-order { display: flex; flex-wrap: wrap; gap: 6px; }
.ltv-o { display: inline-flex; align-items: center; gap: 6px; padding: 3px 10px; border-radius: 14px; background: #fbefdc; border: 1px solid #efcf9c; color: #8a5a0c; font-size: 13.5px; }
.ltv-o i { display: inline-grid; place-items: center; width: 18px; height: 18px; border-radius: 50%; background: #c27a12; color: #fff; font-size: 11px; font-style: normal; }
.ltv-b { display: inline-block; padding: 2px 10px; border-radius: 12px; background: #e6edf7; border: 1px solid #b9c8dc; color: #2b4c7e; font-size: 13px; font-weight: 500; }
@media (max-width: 1000px) { .ltv { grid-template-columns: 1fr; } }
.lt-main-head { display: flex; justify-content: space-between; align-items: flex-start; gap: 12px; }
.lt-main-head h2 { margin: 0 0 2px; font-size: 18px; }
.lt-ban { display: flex; flex-wrap: wrap; align-items: center; gap: 10px; padding: 10px 14px; border: 1px solid var(--fin-line); border-radius: 10px; background: var(--fin-teal-50); }
.lt-ban--wait { border-color: #f1d58a; background: #fff8e6; }
.lt-ban-txt { flex: 1; min-width: 0; font-size: 13px; }
.lt-gap0 { margin: 0; }
.lt-note { margin: 6px 0 0; }
.lt-head-btns { display: flex; flex-wrap: wrap; gap: 8px; align-items: center; }
.lt-cnt { padding: 0 7px; border-radius: 999px; background: #eef1f3; font-size: 11.5px; }
.lt-h3 { margin: 0; font-size: 15px; color: var(--fin-teal-700); }
.lt-version { display: flex; flex-direction: column; gap: 12px; }
.lt-version-head h3 { margin: 0 0 2px; font-size: 16px; display: flex; gap: 8px; align-items: center; }
.lt-form { border: 0; padding: 0; margin: 0; display: flex; flex-direction: column; gap: 14px; min-width: 0; }
.lt-check { flex-direction: row; align-items: center; gap: 8px; }
.lt-order { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: 6px; }
.lt-order li { display: flex; align-items: center; gap: 10px; border: 1px solid #e1e7ec; border-radius: 8px; padding: 5px 10px; font-size: 14px; }
.lt-cards { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 14px; }
.lt-card { border: 1px solid #8ea4c2; border-radius: 9px; background: #fff; min-width: 0; overflow: hidden; }
.lt-ch { display: flex; align-items: center; gap: 10px; padding: 10px 14px; border-bottom: 1px solid #b9c8dc; background: #e6edf7; }
.lt-ch h4 { margin: 0; font-size: 15px; font-weight: 600; color: #2b4c7e; }
.lt-ic { display: none; }
.lt-card.t-amber { border-color: #d9aa63; } .lt-card.t-amber .lt-ch { background: #fbefdc; border-color: #efcf9c; } .lt-card.t-amber .lt-ch h4 { color: #8a5a0c; }
.lt-card.t-brown { border-color: #c49a6c; } .lt-card.t-brown .lt-ch { background: #f5e9dc; border-color: #e0c3a2; } .lt-card.t-brown .lt-ch h4 { color: #7a4510; }
.lt-card.t-teal { border-color: #7fb5b5; } .lt-card.t-teal .lt-ch { background: #e1f0f0; border-color: #a9d0d0; } .lt-card.t-teal .lt-ch h4 { color: #0f6e6e; }
.lt-cb { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 12px 14px; padding: 12px 14px; align-items: start; }
.lt-cb .c3-muted { margin: 0; color: #2b3d4f; }
.lt-full { grid-column: 1 / -1; }
.lt-half { max-width: 50%; }
.lt-cb .fc-field > span [title], .lt-cb .fc-field > span[title], .lt-order[title] { cursor: help; }
.lt-cb .fc-field > span[title] { text-decoration: underline dotted #8796a2; text-underline-offset: 3px; }
.lt-rel { position: relative; }
.lt-help { width: 20px; height: 20px; border: 0; border-radius: 50%; background: #0f6e6e; color: #fff; font-size: 11px; margin-inline-start: 6px; cursor: pointer; vertical-align: middle; padding: 0; }
.lt-pop { position: absolute; top: 100%; inset-inline-end: 0; margin-top: 6px; width: min(520px, 90vw); z-index: 20; background: #fff; border: 1px solid #0f6e6e; border-radius: 12px;
  box-shadow: 0 12px 32px rgba(16, 34, 58, .22); padding: 12px 14px; color: #10223a; font-weight: 400; }
.lt-pop h5 { margin: 0 24px 2px 0; font-size: 15px; }
.lt-pop small { font-size: 12.5px; color: #2b3d4f; }
.lt-x { position: absolute; top: 8px; inset-inline-end: 8px; border: 0; background: none; color: #2b3d4f; cursor: pointer; font-size: 15px; }
.lt-tabs { display: flex; flex-wrap: wrap; gap: 6px; margin: 8px 0 4px; }
.lt-tabs button { font: inherit; font-size: 12px; border: 1px solid #cfd8df; border-radius: 6px; padding: 3px 8px; background: #fff; color: #10223a; cursor: pointer; }
.lt-tabs button.on { background: #0f6e6e; border-color: #0f6e6e; color: #fff; }
.lt-pop table { width: 100%; border-collapse: collapse; font-size: 13px; }
.lt-pop th { text-align: end; font-size: 11.5px; color: #2b3d4f; text-transform: uppercase; padding: 4px 6px; border-bottom: 1px solid #e1e7ec; }
.lt-pop td { text-align: end; padding: 4px 6px; border-bottom: 1px dashed #e8edf1; }
.lt-pop th:first-child, .lt-pop td:first-child { text-align: start; }
.lt-pop td b { color: #10223a; }
.lt-bar { display: inline-flex; height: 10px; border-radius: 3px; overflow: hidden; vertical-align: middle; }
.lt-bar i, .lt-leg i { display: block; }
.lt-bar .p, .lt-leg .p { background: #0f6e6e; }
.lt-bar .i, .lt-leg .i { background: #e8a33d; }
.lt-leg { display: flex; gap: 14px; font-size: 12px; margin-top: 6px; color: #2b3d4f; }
.lt-leg span { display: inline-flex; align-items: center; gap: 5px; }
.lt-leg i { width: 10px; height: 10px; border-radius: 2px; }
.lt-n { width: 22px; height: 22px; border-radius: 50%; background: #e6f3f4; color: #0f6e6e; font-weight: 800; font-size: 12px; display: inline-grid; place-items: center; }
.lt-reason.lt-reason { margin-top: 2px; flex: none; }

.lt-move { display: inline-flex; gap: 4px; margin-inline-start: auto; }
.lt-edit-ic { color: #b4570e; margin-inline-end: 8px; }
.lt-pair { display: flex; gap: 8px; width: 100%; }
.fc-field .lt-pair .fx-search.fx-search { width: 90px; flex: none; }
.fc-field .lt-pair .fx-select.fx-select { flex: 1 1 auto; width: auto; min-width: 0; }
.lt-actions { display: flex; justify-content: flex-end; gap: 8px; flex-wrap: wrap; }
.lt-none { display: flex; flex-direction: column; align-items: center; gap: 8px; padding: 32px; text-align: center; }
.lt-none > .fa { font-size: 28px; color: var(--fin-muted); }
@media (max-width: 900px) {
  .lt-layout { grid-template-columns: 1fr; }
  .lt-cards { grid-template-columns: 1fr; }
}
</style>
