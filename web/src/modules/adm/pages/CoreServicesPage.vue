<template>
  <!-- Admin > Core Services (Ahmed, 15 Dec 2026): the services every business line uses, one card each; a card opens that service's
       setup (settings, and for Treasury and Cheques Wallet their accounting rules). -->
  <div class="fx cs">
    <div class="fx-head">
      <div>
        <nav class="cs-crumbs" :aria-label="tr('Breadcrumb')">
          <RouterLink to="/">{{ tr('Home') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink to="/admin">{{ tr('Administration') }}</RouterLink><span aria-hidden="true">›</span>
          <b>{{ tr('Core Services') }}</b>
        </nav>
        <h1>{{ tr('Core Services') }}</h1>
      </div>
      <div class="fx-actions">
        <RouterLink to="/admin" class="fx-btn"><span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Admin Setup') }}</RouterLink>
      </div>
    </div>
    <div class="cs-grid">
      <RouterLink v-for="h in CORE_SERVICES" :key="h.code" class="cs-card" :to="h.direct && h.links[0] ? h.links[0].to : { name: 'adm-module', params: { code: h.code.toLowerCase() } }">
        <i class="cs-ic" :class="h.icon" aria-hidden="true"></i>
        <span class="cs-t"><b>{{ tr(h.title) }}</b><small>{{ tr(h.description) }}</small></span>
        <span class="fa fa-chevron-right cs-go" aria-hidden="true"></span>
      </RouterLink>
    </div>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import { tr } from '@/shared/layout/language'
import { CORE_SERVICES } from '../moduleSetup'
</script>

<style scoped>
.cs-crumbs { display: flex; gap: 6px; align-items: center; font-size: 13px; color: #2b3d4f; }
.cs-crumbs a { color: #0f6e6e; text-decoration: none; }
.cs-grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(320px, 1fr)); gap: 14px; }
.cs-card { display: flex; gap: 14px; align-items: center; background: #fff; border: 1px solid #e3e8ec; border-top: 4px solid #2b3d4f; border-radius: 12px; padding: 16px; color: #10223a; text-decoration: none; }
.cs-card:hover { box-shadow: 0 4px 14px rgb(16 34 58 / 10%); }
.cs-ic { width: 46px; height: 46px; border-radius: 12px; background: #eef1f4; color: #2b3d4f; display: grid; place-items: center; font-size: 20px; flex: none; }
.cs-t { display: flex; flex-direction: column; min-width: 0; }
.cs-t b { font-size: 17px; }
.cs-t small { color: #2b3d4f; font-size: 13px; }
.cs-go { margin-inline-start: auto; color: #0f6e6e; }
</style>
