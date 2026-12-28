// Collection and Repayments (api/collection), from APEX App 136: repayment transactions (pages 5, 6, 7) and cheques collection (page 712).
import { http } from '@/shared/api/http'
import type { Claim, ClaimRow } from '@/modules/crm/api/invoiceEntry.api'

export type Option = { value: string; label: string }

/** Page 5 row: FNV_REPAYMENT_TRANSACTIONS with the client's name */
export type RepaymentRow = {
  repaymentTxnId: number
  repaymentNumber: string
  clientId: number
  clientName: string | null
  repaymentMethod: string
  transactionDate: string
  valueDate: string
  currencyCode: string | null
  receiptAmount: number
  allocatedAmount: number
  /** the part of allocatedAmount sent back to the customer (26 Dec 2026): a refund is not a use */
  refundedAmount: number
  statusCode: string
  // the collection's GL transaction set (CAP-COL-...), none before posting
  glTranSetId?: string | null
}

export type RepaymentSource = {
  repaymentSourceId: number
  sourceType: string
  chequeId: number | null
  sourceAmount: number
  allocatedAmount: number
  statusCode: string
}

export type RepaymentAllocation = {
  allocationId: number
  repaymentSourceId: number
  componentCode: string
  disbursementId: number
  allocationAmount: number
}

/** Page 6 form */
export type RepaymentForm = {
  repaymentTxnId: number
  repaymentNumber: string
  clientId: number
  clientName: string | null
  repaymentMethod: string
  transactionDate: string
  valueDate: string
  receiptAmount: number
  statusCode: string
  bankStatementReference: string | null
  externalReference: string | null
  reversalReason: string | null
  notes: string | null
  sources: RepaymentSource[]
  allocations: RepaymentAllocation[]
  glTranSetId?: string | null
}


/** Page 7 New Bank Transfer */
export type BankTransfer = {
  clientId: number | null
  receiptAmount: number | null
  transactionDate: string | null
  valueDate: string | null
  notes: string | null
  bankStatementReference: string | null
  externalReference: string | null
  /** our current account the customer paid into (11 Dec 2026) */
  depositAccountId: number | null
  /** the approver, when the approval type lets the maker pick (20 Dec 2026) */
  pickedApprover: string | null
}

export type DepositAccount = {
  accountId: number; bankId: number; bankName: string; label: string; currencyCode: string; balance: number
  accountNo: string; accountName: string | null; glCode: string | null; purpose: string | null
}
/** The Collection Settings in force and the accounts a customer can pay into. */
export type BankTransferOptions = { isApprovalRequired: boolean; isProofRequired: boolean; accounts: DepositAccount[]; businessDate: string }
export type BankTransferGlLine = { journalNo: number; account: string; accountName: string | null; dr: number; cr: number; description: string | null }
/** A bank transfer as its second user sees it (bank-transfer-preview). */
export type BankTransferView = {
  repaymentTxnId: number; repaymentNumber: string; clientId: number; clientName: string | null; statusCode: string; amount: number; currencyCode: string | null
  depositAccountId: number | null; accountLabel: string | null; transactionDate: string; valueDate: string; bankStatementReference: string | null
  externalReference: string | null; notes: string | null; savedBy: string; savedAt: string; proofFileName: string | null; proofSizeBytes: number | null
  glTranSetId: string | null; approvedBy: string | null; approvedAt: string | null; rejectedBy: string | null; rejectReason: string | null
  glLines: BankTransferGlLine[]; glProblem: string | null
  bankName: string | null; accountNo: string | null; accountName: string | null; usedAmount: number
  payments: { paymentDate: string; paidFor: string; amount: number; glTranSetId: string | null; kind: string
    feesAmount?: number | null; insuranceAmount?: number | null; downPaymentAmount?: number | null }[]
  isApprovalRequired: boolean; reversalRequestedBy: string | null; reversalRequestedAt: string | null; reversalReason: string | null
  reversedBy: string | null; reversedAt: string | null; reversalGlTranSetId: string | null; reversalGlLines: BankTransferGlLine[]
  accountBalance: number | null; customerBalance: number | null
  /** who has its approval in the Inbox (the user, or the role) */
  waitingWith?: string | null
  /** sent back to the customer (26 Dec 2026); usedAmount does not include it */
  refundedAmount: number
}

export type RepaymentSaved = { repaymentTxnId: number; repaymentNumber: string; message: string }

