// Admin setup by kind (Ahmed, 15 Dec 2026): Core Services (shared by every business line: CRM, Collection, Treasury, GL, Workflow,
// Cheques Wallet, End of Day) each open their own small page; a business line's rules (Factoring, Consumer Finance) open as its Line
// parameters inside Business Lines. Module Setup is retired: every link it had is kept here.
import type { RouteLocationRaw } from 'vue-router'

export type ModuleLink = { title: string; text: string; icon: string; to: RouteLocationRaw; perm?: string }
/** kind CORE: a core service (Admin › Core Services); LINE: a business line's parameters, with the line it belongs to. */
// direct: the card opens its one setup screen at once, with no page in between (Collection, Ahmed, 16 Dec 2026)
export type ModuleHub = { code: string; title: string; description: string; icon: string; links: ModuleLink[]; kind: 'CORE' | 'LINE'; line?: string; direct?: boolean }

// a core module's accounting rules: the rules of its record in ADM_PRODUCTS
const rules = (productCode: string, text: string): ModuleLink =>
  ({ title: 'Accounting rules', text, icon: 'fa-sitemap', to: { path: '/admin/product-event-rules', query: { productCode } }, perm: 'ADM.PRODUCT.VIEW' })

// a list kept in Reference Data (Admin › Reference Data › the list)
const lookup = (name: string, title: string, text: string, icon: string): ModuleLink =>
  ({ title, text, icon, to: { name: 'adm-lookup', params: { lookupName: name } } })

const settings = (code: string, title: string, text: string): ModuleLink =>
  ({ title, text, icon: 'fa-sliders', to: { name: 'adm-module-settings-one', params: { code: code.toLowerCase() } }, perm: 'ADM.SETTINGS.VIEW' })

