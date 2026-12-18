<template>
  <!-- Customer collection page (agreed with Ahmed, 16 Dec 2026, Preview 9): the overdue bills, the promises to pay, logging a contact (call,
       SMS, WhatsApp, visit or letter, after it happened) and the contact history with the payments and the promise results. -->
  <div class="fx cl">
    <div class="cl-crumb"><RouterLink :to="{ name: 'collections-worklist' }">{{ tr('Collections Worklist') }}</RouterLink> ›
      <b>{{ c ? `${c.clientName} · ${c.loanNumber}` : '…' }}</b></div>

    <template v-if="c">
      <div class="cs-hero">
        <div class="cs-av" aria-hidden="true"><span class="fa fa-user"></span></div>
        <div>
          <h1>{{ c.clientName }}</h1>
          <div class="cl-sub">
            {{ c.clientNumber }} ·
            <a v-if="c.mobile" :href="`tel:${c.mobile.replace(/\s/g, '')}`" :title="tr('Call')"><span class="fa fa-phone" aria-hidden="true"></span> {{ c.mobile }}</a>
            <template v-else>{{ tr('No mobile') }}</template>
            <a v-if="wa" :href="wa" target="_blank" rel="noopener" class="cs-wa" :title="tr('WhatsApp reminder')"><span class="fa fa-whatsapp" aria-hidden="true"></span></a>
            · {{ c.loanNumber }}<template v-if="c.goods"> · {{ c.goods }}</template>
          </div>
        </div>
        <div class="cs-facts">
          <template v-if="!c.daysLate && c.dueInDays != null">
            <div><small>{{ tr('Next instalment') }}</small><b>{{ dueIn(c.dueInDays) }}</b> <span class="cl-b cl-po">{{ tr(DUE_SOON) }}</span></div>
            <div><small>{{ tr('Due soon') }}</small><b>{{ formatAmount(c.dueSoonAmount) }}</b></div>
          </template>
          <template v-else>
            <div><small>{{ tr('Days late') }}</small><b>{{ c.daysLate }}</b> <span v-if="c.daysLate" class="cl-b" :class="bucketClass(c.bucket)">{{ c.bucket }}</span></div>
            <div><small>{{ tr('Overdue') }}</small><b>{{ formatAmount(c.overdueAmount) }}</b></div>
          </template>
          <div><small>{{ tr('Pay off today') }}</small><b>{{ c.payoffToday == null ? '—' : formatAmount(c.payoffToday) }}</b></div>
          <div>
            <small>{{ tr('Collector') }}</small>
            <template v-if="!changing">
              <b>{{ c.collectorName ?? tr('Not assigned') }}</b>
              <button v-if="c.canAssign" type="button" class="cs-change" @click="changing = true; newCollector = c.collector ?? ''">· {{ tr('change') }}</button>
            </template>
            <span v-else class="cs-assign">
              <select v-model="newCollector" class="cl-in" :aria-label="tr('Collector')">
                <option value="">{{ tr('Not assigned') }}</option>
                <option v-for="u in c.collectors" :key="u.userName" :value="u.userName">{{ u.name }}</option>
              </select>
              <button type="button" class="cl-btn cl-btn--pri" :disabled="saving" @click="assign">{{ tr('Save') }}</button>
              <button type="button" class="cl-btn" @click="changing = false">{{ tr('Cancel') }}</button>
            </span>
          </div>
          <div v-if="legal?.inLegal"><small>{{ tr('Legal') }}</small><span class="cl-b cl-pb">{{ tr('In legal') }}</span></div>
        </div>
      </div>

      <div v-if="c.isClosed" class="cs-closed"><span class="fa fa-lock" aria-hidden="true"></span>
        <div><b>{{ c.closedDate ? `${tr('Paid off')} ${tr('on')} ${formatDate(c.closedDate)}` : tr('Paid off') }}</b>
          <small>{{ tr('This finance is closed; the page is display only.') }}</small></div></div>
      <!-- the page's parts on tabs (Ahmed, 17 Dec 2026, Previews 18 and 19) -->
      <div class="cl-tabs" role="tablist">
        <button type="button" role="tab" :aria-selected="tab === 'collection'" :class="{ on: tab === 'collection' }" @click="setTab('collection')">
          <span class="fa fa-phone" aria-hidden="true"></span>{{ tr('Collection') }}
        </button>
        <button type="button" role="tab" :aria-selected="tab === 'settlement'" :class="{ on: tab === 'settlement' }" @click="setTab('settlement')">
          <span class="fa fa-balance-scale" aria-hidden="true"></span>{{ tr('Settlement') }} · {{ st?.settlements.length ?? 0 }}
        </button>
        <button type="button" role="tab" :aria-selected="tab === 'legal'" :class="{ on: tab === 'legal' }" @click="setTab('legal')">
          <span class="fa fa-gavel" aria-hidden="true"></span>{{ tr('Legal') }}
        </button>
        <!-- repossession of the goods (Collections Phase 3 C, 18 Dec 2026) -->
        <button type="button" role="tab" :aria-selected="tab === 'repossession'" :class="{ on: tab === 'repossession' }" @click="setTab('repossession')">
          <span class="fa fa-truck" aria-hidden="true"></span>{{ tr('Repossession') }}
        </button>
      </div>

      <!-- the tab's sections on sub-tabs (Ahmed, 18 Dec 2026, Preview 24) -->
      <div v-show="tab === 'collection'" class="cs-tab">
       <div class="cl-card sx">
        <div class="sx-tabs" role="tablist">
          <button type="button" role="tab" :class="{ on: ctab === 'bills' }" @click="ctab = 'bills'"><span class="fa fa-calendar-times-o" aria-hidden="true"></span>{{ tr(c.daysLate ? 'Overdue bills' : 'Bill due soon') }} · {{ c.bills.length }}</button>
          <button type="button" role="tab" :class="{ on: ctab === 'promises' }" @click="ctab = 'promises'"><span class="fa fa-handshake-o" aria-hidden="true"></span>{{ tr('Promises') }} · {{ c.promises.length }}</button>
          <button v-if="!c.isClosed" type="button" role="tab" :class="{ on: ctab === 'contact' }" @click="ctab = 'contact'"><span class="fa fa-phone" aria-hidden="true"></span>{{ tr('Log a contact') }}</button>
          <button type="button" role="tab" :class="{ on: ctab === 'history' }" @click="ctab = 'history'"><span class="fa fa-history" aria-hidden="true"></span>{{ tr('Contact history') }} · {{ c.history.length }}</button>
          <button type="button" role="tab" :class="{ on: ctab === 'visits' }" @click="ctab = 'visits'"><span class="fa fa-map-marker" aria-hidden="true"></span>{{ tr('Visits') }}</button>
          <span class="sx-sp"></span>
          <RouterLink v-if="!c.isClosed" class="cl-btn cl-btn--pri sx-act" :to="{ name: 'collection-customer-payments', query: { clientId: c.clientId, cfLoanId: c.loanId } }">
            <span class="fa fa-credit-card" aria-hidden="true"></span>{{ tr('Pay Customer Dues') }}
          </RouterLink>
        </div>
        <div v-if="ctab === 'visits'" class="sx-sec">
          <CollectionCaseVisits :loan-id="loanId" :today="c.today" :address="c.address" :collector="c.collector" :collectors="c.collectors" :can-plan="c.canAssign && !c.isClosed" />
        </div>
        <div v-show="ctab === 'bills'" class="sx-sec">
          <div class="sx-head"><div class="sx-ic"><span class="fa fa-calendar-times-o" aria-hidden="true"></span></div><div><h3>{{ tr(c.daysLate ? 'Overdue bills' : 'Bill due soon') }}</h3><small>{{ tr(c.daysLate ? 'Unpaid bills, oldest first' : 'The next bill and when it is due') }}</small></div></div>
          <table class="cl-t">
            <thead><tr><th>{{ tr('Bill') }}</th><th>{{ tr('Due') }}</th><th class="cl-rr">{{ tr('Days late') }}</th><th class="cl-rr">{{ tr('Amount') }}</th><th class="cl-rr">{{ tr('Late fee') }}</th></tr></thead>
            <tbody>
              <tr v-for="b in c.bills" :key="b.installmentNo">
                <td>#{{ b.installmentNo }}</td><td>{{ formatDate(b.dueDate) }}</td><td class="cl-rr">{{ b.daysLate > 0 ? b.daysLate : dueIn(-b.daysLate) }}</td>
                <td class="cl-rr">{{ formatAmount(b.amount) }}</td><td class="cl-rr">{{ b.lateFee ? formatAmount(b.lateFee) : '—' }}</td>
              </tr>
              <tr v-if="!c.bills.length"><td colspan="5" class="cl-empty">{{ tr('No overdue bills') }}</td></tr>
              <tr v-else class="cs-tot"><td colspan="3">{{ tr(c.bills.some((b) => b.daysLate <= 0) ? 'Total' : 'Total overdue') }}</td><td class="cl-rr">{{ formatAmount(billsTotal) }}</td><td class="cl-rr">{{ formatAmount(feesTotal) }}</td></tr>
            </tbody>
          </table>
        </div>

        <div v-show="ctab === 'promises'" class="sx-sec">
          <div class="sx-head"><div class="sx-ic"><span class="fa fa-handshake-o" aria-hidden="true"></span></div><div><h3>{{ tr('Promises to pay') }}</h3><small>{{ tr('What the customer promised to pay, and by when') }}</small></div></div>
          <table class="cl-t">
            <thead><tr><th>{{ tr('Made') }}</th><th>{{ tr('Pay by') }}</th><th class="cl-rr">{{ tr('Amount') }}</th><th class="cl-rr">{{ tr('Paid') }}</th><th>{{ tr('Status') }}</th></tr></thead>
            <tbody>
              <tr v-for="p in c.promises" :key="p.promiseId">
                <td>{{ dm(p.madeDate) }} · {{ p.madeBy }}</td><td>{{ formatDate(p.payByDate) }}</td>
                <td class="cl-rr">{{ formatAmount(p.amount) }}</td><td class="cl-rr">{{ formatAmount(p.paidAmount) }}</td>
                <td><span class="cl-b" :class="promiseClass[p.statusCode]">{{ tr(promiseNames[p.statusCode] ?? p.statusCode) }}</span></td>
              </tr>
              <tr v-if="!c.promises.length"><td colspan="5" class="cl-empty">{{ tr('No promises yet') }}</td></tr>
            </tbody>
          </table>
        </div>

        <div v-if="!c.isClosed" v-show="ctab === 'contact'" class="sx-sec">
          <div class="sx-head"><div class="sx-ic"><span class="fa fa-phone" aria-hidden="true"></span></div><div><h3>{{ tr('Log a contact') }}</h3><small>{{ tr('Record a call, visit or message and what was agreed') }}</small></div></div>
          <div v-if="!c.canWork" class="cl-empty">
            <span class="fa fa-lock" aria-hidden="true"></span>
            {{ c.collectorName ? `${tr('Assigned to')} ${c.collectorName}. ${tr('View only.')}` : tr('Not assigned to you yet. A Collections supervisor assigns finances.') }}
          </div>
          <div v-else class="cs-form">
            <div class="cs-f cs-wide"><small>{{ tr('Channel') }} <b>*</b></small>
              <div class="cs-seg" role="radiogroup" :aria-label="tr('Channel')">
                <button v-for="ch in c.channels" :key="ch.code" type="button" role="radio" :aria-checked="form.channelCode === ch.code"
                        :class="{ on: form.channelCode === ch.code }" @click="form.channelCode = ch.code">
                  <span class="fa" :class="channelIcons[ch.code]" aria-hidden="true"></span> {{ tr(ch.name) }}
                </button>
              </div>
            </div>

            <!-- each channel's helper (16 Dec 2026): only the email is sent by the system; the others open the phone, WhatsApp or the letter -->
            <div class="cs-help cs-wide">
              <template v-if="form.channelCode === 'CALL'">
                <span class="fa fa-phone" aria-hidden="true"></span>
                <template v-if="c.mobile"><b dir="ltr">{{ c.mobile }}</b>
                  <a class="cl-btn" :href="`tel:${c.mobile.replace(/\s/g, '')}`"><span class="fa fa-phone" aria-hidden="true"></span>{{ tr('Call now') }}</a></template>
                <span v-else>{{ tr('No mobile in CRM') }}</span>
              </template>
              <template v-else-if="form.channelCode === 'SMS'">
                <div class="cs-msg"><small>{{ tr('Ready text') }} · English</small><p>{{ reminderEn }}</p>
                  <button type="button" class="cl-btn" @click="copy(reminderEn)"><span class="fa fa-copy" aria-hidden="true"></span>{{ tr('Copy') }}</button></div>
                <div class="cs-msg" dir="rtl"><small>{{ tr('Ready text') }} · العربية</small><p>{{ reminderAr }}</p>
                  <button type="button" class="cl-btn" @click="copy(reminderAr)"><span class="fa fa-copy" aria-hidden="true"></span>{{ tr('Copy') }}</button></div>
              </template>
              <template v-else-if="form.channelCode === 'WHATSAPP'">
                <template v-if="waNumber(c.mobile)">
                  <a class="cl-btn" :href="waLink(reminderEn)" target="_blank" rel="noopener"><span class="fa fa-whatsapp" aria-hidden="true"></span>{{ tr('Open WhatsApp') }} · English</a>
                  <a class="cl-btn" :href="waLink(reminderAr)" target="_blank" rel="noopener"><span class="fa fa-whatsapp" aria-hidden="true"></span>{{ tr('Open WhatsApp') }} · العربية</a>
                </template>
                <span v-else>{{ tr('No mobile in CRM') }}</span>
              </template>
              <template v-else-if="form.channelCode === 'EMAIL'">
                <span class="fa fa-envelope-o" aria-hidden="true"></span>
                <b v-if="c.email" dir="ltr">{{ c.email }}</b><span v-else class="cl-hot">{{ tr('No email in CRM') }}</span>
              </template>
              <template v-else-if="form.channelCode === 'VISIT'">
                <span class="fa fa-map-marker" aria-hidden="true"></span><span>{{ c.address || tr('No address in CRM') }}</span>
              </template>
              <template v-else-if="form.channelCode === 'LETTER'">
                <RouterLink class="cl-btn" :to="{ name: 'collection-letter', params: { loanId: c.loanId } }" target="_blank">
                  <span class="fa fa-print" aria-hidden="true"></span>{{ tr('Print demand letter') }}
                </RouterLink>
              </template>
            </div>

            <div class="ix-sec ix-sec--n"><span class="fa fa-flag-o" aria-hidden="true"></span>{{ tr('What happened') }}</div>
            <label class="cs-f"><small>{{ tr('Outcome') }} <b>*</b></small><div class="ix"><span class="fa fa-flag-o" aria-hidden="true"></span><select v-model="form.outcomeCode">
                <option value="">—</option>
                <option v-for="o in outcomes" :key="o.code" :value="o.code">{{ tr(o.name) }}</option>
              </select></div></label>
            <div class="cs-f"><small>{{ tr('Next action') }}</small>
              <div style="display:flex;gap:8px">
                <div class="ix" style="flex:1"><span class="fa fa-arrow-circle-right" aria-hidden="true"></span><select v-model="form.nextActionCode" :aria-label="tr('Next action')">
                  <option value="">—</option>
                  <option v-for="a in c.actions" :key="a.code" :value="a.code">{{ tr(a.name) }}</option>
                </select></div>
                <div class="ix" style="flex:1"><span class="fa fa-calendar" aria-hidden="true"></span><input v-model="form.nextActionDate" type="date" :min="c.today" :aria-label="tr('Next action date')"></div>
              </div>
            </div>
            <template v-if="sending">
              <label class="cs-f cs-wide"><small>{{ tr('Subject') }} <b>*</b></small><div class="ix"><span class="fa fa-envelope-o" aria-hidden="true"></span><input v-model="mail.subject" maxlength="300"></div></label>
              <label class="cs-f"><small>{{ tr('Message') }} · English</small><div class="ix"><span class="fa fa-file-text-o" aria-hidden="true"></span><textarea v-model="mail.en" rows="5"></textarea></div></label>
              <label class="cs-f"><small>{{ tr('Message') }} · العربية</small><div class="ix"><span class="fa fa-file-text-o" aria-hidden="true"></span><textarea v-model="mail.ar" rows="5" dir="rtl"></textarea></div></label>
            </template>
            <div v-if="promising" class="cs-ptp">
              <span class="fa fa-handshake-o" aria-hidden="true" style="font-size:20px;color:#2b4c7e"></span>
              <label class="cs-f"><small>{{ tr('Promise: amount') }} <b>*</b></small><div class="ix"><span class="fa fa-money" aria-hidden="true"></span><input v-model.number="form.promiseAmount" type="number" min="0" step="0.01"></div></label>
              <label class="cs-f"><small>{{ tr('Pay by') }} <b>*</b></small><div class="ix"><span class="fa fa-calendar" aria-hidden="true"></span><input v-model="form.promiseDate" type="date" :min="c.today"></div></label>
            </div>
            <label class="cs-f cs-wide"><small>{{ tr('Note') }}</small><div class="ix"><span class="fa fa-sticky-note-o" aria-hidden="true"></span><input v-model="form.note" maxlength="1000"></div></label>
            <div class="cs-limits">
              <span class="fa fa-shield" aria-hidden="true"></span>
              {{ tr('Contact rules') }}: {{ tr('calls allowed') }} {{ hh(c.rules.fromHour) }}–{{ hh(c.rules.toHour) }}
              · {{ c.rules.callsToday }} {{ tr('of') }} {{ c.rules.maxCallsDay }} {{ tr('calls today') }}
              · {{ c.rules.contactsWeek }} {{ tr('of') }} {{ c.rules.maxContactsWeek }} {{ tr('contacts this week') }}
            </div>
            <div class="cs-act">
              <button v-if="sending" type="button" class="cl-btn cl-btn--pri" :disabled="saving || !c.email || !mail.subject.trim()" @click="sendEmail">
                <span class="fa fa-paper-plane" aria-hidden="true"></span>{{ tr('Send email') }}
              </button>
              <button v-else type="button" class="cl-btn cl-btn--pri" :disabled="saving || !form.channelCode || !form.outcomeCode" @click="save">
                <span class="fa fa-check" aria-hidden="true"></span>{{ tr('Save contact') }}
              </button>
            </div>
          </div>
        </div>

        <div v-show="ctab === 'history'" class="sx-sec">
          <div class="sx-head"><div class="sx-ic"><span class="fa fa-history" aria-hidden="true"></span></div><div><h3>{{ tr('Contact history') }}</h3><small>{{ tr('Every contact, reminder and payment') }}</small></div></div>
          <div class="cs-tl">
            <div v-for="(h, i) in c.history" :key="i" class="cs-ev">
              <div class="cs-dot" :style="dot(h.kind).style"><span class="fa" :class="dot(h.kind).icon" aria-hidden="true"></span></div>
              <div><div class="cs-t">{{ tr(h.title) }}</div><div v-if="h.detail" class="cl-sub">{{ h.detail }}</div></div>
              <div class="cs-who cl-sub">{{ formatDateTime(h.at) }}<br>{{ h.by }}</div>
            </div>
            <div v-if="!c.history.length" class="cl-empty">{{ tr('No contacts yet') }}</div>
          </div>
        </div>
       </div>
      </div>

      <div v-show="tab === 'settlement'" class="cs-tab">
        <!-- Phase 2 (Preview 10): a settlement, approved by a second user in the Inbox; on sub-tabs (Preview 24) -->
       <div class="cl-card sx">
        <div class="sx-tabs" role="tablist">
          <button v-if="!c.isClosed" type="button" role="tab" :class="{ on: stabNow === 'propose' }" @click="stab = 'propose'"><span class="fa fa-balance-scale" aria-hidden="true"></span>{{ tr('Propose') }}</button>
          <button v-if="approving" type="button" role="tab" :class="{ on: stabNow === 'approval' }" @click="stab = 'approval'"><span class="fa fa-inbox" aria-hidden="true"></span>{{ tr('Approval') }}</button>
          <button type="button" role="tab" :class="{ on: stabNow === 'list' }" @click="stab = 'list'"><span class="fa fa-list" aria-hidden="true"></span>{{ tr('Settlements') }} · {{ st?.settlements.length ?? 0 }}</button>
        </div>
        <div v-if="stabNow === 'propose' && st && !st.canPropose" class="sx-sec">
          <div class="sx-head"><div class="sx-ic"><span class="fa fa-balance-scale" aria-hidden="true"></span></div><div><h3>{{ tr('Propose a settlement') }}</h3><small>{{ tr('Waive part of the pay-off amount; a second user approves') }}</small></div></div>
          <div class="cl-empty">{{ st.proposeBlocked ? tr(st.proposeBlocked) : tr('A settlement cannot be proposed now.') }}</div>
        </div>
        <div v-if="stabNow === 'propose' && st?.canPropose" class="sx-sec">
          <div class="sx-head"><div class="sx-ic"><span class="fa fa-balance-scale" aria-hidden="true"></span></div><div><h3>{{ tr('Propose a settlement') }}</h3><small>{{ tr('Waive part of the pay-off amount; a second user approves') }}</small></div></div>
          <table class="cl-t">
            <thead><tr><th>{{ tr('Pay off today') }}</th><th class="cl-rr">{{ tr('Due') }}</th><th class="cl-rr">{{ tr('Waive') }}</th><th class="cl-rr">{{ tr('To pay') }}</th></tr></thead>
            <tbody>
              <tr v-for="p in parts" :key="p.key">
                <td>{{ tr(p.name) }}</td><td class="cl-rr">{{ formatAmount(p.due) }}</td>
                <td class="cl-rr"><div class="ix ix-wv"><span class="fa fa-scissors" aria-hidden="true"></span><input v-model.number="waive[p.key]" type="number" min="0" :max="p.due" step="0.01" :aria-label="`${tr('Waive')} ${tr(p.name)}`"></div></td>
                <td class="cl-rr">{{ formatAmount(r2(p.due - (waive[p.key] || 0))) }}</td>
              </tr>
              <tr class="cl-tot"><td>{{ tr('Total') }}</td><td class="cl-rr">{{ formatAmount(st.payoff.total) }}</td><td class="cl-rr">{{ formatAmount(waiveTotal) }}</td>
                <td class="cl-rr">{{ formatAmount(r2(st.payoff.total - waiveTotal)) }}</td></tr>
            </tbody>
          </table>
          <div class="cl-form">
            <div class="ix-sec ix-sec--tl"><span class="fa fa-file-text-o" aria-hidden="true"></span>{{ tr('Terms') }}</div>
            <label class="cl-f"><small>{{ tr('Pay by') }} <b>*</b></small><div class="ix"><span class="fa fa-calendar" aria-hidden="true"></span><input v-model="sf.payBy" type="date" :min="c.today"></div></label>
            <label class="cl-f"><small>{{ tr('Paid in') }}</small><div class="ix"><span class="fa fa-list-ol" aria-hidden="true"></span><select v-model="sf.paidIn">
                <option v-for="(n, k) in paidInNames" :key="k" :value="k">{{ tr(n) }}</option>
              </select></div></label>
            <label class="cl-f cl-wide"><small>{{ tr('Reason') }} <b>*</b></small><div class="ix"><span class="fa fa-commenting-o" aria-hidden="true"></span><input v-model="sf.reason" maxlength="500"></div></label>
            <div class="cl-info">
              <span class="fa fa-info-circle" aria-hidden="true"></span>
              {{ tr('A second user approves it. Paid in full by the date: the finance is closed and the waived') }} {{ formatAmount(waiveTotal) }}
              {{ tr('is posted. Not paid: it expires and nothing is waived.') }}
            </div>
            <div class="cl-act">
              <button type="button" class="cl-btn cl-btn--pri" :disabled="saving || !sf.payBy || !sf.reason.trim()" @click="propose">
                <span class="fa fa-paper-plane" aria-hidden="true"></span>{{ tr('Send for approval') }}
              </button>
            </div>
          </div>
        </div>

        <!-- the approver opens the customer collection page from the Inbox task (COL_SETTLEMENT_APPROVAL) -->
        <div v-if="stabNow === 'approval' && approving && pending" class="sx-sec">
          <div class="sx-head"><div class="sx-ic"><span class="fa fa-inbox" aria-hidden="true"></span></div><div><h3>{{ tr("Approver's Inbox task") }}</h3><small>{{ tr('The settlement waiting for your decision') }}</small></div></div>
          <div class="cl-form">
            <div class="cl-f cl-wide"><small>{{ tr('Settlement') }}</small>
              <b>{{ c.loanNumber }} · {{ c.clientName }} · {{ st?.daysLate ?? c.daysLate }} {{ tr('days late') }}</b>
              <div class="cl-sub">
                {{ tr('Pay') }} {{ formatAmount(pending.settlementAmount) }} {{ tr('by') }} {{ formatDate(pending.payByDate) }} · {{ tr('waive') }} {{ formatAmount(pending.waiveAmount) }}<template v-if="waivedParts(pending)"> ({{ waivedParts(pending) }})</template>
                · {{ tr(paidInNames[pending.paidInCode] ?? pending.paidInCode) }} · {{ tr('proposed by') }} {{ pending.proposedByName }}
              </div>
              <div class="cl-sub">{{ pending.reason }}</div>
            </div>
            <div class="ix-sec ix-sec--n"><span class="fa fa-check-square-o" aria-hidden="true"></span>{{ tr('Your decision') }}</div>
            <label class="cl-f cl-wide"><small>{{ tr('Comment') }}</small><div class="ix"><span class="fa fa-commenting-o" aria-hidden="true"></span><input v-model="decision" maxlength="1000" :placeholder="tr('Required to reject')"></div></label>
            <div v-if="!taskOpen" class="cl-info"><span class="fa fa-info-circle" aria-hidden="true"></span> {{ tr('Claim and start the task from the inbox first.') }}</div>
            <div class="cl-act">
              <button type="button" class="cl-btn" style="color:#b4231a" :disabled="saving || !taskOpen || !decision.trim()" @click="decide(false)">
                <span class="fa fa-times" aria-hidden="true"></span>{{ tr('Reject') }}</button>
              <button type="button" class="cl-btn cl-btn--pri" :disabled="saving || !taskOpen" @click="decide(true)">
                <span class="fa fa-check" aria-hidden="true"></span>{{ tr('Approve') }}</button>
            </div>
          </div>
        </div>

        <div v-if="stabNow === 'list'" class="sx-sec">
          <div class="sx-head"><div class="sx-ic"><span class="fa fa-list" aria-hidden="true"></span></div><div><h3>{{ tr('Settlements') }}</h3><small>{{ tr('Every settlement of this finance and its status') }}</small></div></div>
          <table class="cl-t">
            <thead><tr><th>{{ tr('Proposed') }}</th><th class="cl-rr">{{ tr('To pay') }}</th><th class="cl-rr">{{ tr('Waived') }}</th><th>{{ tr('Pay by') }}</th><th>{{ tr('Status') }}</th></tr></thead>
            <tbody>
              <tr v-for="x in st?.settlements ?? []" :key="x.settlementId" :title="x.decisionComment || x.reason">
                <td>{{ dm(x.proposedDate) }} · {{ firstName(x.proposedByName) }}</td><td class="cl-rr">{{ formatAmount(x.settlementAmount) }}</td>
                <td class="cl-rr">{{ formatAmount(x.statusCode === 'PAID' ? x.waivedAmount : x.waiveAmount) }}</td><td>{{ formatDate(x.payByDate) }}</td>
                <td><span class="cl-b" :class="settlementRowClass[x.statusCode]">{{ tr(settlementNames[x.statusCode] ?? x.statusCode) }}</span></td>
              </tr>
              <tr v-if="!st?.settlements.length"><td colspan="5" class="cl-empty">{{ tr('No settlements') }}</td></tr>
            </tbody>
          </table>
        </div>

       </div>
      </div>

      <div v-if="tab === 'repossession'" class="cs-tab">
        <CollectionRepossessionTab :loan-id="loanId" />
      </div>

      <div v-show="tab === 'legal'" class="cs-tab">
        <CollectionLegalTab v-if="legal" ref="legalTab" :loan-id="loanId" :loan-number="c.loanNumber" :legal="legal" :today="c.today" :closed-finance="c.isClosed" @changed="legal = $event" />
      </div>
    </template>
    <div v-else-if="loading" class="cl-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span> {{ tr('Loading...') }}</div>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import './collections.css'