/** Page 712 grid row (FNV_DUE_CHEQUES_V) */
export type DueCheque = {
  /** The cheque's business line and the account it was deposited into (15 Dec 2026). */
  businessLine: string | null
  depositAccountNo: string | null
  chequeId: number
  chequeRef: string
  chequeNo: string
  dueDate: string
  issuerBankName: string
  drawerNameEn: string
  customerId: string | null
  clientName: string
  bankNameEn: string
  chequeAmount: number
  currencyCode: string
  statusCode: string
  rejectionReasonCode: string | null
}

export type ChequeResult = {
  depositBankAccountId?: number | null
  chequeId: number
  customerId: string
  chequeAmount: number
  newStatusCode: string
  statusDate: string | null
  bankStatementReference: string | null
  reasonCode: string | null
  notes: string | null
}

/** The result of Apply Bank Results: the collection batch it made and its GL transaction set */
export type CollectionApplied = { message: string; collectionBatchId: number; batchNo: string; glTranSetId: string | null }

/** A collection batch: one run of Apply Bank Results (COL_COLLECTION_BATCHES) */
export type CollectionBatch = {
  collectionBatchId: number
  batchNo: string
  batchDate: string
  collectedCount: number
  collectedAmount: number
  bouncedCount: number
  bouncedAmount: number
  rejectedCount: number
  rejectedAmount: number
  repaymentsCount: number
  glTranSetId: string | null
  createdBy: string | null
  createdAt: string | null
  depositedInto: string | null
  /** The transaction sets of the returned cheque charges this batch made (15 Dec 2026) */
  chargeTranSetIds?: string[] | null
}

/** A cheque of a collection batch (COL_COLLECTION_BATCH_LINES) */
export type CollectionBatchLine = {
  lineNo: number
  chequeId: number
  chequeRef: string | null
  chequeNo: string
  dueDate: string
  customerId: string | null
  clientName: string | null
  bankName: string | null
  accountNo: string | null
  glAccount: string | null
  chequeAmount: number
  currencyCode: string | null
  resultCode: string
  statusDate: string
  bankStatementReference: string | null
  reasonCode: string | null
  repaymentTxnId: number | null
  repaymentNumber: string | null
  /** The bank's charge of a returned cheque and its GL transaction set (15 Dec 2026) */
  chargeAmount?: number | null
  chargeTranSetId?: string | null
}

export type CollectionBatchView = { batch: CollectionBatch; lines: CollectionBatchLine[] }

const base = '/api/collection'

export const collectionApi = {
  repayments: () => http.get<RepaymentRow[]>(`${base}/repayments`),
  repayment: (id: number) => http.get<RepaymentForm>(`${base}/repayments/${id}`),
  customers: () => http.get<Option[]>(`${base}/customers`),
  bankTransferOptions: () => http.get<BankTransferOptions>(`${base}/bank-transfers/options`),
  /** Save Transfer (11 Dec 2026): the form as JSON and the proof of payment file. */
  saveBankTransfer: (dto: BankTransfer, proof: File | null) => {
    const form = new FormData()
    form.append('payload', JSON.stringify(dto))
    if (proof) form.append('proof', proof)
    return http.upload<RepaymentSaved>(`${base}/bank-transfers`, form)
  },
  bankTransfer: (id: number) => http.get<BankTransferView>(`${base}/bank-transfers/${id}`),
  bankTransferProof: (id: number) => http.blob(`${base}/bank-transfers/${id}/proof`),
  reverseBankTransfer: (id: number, reason: string, pickedApprover: string | null) =>
    http.post<BankTransferView>(`${base}/bank-transfers/${id}/reverse`, { reason, pickedApprover }),
  depositAccounts: () => http.get<Option[]>(`${base}/deposit-accounts`),
  rejectionReasons: () => http.get<Option[]>(`${base}/rejection-reasons`),
  dueCheques: (filter: { depositBankAccountId: string; dueFrom: string; dueTo: string }) => {
    const q = new URLSearchParams()
    if (filter.depositBankAccountId) q.set('depositBankAccountId', filter.depositBankAccountId)
    if (filter.dueFrom) q.set('dueFrom', filter.dueFrom)
    if (filter.dueTo) q.set('dueTo', filter.dueTo)
    return http.get<DueCheque[]>(`${base}/due-cheques?${q}`)
  },
  applyResults: (rows: ChequeResult[], approver: string | null = null) =>
    http.post<CollectionApplied>(`${base}/due-cheques/results${approver ? `?approver=${encodeURIComponent(approver)}` : ''}`, rows),
  batches: () => http.get<CollectionBatch[]>(`${base}/batches`),
  batch: (id: number) => http.get<CollectionBatchView>(`${base}/batches/${id}`)
}

