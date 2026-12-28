import type { LoanScenarioWorkspaceRequest } from '@/modules/tls/api/loanScenarios.api'
import { http } from '@/shared/api/http'

export type LoanOption = { id: number; code: string; name: string; licenceCode?: string | null }

/** A consumer finance charge: timingCode is Credit's decision (PAID_UPFRONT or FINANCE_WITH_PRINCIPAL), defaultTimingCode the rule's. */
export type CfCharge = {
  chargeCode: string; chargeName: string; basisText: string; amount: number; taxAmount: number; timingCode: string; defaultTimingCode: string
  isOverridden: boolean; ruleAmount: number
}
export type CfCharges = {
  charges: CfCharge[]; financedAmount: number; addedToFinance: number; paidUpfront: number; loanAmount: number; problem: string | null; decided: boolean
}
/** The upfront claim, created when Credit approves: OPEN (unpaid), PARTIALLY_PAID, PAID, CANCELLED, or NONE when nothing is paid upfront. */
export type CfClaimStatus = 'OPEN' | 'PARTIALLY_PAID' | 'PAID' | 'CANCELLED' | 'NONE'
export type CfClaim = {
  statusCode: CfClaimStatus; chargesAmount: number; downPaymentAmount: number; totalAmount: number; glTranSetId: string | null
  paidAmount: number; outstandingAmount: number; insuranceAmount: number
  paidAt: string | null; paidBy: string | null; paymentMethodCode: string | null; paymentReference: string | null; paymentGlTranSetId: string | null
}

/** The claim as its popup shows it (read only; paid in Collection › Customer Payments): lines, payments and their GL. */
export type CfClaimDetail = {
  loanId: number; loanNumber: string; clientId: number; clientName: string; currencyCode: string; statusCode: CfClaimStatus; claimDate: string | null; createdBy: string | null
  lines: { code: string; name: string; amount: number; taxAmount: number; totalAmount: number }[]
  chargesAmount: number; downPaymentAmount: number; totalAmount: number; paidAmount: number; outstandingAmount: number; glTranSetId: string | null
  payments: { claimPaymentId: number; paymentDate: string; paymentAmount: number; chargesAmount: number; downPaymentAmount: number; repaymentNumber: string | null
    paymentMethodCode: string; paymentReference: string | null; glTranSetId: string | null; recordedBy: string; recordedAt: string; insuranceAmount: number }[]
  insuranceAmount: number
}
/** The factoring claim's labels (one standard). */
export const CLAIM_LABELS: Record<string, string> = { OPEN: 'Unpaid', PARTIALLY_PAID: 'Partially Paid', PAID: 'Paid', CANCELLED: 'Cancelled', NONE: 'Nothing upfront' }
export const claimTone = (s: string) => (s === 'PAID' ? 'fx-chip--ok' : s === 'CANCELLED' ? 'fx-chip--bad' : 'fx-chip--warn')

/** One step of the finance for the steps strip: DONE (opens view only), OPEN (worked from the Inbox), LATER. */
/** Where a finance's final clearance stands (22 Dec 2026). */
export type Clearance = {
  statusCode: 'PENDING' | 'CLEARED' | null; clearanceNo: string | null; requestedBy: string | null; requestedAt: string | null
  clearedBy: string | null; clearedAt: string | null; rejectReason: string | null; waiting: string | null; canAsk: boolean; cannotAskReason: string | null
  papersHeld: number
}
/** A hardship case (22 Dec 2026). */
export type HardshipCase = {
  caseId: number; statusCode: 'PENDING' | 'OPEN' | 'ENDED' | 'REJECTED'; reasonCode: string; fromDate: string; toDate: string; notes: string | null
  documentId: number | null; isLateFeeStopped: boolean; requestedBy: string; requestedAt: string; decidedBy: string | null; decidedAt: string | null
  rejectReason: string | null; endedDate: string | null; endedBy: string | null; endReason: string | null
  changeCode: 'STOP_ON' | 'STOP_OFF' | 'END' | null; changeReason: string | null; changeRequestedBy: string | null; waiting: string | null
}
export type Hardship = {
  current: HardshipCase | null; past: HardshipCase[]; canOpen: boolean; cannotOpenReason: string | null; defaultStopLateFees: boolean; maxDays: number; today: string
}
export const HARDSHIP_REASONS: Record<string, string> = {
  JOB_LOSS: 'Job loss', ILLNESS: 'Illness', DEATH_IN_FAMILY: 'Death in the family', DISASTER: 'Disaster', OTHER: 'Other'
}
/** Waive late fees (22 Dec 2026): the bills with late fees, the most that can be waived, the waiver waiting and the ones done. */
export type LateFeeWaiver = {
  waiverId: number; statusCode: 'PENDING' | 'APPROVED' | 'REJECTED' | 'REVERSE_PENDING' | 'REVERSED'; amount: number; reasonCode: string; notes: string | null
  requestedBy: string; requestedAt: string; decidedBy: string | null; decidedAt: string | null; rejectReason: string | null; waivedDate: string | null
  glTranSetId: string | null; reversalReason: string | null; waiting: string | null; canReverse: boolean; cannotReverseReason: string | null
}
export type LateFeeWaiverView = {
  allowed: boolean; problem: string | null; reasonRequired: boolean; lateFeesDue: number; maxAmount: number; maxPct: number
  bills: { installmentId: number; installmentNo: number; dueDate: string; lateFeeLeft: number }[]; waiting: LateFeeWaiver | null; done: LateFeeWaiver[]
}
export const WAIVER_REASONS: Record<string, string> = { HARDSHIP: 'Hardship', OUR_ERROR: 'Our error', GOODWILL: 'Goodwill', OTHER: 'Other' }
export type ClearancePrint = { clearanceNo: string; clearedAt: string; clearedBy: string; isCopy: boolean }

