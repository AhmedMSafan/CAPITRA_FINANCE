<template>
  <!-- Add / Edit customer (redesigned 9 Dec 2026): choose who the customer is, then only that type's fields show.
       An individual has the ID card (both sides read in the browser), identity and contact; a company or a government body has its
       identity and contact. Classification is shared. Roles stay on the Customer 360 Roles tab. Errors open a pop-up and mark their fields. -->
  <Teleport to="body">
    <div v-if="visible" class="fx fc fc-modal-back" role="presentation" @click.self="close">
      <section class="fc-modal cd" :style="{ '--cd-from': JSON.stringify(tr('from card')), '--cd-checkit': JSON.stringify(tr('please check')) }" role="dialog" aria-modal="true" aria-labelledby="cd-title">
        <header class="cd-head">
          <span class="cd-avatar" aria-hidden="true">{{ initials }}</span>
          <div class="cd-title">
            <h2 id="cd-title">{{ title }}</h2>
            <small>
              <b v-if="form.clientNumber">{{ form.clientNumber }}</b>
              <span class="cd-pill" :class="form.isActive ? 'cd-pill--on' : ''">{{ tr(form.isActive ? 'Active' : 'Inactive') }}</span>
              <span>{{ tr(kind === 'I' ? 'Retail customer' : kind === 'G' ? 'Government customer' : 'Corporate customer') }}</span>
            </small>
          </div>
          <button type="button" class="cd-x" :disabled="saving" :aria-label="tr('Close')" @click="close"><span class="fa fa-times" aria-hidden="true"></span></button>
        </header>

        <div v-if="loading" class="fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading client...') }}</div>
        <div v-else class="cd-body">
          <!-- who the customer is -->
          <div class="cd-types" role="radiogroup" :aria-label="tr('Customer type')">
            <button v-for="t in TYPES" :key="t.kind" type="button" class="cd-type" :class="{ 'cd-type--on': kind === t.kind }" role="radio"
              :aria-checked="kind === t.kind" @click="setKind(t.kind)">
              <span class="cd-type-ic"><span class="fa" :class="t.icon" aria-hidden="true"></span></span>
              <span><b>{{ tr(t.label) }}</b><small>{{ tr(t.hint) }}</small></span>
            </button>
          </div>

          <!-- INDIVIDUAL -->
          <div v-if="kind === 'I'" class="cd-two">
            <div class="cd-sec">
              <h3><span class="cd-ic"><span class="fa fa-id-card-o" aria-hidden="true"></span></span>{{ tr('National ID card') }}
                <span v-if="reading" class="cd-state"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Reading... up to a minute') }}</span>
                <span v-else-if="readSides.size" class="cd-state cd-state--ok"><span class="fa fa-check-circle" aria-hidden="true"></span>{{ tr('Read') }}</span>
              </h3>
              <div v-for="side in SIDES" :key="side" class="cd-card">
                <button v-if="photo[side].url" type="button" class="cd-card-open" :aria-label="tr('View the photo in full')" @click="view(side)">
                  <img :src="photo[side].url!" :alt="tr(side === 'FRONT' ? 'Front' : 'Back')">
                  <span class="cd-card-zoom" aria-hidden="true"><span class="fa fa-search-plus"></span></span>
                </button>
                <span v-else class="cd-card-empty">
                  <span class="fa" :class="side === 'FRONT' ? 'fa-id-card-o' : 'fa-id-card'" aria-hidden="true"></span>
                  <b>{{ tr(side === 'FRONT' ? 'Front of the card' : 'Back of the card') }}</b>
                  <small>{{ tr(side === 'FRONT' ? 'National ID, name and address' : 'Job, gender, religion, marital status and expiry') }}</small>
                </span>
                <span v-if="readingSide === side" class="cd-card-scan" aria-hidden="true"></span>
                <div class="cd-card-bar">
                  <span class="cd-card-name">
                    <span class="fa" :class="readSides.has(side) ? 'fa-check-circle cd-ok' : 'fa-camera'" aria-hidden="true"></span>{{ tr(side === 'FRONT' ? 'Front' : 'Back') }}
                  </span>
                  <button v-if="photo[side].url" type="button" class="cd-btn cd-btn--sm" :title="tr('View the photo in full')" @click="view(side)">
                    <span class="fa fa-expand" aria-hidden="true"></span>{{ tr('View') }}</button>
                  <button v-if="photo[side].blob" type="button" class="cd-btn cd-btn--sm" :disabled="reading" @click="readSide(side)">
                    <span class="fa fa-refresh" aria-hidden="true"></span>{{ tr('Read again') }}</button>
                  <label class="cd-btn cd-btn--sm" :class="{ 'cd-btn--teal': !photo[side].url }">
                    <span class="fa fa-upload" aria-hidden="true"></span>{{ tr(photo[side].url ? 'Replace photo' : 'Load photo') }}
                    <input type="file" accept="image/jpeg,image/png,image/webp" hidden :disabled="reading" @change="choose(side, $event)">
                  </label>
                </div>
              </div>
              <p class="cd-readbox">
                <span class="fa fa-info-circle" aria-hidden="true"></span>
                <span v-if="fromCard.size">{{ tr('Green "from card" fields were read clearly. Orange "please check" fields may be wrong: compare them with the card.') }}</span>
                <span v-else>{{ tr('Load both sides of the card: the fields are filled from them, and you check them before you save.') }}</span>
              </p>
              <label v-if="fromCard.size" class="cd-confirm" :class="{ 'cd-bad': !!errors.cardChecked }">
                <input v-model="cardChecked" type="checkbox">
                <span>{{ tr('I checked the values read from the card against the card.') }}</span>
              </label>
            </div>

            <div class="cd-col">
              <div class="cd-sec">
                <h3><span class="cd-ic"><span class="fa fa-user-circle-o" aria-hidden="true"></span></span>{{ tr('Identity') }}<SecState :missing="missing.identity" /></h3>
                <div class="cd-grid">
                  <label class="cd-f cd-span3" :class="mark('nationalId')">
                    <span>{{ tr('National ID') }}<em> *</em></span>
                    <span class="cd-in"><span class="fa fa-hashtag" aria-hidden="true"></span>
                      <input v-model="form.nationalId" type="text" inputmode="numeric" maxlength="14" dir="ltr" :placeholder="tr('14 digits')" @input="unmark('nationalId')"></span>
                    <small v-if="errors.nationalId" class="cd-err">{{ tr(errors.nationalId[0] ?? '') }}</small>
                  </label>
                  <div v-if="facts || expired" class="cd-chips cd-span3">
                    <template v-if="facts">
                      <span class="cd-chip"><span class="fa fa-birthday-cake" aria-hidden="true"></span>{{ tr('Born') }} <bdi dir="ltr">{{ facts.birthDate }}</bdi> · {{ facts.age }} {{ tr('years') }}</span>
                      <span class="cd-chip"><span class="fa" :class="facts.gender === 'Male' ? 'fa-mars' : 'fa-venus'" aria-hidden="true"></span>{{ tr(facts.gender) }}</span>
                      <span v-if="facts.governorate" class="cd-chip"><span class="fa fa-map-marker" aria-hidden="true"></span>{{ tr('Born in') }} {{ tr(facts.governorate) }}</span>
                    </template>
                    <span v-if="expired" class="cd-chip cd-chip--warn"><span class="fa fa-exclamation-triangle" aria-hidden="true"></span>{{ tr('The ID card has expired') }}</span>
                  </div>
                  <label class="cd-f cd-span2" :class="mark('clientNameAr')">
                    <span>{{ tr('Full name (Arabic)') }}<em> *</em></span>
                    <span class="cd-in"><input v-model="form.clientNameAr" type="text" maxlength="500" dir="rtl" class="cd-ar" @input="unmark('clientNameAr')"></span>
                  </label>
                  <label class="cd-f" :class="mark('nationality')">
                    <span>{{ tr('Nationality') }}</span>
                    <span class="cd-in"><span class="fa fa-flag-o" aria-hidden="true"></span><input v-model="form.nationality" type="text" maxlength="100" @input="unmark('nationality')"></span>
                  </label>
                  <label class="cd-f cd-span2" :class="mark('clientName')">
                    <span>{{ tr('Full name (English)') }}<em> *</em></span>
                    <span class="cd-in"><input v-model="form.clientName" type="text" maxlength="500"></span>
                  </label>
                  <label class="cd-f" :class="mark('idExpiryDate')">
                    <span>{{ tr('ID expiry date') }}</span>
                    <span class="cd-in"><span class="fa fa-calendar" aria-hidden="true"></span><input v-model="form.idExpiryDate" type="date" @input="unmark('idExpiryDate')"></span>
                  </label>
                  <label class="cd-f" :class="mark('gender')">
                    <span>{{ tr('Gender') }}</span>
                    <span class="cd-in"><span class="fa fa-venus-mars" aria-hidden="true"></span>
                      <select v-model="form.gender" @change="unmark('gender')"><option :value="null"></option><option v-for="g in GENDERS" :key="g" :value="g">{{ tr(LABEL[g]) }}</option></select></span>
                  </label>
                  <label class="cd-f" :class="mark('religion')">
                    <span>{{ tr('Religion') }}</span>
                    <span class="cd-in"><span class="fa fa-book" aria-hidden="true"></span>
                      <select v-model="form.religion" @change="unmark('religion')"><option :value="null"></option><option v-for="r in RELIGIONS" :key="r" :value="r">{{ tr(LABEL[r]) }}</option></select></span>
                  </label>
                  <label class="cd-f" :class="mark('maritalStatus')">
                    <span>{{ tr('Marital status') }}</span>
                    <span class="cd-in"><span class="fa fa-heart-o" aria-hidden="true"></span>
                      <select v-model="form.maritalStatus" @change="unmark('maritalStatus')"><option :value="null"></option><option v-for="m in MARITAL" :key="m" :value="m">{{ tr(LABEL[m]) }}</option></select></span>
                  </label>
                  <label class="cd-f cd-span3" :class="mark('occupation')">
                    <span>{{ tr('Job') }}</span>
                    <span class="cd-in"><span class="fa fa-briefcase" aria-hidden="true"></span><input v-model="form.occupation" type="text" maxlength="150" dir="auto" @input="unmark('occupation')"></span>
                  </label>
                </div>
              </div>

              <div class="cd-sec">
                <h3><span class="cd-ic"><span class="fa fa-phone" aria-hidden="true"></span></span>{{ tr('Contact') }}<SecState :missing="missing.contact" /></h3>
                <div class="cd-grid">
                  <label class="cd-f" :class="mark('mobileNumber')">
                    <span>{{ tr('Mobile') }}<em> *</em></span>
                    <span class="cd-in"><span class="fa fa-mobile" aria-hidden="true"></span><input v-model="form.mobileNumber" type="tel" maxlength="30" dir="ltr"></span>
                  </label>
                  <label class="cd-f">
                    <span>{{ tr('Second phone') }}</span>
                    <span class="cd-in"><span class="fa fa-phone" aria-hidden="true"></span><input v-model="form.phoneNumber" type="tel" maxlength="30" dir="ltr"></span>
                  </label>
                  <label class="cd-f">
                    <span>{{ tr('Email') }}</span>
                    <span class="cd-in"><span class="fa fa-envelope-o" aria-hidden="true"></span><input v-model="form.email" type="email" maxlength="200" placeholder="name@example.com"></span>
                  </label>
                  <label class="cd-f cd-span2" :class="mark('addressLine')">
                    <span>{{ tr('Home address') }}</span>
                    <span class="cd-in"><span class="fa fa-home" aria-hidden="true"></span><input v-model="form.addressLine" type="text" maxlength="300" dir="auto" @input="unmark('addressLine')"></span>
                  </label>
                  <label class="cd-f" :class="mark('governorate')">
                    <span>{{ tr('Governorate') }}</span>
                    <span class="cd-in"><span class="fa fa-map-o" aria-hidden="true"></span>
                      <select v-model="form.governorate" @change="unmark('governorate')"><option :value="null"></option><option v-for="g in withCurrent(GOVERNORATE_NAMES, form.governorate ?? '')" :key="g" :value="g">{{ tr(g) }}</option></select></span>
                  </label>
                </div>
              </div>

              <!-- FRA income check (Ahmed, 16 Dec 2026): New Finance starts from these and saves back what it used -->
              <div class="cd-sec">
                <h3><span class="cd-ic cd-ic--amber"><span class="fa fa-money" aria-hidden="true"></span></span>{{ tr('Income (DBR)') }}<HelpTip :title="tr('DBR (debt burden ratio)')">
                  <p>{{ tr('The share of the customer\'s monthly income that goes to finance instalments. FRA limit: 50%.') }}</p>
                <code>DBR = ({{ tr('our other finances') }} + {{ tr('other lenders') }} + {{ tr('this finance') }}) ÷ {{ tr('verified monthly income') }} × 100</code>
                <p>{{ tr('Our other finances are added automatically (active and in approval). Other lenders come from the customer\'s statements.') }}</p>
                </HelpTip></h3>
                <div class="cd-grid cd-grid--bottom">
                  <label class="cd-f">
                    <span>{{ tr('Verified monthly income') }} ({{ tr('EGP') }})</span>
                    <span class="cd-in"><span class="fa fa-money" aria-hidden="true"></span><input v-model.number="form.monthlyIncomeAmount" type="number" min="0" step="any" dir="ltr"></span>
                  </label>
                  <label class="cd-f">
                    <span>{{ tr("Other lenders' instalments / month") }} ({{ tr('EGP') }})</span>
                    <span class="cd-in"><span class="fa fa-bank" aria-hidden="true"></span><input v-model.number="form.otherLendersInstalmentsAmount" type="number" min="0" step="any" dir="ltr"></span>
                  </label>
                  <label class="cd-f">
                    <span>{{ tr('Verified on') }}</span>
                    <span class="cd-in"><span class="fa fa-calendar" aria-hidden="true"></span><input v-model="form.incomeVerifiedDate" type="date" dir="ltr"></span>
                  </label>
                </div>
              </div>
            </div>
          </div>

          <!-- COMPANY or GOVERNMENT -->
          <template v-else>
            <div class="cd-sec">
              <h3><span class="cd-ic"><span class="fa" :class="kind === 'G' ? 'fa-university' : 'fa-building-o'" aria-hidden="true"></span></span>{{ tr(kind === 'G' ? 'Government body' : 'Company identity') }}<SecState :missing="missing.identity" /></h3>
              <div class="cd-grid">
                <label class="cd-f cd-span2" :class="mark('clientName')">
                  <span>{{ tr('Legal name (English)') }}<em> *</em></span>
                  <span class="cd-in"><input v-model="form.clientName" type="text" maxlength="500"></span>
                </label>
                <label class="cd-f">
                  <span>{{ tr('Short name') }}</span>
                  <span class="cd-in"><input v-model="form.shortName" type="text" maxlength="100"></span>
                </label>
                <label class="cd-f cd-span2" :class="mark('clientNameAr')">
                  <span>{{ tr('Legal name (Arabic)') }}<em> *</em></span>
                  <span class="cd-in"><input v-model="form.clientNameAr" type="text" maxlength="500" dir="rtl" class="cd-ar"></span>
                </label>
                <label class="cd-f" :class="mark('legalStructure')">
                  <span>{{ tr('Legal structure') }}<em> *</em></span>
                  <span class="cd-in"><span class="fa fa-sitemap" aria-hidden="true"></span>
                    <select v-model="form.legalStructure"><option value="" disabled></option><option v-for="t in withCurrent(LEGAL_STRUCTURES, form.legalStructure)" :key="t" :value="t">{{ tr(t) }}</option></select></span>
                </label>
                <label class="cd-f" :class="mark('registrationNumber')">
                  <span>{{ tr('Commercial register no.') }}<em v-if="kind === 'C'"> *</em></span>
                  <span class="cd-in"><span class="fa fa-file-text-o" aria-hidden="true"></span><input v-model="form.registrationNumber" type="text" maxlength="50" dir="ltr"></span>
                </label>
                <label class="cd-f" :class="mark('taxNumber')">
                  <span>{{ tr('Tax card no.') }}<em v-if="kind === 'C'"> *</em></span>
                  <span class="cd-in"><span class="fa fa-file-o" aria-hidden="true"></span><input v-model="form.taxNumber" type="text" maxlength="50" dir="ltr"></span>
                </label>
                <label class="cd-f">
                  <span>{{ tr('VAT no.') }}</span>
                  <span class="cd-in"><span class="fa fa-percent" aria-hidden="true"></span><input v-model="form.vatNumber" type="text" maxlength="50" dir="ltr"></span>
                </label>
                <label v-if="kind === 'C'" class="cd-f">
                  <span>{{ tr('Segment') }}</span>
                  <span class="cd-in"><span class="fa fa-tag" aria-hidden="true"></span>
                    <select v-model="form.clientType"><option v-for="t in withCurrent(SEGMENTS, form.clientType)" :key="t" :value="t">{{ tr(t) }}</option></select></span>
                </label>
                <label class="cd-f">
                  <span>{{ tr('Activity') }}</span>
                  <span class="cd-in"><span class="fa fa-industry" aria-hidden="true"></span><input v-model="form.businessActivity" type="text" maxlength="200" dir="auto"></span>
                </label>
                <label class="cd-f">
                  <span>{{ tr('Established') }}</span>
                  <span class="cd-in"><span class="fa fa-calendar" aria-hidden="true"></span><input v-model="form.establishedDate" type="date"></span>
                </label>
              </div>
            </div>
            <div class="cd-sec">
              <h3><span class="cd-ic"><span class="fa fa-phone" aria-hidden="true"></span></span>{{ tr('Contact') }}<SecState :missing="missing.contact" /></h3>
              <div class="cd-grid">
                <label class="cd-f">
                  <span>{{ tr('Phone') }}</span>
                  <span class="cd-in"><span class="fa fa-phone" aria-hidden="true"></span><input v-model="form.phoneNumber" type="tel" maxlength="30" dir="ltr"></span>
                </label>
                <label class="cd-f">
                  <span>{{ tr('Email') }}</span>
                  <span class="cd-in"><span class="fa fa-envelope-o" aria-hidden="true"></span><input v-model="form.email" type="email" maxlength="200" placeholder="finance@example.com"></span>
                </label>
                <label class="cd-f">
                  <span>{{ tr('Website') }}</span>
                  <span class="cd-in"><span class="fa fa-globe" aria-hidden="true"></span><input v-model="form.website" type="text" maxlength="500" placeholder="https://..."></span>
                </label>
                <label class="cd-f cd-span2">
                  <span>{{ tr('Registered address') }}</span>
                  <span class="cd-in"><span class="fa fa-map-marker" aria-hidden="true"></span><input v-model="form.addressLine" type="text" maxlength="300" dir="auto"></span>
                </label>
                <label class="cd-f">
                  <span>{{ tr('Governorate') }}</span>
                  <span class="cd-in"><span class="fa fa-map-o" aria-hidden="true"></span>
                    <select v-model="form.governorate"><option :value="null"></option><option v-for="g in withCurrent(GOVERNORATE_NAMES, form.governorate ?? '')" :key="g" :value="g">{{ tr(g) }}</option></select></span>
                </label>
              </div>
              <p class="cd-note"><span class="fa fa-info-circle" aria-hidden="true"></span>{{ tr('Owners, signatories and bank accounts stay in Customer 360 > Parties and Bank Accounts.') }}</p>
            </div>
          </template>

          <!-- shared -->
          <div class="cd-sec">
            <h3><span class="cd-ic"><span class="fa fa-tags" aria-hidden="true"></span></span>{{ tr('Classification') }}<SecState :missing="missing.classification" /></h3>
            <div class="cd-grid cd-grid--4">
              <label class="cd-f" :class="mark('clientNumber')">
                <span>{{ tr('Customer number') }}<em v-if="!clientId"> *</em></span>
                <span class="cd-in"><span class="fa fa-barcode" aria-hidden="true"></span><input v-model="form.clientNumber" type="text" maxlength="20" :disabled="!!clientId" dir="ltr"></span>
              </label>
              <label class="cd-f" :class="mark('countryId')">
                <span>{{ tr('Country') }}<em> *</em></span>
                <span class="cd-in"><span class="fa fa-globe" aria-hidden="true"></span>
                  <select v-model.number="form.countryId"><option :value="0" disabled>{{ tr('Select country') }}</option><option v-for="c in options.countries" :key="c.value" :value="Number(c.value)">{{ c.label }}</option></select></span>
              </label>
              <label class="cd-f" :class="mark('baseCurrencyId')">
                <span>{{ tr('Base currency') }}<em> *</em></span>
                <span class="cd-in"><span class="fa fa-money" aria-hidden="true"></span>
                  <select v-model.number="form.baseCurrencyId"><option :value="0" disabled>{{ tr('Select currency') }}</option><option v-for="c in options.currencies" :key="c.value" :value="Number(c.value)">{{ c.label }}</option></select></span>
              </label>
              <label class="cd-f" :class="mark('statusId')">
                <span>{{ tr('Status ID') }}</span>
                <span class="cd-in"><span class="fa fa-circle-o" aria-hidden="true"></span><input v-model.number="form.statusId" type="number" min="0"></span>
              </label>
            </div>
            <div class="cd-toggles">
              <label class="cd-tg"><input v-model="form.isActive" type="checkbox"><b aria-hidden="true"></b>{{ tr('Active') }}</label>
              <label class="cd-tg"><input v-model="form.isRelatedParty" type="checkbox"><b aria-hidden="true"></b>{{ tr('Related party') }}</label>
            </div>
          </div>
        </div>

        <footer class="cd-foot">
          <span class="cd-prog">
            <span v-for="(s, i) in sections" :key="i" class="cd-bar" :class="{ 'cd-bar--off': s.length }"></span>
            {{ doneCount }} {{ tr('of') }} {{ sections.length }} {{ tr('sections complete') }}
          </span>
          <small v-if="!clientId" class="cd-foot-note">{{ tr('A new customer starts as a Client. Add its other roles in Customer 360.') }}</small>
          <button type="button" class="cd-btn" :disabled="saving" @click="close">{{ tr('Cancel') }}</button>
          <button type="button" class="cd-btn cd-btn--save" :disabled="saving || loading || reading" @click="save">
            <span class="fa" :class="saving ? 'fa-spinner fa-spin' : 'fa-check'" aria-hidden="true"></span>{{ tr('Save customer') }}
          </button>
        </footer>
      </section>

      <!-- the original photo in full, to compare with the values read; it can be turned and zoomed -->
      <div v-if="viewing && photo[viewing].url" class="cd-viewer" role="dialog" aria-modal="true" :aria-label="tr('Photo')" @click.self="viewing = null" @keydown.esc.stop="viewing = null">
        <div class="cd-viewer-bar">
          <b>{{ tr(viewing === 'FRONT' ? 'Front of the card' : 'Back of the card') }}</b>
          <button v-if="photo[otherSide].url" type="button" class="cd-btn cd-btn--sm" @click="view(otherSide)">
            <span class="fa fa-exchange" aria-hidden="true"></span>{{ tr(otherSide === 'FRONT' ? 'Front' : 'Back') }}</button>
          <button type="button" class="cd-btn cd-btn--sm" :title="tr('Turn left')" @click="turn = (turn + 270) % 360"><span class="fa fa-rotate-left" aria-hidden="true"></span></button>
          <button type="button" class="cd-btn cd-btn--sm" :title="tr('Turn right')" @click="turn = (turn + 90) % 360"><span class="fa fa-rotate-right" aria-hidden="true"></span></button>
          <button type="button" class="cd-btn cd-btn--sm" @click="zoomed = !zoomed">
            <span class="fa" :class="zoomed ? 'fa-compress' : 'fa-search-plus'" aria-hidden="true"></span>{{ tr(zoomed ? 'Fit' : 'Actual size') }}</button>
          <button ref="viewerClose" type="button" class="cd-btn cd-btn--sm" :aria-label="tr('Close')" @click="viewing = null"><span class="fa fa-times" aria-hidden="true"></span></button>
        </div>
        <div class="cd-viewer-body" :class="{ 'cd-viewer-body--zoom': zoomed }" @click.self="viewing = null">
          <img :src="photo[viewing].url!" :alt="tr(viewing === 'FRONT' ? 'Front of the card' : 'Back of the card')"
            :class="{ 'cd-turned': turn % 180 !== 0 }" :style="{ transform: `rotate(${turn}deg)` }">
        </div>
      </div>
    </div>
  </Teleport>
