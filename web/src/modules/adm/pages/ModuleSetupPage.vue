<template>
  <!-- Admin > Core Services > one service, or a business line's Line parameters (15 Dec 2026): its setup pages, one tile each. -->
  <div v-if="hub" class="fx fc">
    <div class="fx-head">
      <div>
        <nav class="fc-crumbs" :aria-label="tr('Breadcrumb')">
          <RouterLink to="/">{{ tr('Home') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink :to="{ name: 'adm-home' }">{{ tr('Administration') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink :to="back">{{ tr(hub.kind === 'LINE' ? 'Business Lines' : 'Core Services') }}</RouterLink><span aria-hidden="true">›</span>
          <b>{{ tr(hub.title) }}</b>
        </nav>
        <h1>{{ tr(hub.title) }}<template v-if="hub.kind === 'LINE'"> · {{ tr('Line parameters') }}</template></h1>
      </div>
      <div class="fx-actions">
        <RouterLink :to="back" class="fx-btn"><span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Back') }}</RouterLink>
      </div>
    </div>
    <div class="es-grid">
      <template v-for="l in hub.links" :key="l.title">
        <RouterLink v-if="!l.perm || hasPermission(l.perm)" :to="l.to" class="fx-card es-link">
          <span class="es-ic" aria-hidden="true"><span class="fa" :class="l.icon"></span></span>
          <span><b>{{ tr(l.title) }}</b><small>{{ tr(l.text) }}</small></span>
          <span class="fa fa-chevron-right es-go" aria-hidden="true"></span>
        </RouterLink>
        <div v-else class="fx-card es-link is-off">
          <span class="es-ic" aria-hidden="true"><span class="fa fa-lock"></span></span>
          <span><b>{{ tr(l.title) }}</b><small>{{ tr('No permission') }}</small></span>
        </div>
      </template>
    </div>
  </div>
  <div v-else class="fx fc"><div class="fx-card fx-empty">{{ tr('This module has no setup.') }}</div></div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import { computed } from 'vue'
import { hasPermission } from '@/shared/auth/session'
import { tr } from '@/shared/layout/language'
import { hubOf } from '../moduleSetup'

const props = defineProps<{ code: string }>()
const hub = computed(() => hubOf(props.code))
// a core service goes back to Core Services; a line's parameters to that business line
const back = computed(() => (hub.value?.kind === 'LINE' && hub.value.line
  ? { name: 'adm-products-line', params: { line: hub.value.line } } : { name: 'adm-core-services' }))
</script>

<style scoped>
.es-grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(300px, 1fr)); gap: 14px; }
.es-link { display: flex; align-items: center; gap: 14px; padding: 16px 18px; text-decoration: none; color: #10223a; border-top: 4px solid #e87722; }
.es-link:hover { box-shadow: 0 6px 18px rgba(16, 34, 58, 0.1); }
.es-link.is-off { opacity: .7; }
.es-link b { display: block; font-size: 15px; }
.es-link small { display: block; color: #2b3d4f; margin-top: 3px; }
.es-ic { width: 40px; height: 40px; border-radius: 10px; background: #fff1e6; color: #b4570e; display: grid; place-items: center; font-size: 18px; flex: none; }
.es-go { margin-inline-start: auto; color: #5d6b78; }
</style>