import { computed, onMounted, reactive, ref, watch } from 'vue'
import { useFeedback } from '@/shared/feedback/useFeedback'
import { askConfirm } from '@/shared/feedback/feedback'
import CollectionLegalTab from './CollectionLegalTab.vue'
import CollectionCaseVisits from './CollectionCaseVisits.vue'
import CollectionRepossessionTab from './CollectionRepossessionTab.vue'
import { tr } from '@/shared/layout/language'
import { formatDate, formatDateTime } from '@/shared/format/datetime'
import { formatAmount } from '@/shared/format/money'
import { onBeforeRouteLeave, useRoute, useRouter } from 'vue-router'
import { workflowService } from '@/modules/wfe/services/workflowService'
import type { WorkflowInboxTask } from '@/modules/wfe/models/workflow'
import {
  bucketClass, DUE_SOON, dueIn, channelIcons, collectionsApi, dm, paidInNames, promiseClass, promiseNames, settlementNames, settlementRowClass, waNumber,
  type ColCase, type ColLegal, type ColSettlement, type ColSettlements
} from '../api/collections.api'

const props = defineProps<{ loanId: number }>()
const route = useRoute()
const router = useRouter()

const c = ref<ColCase | null>(null)
const loading = ref(false)
const saving = ref(false)
const error = ref('')
const notice = ref('')
useFeedback({ errors: [error], notices: [notice] })