</template>

<script setup lang="ts">
import HelpTip from '@/shared/components/HelpTip.vue'
import { computed, defineComponent, h, nextTick, reactive, ref, watch } from 'vue'
import { ApiError } from '@/shared/api/http'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { tr } from '@/shared/layout/language'
import { crmApi, type CrmClientForm, type CrmClientOptions } from '../api/crm.api'
import { GOVERNORATE_NAMES, idFacts } from '../utils/egyptId'

// clientId null = Add Client
const props = defineProps<{ clientId: number | null }>()
const visible = defineModel<boolean>('visible', { required: true })
const emit = defineEmits<{ saved: [client: CrmClientForm] }>()

// who the customer is: I = individual (INDIVIDUAL), C = company (CORPORATE or SME), G = government (GOVERNMENT)
type Kind = 'I' | 'C' | 'G'
const TYPES: { kind: Kind; icon: string; label: string; hint: string }[] = [
  { kind: 'I', icon: 'fa-user', label: 'Individual', hint: 'A person: national ID, consumer finance' },
  { kind: 'C', icon: 'fa-building', label: 'Company', hint: 'Corporate or SME: register and tax card' },
  { kind: 'G', icon: 'fa-university', label: 'Government', hint: 'A public body' }
]
const SEGMENTS = ['CORPORATE', 'SME']
const LEGAL_STRUCTURES = ['LLC', 'JSC', 'PARTNERSHIP', 'SOLE']
const GENDERS = ['MALE', 'FEMALE']
const RELIGIONS = ['MUSLIM', 'CHRISTIAN', 'OTHER']
const MARITAL = ['SINGLE', 'MARRIED', 'DIVORCED', 'WIDOWED']
const LABEL: Record<string, string> = {
  MALE: 'Male', FEMALE: 'Female', MUSLIM: 'Muslim', CHRISTIAN: 'Christian', OTHER: 'Other',
  SINGLE: 'Single', MARRIED: 'Married', DIVORCED: 'Divorced', WIDOWED: 'Widowed'
}