/** A payment source of the customer with balance left */
export type RefundRow = {
  actionId: number; askedAt: string; amount: number; sources: string; paidFrom: string; paidTo: string; reason: string | null
  statusCode: 'WAITING' | 'REFUNDED' | 'REJECTED' | 'RECALLED'; askedBy: string; decidedBy: string | null; decidedAt: string | null; glTranSetId: string | null
}

export type RefundOptions = {
  payFrom: { accountId: number; label: string }[]
  customerAccounts: { bankAccountId: number; label: string; canPay: boolean; whyNot: string | null }[]
  approvalNeeded: boolean
  /** an individual: the customer's bank (from this list) and account number are typed with the refund (25 Dec 2026) */
  isIndividual: boolean
  banks: string[]
}

export type ClaimSource = {
  repaymentSourceId: number
  repaymentNumber: string
  sourceType: string
  reference: string | null
  valueDate: string
  sourceAmount: number
  usedAmount: number
  availableAmount: number
}

/** Customer Payments by dues (12 Dec 2026): a factoring claim (FCT) or a consumer finance claim (CF, id = the finance); instalments later */
export type Due = { kind: 'FCT' | 'CF' | 'INST' | 'CHQ' | 'LGL' | 'RET'; id: number; reference: string; detail: string | null; dueDate: string; amount: number; paidAmount: number
  outstandingAmount: number; statusCode: string; loanId: number | null; interestDate: string | null }
/** The new schedule's shape of a Pay & reschedule; empty fields take the finance's own */
export type NewShape = { newCount: number | null; newFrequency: string | null; newScheduleType: string | null; newFirstDue: string | null; newHolidayRule: string | null }
/** One bill of a finance (18 Dec 2026): its parts, paid and left; status PAID, PART (part paid), OVERDUE, DUE (today) or NOT_DUE */
export type FinanceBill = {
  installmentNo: number; count: number; dueDate: string; principal: number; interest: number; lateFee: number; charges: number; insurance: number
  total: number; paid: number; left: number; statusCode: 'PAID' | 'PART' | 'OVERDUE' | 'DUE' | 'NOT_DUE'
}
/** How an amount would pay a finance (15 Dec 2026): Pay bills, Pay & reschedule or Pay off, nothing saved */
export type FinancePlan = {
  mode: 'BILLS' | 'RESCHEDULE' | 'PAYOFF'; amount: number; used: number
  bills: { installmentNo: number; count: number; dueDate: string; interest: number; principal: number; other: number; total: number; full: boolean }[]
  duesAmount: number; interestToDate: number; feePct: number; feeAmount: number; principalReduced: number; interestCredit: number; principalAfter: number
  newSchedule: { no: number; dueDate: string; principal: number; interest: number; total: number }[]
  newCount: number; newFrequency: string; newScheduleType: string; newFirstDue: string | null; newHolidayRule: string; ratePct: number
  payoffPrincipal: number; payoffTotal: number; inWindow: boolean; problem: string | null
  /** an approved Collections settlement (17 Dec 2026): Pay off pays what is still to pay on it and the rest is waived */
  settlementId?: number | null; settlementAmount?: number; settlementPaid?: number; settlementWaived?: number; settlementPayBy?: string | null
  /** Pay off: the insurance on the bills not yet due, owed to the insurer (in payoffTotal) */
  payoffInsurance?: number
}
/** Customer Payments History (13 Dec 2026): one payment of a due (one GL entry) with each payment source it used */
export type PaymentHistory = {
  paymentDate: string; clientId: number; clientName: string | null; clientNumber: string | null; kind: string; dueId: number; dueReference: string
  paidFrom: { source: string; amount: number }[]; amount: number; isPart: boolean; glTranSetId: string | null
  /** BILLS, RESCHEDULE, PAYOFF or CLAIM; the reversal waiting or done (15 Dec 2026) */
  paidWhat: string | null; reversalStatus: 'PENDING' | 'APPROVED' | null; reversalId: number | null; reversalBy: string | null
}
/** What reversing a payment would undo, and why it cannot when it cannot (15 Dec 2026) */
export type ReversalPreview = {
  kind: string; glTranSetId: string; dueReference: string; amount: number; what: string; steps: { code: string; title: string; detail: string }[]; blocked: string | null
  isApprovalRequired: boolean
}
/** a Collections settlement of one of the customer's finances, waiting for approval or approved (17 Dec 2026) */
export type DueSettlement = {
  loanId: number; statusCode: string; settlementAmount: number; waiveAmount: number; payByDate: string
  proposedDate?: string; proposedByName?: string | null; decidedByName?: string | null; decidedAt?: string | null; paidInCode?: string | null; reason?: string | null
  principalDue?: number; principalWaive?: number; interestDue?: number; interestWaive?: number; lateFeeDue?: number; lateFeeWaive?: number
  chargesDue?: number; chargesWaive?: number
}
/** a finance of the customer: its product, for the details popup */
export type DueFinance = { loanId: number; loanNumber: string; productName: string; payoffToday?: number | null }
export type Dues = { customerBalance: number; dues: Due[]; sources: ClaimSource[]; settlements?: DueSettlement[]; finances?: DueFinance[] }