const changing = ref(false)
const newCollector = ref('')

const blank = () => ({
  channelCode: 'CALL', outcomeCode: '', nextActionCode: '', nextActionDate: '', promiseAmount: null as number | null, promiseDate: '', note: ''
})
const form = reactive(blank())

const billsTotal = computed(() => (c.value?.bills ?? []).reduce((s, b) => s + b.amount, 0))
const feesTotal = computed(() => (c.value?.bills ?? []).reduce((s, b) => s + b.lateFee, 0))
const hh = (h: number) => `${String(h).padStart(2, '0')}:00`

// the ready reminder: overdue, the overdue amount; else the coming instalment and its date (Due soon)
const coming = computed(() => c.value?.bills.find((b) => b.daysLate <= 0) ?? null)
const isOverdue = computed(() => (c.value?.overdueAmount ?? 0) > 0 || !coming.value)
const reminderEn = computed(() => {
  const v = c.value
  if (!v) return ''
  return isOverdue.value
    ? `Dear ${v.clientName}, this is a reminder from CAPITRA Finance that ${formatAmount(v.overdueAmount)} EGP is overdue `
      + `on your finance ${v.loanNumber}. Please pay at your earliest convenience or reply to this message. Thank you.`
    : `Dear ${v.clientName}, this is a reminder from CAPITRA Finance that your instalment of ${formatAmount(v.dueSoonAmount)} EGP `
      + `on your finance ${v.loanNumber} is due on ${formatDate(coming.value?.dueDate ?? '')}. Thank you.`
})
const reminderAr = computed(() => {
  const v = c.value
  if (!v) return ''
  return isOverdue.value
    ? `السيد/السيدة ${v.clientName}، نذكركم من كابيترا للتمويل بأن مبلغ ${formatAmount(v.overdueAmount)} جنيه متأخر السداد على تمويلكم رقم `
      + `${v.loanNumber}. يرجى السداد في أقرب وقت أو الرد على هذه الرسالة. شكرًا لكم.`
    : `السيد/السيدة ${v.clientName}، نذكركم من كابيترا للتمويل بأن قسطكم بمبلغ ${formatAmount(v.dueSoonAmount)} جنيه على تمويلكم رقم `
      + `${v.loanNumber} مستحق في ${formatDate(coming.value?.dueDate ?? '')}. شكرًا لكم.`
})
/** WhatsApp with the ready reminder; the collector sends it from their own WhatsApp. */
const waLink = (text: string) => `https://wa.me/${waNumber(c.value?.mobile ?? null)}?text=${encodeURIComponent(text)}`
const wa = computed(() => (waNumber(c.value?.mobile ?? null) ? waLink(reminderEn.value) : null))