const empty = (): CrmClientForm => ({
  clientId: null, clientNumber: '', clientName: '', clientNameAr: '', shortName: null, clientType: 'INDIVIDUAL', clientRoleCode: null,
  legalStructure: 'INDIVIDUAL', registrationNumber: null, taxNumber: null, email: null, phoneNumber: null, mobileNumber: null, website: null,
  countryId: 0, baseCurrencyId: 0, statusId: 0, isActive: true, isSupplier: false, isRelatedParty: false, nationalId: null,
  nationality: null, idExpiryDate: null, gender: null, religion: null, maritalStatus: null, occupation: null, addressLine: null, governorate: null,
  monthlyIncomeAmount: null, otherLendersInstalmentsAmount: null, incomeVerifiedDate: null,
  vatNumber: null, businessActivity: null, establishedDate: null
})

const form = reactive<CrmClientForm>(empty())
const kind = computed<Kind>(() => {
  const t = form.clientType.toUpperCase()
  return t === 'INDIVIDUAL' ? 'I' : t === 'GOVERNMENT' ? 'G' : 'C'
})
/** An individual's legal structure is always INDIVIDUAL; a company or government body chooses its own. */
function setKind(k: Kind) {
  if (k === kind.value) return
  form.clientType = k === 'I' ? 'INDIVIDUAL' : k === 'G' ? 'GOVERNMENT' : 'CORPORATE'
  form.legalStructure = k === 'I' ? 'INDIVIDUAL' : form.legalStructure === 'INDIVIDUAL' ? '' : form.legalStructure
  errors.value = {}
}

