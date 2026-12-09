<template>
  <!-- Add Client / Edit Client: Basic Information, Contact Information and Classification. Roles (Client, Supplier, Debtor, Payee)
       are kept on the Customer 360 Roles tab, so this dialog no longer has a role or a supplier field. Errors open a pop-up and mark their fields. -->
  <Teleport to="body">
    <div v-if="visible" class="fx fc fc-modal-back" role="presentation" @click.self="close">
      <section class="fc-modal crm-dlg" role="dialog" aria-modal="true" aria-labelledby="crm-dlg-title">
        <header class="fc-docs-head">
          <span class="fc-sec-ic" aria-hidden="true"><span class="fa" :class="clientId ? 'fa-pencil' : 'fa-user-plus'"></span></span>
          <div>
            <h2 id="crm-dlg-title">{{ tr(clientId ? 'Edit Client' : 'Add Client') }}</h2>
            <small v-if="clientId">{{ form.clientNumber }} · {{ form.clientName }}</small>
          </div>
          <button type="button" class="fx-btn fx-btn--sm" :disabled="saving" :aria-label="tr('Close')" @click="close"><span class="fa fa-times" aria-hidden="true"></span></button>
        </header>

        <div v-if="loading" class="fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading client...') }}</div>
        <template v-else>
          <div class="crm-sec">
            <h3><span class="fa fa-id-card-o" aria-hidden="true"></span>{{ tr('Basic Information') }}</h3>
            <div class="crm-grid">
              <label class="fc-field" :class="bad('clientNumber')">
                <span>{{ tr('Client Number') }}<b v-if="!clientId"> *</b></span>
                <input v-model="form.clientNumber" class="fx-search" type="text" maxlength="20" :disabled="!!clientId" :placeholder="tr('Enter client number')">
              </label>
              <label class="fc-field" :class="bad('clientName')">
                <span>{{ tr('Client Name') }}<b> *</b></span>
                <input v-model="form.clientName" class="fx-search" type="text" maxlength="500" :placeholder="tr('Enter client name')">
              </label>
              <label class="fc-field" :class="bad('clientNameAr')">
                <span>{{ tr('Arabic Client Name') }}<b> *</b></span>
                <input v-model="form.clientNameAr" class="fx-search" type="text" maxlength="500" dir="rtl" :placeholder="tr('Enter Arabic client name')">
              </label>
              <label class="fc-field">
                <span>{{ tr('Short Name') }}</span>
                <input v-model="form.shortName" class="fx-search" type="text" maxlength="100" :placeholder="tr('Enter short name')">
              </label>
              <label class="fc-field" :class="bad('clientType')">
                <span>{{ tr('Client Type') }}<b> *</b></span>
                <select v-model="form.clientType" class="fx-select">
                  <option value="" disabled></option>
                  <option v-for="t in withCurrent(CLIENT_TYPES, form.clientType)" :key="t" :value="t">{{ t }}</option>
                </select>
              </label>
              <label class="fc-field" :class="bad('legalStructure')">
                <span>{{ tr('Legal Structure') }}<b> *</b></span>
                <select v-model="form.legalStructure" class="fx-select">
                  <option value="" disabled></option>
                  <option v-for="t in withCurrent(LEGAL_STRUCTURES, form.legalStructure)" :key="t" :value="t">{{ t }}</option>
                </select>
              </label>
              <label class="fc-field">
                <span>{{ tr('Registration Number') }}</span>
                <input v-model="form.registrationNumber" class="fx-search" type="text" maxlength="50" :placeholder="tr('Enter registration number')">
              </label>
              <label class="fc-field">
                <span>{{ tr('Tax Number') }}</span>
                <input v-model="form.taxNumber" class="fx-search" type="text" maxlength="50" :placeholder="tr('Enter tax number')">
              </label>
              <label v-if="form.clientType === 'INDIVIDUAL'" class="fc-field" :class="bad('nationalId')">
                <span>{{ tr('National ID') }}</span>
                <input v-model="form.nationalId" class="fx-search" type="text" inputmode="numeric" maxlength="14" dir="ltr" :placeholder="tr('14 digits')">
                <small v-if="errors.nationalId" class="crm-err">{{ tr(errors.nationalId[0] ?? '') }}</small>
              </label>
            </div>
          </div>

          <!-- national ID card photos (9 Dec 2026): the front is read in the browser and the user confirms what was read -->
          <div v-if="form.clientType === 'INDIVIDUAL'" class="crm-sec">
            <h3><span class="fa fa-id-card-o" aria-hidden="true"></span>{{ tr('National ID card') }}</h3>
            <div class="crm-idcards">
              <div v-for="side in SIDES" :key="side" class="crm-idcard">
                <span class="crm-idlabel">{{ tr(side === 'FRONT' ? 'Front' : 'Back') }}</span>
                <img v-if="photo[side].url" :src="photo[side].url" :alt="tr(side === 'FRONT' ? 'Front' : 'Back')">
                <span v-else class="crm-idempty"><span class="fa fa-camera" aria-hidden="true"></span>{{ tr('No photo yet') }}</span>
                <label class="fx-btn fx-btn--sm"><span class="fa fa-upload" aria-hidden="true"></span>{{ tr(photo[side].url ? 'Replace photo' : 'Load photo') }}
                  <input type="file" accept="image/jpeg,image/png,image/webp" hidden @change="choose(side, $event)"></label>
              </div>
              <div class="crm-idread">
                <p v-if="reading" class="crm-idbusy"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Reading the ID card...') }}</p>
                <template v-else-if="read">
                  <b>{{ tr('Read from the card') }}</b>
                  <table><tbody>
                    <tr><td>{{ tr('National ID') }}</td><td dir="ltr">{{ read.nationalId ?? tr('not found') }}</td></tr>
                    <tr><td>{{ tr('Name') }}</td><td>{{ read.nameAr ?? tr('not found') }}</td></tr>
                    <template v-if="read.facts">
                      <tr><td>{{ tr('Birth date') }}</td><td dir="ltr">{{ read.facts.birthDate }} ({{ read.facts.age }} {{ tr('years') }})</td></tr>
                      <tr><td>{{ tr('Gender') }}</td><td>{{ tr(read.facts.gender) }}</td></tr>
                      <tr v-if="read.facts.governorate"><td>{{ tr('Born in') }}</td><td>{{ tr(read.facts.governorate) }}</td></tr>
                    </template>
                  </tbody></table>
                  <small>{{ tr('Check each value against the card before you use it.') }}</small>
                  <button type="button" class="fx-btn fx-btn--teal fx-btn--sm" :disabled="!read.nationalId && !read.nameAr" @click="useRead">
                    <span class="fa fa-check" aria-hidden="true"></span>{{ tr('Use these values') }}</button>
                </template>
                <template v-else-if="facts">
                  <b>{{ tr('From the national ID') }}</b>
                  <table><tbody>
                    <tr><td>{{ tr('Birth date') }}</td><td dir="ltr">{{ facts.birthDate }} ({{ facts.age }} {{ tr('years') }})</td></tr>
                    <tr><td>{{ tr('Gender') }}</td><td>{{ tr(facts.gender) }}</td></tr>
                    <tr v-if="facts.governorate"><td>{{ tr('Born in') }}</td><td>{{ tr(facts.governorate) }}</td></tr>
                  </tbody></table>
                </template>
                <p v-else class="crm-idhint">{{ tr('Load a photo of the front: the national ID number and the name are read from it.') }}</p>
              </div>
            </div>
          </div>

          <div class="crm-sec">
            <h3><span class="fa fa-phone" aria-hidden="true"></span>{{ tr('Contact Information') }}</h3>
            <div class="crm-grid">
              <label class="fc-field">
                <span>{{ tr('Email') }}</span>
                <input v-model="form.email" class="fx-search" type="email" maxlength="200" placeholder="client@example.com">
              </label>
              <label class="fc-field">
                <span>{{ tr('Phone Number') }}</span>
                <input v-model="form.phoneNumber" class="fx-search" type="text" maxlength="30" :placeholder="tr('Enter phone number')">
              </label>
              <label class="fc-field">
                <span>{{ tr('Mobile Number') }}</span>
                <input v-model="form.mobileNumber" class="fx-search" type="text" maxlength="30" :placeholder="tr('Enter mobile number')">
              </label>
              <label class="fc-field">
                <span>{{ tr('Website') }}</span>
                <input v-model="form.website" class="fx-search" type="text" maxlength="500" placeholder="https://...">
              </label>
            </div>
          </div>

          <div class="crm-sec">
            <h3><span class="fa fa-tags" aria-hidden="true"></span>{{ tr('Classification') }}</h3>
            <div class="crm-grid">
              <label class="fc-field" :class="bad('countryId')">
                <span>{{ tr('Country ID') }}</span>
                <select v-model.number="form.countryId" class="fx-select">
                  <option :value="0" disabled>{{ tr('Select country') }}</option>
                  <option v-for="c in options.countries" :key="c.value" :value="Number(c.value)">{{ c.label }}</option>
                </select>
              </label>
              <label class="fc-field" :class="bad('baseCurrencyId')">
                <span>{{ tr('Base Currency ID') }}</span>
                <select v-model.number="form.baseCurrencyId" class="fx-select">
                  <option :value="0" disabled>{{ tr('Select currency') }}</option>
                  <option v-for="c in options.currencies" :key="c.value" :value="Number(c.value)">{{ c.label }}</option>
                </select>
              </label>
              <label class="fc-field" :class="bad('statusId')">
                <span>{{ tr('Status ID') }}</span>
                <input v-model.number="form.statusId" class="fx-search" type="number" min="0">
              </label>
              <label class="fc-field">
                <span>{{ tr('Status') }}</span>
                <select v-model="form.isActive" class="fx-select">
                  <option :value="true">{{ tr('Active') }}</option>
                  <option :value="false">{{ tr('Inactive') }}</option>
                </select>
              </label>
              <label class="fc-field">
                <span>{{ tr('Related Party') }}</span>
                <select v-model="form.isRelatedParty" class="fx-select">
                  <option :value="true">{{ tr('Yes') }}</option>
                  <option :value="false">{{ tr('No') }}</option>
                </select>
              </label>
            </div>
          </div>
        </template>

        <footer class="crm-foot">
          <small v-if="!clientId" class="crm-foot-note"><span class="fa fa-info-circle" aria-hidden="true"></span>{{ tr('A new customer starts as a Client. Add its other roles in Customer 360.') }}</small>
          <button type="button" class="fx-btn" :disabled="saving" @click="close"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Cancel') }}</button>
          <button type="button" class="fx-btn fx-btn--teal" :disabled="saving || loading" @click="save">
            <span class="fa" :class="saving ? 'fa-spinner fa-spin' : 'fa-check'" aria-hidden="true"></span>{{ tr(clientId ? 'Update' : 'Save') }}
          </button>
        </footer>
      </section>
    </div>
  </Teleport>