export type CfStepView = {
  stepCode: string; stepName: string; role: string | null; status: 'DONE' | 'OPEN' | 'LATER'; outcome: string | null; doneBy: string | null
  doneAt: string | null; glTranSetIds: string[]
  /** a supplier payment returned while it waits: its latest reason (22 Dec 2026) */
  note?: string | null
}

export type CfStep = {
  stepCode: string; stepName: string; inboxId: number | null; isMine: boolean; charges: CfCharges | null; accounts: PayingAccount[] | null
  productRatePct: number | null; rateMarginPct: number; terms: CfTerms | null; supplierDue: CfSupplierDue | null
  /** Approving Credit creates the claim (finances started from 27 Nov 2026). */
  claimAtCredit: boolean
  /** A completed step opened view only (28 Nov 2026), with the GL tran sets it posted. */
  viewOnly: boolean
  /** Supplier payment: the source of funds (own capital or bank lines) with the bank rules. */
  funding?: CfFunding | null
  glTranSetIds: string[] | null
  /** Supplier payment: every line must be met before Pay the supplier (9 Dec 2026). */
  checklist?: CfCheck[] | null
  /** Delivery: the supplier took the down payment, so its receipt is uploaded and confirmed here. */
  downPaymentProof?: boolean
  /** Schedule and contract waits until the claim is paid (setting, 15 Dec 2026). */
  waitForClaim?: boolean
  /** Supplier payment: its latest return with the reason, while it waits (22 Dec 2026) */
  lastReturn?: string | null
}
export type CfCheck = { code: string; label: string; ok: boolean; note: string | null }
type Opt = { value: string; label: string }
/** A finance's own financial values, which Credit approval can change (the price is the supplier's). */
export type CfTerms = {
  priceAmount: number; downPaymentAmount: number; minDownPaymentAmount: number; termMonths: number; repaymentFrequencyCode: string
  interestMethodCode: string; annualRatePct: number; dayCountCode: string; lateFeeTypeCode: string; lateFeeRatePct: number | null
  lateFeeFlatAmount: number | null; lateFeeBaseCode: string; lateFeeGraceDays: number; paymentOrder: string[]; isInsuranceRequired: boolean
  isPrepaymentAllowed: boolean; prepaymentRecalcCode: string; prepaymentFeePct: number; earlySettlementFeePct: number; earlyPaymentWindow: string | null
  /** The insurance premium, paid upfront with the claim (15 Dec 2026). */
  insurancePremiumAmount: number | null
  /** How the insurance is paid (15 Dec 2026): UPFRONT with the claim, or SPREAD in equal parts over the instalments. */
  insuranceTimingCode: string
  options: { frequencies: Opt[]; interestMethods: Opt[]; dayCounts: Opt[]; lateFeeTypes: Opt[]; lateFeeBases: Opt[]; paymentParts: Opt[]; prepaymentRecalcs: Opt[]; windowUnits: Opt[] }
}
/** Credit approval's decision: per charge code its timing and amount (0 waives it), and the margin on the product rate. */
export type CfCreditDecision = {
  chargeTimings: Record<string, string>; chargeAmounts: Record<string, number>; rateMarginPct: number | null; terms: Partial<Omit<CfTerms, 'options'>> | null
}

export type CfSupplierOption = {
  applicationId: number; applicationRef: string; clientId: number; clientNumber: string; supplierName: string; goodsCategoryCodes: string[]
  minDownPaymentPct: number; downPaymentCollectorCode: string; commissionPct: number; paymentDays: number; deliveryDays: number
  validFromDate: string; validToDate: string | null
}