const title = computed(() => form.clientName.trim() || form.clientNameAr.trim() || tr(props.clientId ? 'Edit customer' : 'New customer'))
const initials = computed(() => {
  const words = (form.clientName.trim() || form.clientNameAr.trim()).split(/\s+/).filter(Boolean)
  if (!words.length) return kind.value === 'I' ? '?' : '#'
  return ((words[0]![0] ?? '') + (words.length > 1 ? words[words.length - 1]![0] ?? '' : '')).toUpperCase()
})

// the ID card photos: what is shown, the picture to read, and a newly chosen file saved with the customer
type Side = 'FRONT' | 'BACK'
const SIDES: Side[] = ['FRONT', 'BACK']
const photo = reactive<Record<Side, { url: string | null; blob: Blob | null; file: File | null }>>({
  FRONT: { url: null, blob: null, file: null }, BACK: { url: null, blob: null, file: null }
})
const readingSide = ref<Side | null>(null)
const reading = computed(() => readingSide.value !== null)
// the full-size viewer: which side, turned how far, fitted or at its actual size
const viewing = ref<Side | null>(null)
const turn = ref(0)
const zoomed = ref(false)
const viewerClose = ref<HTMLButtonElement | null>(null)
const otherSide = computed<Side>(() => (viewing.value === 'FRONT' ? 'BACK' : 'FRONT'))
function view(side: Side) {
  viewing.value = side
  turn.value = 0
  zoomed.value = false
  void nextTick(() => viewerClose.value?.focus())
}
const readSides = ref(new Set<Side>())
// the fields filled from the card: true when the reader was sure ("from card"), false when the user must check it ("please check");
// a field loses its mark when the user changes it
const fromCard = ref(new Map<string, boolean>())
const unmark = (field: string) => { if (fromCard.value.has(field)) { const m = new Map(fromCard.value); m.delete(field); fromCard.value = m } }
// the user confirms the values read from the card before saving
const cardChecked = ref(false)
// the national ID as read from each side: both sides agreeing makes it sure
const idRead = ref<Partial<Record<Side, string>>>({})
const SURE = 0.6
const facts = computed(() => idFacts(form.nationalId))
const expired = computed(() => !!form.idExpiryDate && form.idExpiryDate < new Date().toISOString().slice(0, 10))