</template>

<script setup lang="ts">
import { computed, reactive, ref, watch } from 'vue'
import { ApiError } from '@/shared/api/http'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { tr } from '@/shared/layout/language'
import { crmApi, type CrmClientForm, type CrmClientOptions } from '../api/crm.api'
import { idFacts, ocrEgyptId, type EgyptIdReading } from '../utils/egyptId'

// clientId null = Add Client
const props = defineProps<{ clientId: number | null }>()
const visible = defineModel<boolean>('visible', { required: true })
const emit = defineEmits<{ saved: [client: CrmClientForm] }>()

// FINOVA's fixed lists
const CLIENT_TYPES = ['CORPORATE', 'SME', 'INDIVIDUAL', 'GOVERNMENT']
const LEGAL_STRUCTURES = ['LLC', 'JSC', 'PARTNERSHIP', 'SOLE']

const empty = (): CrmClientForm => ({
  clientId: null, clientNumber: '', clientName: '', clientNameAr: '', shortName: null, clientType: '', clientRoleCode: null,
  legalStructure: '', registrationNumber: null, taxNumber: null, email: null, phoneNumber: null, mobileNumber: null, website: null,
  countryId: 0, baseCurrencyId: 0, statusId: 0, isActive: true, isSupplier: false, isRelatedParty: false, nationalId: null
})