export const MODULE_HUBS: ModuleHub[] = [
  {
    // one setup screen: the card opens it directly (Ahmed, 17 Dec 2026)
    kind: 'CORE', code: 'CRM', title: 'CRM', icon: 'pi pi-users', direct: true,
    description: 'Maker-checker, bank account waiting days, KYC warning and review cycles.',
    links: [settings('CRM', 'CRM Settings', 'Maker-checker, bank account waiting days, KYC warning and review cycles.')]
  },
  {
    // Banks are in the Treasury application, not in its setup (Ahmed, 17 Dec 2026)
    kind: 'CORE', code: 'TRS', title: 'Treasury', icon: 'pi pi-building-columns',
    description: 'Bank rule maker-checker, overrides, the source of funds and the GL entries of treasury.',
    links: [
      settings('TRS', 'Treasury Settings', 'Approvals of limits, tranches and bank rules, and the source of funds.'),
      rules('TREASURY', 'The GL entries of treasury: tranches, drawdowns and repayments.')
    ]
  },
  {
    kind: 'LINE', line: 'FACTORING', code: 'FCT', title: 'Factoring', icon: 'pi pi-file', description: 'Minimum advance rate and open offers per client.',
    links: [settings('FCT', 'Factoring Settings', 'Minimum advance rate and open offers per client.')]
  },
  {
    kind: 'LINE', line: 'CONSUMER_FINANCE', code: 'LND', title: 'Consumer finance', icon: 'pi pi-shopping-cart', description: 'Parameters by effective date, eligibility, segregation and down payment.',
    links: [
      { title: 'Consumer finance parameters', text: 'Legal limits, provisions and policy values, by effective date.', icon: 'fa-percent', to: '/lnd/parameters', perm: 'LND.PARAMETERS.VIEW' },
      settings('LND', 'Consumer finance Settings', 'Who may take a finance, who may approve and pay it, and the down payment proof.')
    ]
  },
  {
    // Purchased Portfolio (Ahmed, 31 Dec 2026): what a developer's limit counts, and who approves a limit and a portfolio above it
    kind: 'LINE', line: 'MORTGAGE', code: 'MPP', title: 'Purchased Portfolio', icon: 'pi pi-building', description: 'Developer limits: what they count and who approves them.',
    links: [settings('MPP', 'Purchased Portfolio Settings', 'What a developer\'s limit counts, and who approves a limit and a portfolio above it.')]
  },
  {
    // Collection and the Cheques Wallet are separate, each with its own product and journal source (Ahmed, 16 Dec 2026)
    kind: 'CORE', code: 'COL', title: 'Collection', icon: 'pi pi-wallet',
    description: 'Bank transfers, returned cheques, the rules for contacting customers, legal cases and their GL entries.',
    links: [
      settings('COL', 'Collection Settings', 'Bank transfers, returned cheques, the rules for contacting customers and the automatic reminders.'),
      rules('COLLECTION', 'The GL entries of cheques collected, bank transfers, returned cheque charges and legal fees.'),
      // the lists of the legal cases (Collections Phase 2, 17 Dec 2026)
      { title: 'Assignment rules', text: 'How overdue finances are given to collectors automatically: days late, amount, product, governorate.', icon: 'fa-random', to: { name: 'collection-assignment-rules' }, perm: 'ADM.SETTINGS.VIEW' },
      lookup('lawyer', 'Lawyers', 'The lawyers a finance is sent to: external lawyers and the legal department.', 'fa-briefcase'),
      lookup('legal-case-type', 'Legal case types', 'Returned cheque, breach of contract, trust receipt ...', 'fa-gavel')
    ]
  },
  {
    // the chart of accounts, periods and journal sources are in the Accounting application; the card opens GL Settings (17 Dec 2026)
    kind: 'CORE', code: 'GL', title: 'General ledger', icon: 'pi pi-book', direct: true, description: 'How accounting periods open.',
    links: [settings('GL', 'GL Settings', 'How accounting periods open.')]
  },
  {
    kind: 'CORE', code: 'EOD', title: 'End of Day', icon: 'pi pi-moon', description: 'The night batch tasks, weekends and holidays.',
    links: [
      // run it from this screen, not only from the menu (Ahmed, 23 Dec 2026)
      { title: 'Run End of Day', text: 'Run the night batch for the business date and move to the next day.', icon: 'fa-moon-o', to: { name: 'eod-home' }, perm: 'EOD.VIEW' },
      { title: 'Tasks', text: 'The night batch tasks: switched on or off, their order and their settings.', icon: 'fa-tasks', to: { name: 'eod-jobs' }, perm: 'EOD.VIEW' },
      settings('EOD', 'Settings', 'When the interest of weekends and holidays is accrued.'),
      { title: 'Business Calendar', text: 'Weekend days and holidays for all of CAPITRA.', icon: 'fa-calendar', to: { name: 'adm-calendar' }, perm: 'ADM.SETTINGS.VIEW' }
    ]
  },
  {
    kind: 'CORE', code: 'WF', title: 'Workflow', icon: 'pi pi-sitemap', description: 'Workflow definitions, their designer, forms and data sources.',
    links: [
      { title: 'Workflow definitions', text: 'The workflows and their steps.', icon: 'fa-sitemap', to: '/workflowengine/registry' },
      { title: 'Document designer', text: 'The forms the steps show.', icon: 'fa-file-text-o', to: '/workflowengine/forms' },
      { title: 'Data sources', text: 'Where the forms read their data.', icon: 'fa-database', to: '/workflowengine/data-sources' }
    ]
  },
  {
    // like the other core services: its settings and its accounting rules (Ahmed, 17 Dec 2026)
    kind: 'CORE', code: 'CHW', title: 'Cheques Wallet', icon: 'pi pi-wallet', description: 'The settings and GL entries of the clients\' cheques in custody.',
    links: [
      settings('CHW', 'Cheques Wallet Settings', 'The settings of the clients\' cheques in custody (none yet).'),
      rules('CHEQUE_WALLET', 'The GL entries of the cheques received in the wallet.')
    ]
  }
]

export const CORE_SERVICES = MODULE_HUBS.filter((h) => h.kind === 'CORE')
/** The Line parameters of a business line, when it has some. */
export const lineHub = (line: string) => MODULE_HUBS.find((h) => h.kind === 'LINE' && h.line === line) ?? null

export const hubOf = (code: string) => MODULE_HUBS.find((h) => h.code === code.toUpperCase()) ?? null