function clearPhotos() {
  for (const s of SIDES) {
    if (photo[s].url) URL.revokeObjectURL(photo[s].url!)
    photo[s] = { url: null, blob: null, file: null }
  }
  readSides.value = new Set()
  fromCard.value = new Map()
  idRead.value = {}
  cardChecked.value = false
}
async function choose(side: Side, e: Event) {
  const input = e.target as HTMLInputElement
  const file = input.files?.[0]
  input.value = ''
  if (!file) return
  if (photo[side].url) URL.revokeObjectURL(photo[side].url!)
  photo[side] = { url: URL.createObjectURL(file), blob: file, file }
  await readSide(side)
}
/**
 * Reads one side of the card with the ID card reader on our server and puts what was found into the form: a field the reader was
 * sure of is marked "from card", the others "please check". The user checks them against the card, then saves.
 */
async function readSide(side: Side) {
  const blob = photo[side].blob
  if (!blob || reading.value) return
  readingSide.value = side
  const marks = new Map(fromCard.value)
  let filled = 0
  const put = <K extends keyof CrmClientForm>(field: K, value: CrmClientForm[K] | null | undefined, sure: boolean) => {
    if (value === null || value === undefined || value === '') return
    // what the user typed is kept: the card fills an empty field, or one it filled before
    const now = form[field]
    if (now !== null && now !== undefined && now !== '' && !marks.has(field)) return
    form[field] = value as CrmClientForm[K]
    marks.set(field, sure)
    filled++
  }
  try {
    const r = await crmApi.readIdCard(side, blob)
    const f = (k: string) => r.fields[k] ?? { value: null, confidence: 0 }
    const sure = (k: string) => f(k).confidence >= SURE
    const nid = f('nationalId')
    if (nid.value) {
      idRead.value = { ...idRead.value, [side]: nid.value }
      const other = idRead.value[side === 'FRONT' ? 'BACK' : 'FRONT']
      // the two sides agreeing makes the number sure; disagreeing, the surer reading is kept and must be checked
      if (other === nid.value) put('nationalId', nid.value, true)
      else if (!other || !marks.has('nationalId') || nid.confidence > 0.75) put('nationalId', nid.value, sure('nationalId') && !other)
      else marks.set('nationalId', false)
    }
    if (side === 'FRONT') {
      put('clientNameAr', f('nameAr').value, sure('nameAr'))
      put('addressLine', f('address').value, sure('address'))
      put('governorate', f('governorate').value, sure('governorate'))
    } else {
      put('occupation', f('occupation').value, sure('occupation'))
      put('gender', f('gender').value, sure('gender'))
      put('religion', f('religion').value, sure('religion'))
      put('maritalStatus', f('maritalStatus').value, sure('maritalStatus'))
      put('idExpiryDate', f('expiryDate').value, sure('expiryDate'))
    }
    const idf = idFacts(form.nationalId)
    if (idf && !form.gender) put('gender', idf.gender === 'Male' ? 'MALE' : 'FEMALE', marks.get('nationalId') ?? false)
    if (idf && !form.nationality) put('nationality', 'Egyptian', true)
    readSides.value = new Set([...readSides.value, side])
    fromCard.value = marks
    cardChecked.value = false
    if (filled) showSuccess(tr('Read from the card. Check the marked fields, then save.'))
    else showError(tr('Nothing could be read from this photo. Try a sharper, straight photo of the card.'))
  } catch (err) {
    showError(err instanceof Error ? tr(err.message) : String(err))
  } finally {
    readingSide.value = null
  }
}

