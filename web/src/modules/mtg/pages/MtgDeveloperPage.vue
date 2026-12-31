<template>
  <!-- A developer's old link (1 Jan 2027): the developer is set up in CRM, Customer 360 › Real Estate Developer; this page opens it there. -->
  <div class="fx fc">
    <div class="fx-empty">
      <template v-if="missing"><span class="fa fa-info-circle" aria-hidden="true"></span>{{ tr('This developer has no CRM customer: developers are made from CRM.') }}
        <RouterLink :to="{ name: 'mtg-workspace' }">{{ tr('Back to Mortgage Workspace') }}</RouterLink></template>
      <template v-else><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading...') }}</template>
    </div>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import { onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import { showError } from '@/shared/feedback/feedback'
import { tr } from '@/shared/layout/language'
import { developersApi } from '../api/developers.api'

const props = defineProps<{ developerId: number }>()
const router = useRouter()
const missing = ref(false)

onMounted(async () => {
  try {
    const d = await developersApi.get(props.developerId)
    if (d.clientId) await router.replace({ name: 'crm-customer-workspace', params: { clientId: d.clientId }, query: { tab: 'developer' } })
    else missing.value = true
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
    missing.value = true
  }
})
</script>
