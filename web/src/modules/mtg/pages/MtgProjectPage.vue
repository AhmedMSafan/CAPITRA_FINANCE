<template>
  <!-- A developer's project (Ahmed, 1 Jan 2027), in place of FINOVA's Projects Details (App 105 page 106): the same fields on the CAPITRA
       form style, opened from the Developer Workspace (Projects › + New Project, or a project's row). The developer comes from the workspace. -->
  <div class="fx fc fs2">
    <div class="fx-head">
      <div>
        <nav class="fc-crumbs" :aria-label="tr('Breadcrumb')">
          <RouterLink to="/">{{ tr('Home') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink :to="{ name: 'mtg-workspace' }">{{ tr('Mortgage Workspace') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink :to="back">{{ tr('Developer Workspace') }}</RouterLink><span aria-hidden="true">›</span>
          <b>{{ tr(isNew ? 'New Project' : 'Project') }}</b>
        </nav>
        <h1>{{ isNew ? tr('New Project') : (form.projectNameEn || form.projectNameAr || tr('Project')) }}</h1>
      </div>
      <div class="fx-actions">
        <RouterLink :to="back" class="fx-btn"><span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Back to Developer Workspace') }}</RouterLink>
      </div>
    </div>

    <section class="fx-card fx-card-pad pj-dev">
      <span class="pj-ic" aria-hidden="true"><span class="fa fa-building-o"></span></span>
      <span class="pj-l">{{ tr('Developer') }}</span>
      <span class="fs-val">{{ developerName || '—' }}</span>
    </section>

    <div class="pj-grid">
      <section class="fx-card fx-card-pad">
        <h3 class="fs-group">{{ tr('Project') }}</h3>
        <div class="c3-grid pj-2">
          <label class="fc-field" :class="{ 'c3-bad': errors.projectCode }"><span>{{ tr('Project Code') }} <b>*</b></span>
            <input v-model="form.projectCode" class="fx-search" type="text" maxlength="30" :disabled="!canEdit"><small v-if="errors.projectCode" class="pj-err">{{ errors.projectCode }}</small></label>
          <label class="fc-field" :class="{ 'c3-bad': errors.projectStatus }"><span>{{ tr('Project Status') }} <b>*</b></span>
            <select v-model="form.projectStatus" class="fx-select" :disabled="!canEdit">
              <option :value="null" disabled>{{ tr('Choose...') }}</option>
              <option v-for="s in PROJECT_STATUSES" :key="s.value" :value="s.value">{{ tr(s.label) }}</option>
            </select>
            <small v-if="errors.projectStatus" class="pj-err">{{ errors.projectStatus }}</small>
            <small v-else-if="form.projectStatus" class="pj-hint">{{ tr(statusOf(form.projectStatus).active ? 'Takes new portfolios.' : 'Takes no new portfolios.') }}</small></label>
          <label class="fc-field" :class="{ 'c3-bad': errors.projectNameAr }"><span>{{ tr('Project Name AR') }} <b>*</b></span>
            <input v-model="form.projectNameAr" class="fx-search" type="text" dir="rtl" maxlength="300" :disabled="!canEdit"><small v-if="errors.projectNameAr" class="pj-err">{{ errors.projectNameAr }}</small></label>
          <label class="fc-field"><span>{{ tr('Project Name EN') }}</span>
            <input v-model="form.projectNameEn" class="fx-search" type="text" maxlength="300" :disabled="!canEdit"></label>
          <label class="fc-field"><span>{{ tr('Completion %') }}</span>
            <input v-model.number="form.projectCompletionPct" class="fx-search" type="number" min="0" max="100" step="0.01" :disabled="!canEdit"></label>
        </div>
      </section>

      <section class="fx-card fx-card-pad">
        <h3 class="fs-group">{{ tr('Land and licence') }}</h3>
        <div class="c3-grid pj-2">
          <label class="fc-field pj-wide"><span>{{ tr('Location') }}</span>
            <textarea v-model="form.locationText" class="fx-search" rows="2" maxlength="1000" :disabled="!canEdit"></textarea></label>
          <label class="fc-field"><span>{{ tr('Land Area') }}</span>
            <input v-model.number="form.landArea" class="fx-search" type="number" min="0" step="0.01" :disabled="!canEdit"></label>
          <label class="fc-field"><span>{{ tr('Title Deed No.') }}</span>
            <input v-model="form.titleDeedNo" class="fx-search" type="text" maxlength="100" :disabled="!canEdit"></label>
          <label class="fc-field"><span>{{ tr('Building License No.') }}</span>
            <input v-model="form.buildingLicenseNo" class="fx-search" type="text" maxlength="100" :disabled="!canEdit"></label>
          <label class="fc-field"><span>{{ tr('Building License Date') }}</span>
            <input v-model="form.buildingLicenseDate" class="fx-search" type="date" :disabled="!canEdit"></label>
        </div>
      </section>
    </div>

    <div v-if="canEdit" class="fx-card fx-card-pad c3-foot pj-foot">
      <button v-if="!isNew" type="button" class="fx-btn pj-del" :disabled="busy" @click="remove"><span class="fa fa-trash-o" aria-hidden="true"></span>{{ tr('Delete') }}</button>
      <span class="pj-sp"></span>
      <RouterLink :to="back" class="fx-btn">{{ tr('Cancel') }}</RouterLink>
      <button type="button" class="fx-btn fx-btn--teal" :disabled="busy" @click="save"><span class="fa fa-check" aria-hidden="true"></span>{{ tr('Save') }}</button>
    </div>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import '@/shared/styles/form-style.css'
import { computed, onMounted, reactive, ref } from 'vue'
import { useRouter } from 'vue-router'
import { hasPermission } from '@/shared/auth/session'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { tr } from '@/shared/layout/language'
import { developersApi, projectsApi, PROJECT_STATUSES, statusOf, type MtgProjectForm } from '../api/developers.api'

const props = defineProps<{ developerId: number; projectId?: number }>()
const router = useRouter()
const canEdit = hasPermission('MTG.MASTER_DATA.EDIT')
const isNew = computed(() => !props.projectId)
const back = computed(() => ({ name: 'mtg-developer', params: { developerId: props.developerId }, query: { tab: 'projects' } }))
const developerName = ref('')
const busy = ref(false)
const errors = reactive<Record<string, string>>({})
const form = reactive<MtgProjectForm>({
  projectCode: '', projectNameAr: '', projectNameEn: null, locationText: null, landArea: null, titleDeedNo: null, buildingLicenseNo: null,
  buildingLicenseDate: null, projectCompletionPct: null, projectStatus: 'UNDER_CONSTRUCTION', isActive: true, rowVersion: 0
})

function setErrors(err: unknown) {
  Object.keys(errors).forEach((k) => delete errors[k])
  const found = (err as { problem?: { errors?: Record<string, string[]> } } | null)?.problem?.errors
  if (found && Object.keys(found).length) for (const [k, v] of Object.entries(found)) errors[k] = v[0] ?? ''
  else if (err instanceof Error) showError(err.message)
}

async function save() {
  busy.value = true
  try {
    if (props.projectId) await projectsApi.update(props.projectId, form)
    else await projectsApi.create(props.developerId, form)
    showSuccess(tr('Saved.'))
    await router.push(back.value)
  } catch (err) {
    setErrors(err)
  } finally {
    busy.value = false
  }
}

async function remove() {
  if (!props.projectId) return
  busy.value = true
  try {
    const gone = await projectsApi.remove(props.projectId)
    showSuccess(tr(gone ? 'The project was deleted.' : 'The project has portfolios or units: it was closed.'))
    await router.push(back.value)
  } catch (err) {
    setErrors(err)
  } finally {
    busy.value = false
  }
}

onMounted(async () => {
  try {
    const d = await developersApi.get(props.developerId)
    developerName.value = `${d.developerCode} · ${d.legalNameEn || d.legalNameAr}`
    if (props.projectId) {
      Object.assign(form, await projectsApi.get(props.projectId))
      // a status typed as free text before the list (1 Jan 2027) is chosen again
      if (form.projectStatus && !PROJECT_STATUSES.some((s) => s.value === form.projectStatus)) form.projectStatus = null
    }
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  }
})
</script>

<style scoped>
.pj-dev { display: flex; align-items: center; gap: 12px; margin-bottom: 14px; }
.pj-ic { display: grid; place-items: center; width: 36px; height: 36px; border-radius: 10px; background: #fdf1e6; color: #c46a1c; }
.pj-l { font-size: 13px; color: #5b6b7b; }
.pj-grid { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 14px; align-items: start; }
@media (max-width: 1000px) { .pj-grid { grid-template-columns: minmax(0, 1fr); } }
.pj-2 { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); column-gap: 16px; }
.pj-wide { grid-column: 1 / -1; }
.pj-hint { color: #5b6b7b !important; }
.pj-err { color: #c0392b !important; }
.pj-foot { display: flex; align-items: center; gap: 10px; margin-top: 14px; }
.pj-sp { flex: 1; }
.pj-del { color: #b42318; border-color: #f0c4bf; }
</style>