const options = ref<CrmClientOptions>({ countries: [], currencies: [], clientRoles: [] })
const errors = ref<Record<string, string[]>>({})
const loading = ref(false)
const saving = ref(false)

const mark = (field: string) => ({
  'cd-bad': !!errors.value[field], 'cd-read': fromCard.value.get(field) === true, 'cd-check': fromCard.value.get(field) === false
})
// a value saved before (e.g. PROSPECT, HOLDING) stays selectable even when it is not in the list
const withCurrent = (list: string[], value: string) => (value && !list.includes(value) ? [...list, value] : list)
const blank = (v: string | null | undefined) => !v || !v.trim()

// what each section still needs, for its header and the footer
const missing = computed(() => {
  const identity: string[] = []
  const contact: string[] = []
  const classification: string[] = []
  if (kind.value === 'I') {
    if (blank(form.nationalId)) identity.push('National ID')
    if (blank(form.clientNameAr)) identity.push('Arabic name')
    if (blank(form.clientName)) identity.push('English name')
    if (blank(form.mobileNumber)) contact.push('Mobile')
  } else {
    if (blank(form.clientName)) identity.push('English name')
    if (blank(form.clientNameAr)) identity.push('Arabic name')
    if (blank(form.legalStructure)) identity.push('Legal structure')
    if (kind.value === 'C' && blank(form.registrationNumber)) identity.push('Commercial register')
    if (kind.value === 'C' && blank(form.taxNumber)) identity.push('Tax card')
  }
  if (!props.clientId && blank(form.clientNumber)) classification.push('Customer number')
  if (!form.countryId) classification.push('Country')
  if (!form.baseCurrencyId) classification.push('Base currency')
  return { identity, contact, classification }
})
const sections = computed(() => [missing.value.identity, missing.value.contact, missing.value.classification])
const doneCount = computed(() => sections.value.filter((s) => !s.length).length)

// a section's header: Complete, or what it still needs
const SecState = defineComponent({
  props: { missing: { type: Array as () => string[], required: true } },
  setup(p) {
    return () => p.missing.length
      ? h('span', { class: 'cd-state cd-state--todo' }, [h('span', { class: 'fa fa-exclamation-circle', 'aria-hidden': 'true' }), p.missing.map((m) => tr(m)).join(', ') + ' ' + tr('missing')])
      : h('span', { class: 'cd-state cd-state--ok' }, [h('span', { class: 'fa fa-check-circle', 'aria-hidden': 'true' }), tr('Complete')])
  }
})

// the checks before calling the API; the server checks the same
function check(): Record<string, string[]> {
  const e: Record<string, string[]> = {}
  if (!props.clientId && blank(form.clientNumber)) e.clientNumber = ['Client Number is required.']
  if (blank(form.clientName)) e.clientName = ['Client Name is required.']
  if (blank(form.clientNameAr)) e.clientNameAr = ['Arabic Client Name is required.']
  if (kind.value === 'I') {
    if (fromCard.value.size && !cardChecked.value) e.cardChecked = ['Tick "I checked the values read from the card" after comparing them with the card.']
    if (blank(form.nationalId)) e.nationalId = ['National ID is required.']
    if (blank(form.mobileNumber)) e.mobileNumber = ['Mobile is required.']
  } else {
    if (blank(form.legalStructure)) e.legalStructure = ['Legal Structure is required.']
    if (kind.value === 'C' && blank(form.registrationNumber)) e.registrationNumber = ['Commercial register no. is required.']
    if (kind.value === 'C' && blank(form.taxNumber)) e.taxNumber = ['Tax card no. is required.']
  }
  return e
}

function report(e: Record<string, string[]>) {
  errors.value = e
  showError(Object.values(e).flat().map((m) => tr(m)).join('\n'))
}

async function save() {
  const e = check()
  if (Object.keys(e).length) return report(e)
  errors.value = {}
  saving.value = true
  try {
    const amount = (v: unknown) => (v === null || v === undefined || v === '' ? null : Number(v))
    const body: CrmClientForm = {
      ...form, idExpiryDate: form.idExpiryDate || null, establishedDate: form.establishedDate || null,
      monthlyIncomeAmount: amount(form.monthlyIncomeAmount), otherLendersInstalmentsAmount: amount(form.otherLendersInstalmentsAmount),
      incomeVerifiedDate: form.incomeVerifiedDate || null
    }
    const saved = props.clientId ? await crmApi.update(props.clientId, body) : await crmApi.create(body)
    // the ID card photos chosen go with an individual
    const id = props.clientId ?? saved.clientId
    if (id && kind.value === 'I') for (const s of SIDES) if (photo[s].file) await crmApi.saveIdImage(id, s, photo[s].file!)
    visible.value = false
    showSuccess(tr(props.clientId ? 'Client updated.' : 'Client created.'))
    emit('saved', saved)
  } catch (err) {
    if (err instanceof ApiError && err.problem?.errors) report(err.problem.errors)
    else showError(err instanceof Error ? err.message : String(err))
  } finally {
    saving.value = false
  }
}

function close() {
  if (!saving.value) visible.value = false
}