export type LoanRequest = {
  /** the user confirmed the banned goods warning (22 Dec 2026) */
  bannedConfirmed?: boolean
  clientId: number | null
  productId: number | null
  principalAmount: number | null
  termMonths: number | null
  disbursementDate: string | null
  firstDueDate: string | null
  notes: string | null
  // consumer finance: the financed item
  goodsCategoryCode: string | null
  goodsDescription: string | null
  goodsBrandModel: string | null
  merchantName: string | null
  goodsPriceAmount: number | null
  downPaymentAmount: number | null
  /** Consumer finance: the active supplier agreement the goods are bought under. */
  supplierApplicationId?: number | null
  /** FRA income check (15 Dec 2026): the verified monthly income and the monthly instalments to other lenders (0 if none). */
  monthlyIncomeAmount?: number | null
  otherLendersInstalmentsAmount?: number | null
  // New Finance: a saved scenario of the Finance Calculator gives the amount, dates, rate and schedule
  scenarioId?: number | null
  // the rate for this finance only; when it differs from the scenario's, the schedule is worked out again (the scenario is unchanged)
  ratePct?: number | null
  // or a schedule the Finance Calculator handed back without saving it (its terms; the server works it out again)
  calculation?: LoanScenarioWorkspaceRequest | null
}

export type ScenarioOption = { id: number; name: string; principalAmount: number; ratePct: number; scheduleMode: string; principalMethod: string }

export type ScheduleLine = { installmentNo: number; dueDate: string; openingPrincipal: number; principal: number; interest: number; total: number; closingPrincipal: number }

export type IncomeCheck = {
  ourInstalments: number; limitPct: number | null
  /** What the customer record holds (16 Dec 2026), and whether it was verified too long ago. */
  monthlyIncomeAmount: number | null; otherLendersInstalmentsAmount: number | null; incomeVerifiedDate: string | null
  verifyMonths: number; isVerificationOld: boolean
  /** The other finances counted (16 Dec 2026), for the drill-down. */
  finances: { loanId: number; loanNumber: string; statusCode: string; installmentAmount: number; nextDueDate: string | null }[] | null
  /** At Credit approval: this finance's instalment and number. */
  thisInstalment: number | null; thisLoanNumber: string | null
  /** Why this finance's instalment cannot be worked out yet (20 Dec 2026). */
  thisProblem?: string | null
}

export type LoanPreview = {
  versionNo: number; repaymentFrequencyCode: string; interestMethodCode: string; annualRatePct: number; installmentCount: number
  installmentAmount: number; totalInterestAmount: number; totalRepayableAmount: number; firstDueDate: string; maturityDate: string; schedule: ScheduleLine[]
}

export type LoanListItem = {
  loanId: number; loanNumber: string; clientId: number; clientName: string; productCode: string; productName: string; licenceCode: string
  statusCode: string; principalAmount: number; termMonths: number; installmentAmount: number; disbursementDate: string; maturityDate: string; createdAt: string
  clientNumber: string
}

export type Installment = {
  installmentNo: number; dueDate: string; openingPrincipal: number; principalDue: number; interestDue: number; chargesDue: number; insuranceDue: number
  lateFeeDue: number; totalDue: number; totalPaid: number; closingPrincipal: number; statusCode: string
  /** the schedule's own date, where interest runs to; the due date is it moved off a weekend or holiday (13 Dec 2026) */
  interestDate: string
}

export type Loan = {
  loanId: number; loanNumber: string; clientId: number; clientName: string; productId: number; productCode: string; productName: string; versionNo: number
  licenceCode: string; statusCode: string; isNonAccrual: boolean; daysLate: number; interestSuspenseAmount: number; lateFeeSuspenseAmount: number
  isWriteOffProposed: boolean; lastEodDate: string | null; currencyCode: string; principalAmount: number; termMonths: number; installmentCount: number
  installmentAmount: number; totalInterestAmount: number; disbursementDate: string; firstDueDate: string; maturityDate: string
  repaymentFrequencyCode: string; interestMethodCode: string; annualRatePct: number; dayCountCode: string; lateFeeGraceDays: number; lateFeeTypeCode: string
  lateFeeRatePct: number | null; lateFeeFlatAmount: number | null; lateFeeBaseCode: string; paymentOrder: string[]; isInsuranceRequired: boolean
  isPrepaymentAllowed: boolean; prepaymentRecalcCode: string; prepaymentFeePct: number; earlySettlementFeePct: number
  notes: string | null; createdBy: string; createdAt: string; rowVersion: number
  installments: Installment[]
  history: { fromStatusCode: string | null; toStatusCode: string; reason: string | null; by: string; at: string }[]
  events: { eventCode: string; eventDate: string; eventAmount: number; glTranSetId: string | null; notes: string | null; by: string; at: string }[]
  goods: {
    categoryCode: string; categoryName: string; description: string; brandModel: string | null; merchantName: string | null; priceAmount: number; downPaymentAmount: number
    supplierApplicationId: number | null; downPaymentCollectorCode: string | null; supplierMinDownPaymentPct: number | null; supplierCommissionPct: number | null
    supplierPaymentDays: number | null; supplierDeliveryDays: number | null
  } | null
  charges?: CfCharge[] | null
  claim?: CfClaim | null
  rateMarginPct?: number
  /** what happens to a due date on a weekend or holiday: MODIFIED_FORWARD, FORWARD, BACKWARD or NONE */
  holidayRuleCode?: string
  /** Consumer finance: its delivery (step 5), once recorded. */
  delivery?: { deliveryDate: string; deliveryNoteNo: string | null; serialNo: string | null; glTranSetId: string | null; supplierPaymentDueDate: string | null } | null
  /** Consumer finance: the payment to the supplier (step 6), once made. */
  supplierPayment?: {
    commissionAmount: number; commissionReason: string | null; netAmount: number; reference: string | null; paidAt: string; paidBy: string | null; glTranSetId: string | null
  } | null
}