// the outcomes of the chosen channel; the promise box for the "promised to pay" ones
const outcomes = computed(() => (c.value?.outcomes ?? []).filter((o) => o.channel === form.channelCode))
const promising = computed(() => outcomes.value.some((o) => o.code === form.outcomeCode && o.promise))
// Email · Sent: the system sends the email (Communication Center mail server) and logs the contact
const sending = computed(() => form.channelCode === 'EMAIL' && form.outcomeCode === 'SENT')
const mail = reactive({ subject: '', en: '', ar: '' })
const fillMail = () => Object.assign(mail, {
  subject: `CAPITRA Finance · ${isOverdue.value ? 'payment reminder' : 'instalment reminder'} · ${c.value?.loanNumber ?? ''}`,
  en: reminderEn.value, ar: reminderAr.value
})
watch(() => form.channelCode, (ch) => {
  form.outcomeCode = ch === 'EMAIL' ? 'SENT' : ''
  if (ch === 'EMAIL') fillMail()
})

async function copy(text: string) {
  try {
    await navigator.clipboard.writeText(text)
    notice.value = tr('Copied.')
  } catch {
    error.value = tr('Could not copy; select the text and copy it.')
  }
}

function dot(kind: string): { icon: string; style: string } {
  if (kind === 'PROMISE:BROKEN') return { icon: 'fa-chain-broken', style: 'background:#fdecea;color:#b4231a' }
  if (kind === 'PROMISE:KEPT') return { icon: 'fa-check', style: 'background:#e6f4ec;color:#146b43' }
  if (kind === 'PAYMENT') return { icon: 'fa-money', style: 'background:#e6f4ec;color:#146b43' }
  return { icon: channelIcons[kind.replace('CONTACT:', '')] ?? 'fa-comment', style: 'background:#eef2f8;color:#2b4c7e' }
}