/** Customer Payments: customer claims paid from the customer's payment sources */
export const claimPaymentApi = {
  dues: (clientId: number, from?: string | null, to?: string | null) =>
    http.get<Dues>(`${base}/claims/dues/${clientId}?${new URLSearchParams({ ...(from ? { from } : {}), ...(to ? { to } : {}) }).toString()}`),
  /** every bill of a finance with its parts, what is paid and what is left (18 Dec 2026) */
  financeBills: (loanId: number) => http.get<FinanceBill[]>(`${base}/claims/dues/finance-bills/${loanId}`),
  financePlan: (loanId: number, mode: string, amount: number, shape: NewShape) =>
    http.post<FinancePlan>(`${base}/claims/dues/finance-plan`, { loanId, mode, amount, ...shape }),
  payFinance: (clientId: number, loanId: number, mode: string, sources: { repaymentSourceId: number; amount: number }[], shape: NewShape, pickedApprover: string | null = null) =>
    http.post<{ message: string; dues: Dues }>(`${base}/claims/dues/pay-finance`, { clientId, loanId, mode, sources, ...shape, pickedApprover }),
  reversalPreview: (kind: string, gl: string) => http.get<ReversalPreview>(`${base}/claims/payments/reversal-preview?${new URLSearchParams({ kind, gl }).toString()}`),
  requestReversal: (kind: string, glTranSetId: string, reason: string, pickedApprover: string | null) =>
    http.post<{ message: string }>(`${base}/claims/payments/reversals`, { kind, glTranSetId, reason, pickedApprover }),
  payments: (from: string | null, to: string | null) =>
    http.get<PaymentHistory[]>(`${base}/claims/payments?${new URLSearchParams({ ...(from ? { from } : {}), ...(to ? { to } : {}) }).toString()}`),
  /** refund to the customer (25 Dec 2026): our accounts, the customer's bank accounts, and whether another user approves it */
  refunds: (clientId: number) => http.get<RefundRow[]>(`${base}/claims/dues/refunds/${clientId}`),
  refundOptions: (clientId: number) => http.get<RefundOptions>(`${base}/claims/dues/refund-options/${clientId}`),
  refund: (dto: { clientId: number; sources: { repaymentSourceId: number; amount: number }[]; payFromAccountId: number | null; customerBankAccountId: number | null;
    reason: string; pickedApprover: string | null; toBankName?: string | null; toAccountNo?: string | null }) => http.post<{ message: string; dues: Dues }>(`${base}/claims/dues/refund`, dto),
  /** one due from one or more sources, an amount from each; one GL entry */
  payDue: (clientId: number, kind: string, id: number, sources: { repaymentSourceId: number; amount: number }[], pickedApprover: string | null = null) =>
    http.post<{ message: string; dues: Dues }>(`${base}/claims/dues/pay`, { clientId, kind, id, sources, pickedApprover }),
  customers: () => http.get<Option[]>(`${base}/claims/customers`),
  claims: (clientId: number, openOnly = true) => http.get<ClaimRow[]>(`${base}/claims?clientId=${clientId}&openOnly=${openOnly}`),
  claim: (claimId: number) => http.get<Claim>(`${base}/claims/${claimId}`),
  sources: (clientId: number) => http.get<ClaimSource[]>(`${base}/claims/sources/${clientId}`),
  pay: (claimId: number, repaymentSourceId: number, amount: number | null) =>
    http.post<{ claim: Claim; message: string }>(`${base}/claims/${claimId}/pay`, { repaymentSourceId, amount }),
  // consumer finance claims (Ahmed, 27 Nov 2026), in the same shape; claim id and number are the finance's
  cfClaims: (clientId: number) => http.get<ClaimRow[]>(`${base}/claims/cf?clientId=${clientId}`),
  cfClaim: (loanId: number) => http.get<Claim>(`${base}/claims/cf/${loanId}`),
  cfPay: (loanId: number, repaymentSourceId: number, amount: number | null) =>
    http.post<{ claim: Claim; message: string }>(`${base}/claims/cf/${loanId}/pay`, { repaymentSourceId, amount })
}