watch(visible, async (open) => {
  viewing.value = null
  if (!open) return
  Object.assign(form, empty())
  errors.value = {}
  clearPhotos()
  loading.value = true
  try {
    const [opts, client] = await Promise.all([crmApi.options(), props.clientId ? crmApi.client(props.clientId) : Promise.resolve(null)])
    options.value = opts
    if (client) Object.assign(form, client)
    if (props.clientId) {
      const saved = await crmApi.idImages(props.clientId).catch(() => [])
      for (const img of saved) {
        const b = await crmApi.idImageFile(props.clientId, img.sideCode).catch(() => null)
        if (b) photo[img.sideCode] = { url: URL.createObjectURL(b), blob: b, file: null }
      }
    }
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  } finally {
    loading.value = false
  }
})
</script>

<style scoped>
.cd { --cd-ink: #10223a; --cd-ink2: #2b3d4f; --cd-line: #d7dfe6; --cd-teal: #0f6e6e; --cd-teal2: #e3f3f1; --cd-orange: #c25a14; --cd-ok: #1e7a4f; --cd-soft: #f4f7f9;
  width: min(1120px, calc(100vw - 32px)); max-height: calc(100vh - 32px); display: flex; flex-direction: column; padding: 0; overflow: hidden; color: var(--cd-ink); }