// ---------------------------------------------------------------- Phase 2: settlement (Preview 10) and legal case (Preview 11)

const st = ref<ColSettlements | null>(null)
const legal = ref<ColLegal | null>(null)
const task = ref<WorkflowInboxTask | null>(null)
const r2 = (v: number) => Math.round(v * 100) / 100
const firstName = (n: string) => n.split(' ')[0]

type PartKey = 'principal' | 'interest' | 'lateFee' | 'charges'
const waive = reactive<Record<PartKey, number>>({ principal: 0, interest: 0, lateFee: 0, charges: 0 })
const sf = reactive({ payBy: '', paidIn: 'ONE', reason: '' })
const parts = computed(() => {
  const p = st.value?.payoff
  if (!p) return []
  return [
    { key: 'principal' as PartKey, name: 'Principal', due: p.principal }, { key: 'interest' as PartKey, name: 'Interest due', due: p.interest },
    { key: 'lateFee' as PartKey, name: 'Late fees', due: p.lateFee }, { key: 'charges' as PartKey, name: 'Charges and insurance', due: p.charges }
  ]
})
const waiveTotal = computed(() => r2(parts.value.reduce((t, p) => t + (Number(waive[p.key]) || 0), 0)))
const pending = computed(() => st.value?.settlements.find((x) => x.statusCode === 'PENDING') ?? null)
const taskOpen = computed(() => task.value?.status === 'IN_PROGRESS' || task.value?.status === 'CLAIMED')
const decision = ref('')