/** Supplier payment (step 6): what the supplier is owed, its agreed commission and the net. */
export type CfSupplierDue = { payableAmount: number; commissionPct: number; commissionAmount: number; netAmount: number; dueDate: string | null }
/** Rules and GL (read only): a page's role, the rules its buttons post, their charges and GL lines with this finance's amounts. */
export type CfRuleUse = {
  button: string; ruleCode: string; ruleName: string | null; linkedBy: string; categoryCode: string | null; problem: string | null
  /** Why the rule posts nothing on this finance (null when it does). */
  notApplied: string | null
  charges: { chargeCode: string; chargeName: string; calculation: string; defaultTiming: string; income: string; onThisFinance: string | null }[]
  lines: { journalNo: number; debitCredit: string; account: string; amountCode: string; chargeCode: string | null; amount: number | null; note?: string | null }[]
}
export type CfRulePage = { stepCode: string; stepName: string; role: string | null; note: string; rules: CfRuleUse[] }
export type CfRules = { productCode: string | null; productName: string | null; pages: CfRulePage[] }
export type CfSupplierPayment = {
  bankAccountId: number | null; reference: string | null; commissionAmount: number | null; commissionReason: string | null
  /** Where the money comes from (13 Dec 2026): own capital or from banks, one of our current accounts, the whole net. */
  sources?: { sourceTypeCode: 'OWN_FUNDS' | 'BANK'; accountId: number | null; amount: number; facilityId?: number | null; splits?: { trancheId: number; amount: number }[] | null }[]
}

/** A saved source of a supplier payment: own capital or from banks, the account that pays it and, once paid, the GL entry. */
export type CfFundingLine = {
  sourceTypeCode: 'OWN_FUNDS' | 'BANK'; amount: number; statusCode: string; accountId: number | null; bankName: string | null; accountNo: string | null
  purpose: string | null; glTranSetId: string | null
  /** a bank limit (19 Dec 2026): the limit, what each tranche gives, and the approval of going above a rule */
  facilityId: number | null; facilityRef: string | null; splits: { trancheId: number; trancheName: string; amount: number }[] | null
  approvalStatus: 'PENDING' | 'APPROVED' | 'REJECTED' | null; approvalWith: string | null; approvalReason: string | null
}

/** A tranche of a bank limit a payment can take from. */
export type LimitTranche = { trancheId: number; trancheName: string; receivedDate: string | null; amount: number; available: number }

/** A bank limit a payment can come from: its account, what is left, the business line's share; unavailable says why it cannot pay. */
export type LimitOption = {
  facilityId: number; facilityRef: string; bankId: number; bankName: string; accountId: number | null; accountNo: string | null; accountName: string | null
  accountBalance: number; accountGlCode: string | null; available: number; lineText: string | null; lineAvailable: number | null
  lineBreachCode: 'BLOCK' | 'OVERRIDE' | null; unavailable: string | null; tranches: LimitTranche[]; lineName: string | null
  approvedLimit: number; limitUsed: number
  shares: { businessLineCode: string; businessLineName: string; pct: number; allowed: number; used: number; available: number; isThis: boolean; aboveShare: number; isCappedByLimit: boolean; usedByOthers: number; usedByOthersNames: string | null }[] | null
}

/** One of our current accounts in the finance's currency, with its description, balance and GL account. */
export type CfFundingAccount = {
  accountId: number; bankId: number; bankName: string; accountNo: string; purpose: string | null; balance: number; glCode: string | null; glName: string | null
}

