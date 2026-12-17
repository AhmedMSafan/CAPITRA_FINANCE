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
      </div>

      <div v-show="tab === 'collection'" class="cs-tab">
        <div class="cl-card cl-br">
          <div class="cl-ch"><div class="cl-ci"><span class="fa fa-calendar-times-o"></span></div><h2>{{ tr(c.daysLate ? 'Overdue bills' : 'Bill due soon') }}</h2>
            <RouterLink class="cl-btn cl-btn--pri" style="margin-left:auto" :to="{ name: 'collection-customer-payments', query: { clientId: c.clientId, cfLoanId: c.loanId } }">
              <span class="fa fa-credit-card" aria-hidden="true"></span>{{ tr('Pay Customer Dues') }}
            </RouterLink>
          </div>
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

        <div class="cl-card cl-g">
          <div class="cl-ch"><div class="cl-ci"><span class="fa fa-handshake-o"></span></div><h2>{{ tr('Promises to pay') }}</h2></div>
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

        <div class="cl-card cl-n">
          <div class="cl-ch"><div class="cl-ci"><span class="fa fa-phone"></span></div><h2>{{ tr('Log a contact') }}</h2></div>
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

        <div class="cl-card cl-a">
          <div class="cl-ch"><div class="cl-ci"><span class="fa fa-history"></span></div><h2>{{ tr('Contact history') }}</h2></div>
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

      <div v-show="tab === 'settlement'" class="cs-tab">
        <!-- Phase 2 (Preview 10): a settlement, approved by a second user in the Inbox -->
        <div v-if="st?.canPropose" class="cl-card cl-tl">
          <div class="cl-ch"><div class="cl-ci"><span class="fa fa-balance-scale"></span></div><h2>{{ tr('Propose a settlement') }}</h2></div>
          <table class="cl-t">
            <thead><tr><th>{{ tr('Pay off today') }}</th><th class="cl-rr">{{ tr('Due') }}</th><th class="cl-rr">{{ tr('Waive') }}</th><th class="cl-rr">{{ tr('To pay') }}</th></tr></thead>
            <tbody>
              <tr v-for="p in parts" :key="p.key">
                <td>{{ tr(p.name) }}</td><td class="cl-rr">{{ formatAmount(p.due) }}</td>
                <td class="cl-rr"><input v-model.number="waive[p.key]" class="cl-in cl-wv" type="number" min="0" :max="p.due" step="0.01" :aria-label="`${tr('Waive')} ${tr(p.name)}`"></td>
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
        <div v-if="pending && task && task.workflowCode === 'COL_SETTLEMENT_APPROVAL'" class="cl-card cl-n">
          <div class="cl-ch"><div class="cl-ci"><span class="fa fa-inbox"></span></div><h2>{{ tr("Approver's Inbox task") }}</h2></div>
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

        <div v-if="st?.settlements.length" class="cl-card cl-tl">
          <div class="cl-ch"><div class="cl-ci"><span class="fa fa-list"></span></div><h2>{{ tr('Settlements') }}</h2></div>
          <table class="cl-t">
            <thead><tr><th>{{ tr('Proposed') }}</th><th class="cl-rr">{{ tr('To pay') }}</th><th class="cl-rr">{{ tr('Waived') }}</th><th>{{ tr('Pay by') }}</th><th>{{ tr('Status') }}</th></tr></thead>
            <tbody>
              <tr v-for="x in st.settlements" :key="x.settlementId" :title="x.decisionComment || x.reason">
                <td>{{ dm(x.proposedDate) }} · {{ firstName(x.proposedByName) }}</td><td class="cl-rr">{{ formatAmount(x.settlementAmount) }}</td>
                <td class="cl-rr">{{ formatAmount(x.statusCode === 'PAID' ? x.waivedAmount : x.waiveAmount) }}</td><td>{{ formatDate(x.payByDate) }}</td>
                <td><span class="cl-b" :class="settlementRowClass[x.statusCode]">{{ tr(settlementNames[x.statusCode] ?? x.statusCode) }}</span></td>
              </tr>
            </tbody>
          </table>
        </div>

        <div v-if="st && !st.canPropose && !st.settlements.length" class="cl-card cl-tl">
          <div class="cl-empty">{{ st.proposeBlocked ? tr(st.proposeBlocked) : tr('No settlements') }}</div>
        </div>
      </div>

      <div v-show="tab === 'legal'" class="cs-tab">
        <div v-if="legal?.canSend" class="cl-card cl-n">
          <div class="cl-ch"><div class="cl-ci"><span class="fa fa-share"></span></div><h2>{{ tr('Send to legal') }}</h2></div>
          <div class="cl-form">
            <div class="ix-sec ix-sec--n"><span class="fa fa-gavel" aria-hidden="true"></span>{{ tr('The case') }}</div>
            <label class="cl-f"><small>{{ tr('Case type') }} <b>*</b></small><div class="ix"><span class="fa fa-folder-open-o" aria-hidden="true"></span><select v-model="lf.caseType"><option value="">—</option><option v-for="o in legal.caseTypes" :key="o.code" :value="o.code">{{ o.name }}</option></select></div></label>
            <label class="cl-f"><small>{{ tr('Lawyer') }} <b>*</b></small><div class="ix"><span class="fa fa-user-circle-o" aria-hidden="true"></span><select v-model="lf.lawyer"><option value="">—</option><option v-for="o in legal.lawyers" :key="o.code" :value="o.code">{{ o.name }}</option></select></div></label>
            <label class="cl-f cl-wide"><small>{{ tr('Reason') }} <b>*</b></small><div class="ix"><span class="fa fa-commenting-o" aria-hidden="true"></span><input v-model="lf.reason" maxlength="500"></div></label>
            <div class="cl-info"><span class="fa fa-info-circle" aria-hidden="true"></span>
              {{ tr('A Collections supervisor sends a finance to legal. It stays on the worklist with "In legal"; collectors can still log contacts.') }}</div>
            <div class="cl-act">
              <button type="button" class="cl-btn cl-btn--pri" :disabled="saving || !lf.caseType || !lf.lawyer || !lf.reason.trim()" @click="sendToLegal">
                <span class="fa fa-gavel" aria-hidden="true"></span>{{ tr('Send to legal') }}</button>
            </div>
          </div>
        </div>

        <template v-if="legal?.case">
        <!-- the legal case by stage (Ahmed, 17 Dec 2026, Preview 21): a stage chip shows that stage's fields; what earlier stages recorded is
             summarised above (✎ to correct it); Save moves the case to the chosen stage -->
        <div class="cl-card cl-br">
          <div class="cl-ch"><div class="cl-ci"><span class="fa fa-gavel"></span></div><h2>{{ tr('Legal case') }}</h2></div>
          <div class="cl-stages">
            <template v-if="canEditCase">
              <button v-for="(g, i) in legal.stages" :key="g.code" type="button" :class="{ on: i === efStageAt, done: i < efStageAt }" @click="ef.stageCode = g.code">{{ tr(g.name) }}</button>
              <small class="cl-sub" style="align-self:center;margin-left:6px">{{ tr('Click a stage to move the case, then Save') }}</small>
            </template>
            <template v-else><span v-for="(g, i) in legal.stages" :key="g.code" :class="{ on: i === stageAt, done: i < stageAt }">{{ tr(g.name) }}</span></template>
          </div>
          <div class="cl-form">
            <template v-if="doneStages.length">
              <div class="ix-sec ix-sec--done"><span class="fa fa-check" aria-hidden="true"></span>{{ tr(canEditCase ? 'Done so far' : 'The case') }}</div>
              <div class="ix-done">
                <template v-for="g in doneStages" :key="g.code">
                  <template v-for="f in stageFields[g.code] ?? []" :key="f.key">
                    <label v-if="unlocked.includes(g.code) && !f.ro" class="cl-f">
                      <small>{{ tr(g.name) }} · {{ tr(f.label).toLowerCase() }}</small>
                      <div class="ix"><span class="fa" :class="f.icon" aria-hidden="true"></span>
                        <select v-if="f.kind === 'select'" v-model="ef[f.key as EfKey]"><option v-for="o in f.options?.() ?? []" :key="o.code" :value="o.code">{{ tr(o.name) }}</option></select>
                        <input v-else-if="f.kind === 'date'" v-model="ef[f.key as EfKey]" type="date" :max="f.past ? c.today : undefined">
                        <input v-else-if="f.kind === 'amount'" v-model.number="ef[f.key as EfKey]" type="number" min="0" step="0.01">
                        <input v-else v-model="ef[f.key as EfKey]" :maxlength="f.max">
                      </div>
                    </label>
                    <div v-else class="cl-f">
                      <small>{{ tr(g.name) }} · {{ tr(f.label).toLowerCase() }}</small>
                      <div class="ix ro"><span class="fa" :class="f.icon" aria-hidden="true"></span><b :class="f.key === 'nextHearingDate' ? (hearingPast ? 'cl-hot' : 'cs-navy') : ''">{{ shown(f) }}</b>
                        <button v-if="canEditCase && !f.ro" type="button" class="ix-pen" :title="tr('Correct')" @click="unlocked.push(g.code)"><span class="fa fa-pencil" aria-hidden="true"></span></button>
                      </div>
                    </div>
                  </template>
                </template>
              </div>
            </template>

            <template v-if="canEditCase">
              <div class="ix-sec"><span class="fa fa-gavel" aria-hidden="true"></span>{{ tr(legal.stages[efStageAt]?.name ?? '') }}</div>
              <template v-for="f in stageFields[String(ef.stageCode)] ?? []" :key="f.key">
                <div v-if="f.ro" class="cl-f"><small>{{ tr(f.label) }}</small>
                  <div class="ix ro"><span class="fa" :class="f.icon" aria-hidden="true"></span><b>{{ shown(f) }}</b></div></div>
                <label v-else class="cl-f" :class="{ 'cl-wide': f.wide }"><small>{{ tr(f.label) }} <b v-if="isRequired(f)">*</b></small>
                  <div class="ix"><span class="fa" :class="f.icon" aria-hidden="true"></span>
                    <select v-if="f.kind === 'select'" v-model="ef[f.key as EfKey]">
                      <option v-if="!f.noBlank" value="">—</option>
                      <option v-for="o in f.options?.() ?? []" :key="o.code" :value="o.code">{{ tr(o.name) }}</option>
                    </select>
                    <input v-else-if="f.kind === 'date'" v-model="ef[f.key as EfKey]" type="date" :max="f.past ? c.today : undefined">
                    <input v-else-if="f.kind === 'amount'" v-model.number="ef[f.key as EfKey]" type="number" min="0" step="0.01">
                    <input v-else v-model="ef[f.key as EfKey]" :maxlength="f.max">
                  </div>
                </label>
              </template>
              <div v-if="ef.stageCode === 'IN_COURT'" class="cl-info"><span class="fa fa-info-circle" aria-hidden="true"></span> {{ tr('Record each hearing in Hearings below.') }}</div>
              <div class="cl-act">
                <button type="button" class="cl-btn" :disabled="!caseDirty" @click="resetCase">{{ tr('Cancel') }}</button>
                <button type="button" class="cl-btn cl-btn--pri" :disabled="saving || !caseDirty || missingRequired" @click="saveLegal"><span class="fa fa-check" aria-hidden="true"></span>{{ tr('Save') }}</button>
              </div>
            </template>
          </div>
        </div>

        <div class="cl-card cl-br">
          <div class="cl-ch"><div class="cl-ci"><span class="fa fa-money"></span></div><h2>{{ tr('Legal fees') }}</h2>
            <button v-if="legal.canEdit && !addingFee" type="button" class="cl-btn" style="margin-left:auto" @click="addingFee = true">
              <span class="fa fa-plus" aria-hidden="true"></span>{{ tr('Add fee') }}</button>
          </div>
          <table class="cl-t">
            <thead><tr><th>{{ tr('Date') }}</th><th>{{ tr('Fee description') }}</th><th class="cl-rr">{{ tr('Amount') }}</th><th>{{ tr('Charged to') }}</th></tr></thead>
            <tbody>
              <tr v-for="f in legal.case.fees" :key="f.feeId">
                <td>{{ formatDate(f.feeDate) }}</td><td>{{ f.feeName }}</td><td class="cl-rr">{{ formatAmount(f.amount) }}</td>
                <td><span class="cl-b" :class="f.chargedToCode === 'CUSTOMER' ? 'cl-po' : 'cl-b3'">{{ tr(f.chargedToCode === 'CUSTOMER' ? 'Customer' : 'Our expense') }}</span></td>
              </tr>
              <tr v-if="!legal.case.fees.length"><td colspan="4" class="cl-empty">{{ tr('No fees yet') }}</td></tr>
              <tr v-else class="cl-tot"><td colspan="2">{{ tr('Total') }}</td><td class="cl-rr">{{ formatAmount(feesTotalLegal) }}</td><td></td></tr>
            </tbody>
          </table>
          <div v-if="addingFee" class="cl-form">
              <div class="ix-sec"><span class="fa fa-plus-circle" aria-hidden="true"></span>{{ tr('New fee') }}</div>
            <label class="cl-f"><small>{{ tr('Date') }}</small><div class="ix"><span class="fa fa-calendar" aria-hidden="true"></span><input v-model="ff.feeDate" type="date" :max="c.today"></div></label>
            <label class="cl-f"><small>{{ tr('Fee description') }} <b>*</b></small><div class="ix"><span class="fa fa-file-text-o" aria-hidden="true"></span><input v-model="ff.feeName" maxlength="200"></div></label>
            <label class="cl-f"><small>{{ tr('Amount') }} <b>*</b></small><div class="ix"><span class="fa fa-money" aria-hidden="true"></span><input v-model.number="ff.amount" type="number" min="0" step="0.01"></div></label>
            <label class="cl-f"><small>{{ tr('Charged to') }} <b>*</b></small><div class="ix"><span class="fa fa-user" aria-hidden="true"></span><select v-model="ff.chargedTo"><option value="CUSTOMER">{{ tr('Customer') }}</option><option value="COMPANY">{{ tr('Our expense') }}</option></select></div></label>
            <div class="cl-act">
              <button type="button" class="cl-btn" @click="addingFee = false">{{ tr('Cancel') }}</button>
              <button type="button" class="cl-btn cl-btn--pri" :disabled="saving || !ff.feeName.trim() || !ff.amount" @click="saveFee">
                <span class="fa fa-check" aria-hidden="true"></span>{{ tr('Save') }}</button>
            </div>
          </div>
        </div>

        <div class="cl-card cl-br">
          <div class="cl-ch"><div class="cl-ci"><span class="fa fa-calendar"></span></div><h2>{{ tr('Hearings') }}</h2>
            <button v-if="legal.canEdit && !addingHearing" type="button" class="cl-btn" style="margin-left:auto" @click="addingHearing = true">
              <span class="fa fa-plus" aria-hidden="true"></span>{{ tr('Add hearing') }}</button>
          </div>
          <table class="cl-t">
            <thead><tr><th>{{ tr('Date') }}</th><th>{{ tr('What happened') }}</th><th>{{ tr('Next') }}</th></tr></thead>
            <tbody>
              <tr v-for="h in legal.case.hearings" :key="h.hearingId">
                <td>{{ formatDate(h.hearingDate) }}</td><td>{{ h.outcome }}</td><td>{{ h.nextHearingDate ? formatDate(h.nextHearingDate) : '' }}</td>
              </tr>
              <tr v-if="upcoming"><td>{{ formatDate(upcoming) }}</td><td class="cl-sub">— {{ tr('upcoming') }} —</td><td></td></tr>
              <tr v-if="!legal.case.hearings.length && !upcoming"><td colspan="3" class="cl-empty">{{ tr('No hearings yet') }}</td></tr>
            </tbody>
          </table>
          <div v-if="addingHearing" class="cl-form">
            <div class="ix-sec"><span class="fa fa-plus-circle" aria-hidden="true"></span>{{ tr('New hearing') }}</div>
            <label class="cl-f"><small>{{ tr('Date') }} <b>*</b></small><div class="ix"><span class="fa fa-calendar" aria-hidden="true"></span><input v-model="hf.date" type="date"></div></label>
            <label class="cl-f"><small>{{ tr('Next') }}</small><div class="ix"><span class="fa fa-calendar-plus-o" aria-hidden="true"></span><input v-model="hf.next" type="date"></div></label>
            <label class="cl-f cl-wide"><small>{{ tr('What happened') }} <b>*</b></small><div class="ix"><span class="fa fa-commenting-o" aria-hidden="true"></span><input v-model="hf.outcome" maxlength="500"></div></label>
            <div class="cl-act">
              <button type="button" class="cl-btn" @click="addingHearing = false">{{ tr('Cancel') }}</button>
              <button type="button" class="cl-btn cl-btn--pri" :disabled="saving || !hf.date || !hf.outcome.trim()" @click="saveHearing">
                <span class="fa fa-check" aria-hidden="true"></span>{{ tr('Save') }}</button>
            </div>
          </div>
        </div>
        </template>

        <div v-if="legal && !legal.case && !legal.canSend" class="cl-card cl-br">
          <div class="cl-empty">{{ tr('Not in legal. A Collections supervisor sends a finance to legal.') }}</div>
        </div>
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
import { tr } from '@/shared/layout/language'
import { formatDate, formatDateTime } from '@/shared/format/datetime'
import { formatAmount } from '@/shared/format/money'
import { onBeforeRouteLeave, useRoute, useRouter } from 'vue-router'
import { workflowService } from '@/modules/wfe/services/workflowService'
import type { WorkflowInboxTask } from '@/modules/wfe/models/workflow'
import {
  bucketClass, DUE_SOON, dueIn, channelIcons, collectionsApi, dm, paidInNames, promiseClass, promiseNames, settlementNames, settlementRowClass, waNumber,
  type ColCase, type ColLegal, type ColOption, type ColSettlement, type ColSettlements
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

const stageAt = computed(() => (legal.value?.stages ?? []).findIndex((g) => g.code === legal.value?.case?.stageCode))
const feesTotalLegal = computed(() => (legal.value?.case?.fees ?? []).reduce((t, f) => t + f.amount, 0))
/** the next hearing, while no hearing of that day is recorded */
const upcoming = computed(() => {
  const k = legal.value?.case
  return k?.nextHearingDate && !k.hearings.some((h) => h.hearingDate === k.nextHearingDate) ? k.nextHearingDate : null
})
/** the list with the case's own value kept when it is no longer active */
const withCurrent = (list: ColOption[], code: string, name: string) => (list.some((o) => o.code === code) ? list : [{ code, name }, ...list])

// the legal case form is open for a Collections supervisor until the case is closed: stages are clicked, one Save keeps everything (Preview 19);
// each stage has its own fields, the earlier stages are summarised above them (Preview 21)
const canEditCase = computed(() => !!legal.value?.canEdit && !!legal.value.case && legal.value.case.stageCode !== 'CLOSED')
type EfKey = 'stageCode' | 'caseTypeCode' | 'lawyerCode' | 'caseNumber' | 'courtName' | 'filedDate' | 'amountClaimed' | 'nextHearingDate'
  | 'judgmentDate' | 'judgmentResultCode' | 'amountAwarded' | 'enforcementDate' | 'amountRecovered' | 'closingReasonCode'
const AMOUNTS: EfKey[] = ['amountClaimed', 'amountAwarded', 'amountRecovered']
const ef = reactive<Record<EfKey, string | number | null>>({
  stageCode: '', caseTypeCode: '', lawyerCode: '', caseNumber: '', courtName: '', filedDate: '', amountClaimed: null, nextHearingDate: '',
  judgmentDate: '', judgmentResultCode: '', amountAwarded: null, enforcementDate: '', amountRecovered: null, closingReasonCode: ''
})
const efOf = (): Record<EfKey, string | number | null> | null => {
  const k = legal.value?.case
  return k ? {
    stageCode: k.stageCode, caseTypeCode: k.caseTypeCode, lawyerCode: k.lawyerCode, caseNumber: k.caseNumber ?? '', courtName: k.courtName ?? '',
    filedDate: k.filedDate ?? '', amountClaimed: k.amountClaimed, nextHearingDate: k.nextHearingDate ?? '', judgmentDate: k.judgmentDate ?? '',
    judgmentResultCode: k.judgmentResultCode ?? '', amountAwarded: k.amountAwarded, enforcementDate: k.enforcementDate ?? '',
    amountRecovered: k.amountRecovered, closingReasonCode: k.closingReasonCode ?? ''
  } : null
}
const unlocked = ref<string[]>([])
const resetCase = () => {
  const v = efOf()
  if (v) Object.assign(ef, v)
  unlocked.value = []
}
watch(() => legal.value?.case, resetCase)
const amountOf = (v: string | number | null) => (v == null || String(v) === '' ? null : Number(v))
const textOf = (v: string | number | null) => String(v ?? '').trim()
const efStageAt = computed(() => (legal.value?.stages ?? []).findIndex((g) => g.code === ef.stageCode))
const caseDirty = computed(() => {
  const v = efOf()
  if (!v || !canEditCase.value) return false
  return (Object.keys(v) as EfKey[]).some((k) => (AMOUNTS.includes(k) ? amountOf(v[k]) !== amountOf(ef[k]) : textOf(v[k]) !== textOf(ef[k])))
})

type StageField = {
  key: EfKey | 'sent' | 'reason' | 'hearings' | 'closed'; label: string; icon: string; kind?: 'text' | 'date' | 'amount' | 'select'
  options?: () => ColOption[]; max?: number; past?: boolean; ro?: boolean; wide?: boolean; noBlank?: boolean
}
const stageFields: Record<string, StageField[]> = {
  PREPARING: [
    { key: 'caseTypeCode', label: 'Case type', icon: 'fa-folder-open-o', kind: 'select', noBlank: true,
      options: () => (legal.value?.case ? withCurrent(legal.value.caseTypes, legal.value.case.caseTypeCode, legal.value.case.caseTypeName) : []) },
    { key: 'lawyerCode', label: 'Lawyer', icon: 'fa-user-circle-o', kind: 'select', noBlank: true,
      options: () => (legal.value?.case ? withCurrent(legal.value.lawyers, legal.value.case.lawyerCode, legal.value.case.lawyerName) : []) },
    { key: 'sent', label: 'Sent to legal', icon: 'fa-share', ro: true },
    { key: 'reason', label: 'Reason', icon: 'fa-commenting-o', ro: true }
  ],
  FILED: [
    { key: 'caseNumber', label: 'Case number', icon: 'fa-hashtag', max: 100 },
    { key: 'courtName', label: 'Court', icon: 'fa-university', max: 200 },
    { key: 'filedDate', label: 'Filed date', icon: 'fa-calendar-check-o', kind: 'date', past: true },
    { key: 'amountClaimed', label: 'Amount claimed', icon: 'fa-money', kind: 'amount' }
  ],
  IN_COURT: [
    { key: 'nextHearingDate', label: 'Next hearing', icon: 'fa-calendar', kind: 'date' },
    { key: 'hearings', label: 'Hearings', icon: 'fa-list', ro: true }
  ],
  JUDGMENT: [
    { key: 'judgmentDate', label: 'Judgment date', icon: 'fa-calendar-check-o', kind: 'date', past: true },
    { key: 'judgmentResultCode', label: 'Result', icon: 'fa-flag-checkered', kind: 'select', options: () => legal.value?.results ?? [] },
    { key: 'amountAwarded', label: 'Amount awarded', icon: 'fa-money', kind: 'amount' }
  ],
  ENFORCEMENT: [
    { key: 'enforcementDate', label: 'Enforcement start date', icon: 'fa-calendar-check-o', kind: 'date', past: true },
    { key: 'amountRecovered', label: 'Amount recovered so far', icon: 'fa-money', kind: 'amount' }
  ],
  CLOSED: [
    { key: 'closingReasonCode', label: 'Closing reason', icon: 'fa-flag', kind: 'select', options: () => legal.value?.closingReasons ?? [] },
    { key: 'closed', label: 'Closed', icon: 'fa-calendar-times-o', ro: true }
  ]
}
/** the stages before the chosen one (the supervisor), or up to the case's stage (read-only) */
const doneStages = computed(() => {
  const all = legal.value?.stages ?? []
  return canEditCase.value ? all.slice(0, Math.max(efStageAt.value, 0)) : all.slice(0, stageAt.value + 1)
})
const optionName = (list: ColOption[], code: string) => tr(list.find((o) => o.code === code)?.name ?? code)
/** a field's value as text, for the summary */
function shown(f: StageField): string {
  const k = legal.value?.case
  if (!k) return '—'
  if (f.key === 'sent') return `${formatDate(k.sentDate)} · ${k.sentByName}`
  if (f.key === 'reason') return k.reason || '—'
  if (f.key === 'hearings') return k.hearings.length ? `${k.hearings.length} ${tr('held')} · ${tr('last')} ${formatDate(k.hearings[k.hearings.length - 1]!.hearingDate)}` : tr('None yet')
  if (f.key === 'closed') return k.closedDate ? formatDate(k.closedDate) : formatDate(c.value?.today ?? '')
  const key = f.key as EfKey
  const v = canEditCase.value ? ef[key] : efOf()?.[key] ?? null
  if (v == null || String(v) === '') return '—'
  if (f.kind === 'amount') return formatAmount(Number(v))
  if (f.kind === 'date') return formatDate(String(v))
  if (f.kind === 'select') return optionName(f.options?.() ?? [], String(v))
  return String(v)
}
const isRequired = (f: StageField) => (ef.stageCode === 'JUDGMENT' && (f.key === 'judgmentDate' || f.key === 'judgmentResultCode'))
  || (ef.stageCode === 'CLOSED' && f.key === 'closingReasonCode')
const missingRequired = computed(() => (stageFields[String(ef.stageCode)] ?? []).some((f) => isRequired(f) && textOf(ef[f.key as EfKey]) === ''))
/** red only once the next hearing date has passed */
const hearingPast = computed(() => !!legal.value?.case?.nextHearingDate && !!c.value && legal.value.case.nextHearingDate < c.value.today)
const leaveOk = () => !caseDirty.value || window.confirm(tr('Leave without saving?'))

type Tab = 'collection' | 'settlement' | 'legal'
// from the Inbox approval task or the worklist's Settlements tab the page opens on Settlement
const tab = ref<Tab>(route.query.inboxId || route.query.tab === 'settlement' ? 'settlement' : 'collection')
const setTab = (t: Tab) => {
  if (t !== tab.value && (tab.value !== 'legal' || leaveOk())) tab.value = t
}
onBeforeRouteLeave(() => leaveOk())

async function legalCall(run: () => Promise<ColLegal>, done: string) {
  saving.value = true
  try {
    legal.value = await run()
    notice.value = tr(done)
    return true
  } catch (e) {
    error.value = e instanceof Error ? e.message : String(e)
    return false
  } finally {
    saving.value = false
  }
}

async function saveLegal() {
  const k = legal.value?.case
  if (!k) return
  if (ef.stageCode === 'CLOSED' && !window.confirm(tr('Close the legal case?'))) return
  const t = (key: EfKey) => textOf(ef[key]) || null
  if (await legalCall(() => collectionsApi.updateLegal(props.loanId, k.legalCaseId, {
    stageCode: String(ef.stageCode), caseTypeCode: String(ef.caseTypeCode), lawyerCode: String(ef.lawyerCode), caseNumber: t('caseNumber'),
    courtName: t('courtName'), filedDate: t('filedDate'), amountClaimed: amountOf(ef.amountClaimed), nextHearingDate: t('nextHearingDate'),
    judgmentDate: t('judgmentDate'), judgmentResultCode: t('judgmentResultCode'), amountAwarded: amountOf(ef.amountAwarded),
    enforcementDate: t('enforcementDate'), amountRecovered: amountOf(ef.amountRecovered), closingReasonCode: t('closingReasonCode')
  }), 'Legal case saved.')) resetCase()
}

const addingFee = ref(false)
const ff = reactive({ feeDate: '', feeName: '', amount: null as number | null, chargedTo: 'CUSTOMER' })
async function saveFee() {
  const k = legal.value?.case
  if (!k || !ff.amount) return
  if (await legalCall(() => collectionsApi.addFee(props.loanId, k.legalCaseId, ff.feeDate || null, ff.feeName.trim(), Number(ff.amount), ff.chargedTo), 'Fee added.')) {
    Object.assign(ff, { feeDate: '', feeName: '', amount: null, chargedTo: 'CUSTOMER' })
    addingFee.value = false
  }
}

const addingHearing = ref(false)
const hf = reactive({ date: '', outcome: '', next: '' })
async function saveHearing() {
  const k = legal.value?.case
  if (!k) return
  if (await legalCall(() => collectionsApi.addHearing(props.loanId, k.legalCaseId, hf.date, hf.outcome.trim(), hf.next || null), 'Hearing added.')) {
    Object.assign(hf, { date: '', outcome: '', next: '' })
    addingHearing.value = false
  }
}

const lf = reactive({ caseType: '', lawyer: '', reason: '' })
async function sendToLegal() {
  if (await legalCall(() => collectionsApi.sendToLegal(props.loanId, lf.caseType, lf.lawyer, lf.reason.trim()), 'Sent to legal.'))
    Object.assign(lf, { caseType: '', lawyer: '', reason: '' })
}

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
.cs-t { font-weight: 700; }
.cs-who { margin-left: auto; text-align: right; white-space: nowrap; }
</style>