.cd * { box-sizing: border-box; min-width: 0; }
.cd-head { display: flex; align-items: center; gap: 14px; padding: 16px 22px; border-bottom: 1px solid var(--cd-line); }
.cd-avatar { flex: none; width: 48px; height: 48px; border-radius: 12px; background: var(--cd-teal); color: #fff; display: grid; place-items: center; font-weight: 800; font-size: 18px; }
.cd-title { flex: 1; }
.cd-title h2 { margin: 0; font-size: 19px; color: var(--cd-ink); overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.cd-title small { display: flex; flex-wrap: wrap; align-items: center; gap: 8px; color: var(--cd-ink2); font-size: 13.5px; }
.cd-pill { padding: 2px 10px; border-radius: 999px; font-size: 12.5px; font-weight: 700; background: #eef1f4; color: var(--cd-ink2); }
.cd-pill--on { background: #dff3e8; color: #146b43; }
.cd-x { flex: none; width: 36px; height: 36px; border: 1px solid var(--cd-line); border-radius: 10px; background: #fff; color: var(--cd-ink); cursor: pointer; }
.cd-body { flex: 1; overflow: auto; padding: 18px 22px; display: flex; flex-direction: column; gap: 16px; }

.cd-types { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 12px; }
.cd-type { display: flex; gap: 12px; align-items: center; text-align: start; padding: 12px 14px; border: 2px solid var(--cd-line); border-radius: 12px; background: #fff; cursor: pointer; color: var(--cd-ink); font: inherit; }
.cd-type b { display: block; font-size: 15px; }
.cd-type small { font-size: 13px; color: var(--cd-ink2); }
.cd-type-ic { flex: none; width: 42px; height: 42px; border-radius: 10px; display: grid; place-items: center; background: var(--cd-soft); color: var(--cd-ink2); font-size: 19px; }
.cd-type--on { border-color: var(--cd-teal); background: var(--cd-teal2); }
.cd-type--on .cd-type-ic { background: var(--cd-teal); color: #fff; }
.cd-type:focus-visible { outline: 3px solid #9fd3c6; outline-offset: 2px; }

.cd-two { display: grid; grid-template-columns: 340px minmax(0, 1fr); gap: 16px; }
.cd-col { display: flex; flex-direction: column; gap: 16px; }
.cd-sec { border: 1px solid var(--cd-line); border-radius: 12px; padding: 14px 16px 16px; background: #fff; }
.cd-sec h3 { display: flex; align-items: center; gap: 9px; margin: 0 0 12px; font-size: 15.5px; color: var(--cd-ink); }
.cd-ic { flex: none; width: 30px; height: 30px; border-radius: 8px; background: var(--cd-teal2); color: var(--cd-teal); display: grid; place-items: center; font-size: 14px; }
.cd-ic--amber { background: #fdf6ea; color: #9a5b13; }
.cd-state { margin-inline-start: auto; display: inline-flex; align-items: center; gap: 5px; font-size: 12.5px; font-weight: 600; color: var(--cd-ink2); text-align: end; }
.cd-state--ok { color: var(--cd-ok); }
.cd-state--todo { color: var(--cd-orange); }

.cd-grid { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 12px 14px; }
.cd-grid--4 { grid-template-columns: repeat(4, minmax(0, 1fr)); }
.cd-span2 { grid-column: span 2; }
.cd-span3 { grid-column: 1 / -1; }
.cd-f { display: flex; flex-direction: column; gap: 6px; font-size: 13px; font-weight: 400; color: #5b6b7b; }
.cd-f em { color: #b42318; font-style: normal; }
.cd-grid--bottom .cd-f { justify-content: flex-end; }
.cd-in { position: relative; height: 42px; border: 1px solid var(--cd-line); border-radius: 9px; padding: 0 12px; display: flex; align-items: center; gap: 8px; background: #f7f9fb; border-color: #9fb0c3; }
.cd-in:focus-within { background: #fff; border-color: #2b4c7e; box-shadow: 0 0 0 3px rgba(43, 76, 126, .12); }
.cd-in > .fa { color: #5d6e7c; flex: none; }
.cd-in input, .cd-in select { flex: 1; height: 100%; border: 0; outline: 0; background: transparent; font-family: inherit; font-size: 15px; font-weight: 400; color: #10223a; width: 100%; }
.cd-in input:disabled { color: var(--cd-ink2); }
.cd-ar { font-family: Cairo, inherit; }
.cd-read .cd-in { border-color: #9fd3c6; background: #f3fbf8; }
.cd-read .cd-in::after { content: var(--cd-from); flex: none; font-size: 11px; font-weight: 700; color: var(--cd-teal); background: var(--cd-teal2); padding: 2px 7px; border-radius: 999px; }
.cd-check .cd-in { border-color: #f0b27a; background: #fff7ef; }
.cd-check .cd-in::after { content: var(--cd-checkit); flex: none; font-size: 11px; font-weight: 700; color: #8a3a0a; background: #ffe6d2; padding: 2px 7px; border-radius: 999px; }
.cd-confirm { display: flex; align-items: flex-start; gap: 8px; margin-top: 10px; padding: 10px 12px; border-radius: 10px; border: 1px solid var(--cd-line); font-size: 13.5px; font-weight: 600; color: var(--cd-ink); cursor: pointer; }
.cd-confirm input { margin-top: 2px; width: 16px; height: 16px; accent-color: var(--cd-teal); }
.cd-confirm.cd-bad { border-color: #b42318; background: #fff6f5; }
.cd-bad .cd-in { border-color: #b42318; background: #fff6f5; }
.cd-err { color: #b42318; font-size: 12.5px; font-weight: 600; }
.cd-chips { display: flex; flex-wrap: wrap; gap: 8px; }
.cd-chip { display: inline-flex; align-items: center; gap: 6px; padding: 5px 11px; border-radius: 999px; background: var(--cd-soft); font-size: 13px; font-weight: 600; color: var(--cd-ink); }
.cd-chip .fa { color: var(--cd-teal); }
.cd-chip--warn { background: #fff1e6; color: #8a3a0a; }
.cd-chip--warn .fa { color: var(--cd-orange); }

/* the ID card slots */
.cd-card { position: relative; border-radius: 12px; overflow: hidden; border: 1px solid #b9cfd9; background: linear-gradient(135deg, #dfece9, #c9e0f0); margin-bottom: 10px; }
.cd-card img, .cd-card-empty { display: block; width: 100%; aspect-ratio: 1.586; object-fit: cover; }
.cd-card-empty { display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 4px; padding: 10px; text-align: center; color: var(--cd-ink2); }
.cd-card-empty > .fa { font-size: 30px; color: #4f7f8f; }
.cd-card-empty b { color: var(--cd-ink); font-size: 14px; }
.cd-card-empty small { font-size: 12.5px; }
.cd-card-scan { position: absolute; left: 0; right: 0; top: 0; height: 3px; background: var(--cd-teal); box-shadow: 0 0 12px var(--cd-teal); animation: cd-scan 1.4s ease-in-out infinite alternate; }
.cd-card-open { display: block; width: 100%; padding: 0; border: 0; background: none; cursor: zoom-in; position: relative; }
.cd-card-open:focus-visible { outline: 3px solid #9fd3c6; outline-offset: -3px; }
.cd-card-zoom { position: absolute; top: 8px; inset-inline-end: 8px; width: 30px; height: 30px; border-radius: 8px; background: rgba(16, 34, 58, .72); color: #fff; display: grid; place-items: center; opacity: .85; }
.cd-card-open:hover .cd-card-zoom { opacity: 1; }
.cd-viewer { position: fixed; inset: 0; z-index: 3000; background: rgba(10, 18, 30, .88); display: flex; flex-direction: column; }
.cd-viewer-bar { display: flex; align-items: center; gap: 8px; flex-wrap: wrap; padding: 12px 16px; background: #fff; color: #10223a; }
.cd-viewer-bar b { margin-inline-end: auto; font-size: 15px; }
.cd-viewer-body { flex: 1; min-height: 0; display: flex; align-items: center; justify-content: center; padding: 16px; overflow: hidden; }
.cd-viewer-body img { max-width: 100%; max-height: 100%; object-fit: contain; transition: transform .2s; background: #fff; border-radius: 6px; }
.cd-viewer-body img.cd-turned { max-width: calc(100vh - 110px); max-height: calc(100vw - 32px); }
.cd-viewer-body--zoom { overflow: auto; align-items: flex-start; justify-content: flex-start; }
.cd-viewer-body--zoom img, .cd-viewer-body--zoom img.cd-turned { max-width: none; max-height: none; margin: auto; }
@keyframes cd-scan { from { top: 0; } to { top: calc(100% - 52px); } }
.cd-card-bar { display: flex; flex-wrap: wrap; align-items: center; gap: 6px; padding: 8px 10px; background: rgba(255, 255, 255, .94); border-top: 1px solid #c9dbe3; }
.cd-card-name { flex: 1; display: inline-flex; align-items: center; gap: 6px; font-size: 13px; font-weight: 700; color: var(--cd-ink); }
.cd-ok { color: var(--cd-ok); }
.cd-readbox { margin: 2px 0 0; display: flex; gap: 8px; padding: 10px 12px; border-radius: 10px; background: #fff8ef; border: 1px solid #f3d3b4; font-size: 13px; color: #5a3a12; }

.cd-btn { display: inline-flex; align-items: center; gap: 7px; height: 40px; padding: 0 16px; border-radius: 10px; border: 1px solid var(--cd-line); background: #fff; font-family: inherit; font-size: 14px; font-weight: 700; color: var(--cd-ink); cursor: pointer; white-space: nowrap; }
.cd-btn:disabled { opacity: .55; cursor: default; }
.cd-btn--teal { background: var(--cd-teal); border-color: var(--cd-teal); color: #fff; }
.cd-btn--save { background: #e87722; border-color: #e87722; color: #fff; }
.cd-btn--save:hover:not(:disabled) { background: #d0661a; border-color: #d0661a; }
.cd-btn--sm { height: 32px; font-size: 12.5px; padding: 0 10px; }
.cd-note { margin: 12px 0 0; display: flex; gap: 6px; align-items: center; font-size: 13px; color: var(--cd-ink2); }

.cd-toggles { display: flex; gap: 22px; flex-wrap: wrap; margin-top: 14px; }
.cd-tg { display: inline-flex; align-items: center; gap: 8px; font-size: 14px; font-weight: 600; color: var(--cd-ink); cursor: pointer; }
.cd-tg input { position: absolute; opacity: 0; width: 1px; height: 1px; }
.cd-tg b { position: relative; width: 38px; height: 22px; border-radius: 999px; background: #b9c4cd; transition: background .15s; }
.cd-tg b::after { content: ""; position: absolute; top: 3px; inset-inline-start: 3px; width: 16px; height: 16px; border-radius: 50%; background: #fff; transition: inset-inline-start .15s; }
.cd-tg input:checked + b { background: var(--cd-teal); }
.cd-tg input:checked + b::after { inset-inline-start: 19px; }
.cd-tg input:focus-visible + b { outline: 3px solid #9fd3c6; outline-offset: 2px; }

.cd-foot { display: flex; align-items: center; flex-wrap: wrap; gap: 10px; padding: 12px 22px; border-top: 1px solid var(--cd-line); background: #fafbfc; }
.cd-prog { display: inline-flex; align-items: center; gap: 6px; font-size: 13.5px; font-weight: 600; color: var(--cd-ink2); margin-inline-end: auto; }
.cd-bar { width: 26px; height: 6px; border-radius: 9px; background: var(--cd-teal); }
.cd-bar--off { background: #d5dde3; }
.cd-foot-note { font-size: 12.5px; color: var(--cd-ink2); }

@media (max-width: 960px) { .cd-two { grid-template-columns: minmax(0, 1fr); } .cd-grid, .cd-grid--4 { grid-template-columns: repeat(2, minmax(0, 1fr)); } .cd-types { grid-template-columns: minmax(0, 1fr); } }
@media (max-width: 560px) { .cd-grid, .cd-grid--4 { grid-template-columns: minmax(0, 1fr); } .cd-span2 { grid-column: auto; } }
</style>
