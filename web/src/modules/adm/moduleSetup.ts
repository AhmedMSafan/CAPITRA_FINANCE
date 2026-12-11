// Admin > Module Setup (agreed with Ahmed, 11 Dec 2026, module-setup-preview): one card per module; each opens its own small page with
// that module's setup, so all setup is in Admin and the menu stays short. A module's settings open on their own page (no other tabs).
import type { RouteLocationRaw } from 'vue-router'

export type ModuleLink = { title: string; text: string; icon: string; to: RouteLocationRaw; perm?: string }
export type ModuleHub = { code: string; title: string; description: string; icon: string; links: ModuleLink[] }

const settings = (code: string, title: string, text: string): ModuleLink =>
  ({ title, text, icon: 'fa-sliders', to: { name: 'adm-module-settings-one', params: { code: code.toLowerCase() } }, perm: 'ADM.SETTINGS.VIEW' })

export const MODULE_HUBS: ModuleHub[] = [
  {
    code: 'CRM', title: 'CRM', icon: 'pi pi-users', description: 'Maker-checker, bank account waiting days, KYC warning and review cycles.',
    links: [settings('CRM', 'CRM Settings', 'Maker-checker, bank account waiting days, KYC warning and review cycles.')]
  },
  {
    code: 'TRS', title: 'Treasury', icon: 'pi pi-building-columns', description: 'Banks and their accounts, bank rules, overrides and the source of funds.',
    links: [
      { title: 'Banks', text: 'Banks, their default rate, GL accounts and our current accounts.', icon: 'fa-university', to: { name: 'trs-banks' }, perm: 'TRS.VIEW' },
      settings('TRS', 'Treasury Settings', 'Bank rule maker-checker, overrides, Suggest order and escrow accounts.')
    ]
  },
  {
    code: 'FCT', title: 'Factoring', icon: 'pi pi-file', description: 'Minimum advance rate and open offers per client.',
    links: [settings('FCT', 'Factoring Settings', 'Minimum advance rate and open offers per client.')]
  },
  {
    code: 'LND', title: 'Consumer finance', icon: 'pi pi-shopping-cart', description: 'Parameters by effective date, eligibility, segregation and down payment.',
    links: [
      { title: 'Consumer finance parameters', text: 'Legal limits, provisions and policy values, by effective date.', icon: 'fa-percent', to: '/lnd/parameters', perm: 'LND.PARAMETERS.VIEW' },
      settings('LND', 'Consumer finance Settings', 'Who may take a finance, who may approve and pay it, and the down payment proof.')
    ]
  },
  {
    code: 'COL', title: 'Collection', icon: 'pi pi-wallet', description: 'Bank transfer approval and proof of payment.',
    links: [settings('COL', 'Collection Settings', 'Bank transfer approval and proof of payment.')]
  },
  {
    code: 'GL', title: 'General ledger', icon: 'pi pi-book', description: 'GL settings, chart of accounts, periods, journal sources and posting.',
    links: [
      settings('GL', 'GL Settings', 'How accounting periods open.'),
      { title: 'Chart of accounts', text: 'Accounts and their mappings.', icon: 'fa-book', to: '/gl/chart-of-accounts', perm: 'GL.SETUP.VIEW' },
      { title: 'Accounting periods', text: 'Open and close months.', icon: 'fa-calendar', to: '/gl/accounting-periods', perm: 'GL.SETUP.VIEW' },
      { title: 'Journal sources', text: 'Where each entry comes from; post at once or wait for approval.', icon: 'fa-exchange', to: '/gl/journal-sources', perm: 'GL.SETUP.VIEW' },
      { title: 'Posting configuration', text: 'Posting rules and accounting settings.', icon: 'fa-cogs', to: '/gl/rule-sets', perm: 'GL.SETUP.VIEW' }
    ]
  },
  {
    code: 'EOD', title: 'End of Day', icon: 'pi pi-moon', description: 'The night batch tasks, weekends and holidays.',
    links: [
      { title: 'Tasks', text: 'The night batch tasks: switched on or off, their order and their settings.', icon: 'fa-tasks', to: { name: 'eod-jobs' }, perm: 'EOD.VIEW' },
      settings('EOD', 'Settings', 'When the interest of weekends and holidays is accrued.'),
      { title: 'Business Calendar', text: 'Weekend days and holidays for all of CAPITRA.', icon: 'fa-calendar', to: { name: 'adm-calendar' }, perm: 'ADM.SETTINGS.VIEW' }
    ]
  }
]

export const hubOf = (code: string) => MODULE_HUBS.find((h) => h.code === code.toUpperCase()) ?? null
