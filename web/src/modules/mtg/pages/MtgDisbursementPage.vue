<template>
  <!--
    Purchased Portfolio › the Disbursement step (Ahmed, 31 Dec 2026): CAPITRA's own screen in place of the APEX page. Pay the developer from a bank
    limit (its tranches and the Mortgage share, as the consumer finance supplier payment) or our own funds; tabs: Payment, Charges, Contracts, GL entries.
  -->
  <div class="fx fc">
    <div class="fx-head">
      <div class="fc-title">
        <span class="fc-title-ic" aria-hidden="true"><span class="fa fa-money"></span></span>
        <div>
          <h1>{{ tr('Pay the developer') }}</h1>
          <p v-if="pv">{{ pv.portfolio.no }} · {{ tr(statusName) }}</p>
        </div>
      </div>
      <div class="fx-actions">
        <RouterLink :to="{ name: 'workflow-inbox' }" class="fx-btn"><span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Back to inbox') }}</RouterLink>
      </div>
    </div>

    <div v-if="pv" class="ds-facts">
      <div><small>{{ tr('Present value of the cheques') }}</small><b>{{ money(pv.totals.pv) }}</b></div>
      <div><small>{{ tr('Our margin') }}</small><b>{{ money(pv.totals.margin) }}</b></div>
      <div><small>{{ tr('Charges kept') }}</small><b>{{ money(pv.totals.fees) }}</b></div>
      <div class="ds-pay"><small>{{ tr('Paid to the developer') }}</small><b>{{ money(screen?.payable ?? 0) }}</b></div>
    </div>

    <div v-if="pv?.done" class="ds-done">
      <span class="fa fa-check-circle" aria-hidden="true"></span>
      <span>{{ tr('The developer was paid') }} · {{ pv.done.on }} · {{ pv.done.by }} · {{ tr('Payment reference') }} {{ pv.done.paymentRef }} · GL {{ pv.done.tranSetId }}</span>
    </div>

    <section v-if="pv" class="fx-card">
      <div class="fc-tabs ds-tabs" role="tablist">
        <button v-for="t in TABS" :key="t.key" type="button" role="tab" class="fc-tab" :aria-selected="tab === t.key" @click="tab = t.key">
          <span class="fa" :class="t.icon" aria-hidden="true"></span>{{ tr(t.label) }}
        </button>
      </div>

      <!-- Payment -->
      <div v-show="tab === 'payment'" class="ds-pane">
        <div v-if="pv.blockers.length" class="ds-msg bad"><b>{{ tr('Cannot be completed') }}</b><span v-for="b in pv.blockers" :key="b">{{ b }}</span></div>
        <div v-if="pv.warnings.length" class="ds-msg warn"><span v-for="w in pv.warnings" :key="w">{{ w }}</span></div>
        <div class="ds-grid">
          <label class="ds-f"><span>{{ tr('Disbursement date') }} <b>*</b></span><input v-model="disbDate" type="date" :disabled="done" @change="load">
            <small v-if="errors.disbDate" class="ds-err">{{ tr(errors.disbDate) }}</small></label>
          <label class="ds-f"><span>{{ tr('Payment reference') }} <b>*</b></span><input v-model="paymentRef" maxlength="100" :disabled="done">
            <small v-if="errors.paymentRef" class="ds-err">{{ tr(errors.paymentRef) }}</small></label>
          <div class="ds-f"><span>{{ tr('Cheques · contracts') }}</span><b class="ds-val">{{ pv.totals.cheques }} · {{ pv.totals.contracts }}</b></div>
        </div>
        <CfFundingSources v-if="screen" ref="fundingRef" :loan-id="portfolioId" :funding="screen.funding" :net="screen.payable" :view="done" developer :error="errors.sources ?? null" />
        <template v-if="!done">
          <label class="ds-f"><span>{{ tr('Comment') }} <b>*</b></span><textarea v-model="comment" rows="2" maxlength="1000"></textarea>
            <small v-if="errors.comment" class="ds-err">{{ tr(errors.comment) }}</small></label>
          <p v-if="held" class="ds-msg warn">{{ held }}</p>
          <div class="ds-actions">
            <button type="button" class="ds-save" :disabled="busy || pv.blockers.length > 0" @click="complete">
              <span class="fa fa-check" aria-hidden="true"></span>{{ tr('Pay the developer and complete') }}
            </button>
          </div>
        </template>
      </div>

      <!-- Charges -->
      <div v-show="tab === 'charges'" class="ds-pane">
        <div class="fx-table-wrap">
          <table class="fx-table gs">
            <thead><tr><th>{{ tr('Charge') }}</th><th class="fx-r">{{ tr('Calculated') }}</th><th class="fx-r">{{ tr('Amount') }}</th><th>{{ tr('Income') }}</th></tr></thead>
            <tbody>
              <tr v-for="c in pv.charges" :key="c.code"><td>{{ tr(c.name) }}<small v-if="c.problem" class="ds-sub ds-bad">{{ c.problem }}</small></td>
                <td class="fx-r">{{ money(c.calc) }}</td><td class="fx-r">{{ money(c.amount) }}</td><td>{{ tr(c.mode === 'PRORATE' ? 'Over the life of the cheques' : 'At once') }}</td></tr>
            </tbody>
            <tfoot><tr><td>{{ tr('Total') }}</td><td></td><td class="fx-r">{{ money(pv.totals.fees) }}</td><td></td></tr></tfoot>
          </table>
        </div>
      </div>

      <!-- Contracts -->
      <div v-show="tab === 'contracts'" class="ds-pane">
        <div class="fx-table-wrap">
          <table class="fx-table gs">
            <thead><tr><th>{{ tr('Investor') }}</th><th>{{ tr('Client') }}</th><th class="fx-r">{{ tr('Cheques') }}</th><th class="fx-r">{{ tr('Face value') }}</th>
              <th class="fx-r">{{ tr('Present value') }}</th><th class="fx-r">{{ tr('Margin') }}</th><th class="fx-r">{{ tr('Charges') }}</th></tr></thead>
            <tbody>
              <tr v-for="c in pv.contracts" :key="c.acc"><td>{{ c.name }}<small class="ds-sub">{{ c.code }}</small></td>
                <td>{{ c.clientNo ?? '—' }}<small class="ds-sub">{{ tr(c.clientNew === 'Y' ? 'New client' : 'Existing client') }}</small></td>
                <td class="fx-r">{{ c.n }}</td><td class="fx-r">{{ money(c.face) }}</td><td class="fx-r">{{ money(c.pv) }}</td><td class="fx-r">{{ money(c.margin) }}</td><td class="fx-r">{{ money(c.fees) }}</td></tr>
            </tbody>
          </table>
        </div>
      </div>

      <!-- GL entries -->
      <div v-show="tab === 'gl'" class="ds-pane">
        <div class="fx-table-wrap">
          <table class="fx-table gs">
            <thead><tr><th>{{ tr('Account') }}</th><th>{{ tr('Description') }}</th><th class="fx-r">{{ tr('Debit') }}</th><th class="fx-r">{{ tr('Credit') }}</th></tr></thead>
            <tbody>
              <tr v-for="(g, i) in pv.gl" :key="i"><td>{{ g.account }}<small class="ds-sub">{{ g.name }}</small></td><td>{{ g.description }}</td>
                <td class="fx-r">{{ g.dr ? money(g.dr) : '' }}</td><td class="fx-r">{{ g.cr ? money(g.cr) : '' }}</td></tr>
            </tbody>
          </table>
          <div v-if="!pv.gl.length" class="fx-empty"><span class="fa fa-book" aria-hidden="true"></span>{{ tr('No GL entries.') }}</div>
        </div>
      </div>
    </section>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import '@/shared/styles/grid-style.css'