/** interest 2,000.00, late fees 2,142.02: the parts the settlement waives */
function waivedParts(x: ColSettlement): string {
  const names: [number, string][] = [[x.waive.principal, 'principal'], [x.waive.interest, 'interest'], [x.waive.lateFee, 'late fees'], [x.waive.charges, 'charges and insurance']]
  return names.filter(([v]) => v > 0).map(([v, n]) => `${tr(n)} ${formatAmount(v)}`).join(', ')
}

async function propose() {
  saving.value = true
  try {
    st.value = await collectionsApi.propose(props.loanId, {
      payByDate: sf.payBy || null, paidInCode: sf.paidIn, reason: sf.reason.trim(), principalWaive: Number(waive.principal) || 0,
      interestWaive: Number(waive.interest) || 0, lateFeeWaive: Number(waive.lateFee) || 0, chargesWaive: Number(waive.charges) || 0
    })
    Object.assign(waive, { principal: 0, interest: 0, lateFee: 0, charges: 0 })
    Object.assign(sf, { payBy: '', paidIn: 'ONE', reason: '' })
    notice.value = tr('Settlement sent for approval.')
  } catch (e) {
    error.value = e instanceof Error ? e.message : String(e)
  } finally {
    saving.value = false
  }
}

async function decide(approve: boolean) {
  if (!pending.value || !task.value) return
  saving.value = true
  try {
    notice.value = tr((await collectionsApi.decide(props.loanId, pending.value.settlementId, task.value.inboxId, approve, decision.value.trim() || null)).message)
    // after an approval, back to the user's inbox
    await router.push({ name: 'workflow-inbox' })
  } catch (e) {
    error.value = e instanceof Error ? e.message : String(e)
  } finally {
    saving.value = false
  }
}