/** The source of funds of a consumer finance's supplier payment (13 Dec 2026): our current accounts and what was chosen. */
export type CfFunding = {
  currencyCode: string; accounts: CfFundingAccount[]; lines: CfFundingLine[]; status: 'NONE' | 'RESERVED' | 'EXECUTED'
  defaultSource: 'OWN_FUNDS' | 'BANK'; limits: LimitOption[]; businessLine: string | null
}

/** The finance summary (13 Dec 2026): balances, interest, delinquency, schedule, payments, booking and every instalment. */
export type FinanceSummaryInstallment = {
  installmentNo: number; dueDate: string; interestDate: string; principal: number; interest: number; lateFee: number; totalDue: number; paid: number
  paidDate: string | null; days: number | null; statusCode: 'PAID_EARLY' | 'PAID_ON_TIME' | 'PAID_LATE' | 'PART_PAID' | 'OVERDUE' | 'NOT_DUE' | 'RESCHEDULED'
}
export type FinanceSummary = {
  loanId: number; loanNumber: string; clientName: string; goods: string | null; statusCode: string; statusLabel: string; asOf: string
  currentBalance: number; amortizedBalance: number; payoffToday: number | null; overdueNow: number
  annualRatePct: number; interestMethodCode: string; dayCountCode: string; interestAccrued: number; interestAccruedNotBilled: number; interestPaid: number
  interestSuspense: number; lastEodDate: string | null
  daysLate: number; bucket: string; overdueCount: number; overdueAmount: number; lateFeesCharged: number; lateFeesPaid: number; isNonAccrual: boolean
  isWriteOffProposed: boolean; worstDaysLate: number; late1To29: number; late30: number; late60: number; late90: number; late120: number
  installmentsPaid: number; installmentCount: number; installmentAmount: number; nextDueDate: string | null; nextDueAmount: number | null; firstDueDate: string
  maturityDate: string; financeAmount: number; termMonths: number; totalInterest: number
  paymentsCount: number; totalPaid: number; principalPaid: number; interestPaidTotal: number; feesPaid: number; paidEarly: number; paidOnTime: number; paidLate: number
  lastPaymentDate: string | null; lastPaymentAmount: number | null; lastPaymentRef: string | null
  deliveryDate: string | null; supplierPaid: number | null; supplierPaidFrom: string | null; claimStatusCode: string | null; claimAmount: number | null
  holidayRuleCode: string; installments: FinanceSummaryInstallment[]
  payoffPrincipal: number | null; payoffInterest: number | null; payoffFees: number | null
  payoffCharges: number | null; payoffLateFees: number | null; payoffSettlementFee: number | null
  claimCharges: number; claimInsurance: number; claimDownPayment: number; claimPaid: number
  delinquentPrincipal: number; delinquentInterest: number; delinquentLateFees: number; delinquentOther: number
}

/** A finance's document (e.g. the signed delivery note). */
export type LoanDocument = {
  documentId: number; documentTypeCode: string | null; documentTitle: string; fileName: string; mimeType: string; fileSizeBytes: number
  stepName: string; createdBy: string; createdAt: string; canRemove: boolean
}
/** Delivery and customer receipt (step 5). */
export type CfDelivery = { deliveryDate: string | null; deliveryNoteNo: string | null; serialNo: string | null; customerConfirmed: boolean; downPaymentReceived?: boolean }

export type PayingAccount = { accountId: number; bankName: string; accountRef: string; accountNo: string; accountTypeCode: string; glAccountCode: string | null }
export type Charge = { chargeCode: string; chargeName: string; amount: number; incomeRecognitionCode: string }
export type Disbursement = {
  disbursementId: number; statusCode: 'REQUESTED' | 'PAID' | 'REJECTED' | 'WITHDRAWN'; paidFromAccountId: number; paidFromAccount: string | null
  payoutMethodCode: string; payeeName: string; payeeAccount: string | null; principalAmount: number; chargesAmount: number; netPayoutAmount: number
  paidDate: string | null; glTranSetId: string | null; charges: Charge[]; requestedBy: string; requestedAt: string; decidedBy: string | null
  decidedAt: string | null; decisionNotes: string | null; canPay: boolean; payBlockedReason: string | null
}
export type DisbursementPage = {
  loanId: number; loanStatusCode: string; canRequest: boolean; canPay: boolean; accounts: PayingAccount[]
  preview: { ruleCode: string | null; principalAmount: number; charges: Charge[]; chargesAmount: number; netPayoutAmount: number; problem: string | null }
  disbursements: Disbursement[]
}
export type ReceiptSource = { sourceType: 'BANK_DEPOSIT' | 'CHEQUE' | 'CREDIT_BALANCE'; depositAccountId: number | null; chequeId: number | null; amount: number | null; reference: string | null }
export type ReceiptsPage = {
  loanId: number; loanStatusCode: string; canReceive: boolean; today: string; overdueToday: number; creditBalance: number
  depositAccounts: { accountId: number; label: string; hasGlAccount: boolean }[]
  cheques: { chequeId: number; chequeRef: string; chequeNo: string; dueDate: string; chequeAmount: number; depositAccount: string | null }[]
  receipts: { repaymentTxnId: number; repaymentNumber: string; valueDate: string; transactionDate: string; receiptAmount: number; allocatedAmount: number
    statusCode: string; glTranSetId: string | null; sources: string; createdBy: string }[]
  writtenOffAmount: number | null; recoveredAmount: number | null
  earlyPayNoticeDate: string | null
}
export type ReceiptPreview = { receiptAmount: number; allocatedAmount: number; creditKeptAmount: number; overdueAmount: number; lines: { installmentNo: number; partCode: string; amount: number }[] }
export type PayoutRequest = { paidFromAccountId: number | null; payoutMethodCode: string; payeeName: string; payeeAccount: string | null }