import { computed, onMounted, reactive, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { tr } from '@/shared/layout/language'
import CfFundingSources from '@/modules/lnd/components/CfFundingSources.vue'
import { disbursementApi, type MtgDisbScreen } from '../api/developers.api'

const route = useRoute()
const router = useRouter()
// the workflow task opens the page with its APEX page items in the query (p217_portfolio_id, p217_task_id)
const q = (k: string) => Number(route.query[k] ?? route.query[k.toUpperCase()] ?? 0) || null
const portfolioId = q('p217_portfolio_id') ?? 0
const taskId = q('p217_task_id')
const screen = ref<MtgDisbScreen | null>(null)
const pv = computed(() => screen.value?.preview ?? null)
const done = computed(() => pv.value?.mode === 'DONE')
const statusName = computed(() => (pv.value?.portfolio.status ?? '').toLowerCase().replace(/_/g, ' ').replace(/^\w/, (c) => c.toUpperCase()))
const tab = ref('payment')
const TABS = [{ key: 'payment', label: 'Payment', icon: 'fa-money' }, { key: 'charges', label: 'Charges', icon: 'fa-percent' },
  { key: 'contracts', label: 'Contracts', icon: 'fa-users' }, { key: 'gl', label: 'GL entries', icon: 'fa-book' }]
const disbDate = ref('')
const paymentRef = ref('')
const comment = ref('')
const busy = ref(false)
const held = ref<string | null>(null)
const errors = reactive<Record<string, string>>({})
const fundingRef = ref<InstanceType<typeof CfFundingSources> | null>(null)

const egp = new Intl.NumberFormat('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
const money = (n: number | null | undefined) => egp.format(n ?? 0)

async function load() {
  if (!portfolioId) return
  try {
    screen.value = await disbursementApi.get(portfolioId, disbDate.value || undefined)
    if (!disbDate.value) disbDate.value = screen.value.preview.totals.disbDate
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  }
}

async function complete() {
  Object.keys(errors).forEach((k) => delete errors[k])
  held.value = null
  const source = fundingRef.value?.lines()[0] ?? null
  busy.value = true
  try {
    const r = await disbursementApi.complete(portfolioId, { disbDate: disbDate.value, marginMode: null, source, paymentRef: paymentRef.value, comment: comment.value, taskId })
    if (r.message) {
      held.value = r.message
      await load()
    } else {
      showSuccess(`${tr('The developer was paid')} · GL ${r.tranSetId}`)
      // done: the portfolio shows where its workflow stands now
      await router.push({ name: 'mtg-203', query: { P203_PORTFOLIO_ID: String(portfolioId) } })
    }
  } catch (err) {
    const found = (err as { problem?: { errors?: Record<string, string[]> } } | null)?.problem?.errors
    if (found && Object.keys(found).length) for (const [k, v] of Object.entries(found)) errors[k] = v[0] ?? ''
    else showError(err instanceof Error ? err.message : String(err))
  } finally {
    busy.value = false
  }
}

onMounted(load)
</script>

<style scoped>
.ds-facts { display: flex; gap: 12px; margin-bottom: 14px; }
.ds-facts > div { flex: 1 1 0; display: grid; gap: 4px; background: #fff; border: 1px solid #e3e8ec; border-radius: 10px; padding: 12px 16px; }
.ds-facts small { font-size: 13px; color: #5b6b7b; }
.ds-facts b { font-size: 18px; color: #10223a; }
.ds-facts .ds-pay { border-color: #2b4c7e; background: #e6edf7; }
.ds-facts .ds-pay b { color: #2b4c7e; }
.ds-done { display: flex; gap: 10px; align-items: center; margin-bottom: 14px; padding: 12px 16px; border-radius: 10px; background: #e6edf7; border: 1px solid #b9c8dc; color: #2b4c7e; }
.ds-tabs { padding-inline: 16px; }
.ds-pane { padding: 16px 20px 20px; display: grid; gap: 14px; }
.ds-grid { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 14px 18px; }
.ds-f { display: grid; gap: 6px; }
.ds-f > span { font-size: 13px; color: #5b6b7b; }
.ds-f > span b { color: #c0392b; }
.ds-f input, .ds-f textarea, .ds-val { font-size: 15px; color: #10223a; background: #f7f9fb; border: 1px solid #9fb0c3; border-radius: 6px; padding: 8px 12px; min-height: 40px; font-weight: 400; font-family: inherit; }
.ds-err { color: #c0392b; font-size: 12px; }
.ds-msg { display: grid; gap: 4px; margin: 0; padding: 10px 14px; border-radius: 8px; font-size: 14px; }
.ds-msg.warn { background: #fff1e6; border: 1px solid #f6c79f; color: #b4560c; }
.ds-msg.bad { background: #fdecea; border: 1px solid #f2b8b0; color: #c0392b; }
.ds-actions { display: flex; justify-content: flex-end; }
.ds-save { display: inline-flex; align-items: center; gap: 8px; background: #E87722; color: #fff; border: 0; border-radius: 6px; padding: 10px 20px; font-size: 14px; font-weight: 600; cursor: pointer; }
.ds-save:disabled { opacity: .6; cursor: default; }
.ds-sub { display: block; font-size: 12px; color: #5b6b7b; }
.ds-bad { color: #c0392b; }
@media (max-width: 900px) { .ds-grid { grid-template-columns: 1fr; } .ds-facts { flex-direction: column; } }
</style>