// the Legal tab is its own component (Preview 23); its unsaved changes are asked about before leaving it
const legalTab = ref<{ dirty: boolean } | null>(null)
const leaveOk = async () => !legalTab.value?.dirty
  || askConfirm(tr('Your changes to the legal case are not saved.'), { title: tr('Leave without saving?'), ok: tr('Leave'), cancel: tr('Stay') })

// the sub-tabs (Preview 24): Collection opens on its bills; Settlement on the approval (from the Inbox), else Propose when possible, else the list
const ctab = ref<'bills' | 'promises' | 'contact' | 'history' | 'visits'>('bills')
const approving = computed(() => !!pending.value && !!task.value && task.value.workflowCode === 'COL_SETTLEMENT_APPROVAL')
const stab = ref<'propose' | 'approval' | 'list' | null>(null)
const stabNow = computed(() => (c.value?.isClosed ? (stab.value === 'propose' ? 'list' : stab.value ?? 'list')
  : stab.value ?? (approving.value ? 'approval' : st.value?.canPropose ? 'propose' : 'list')))

type Tab = 'collection' | 'settlement' | 'legal' | 'repossession'
// from the Inbox approval task or the worklist's Settlements tab the page opens on Settlement
const tab = ref<Tab>(route.query.inboxId || route.query.tab === 'settlement' ? 'settlement' : route.query.tab === 'repossession' ? 'repossession' : 'collection')
async function setTab(t: Tab) {
  if (t !== tab.value && (tab.value !== 'legal' || await leaveOk())) tab.value = t
}
onBeforeRouteLeave(() => leaveOk())

async function load() {
  loading.value = true
  try {
    const inboxId = Number(route.query.inboxId)
    const [one, settlements, legalCase] = await Promise.all([collectionsApi.get(props.loanId), collectionsApi.settlements(props.loanId), collectionsApi.legal(props.loanId)])
    c.value = one
    st.value = settlements
    legal.value = legalCase
    if (Number.isFinite(inboxId) && inboxId > 0) task.value = await workflowService.getTask(inboxId)
    if (form.promiseAmount == null) form.promiseAmount = c.value.overdueAmount || c.value.dueSoonAmount
  } catch (e) {
    error.value = e instanceof Error ? e.message : String(e)
  } finally {
    loading.value = false
  }
}