const form = reactive<CrmClientForm>(empty())

// the ID card photos: what is shown, and a newly chosen file saved with the customer
type Side = 'FRONT' | 'BACK'
const SIDES: Side[] = ['FRONT', 'BACK']
const photo = reactive<Record<Side, { url: string | null; file: File | null }>>({ FRONT: { url: null, file: null }, BACK: { url: null, file: null } })
const reading = ref(false)
const read = ref<EgyptIdReading | null>(null)
const facts = computed(() => idFacts(form.nationalId))
function clearPhotos() {
  for (const s of SIDES) {
    if (photo[s].url) URL.revokeObjectURL(photo[s].url!)
    photo[s] = { url: null, file: null }
  }
  read.value = null
}
async function choose(side: Side, e: Event) {
  const input = e.target as HTMLInputElement
  const file = input.files?.[0]
  input.value = ''
  if (!file) return
  if (photo[side].url) URL.revokeObjectURL(photo[side].url!)
  photo[side] = { url: URL.createObjectURL(file), file }
  if (side !== 'FRONT') return
  reading.value = true
  read.value = null
  try {
    read.value = await ocrEgyptId(file)
  } catch (err) {
    showError(err instanceof Error ? tr(err.message) : String(err))
  } finally {
    reading.value = false
  }
}
/** What was read goes into the form; the user still saves. */
function useRead() {
  const r = read.value
  if (!r) return
  if (r.nationalId) form.nationalId = r.nationalId
  if (r.nameAr) form.clientNameAr = r.nameAr
  showSuccess(tr('The values read from the card are in the form. Check them, then save.'))
}
const options = ref<CrmClientOptions>({ countries: [], currencies: [], clientRoles: [] })
const errors = ref<Record<string, string[]>>({})
const loading = ref(false)
const saving = ref(false)

