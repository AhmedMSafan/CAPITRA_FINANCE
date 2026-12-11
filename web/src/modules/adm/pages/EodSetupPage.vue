<template>
  <!-- Admin > Module Setup > End of Day (Ahmed, 11 Dec 2026): one Admin link for all of the night batch setup, so the menu stays short. -->
  <div class="fx fc">
    <div class="fx-head">
      <div>
        <nav class="fc-crumbs" :aria-label="tr('Breadcrumb')">
          <RouterLink to="/">{{ tr('Home') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink :to="{ name: 'adm-home' }">{{ tr('Administration') }}</RouterLink><span aria-hidden="true">›</span>
          <b>{{ tr('End of Day') }}</b>
        </nav>
        <h1>{{ tr('End of Day') }}</h1>
      </div>
      <div class="fx-actions">
        <RouterLink :to="{ name: 'adm-home' }" class="fx-btn"><span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Back to Administration') }}</RouterLink>
      </div>
    </div>
    <div class="es-grid">
      <RouterLink v-for="l in links" :key="l.title" :to="l.to" class="fx-card es-link">
        <span class="es-ic" aria-hidden="true"><span class="fa" :class="l.icon"></span></span>
        <span><b>{{ tr(l.title) }}</b><small>{{ tr(l.text) }}</small></span>
        <span class="fa fa-chevron-right es-go" aria-hidden="true"></span>
      </RouterLink>
    </div>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import { tr } from '@/shared/layout/language'

const links = [
  { title: 'Tasks', text: 'The night batch tasks: switched on or off, their order and their settings.', icon: 'fa-tasks', to: { name: 'eod-jobs' } },
  { title: 'Settings', text: 'When the interest of weekends and holidays is accrued.', icon: 'fa-sliders', to: { name: 'adm-module-settings', query: { tab: 'EOD' } } },
  { title: 'Business Calendar', text: 'Weekend days and holidays for all of CAPITRA.', icon: 'fa-calendar', to: { name: 'adm-calendar' } }
]
</script>

<style scoped>
.es-grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(300px, 1fr)); gap: 14px; }
.es-link { display: flex; align-items: center; gap: 14px; padding: 16px 18px; text-decoration: none; color: #10223a; border-top: 4px solid #e87722; }
.es-link:hover { box-shadow: 0 6px 18px rgba(16, 34, 58, 0.1); }
.es-link b { display: block; font-size: 15px; }
.es-link small { display: block; color: #2b3d4f; margin-top: 3px; }
.es-ic { width: 40px; height: 40px; border-radius: 10px; background: #fff1e6; color: #b4570e; display: grid; place-items: center; font-size: 18px; flex: none; }
.es-go { margin-inline-start: auto; color: #5d6b78; }
</style>
