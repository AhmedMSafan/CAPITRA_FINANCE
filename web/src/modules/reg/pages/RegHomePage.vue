<template>
  <!-- Regulatory Reports home (30 Dec 2026): one card per report; the iScore monthly data file first, the FRA reports later. -->
  <div class="fx fc">
    <div class="fx-head">
      <div class="fc-title">
        <span class="fc-title-ic" aria-hidden="true"><span class="fa fa-university"></span></span>
        <div>
          <h1>{{ tr('Regulatory Reports') }}</h1>
          <p>{{ tr('The reports the company sends to iScore and the Financial Regulatory Authority.') }}</p>
        </div>
      </div>
    </div>

    <div v-if="!canView" class="fx-card scr-no-access">
      <span class="fa fa-lock" aria-hidden="true"></span>
      <div>
        <b>{{ tr('You have no access to Regulatory Reports') }}</b>
        <p>{{ tr('Ask your administrator for the permission REG.REPORTS.VIEW, then sign out and sign in again.') }}</p>
      </div>
    </div>

    <div v-else class="fc-quick fc-quick--3">
      <RouterLink :to="{ name: 'reg-iscore' }" class="fx-card fc-quick-card fc-quick-card--calc">
        <span class="fc-quick-ic" aria-hidden="true"><span class="fa fa-file-excel-o"></span></span>
        <span class="fc-quick-copy"><b>{{ tr('iScore monthly data file') }}</b>
          <small>{{ tr('The financing data sent to iScore within five days after each month, a section per business line.') }}</small></span>
        <span class="fa fa-angle-right" aria-hidden="true"></span>
      </RouterLink>
      <RouterLink :to="{ name: 'reg-fra-monthly' }" class="fx-card fc-quick-card">
        <span class="fc-quick-ic" aria-hidden="true"><span class="fa fa-bar-chart"></span></span>
        <span class="fc-quick-copy"><b>{{ tr('FRA monthly operational activity') }}</b>
          <small>{{ tr('Contracts, financed values, active clients, governorates and payments received in the month.') }}</small></span>
        <span class="fa fa-angle-right" aria-hidden="true"></span>
      </RouterLink>
      <RouterLink :to="{ name: 'reg-fra-aging' }" class="fx-card fc-quick-card">
        <span class="fc-quick-ic" aria-hidden="true"><span class="fa fa-hourglass-half"></span></span>
        <span class="fc-quick-copy"><b>{{ tr('FRA quarterly portfolio aging and provisions') }}</b>
          <small>{{ tr('Consumer finance by days late, stage and bucket, with the provisions, from the last provision run of the quarter.') }}</small></span>
        <span class="fa fa-angle-right" aria-hidden="true"></span>
      </RouterLink>
      <RouterLink :to="{ name: 'reg-fra-concentration' }" class="fx-card fc-quick-card">
        <span class="fc-quick-ic" aria-hidden="true"><span class="fa fa-pie-chart"></span></span>
        <span class="fc-quick-copy"><b>{{ tr('FRA quarterly concentration') }}</b>
          <small>{{ tr('The largest consumer finance customers at the quarter end and their share of the portfolio.') }}</small></span>
        <span class="fa fa-angle-right" aria-hidden="true"></span>
      </RouterLink>
      <RouterLink :to="{ name: 'reg-fra-complaints' }" class="fx-card fc-quick-card">
        <span class="fc-quick-ic" aria-hidden="true"><span class="fa fa-comments-o"></span></span>
        <span class="fc-quick-copy"><b>{{ tr('FRA semi-annual complaints register') }}</b>
          <small>{{ tr('Every complaint received in the half year, with its reply, the action taken and whether it was answered on time.') }}</small></span>
        <span class="fa fa-angle-right" aria-hidden="true"></span>
      </RouterLink>
    </div>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import '@/modules/scr/components/scr.css'
import { hasPermission } from '@/shared/auth/session'
import { tr } from '@/shared/layout/language'

const canView = hasPermission('REG.REPORTS.VIEW')
</script>