const bad = (field: string) => ({ 'crm-bad': !!errors.value[field] })
// a value saved before (e.g. PROSPECT, HOLDING) stays selectable even when it is not in FINOVA's list
const withCurrent = (list: string[], value: string) => (value && !list.includes(value) ? [...list, value] : list)

// FINOVA's checks before calling the API
function check(): Record<string, string[]> {
  const e: Record<string, string[]> = {}
  if (!props.clientId && !form.clientNumber.trim()) e.clientNumber = ['Client Number is required.']
  if (!form.clientName.trim()) e.clientName = ['Client Name is required.']
  if (!form.clientNameAr.trim()) e.clientNameAr = ['Arabic Client Name is required.']
  if (!form.clientType.trim()) e.clientType = ['Client Type is required.']
  if (!form.legalStructure.trim()) e.legalStructure = ['Legal Structure is required.']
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
    const saved = props.clientId ? await crmApi.update(props.clientId, { ...form }) : await crmApi.create({ ...form })
    // the ID card photos chosen go with the customer
    const id = props.clientId ?? saved.clientId
    if (id) for (const s of SIDES) if (photo[s].file) await crmApi.saveIdImage(id, s, photo[s].file!)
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
        if (b) photo[img.sideCode] = { url: URL.createObjectURL(b), file: null }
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
.crm-dlg { width: min(900px, calc(100vw - 32px)); max-height: calc(100vh - 48px); overflow: auto; display: flex; flex-direction: column; gap: 16px; }
.crm-sec { border: 1px solid var(--fin-line); border-radius: var(--fin-radius); padding: 14px 16px 16px; }
.crm-sec h3 { display: flex; align-items: center; gap: 8px; margin: 0 0 12px; font-size: var(--fs-md, 14px); color: var(--fin-teal-700); }
.crm-sec h3 .fa { color: var(--fin-orange); }
.crm-grid { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 12px 14px; }
.crm-grid .fc-field { flex: none; }
.crm-bad .fx-search, .crm-bad .fx-select { border-color: var(--fin-bad); }
.crm-err { color: var(--fin-bad); font-size: 12.5px; }
.crm-idcards { display: grid; grid-template-columns: repeat(2, minmax(0, 200px)) minmax(0, 1fr); gap: 14px; align-items: start; }
.crm-idcard { display: flex; flex-direction: column; gap: 6px; align-items: flex-start; }
.crm-idlabel { font-size: 13px; font-weight: 700; color: #34495a; }
.crm-idcard img, .crm-idempty { width: 200px; height: 126px; border: 1px solid var(--fin-line); border-radius: 8px; object-fit: cover; background: #f2f5f7; }
.crm-idempty { display: flex; align-items: center; justify-content: center; gap: 6px; color: #34495a; font-size: 13px; }
.crm-idread { padding: 10px 12px; border-radius: 8px; background: #f3f8f7; font-size: 13.5px; color: #1f2d3a; display: flex; flex-direction: column; gap: 6px; }
.crm-idread table td { padding: 2px 10px 2px 0; }
.crm-idread table td:first-child { color: #34495a; }
.crm-idread small { color: #5a4300; }
.crm-idread .fx-btn { align-self: flex-start; }
.crm-idhint, .crm-idbusy { margin: 0; color: #34495a; }
@media (max-width: 760px) { .crm-idcards { grid-template-columns: minmax(0, 1fr); } }
.crm-foot { display: flex; justify-content: flex-end; gap: 8px; margin: 0; }
.crm-foot-note { display: inline-flex; align-items: center; gap: 6px; margin-inline-end: auto; font-size: 12px; color: var(--fin-muted); }
@media (max-width: 760px) { .crm-grid { grid-template-columns: 1fr; } }
</style>