/** The cost of a finance as the customer is told it (9 Dec 2026); indicative before the schedule is built. */
export type Disclosure = {
  loanNumber: string; clientName: string; currencyCode: string; itemDescription: string | null; supplierName: string | null
  priceAmount: number; downPaymentAmount: number; financedAmount: number; upfrontFeesAmount: number; addedFeesAmount: number; loanAmount: number
  totalInterestAmount: number; totalFeesAmount: number; instalmentsTotalAmount: number; totalPayableAmount: number; costOfCreditAmount: number
  termMonths: number; instalmentCount: number; instalmentAmount: number; firstDueDate: string; lastDueDate: string; interestMethodCode: string
  annualRatePct: number; flatRatePct: number; effectiveAnnualRatePct: number; lateFeeText: string; isPrepaymentAllowed: boolean; prepaymentFeePct: number
  earlySettlementFeePct: number; isIndicative: boolean
  schedule: { no: number; dueDate: string; principal: number; interest: number; total: number; balance: number }[]
}

const API = '/api/lnd/loans'

export const loansApi = {
  list: () => http.get<LoanListItem[]>(API),
  get: (id: number) => http.get<Loan>(`${API}/${id}`),
  /** The cost of the finance as the customer is told it (key facts). */
  disclosure: (id: number) => http.get<Disclosure>(`${API}/${id}/disclosure`),
  products: () => http.get<LoanOption[]>(`${API}/products`),
  goodsCategories: () => http.get<LoanOption[]>(`${API}/goods-categories`),
  /** Active Consumer Finance suppliers a finance can be bought from today, with their agreed terms. */
  cfSuppliers: () => http.get<CfSupplierOption[]>(`${API}/cf-suppliers`),
  scenarios: () => http.get<ScenarioOption[]>(`${API}/scenarios`),
  clients: (q: string) => http.get<LoanOption[]>(`${API}/clients?q=${encodeURIComponent(q)}`),
  preview: (body: LoanRequest) => http.post<LoanPreview>(`${API}/preview`, body),
  /** FRA income check: the customer's monthly instalments with us (other than this finance) and the limit in force. */
  /** Credit approval: the DBR with the values on the screen, nothing saved (16 Dec 2026). */
  cfDbr: (loanId: number, decision: CfCreditDecision) => http.post<IncomeCheck>(`${API}/${loanId}/cf-dbr`, decision),
  incomeCheck: (clientId: number, loanId?: number) =>
    http.get<IncomeCheck>(`${API}/income-check?clientId=${clientId}${loanId ? `&loanId=${loanId}` : ''}`),
  create: (body: LoanRequest) => http.post<Loan>(API, body),
  cancel: (id: number, reason: string, rowVersion: number) => http.post<Loan>(`${API}/${id}/cancel`, { reason, rowVersion }),
  /** The CF_FINANCE step waiting now (null when the finance is not in its workflow); with inboxId, whether it is the user's task. */
  /** downPayment: at Credit approval, the charges worked out on a new down payment. */
  /** The finance's steps in order (DONE / OPEN / LATER). */
  cfSteps: (id: number) => http.get<CfStepView[]>(`${API}/${id}/cf-steps`),
  cfStep: (id: number, inboxId: number | null, downPayment?: number, view?: string | null) => {
    const q = new URLSearchParams()
    if (inboxId) q.set('inboxId', String(inboxId))
    if (downPayment !== undefined) q.set('downPayment', String(downPayment))
    if (view) q.set('view', view)
    const qs = q.toString()
    return http.get<CfStep | null>(`${API}/${id}/cf-step${qs ? `?${qs}` : ''}`)
  },
  /** decision: at Credit approval, Credit's decision on the charges and the rate margin. */
  cfFunding: (id: number) => http.get<CfFunding>(`${API}/${id}/cf-funding`),
  summary: (id: number) => http.get<FinanceSummary>(`${API}/${id}/summary`),
  completeCfStep: (id: number, inboxId: number, action: 'ACCEPT' | 'REJECT' | 'RETURN', comment: string | null, decision?: CfCreditDecision, delivery?: CfDelivery,
    supplierPayment?: CfSupplierPayment, bannedConfirmed?: boolean) =>
    http.post<Loan>(`${API}/${id}/cf-step/${inboxId}/complete`, { action, comment, ...decision, delivery: delivery ?? null, supplierPayment: supplierPayment ?? null,
      bannedConfirmed: bannedConfirmed ?? false }),
  /** Rules and GL of New Finance (no loanId: all pages) or of a step of a finance. */
  /** choices: Credit's charges still on the screen (code, timing, amount) and down payment, so the popup shows what Approve would post. */
  cfRules: (loanId: number | null, step: string | null, choices?: { charges: { code: string; timing: string; amount: number }[]; down: number | null; bank?: number | null; commission?: number | null } | null) => {
    const q = new URLSearchParams()
    if (loanId) q.set('loanId', String(loanId))
    if (step) q.set('step', step)
    if (choices) {
      q.set('charges', choices.charges.map((c) => `${c.code}:${c.timing}:${c.amount}`).join(','))
      if (choices.down !== null) q.set('down', String(choices.down))
      // Supplier payment: the part paid from bank lines and the commission on the screen
      if (choices.bank !== undefined && choices.bank !== null) q.set('bank', String(choices.bank))
      if (choices.commission !== undefined && choices.commission !== null) q.set('commission', String(choices.commission))
    }
    const qs = q.toString()
    return http.get<CfRules>(`${API}/cf-rules${qs ? `?${qs}` : ''}`)
  },
  documents: (id: number) => http.get<LoanDocument[]>(`${API}/${id}/documents`),
  addDocument: (id: number, file: File, title: string, documentTypeCode: string | null) => {
    const form = new FormData()
    form.append('file', file)
    form.append('title', title)
    if (documentTypeCode) form.append('documentTypeCode', documentTypeCode)
    return http.upload<LoanDocument>(`${API}/${id}/documents`, form)
  },
  removeDocument: (documentId: number) => http.post<void>(`${API}/documents/${documentId}/remove`),
  documentFile: (documentId: number) => http.blob(`${API}/documents/${documentId}`),
  /** Charges and claim: create the upfront claim (posts the rule's charge GL lines). */
  /** The finance's upfront claim (null when it has none). */
  cfClaim: (id: number) => http.get<CfClaimDetail | null>(`${API}/${id}/claim`),
  createCfClaim: (id: number, inboxId: number) => http.post<Loan>(`${API}/${id}/cf-step/${inboxId}/claim`, {}),
  createCfSchedule: (id: number, inboxId: number, holidayRuleCode: string) => http.post<Loan>(`${API}/${id}/cf-step/${inboxId}/schedule`, { holidayRuleCode }),
  payouts: (id: number) => http.get<DisbursementPage>(`${API}/${id}/disbursements`),
  requestPayout: (id: number, body: PayoutRequest) => http.post<DisbursementPage>(`${API}/${id}/disbursements`, body),
  pay: (id: number, d: number, notes: string | null) => http.post<DisbursementPage>(`${API}/${id}/disbursements/${d}/pay`, { notes }),
  rejectPayout: (id: number, d: number, notes: string) => http.post<DisbursementPage>(`${API}/${id}/disbursements/${d}/reject`, { notes }),
  withdrawPayout: (id: number, d: number) => http.post<DisbursementPage>(`${API}/${id}/disbursements/${d}/withdraw`, {}),
  receipts: (id: number) => http.get<ReceiptsPage>(`${API}/${id}/receipts`),
  receiptPreview: (id: number, valueDate: string, amount: number) =>
    http.get<ReceiptPreview>(`${API}/${id}/receipts/preview?valueDate=${encodeURIComponent(valueDate)}&amount=${amount}`),
  receive: (id: number, body: { valueDate: string | null; sources: ReceiptSource[]; notes: string | null }) => http.post<ReceiptsPage>(`${API}/${id}/receipts`, body),
  prepaymentQuote: (id: number, kind: 'PREPAY' | 'SETTLE', principal: number | null) =>
    http.get<PrepaymentQuote>(`${API}/${id}/receipts/prepayment-quote?kind=${kind}${principal ? `&principal=${principal}` : ''}`),
  papers: (id: number) => http.get<Papers>(`${API}/${id}/papers`),
  /** final clearance (RFP 5.C.5; 22 Dec 2026): asked for here, approved in the Inbox, the letter numbered */
  clearance: (id: number) => http.get<Clearance>(`${API}/${id}/clearance`),
  askClearance: (id: number, pickedApprover: string | null) => http.post<Clearance>(`${API}/${id}/clearance`, { pickedApprover }),
  printClearance: (id: number) => http.post<ClearancePrint>(`${API}/${id}/clearance/print`, {}),
  /** hardship (22 Dec 2026): opened and changed here, approved in the Inbox */
  hardship: (id: number) => http.get<Hardship>(`${API}/${id}/hardship`),
  openHardship: (id: number, body: { reasonCode: string; fromDate: string; toDate: string; notes: string | null; documentId: number | null; stopLateFees: boolean; pickedApprover: string | null }) =>
    http.post<Hardship>(`${API}/${id}/hardship`, body),
  changeHardship: (id: number, changeCode: 'STOP_ON' | 'STOP_OFF' | 'END', reason: string, pickedApprover: string | null) =>
    http.post<Hardship>(`${API}/${id}/hardship/change`, { changeCode, reason, pickedApprover }),
  /** waive late fees (22 Dec 2026), from Pay Customer Dues */
  lateFeeWaivers: (id: number) => http.get<LateFeeWaiverView>(`${API}/${id}/late-fee-waivers`),
  waiveLateFees: (id: number, body: { lines: { installmentNo: number; amount: number }[]; reasonCode: string | null; notes: string | null; documentId: number | null; pickedApprover: string | null }) =>
    http.post<{ message: string }>(`${API}/${id}/late-fee-waivers`, body),
  reverseWaiver: (id: number, waiverId: number, reason: string, pickedApprover: string | null) =>
    http.post<{ message: string }>(`${API}/${id}/late-fee-waivers/${waiverId}/reverse`, { reason, pickedApprover }),
  savePapers: (id: number, papers: { installmentNo: number | null; paperNo: string | null; bankName: string | null }[]) =>
    http.put<Papers>(`${API}/${id}/papers`, { papers }),
  returnPapers: (id: number, paperIds: number[]) => http.post<Papers>(`${API}/${id}/papers/return`, { paperIds }),
  earlyPayNotice: (id: number, noticeDate: string | null) => http.post<ReceiptsPage>(`${API}/${id}/receipts/early-pay-notice`, { noticeDate }),
  prepay: (id: number, body: { kind: 'PREPAY' | 'SETTLE'; principalAmount: number | null; sources: ReceiptSource[]; notes: string | null }) =>
    http.post<ReceiptsPage>(`${API}/${id}/receipts/prepayment`, body),
  reversalPreview: (id: number, txnId: number) => http.get<ReversalPreview>(`${API}/${id}/receipts/${txnId}/reversal`),
  reverse: (id: number, txnId: number, reason: string) => http.post<ReceiptsPage>(`${API}/${id}/receipts/${txnId}/reverse`, { reason })
}