async function save() {
  if (!c.value) return
  saving.value = true
  try {
    const promised = promising.value
    c.value = await collectionsApi.saveContact({
      loanId: c.value.loanId, channelCode: form.channelCode, outcomeCode: form.outcomeCode, note: form.note.trim() || null,
      nextActionCode: form.nextActionCode || null, nextActionDate: form.nextActionDate || null,
      promiseAmount: promised ? form.promiseAmount : null, promiseDate: promised ? form.promiseDate || null : null
    })
    Object.assign(form, blank(), { promiseAmount: c.value.overdueAmount || c.value.dueSoonAmount })
    notice.value = tr('Contact saved.')
  } catch (e) {
    error.value = e instanceof Error ? e.message : String(e)
  } finally {
    saving.value = false
  }
}

async function sendEmail() {
  if (!c.value) return
  saving.value = true
  try {
    c.value = await collectionsApi.sendEmail({
      loanId: c.value.loanId, subject: mail.subject, englishText: mail.en, arabicText: mail.ar, note: form.note.trim() || null,
      nextActionCode: form.nextActionCode || null, nextActionDate: form.nextActionDate || null
    })
    Object.assign(form, blank(), { promiseAmount: c.value.overdueAmount || c.value.dueSoonAmount })
    notice.value = tr('Email sent.')
  } catch (e) {
    error.value = e instanceof Error ? e.message : String(e)
  } finally {
    saving.value = false
  }
}

async function assign() {
  if (!c.value) return
  saving.value = true
  try {
    notice.value = tr((await collectionsApi.assign([c.value.loanId], newCollector.value || null)).message)
    changing.value = false
    await load()
  } catch (e) {
    error.value = e instanceof Error ? e.message : String(e)
  } finally {
    saving.value = false
  }
}

onMounted(load)
</script>

<style scoped>
.cl-crumb { font-size: 13px; color: #2b3d4f; }
.cl-crumb b { color: #c2570c; }
.cs-hero { background: #fff; border: 1px solid #e3e8ec; border-radius: 12px; padding: 14px 18px; display: flex; gap: 18px; align-items: center; margin: 8px 0 14px; flex-wrap: wrap; }
.cs-av { width: 48px; height: 48px; border-radius: 50%; background: #eef2f8; color: #2b4c7e; display: grid; place-items: center; font-size: 20px; flex: none; }
.cs-hero h1 { margin: 0; font-size: 21px; }
.cs-wa { color: #146b43 !important; margin-left: 6px; font-size: 15px; }
.cs-facts { display: flex; gap: 22px; margin-left: auto; flex-wrap: wrap; }
.cs-facts small { display: block; color: #2b3d4f; font-size: 12px; }
.cs-facts b { font-size: 16px; }
.cs-change { margin-left: 4px; border: 0; background: none; color: #2b3d4f; font-size: 12.5px; cursor: pointer; padding: 0; font-family: inherit; }
.cs-change:hover { color: #2b4c7e; text-decoration: underline; }
.cs-assign { display: flex; gap: 6px; align-items: center; }
.cs-tab { display: grid; gap: 14px; }
.cs-closed { display: flex; gap: 12px; align-items: center; margin: 12px 0 0; padding: 12px 16px; border-radius: 10px; background: #eef1f4; color: #2b3d4f; border: 1px solid #dfe4ea; }
.cs-closed > .fa { font-size: 18px; color: #5b6b7a; }
.cs-closed b { display: block; font-size: 15px; }
.cs-closed small { color: #5b6b7a; font-size: 13px; }
.cs-tab > .cl-card { margin: 0; }
.cs-navy { color: #2b4c7e; }
.cs-tot td { font-weight: 800; border-bottom: 0; }
.cs-form { padding: 12px 16px; display: grid; grid-template-columns: 1fr 1fr; gap: 10px 14px; }
.cs-f small { display: block; font-size: 12.5px; color: #2b3d4f; font-weight: 600; margin-bottom: 3px; }
.cs-f small b { color: #b4231a; }
.cs-in { width: 100%; }
.cs-seg { display: flex; gap: 6px; }
.cs-seg button { flex: 1; text-align: center; border: 1px solid #e3e8ec; border-radius: 8px; padding: 7px 4px; font-weight: 600; font-size: 13px; background: #fff; color: #10223a; cursor: pointer; font-family: inherit; }
.cs-seg button.on { background: #2b4c7e; border-color: #2b4c7e; color: #fff; }
.cs-wide { grid-column: 1 / 3; }
.cs-ptp { grid-column: 1 / 3; background: #eef2f8; border-radius: 10px; padding: 10px 12px; display: grid; grid-template-columns: auto 1fr 1fr; gap: 12px; align-items: end; }
.cs-help { display: flex; gap: 10px; align-items: center; flex-wrap: wrap; background: #eef2f8; border-radius: 10px; padding: 9px 12px; font-size: 13.5px; color: #10223a; }
.cs-help > .fa { color: #2b4c7e; }
.cs-msg { flex: 1 1 260px; background: #fff; border: 1px solid #e3e8ec; border-radius: 8px; padding: 8px 10px; }
.cs-msg small { display: block; color: #2b3d4f; font-weight: 600; }
.cs-msg p { margin: 4px 0 8px; }
textarea.cs-in { resize: vertical; font: inherit; }
.cs-limits { grid-column: 1 / 3; background: #fdf6ea; color: #6b4a08; border-radius: 10px; padding: 8px 12px; font-size: 13px; }
.cs-act { grid-column: 1 / 3; display: flex; gap: 10px; justify-content: flex-end; }
.cs-tl { padding: 6px 16px 12px; }
.cs-ev { display: flex; gap: 12px; padding: 10px 0; border-bottom: 1px solid #e3e8ec; }
.cs-ev:last-child { border: 0; }
.cs-dot { width: 30px; height: 30px; border-radius: 50%; display: grid; place-items: center; flex: none; font-size: 13px; }
.cs-t { font-weight: 600; font-size: 14px; }
.sx-sec .cl-f > b { font-size: 15px; font-weight: 600; }
.cs-who { margin-left: auto; text-align: right; white-space: nowrap; }
</style>