export type ReversalPreview = {
  repaymentTxnId: number; repaymentNumber: string; kind: 'RECEIPT' | 'RECOVERY'; receiptAmount: number; allocatedAmount: number
  blocked: string | null; reopensLoan: boolean
  replayed: { repaymentTxnId: number; repaymentNumber: string; valueDate: string; receiptAmount: number; allocatedBefore: number; allocatedAfter: number
    creditKeptBefore: number; creditKeptAfter: number }[]
}

/** A consumer finance's commercial papers (21 Dec 2026, Decree 869/2021 Cl 4.5). */
export type Paper = {
  paperId: number | null; installmentNo: number | null; dueDate: string; amount: number; paperNo: string | null; bankName: string | null
  statusCode: 'MISSING' | 'HELD' | 'RETURNED'; receivedDate: string | null; returnedDate: string | null; returnedBy: string | null; canHandBack: boolean
}
export type Papers = {
  isRequired: boolean; paperTypeCode: string; paperTypeLabel: string; paperCountCode: string; checkStepCode: string; checkStepLabel: string
  isReturnOnPayment: boolean; isReturnAtClearance: boolean; expected: number; held: number; canEdit: boolean; papers: Paper[]
}
export type PrepaymentQuote = {
  kind: 'PREPAY' | 'SETTLE'; date: string; duesAmount: number; interestToDate: number; principalAmount: number; feeAmount: number; totalAmount: number
  principalNotDue: number; recalcCode: string; feePct: number
  newSchedule: { installmentNo: number; dueDate: string; principal: number; interest: number; total: number; closingPrincipal: number }[]
  problem: string | null
}
