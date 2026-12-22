// The Consumer Finance Workspace (api/lnd/customers): the customers, and one customer's loans and payments.
import { http } from '@/shared/api/http'

export type LwCustomer = {
  clientId: number; clientNumber: string; clientName: string; clientType: string; phoneNumber: string | null; email: string | null; isActive: boolean
  activeLoans: number; outstandingPrincipal: number
}

export type LwLoan = {
  loanId: number; loanNumber: string; productCode: string; productName: string; licenceCode: string; statusCode: string; principalAmount: number
  principalOutstanding: number; overdueAmount: number; daysLate: number; isNonAccrual: boolean; nextDueDate: string | null; nextDueAmount: number
  disbursementDate: string; maturityDate: string
  /** Net paid to the supplier (consumer finance), once paid. */
  netPaidAmount?: number | null
  /** The payoff today: principal, interest and fees due. */
  payoffAmount?: number | null
  /** an open hardship case's end date (22 Dec 2026) */
  hardshipUntil?: string | null
  /** The workflow step a consumer finance is waiting at, if any. */
  stepName: string | null
  /** Completed workflow steps, each opens view only with its GL tran sets (28 Nov 2026). */
  completedSteps: { stepCode: string; stepName: string; doneBy: string | null; doneAt: string | null; glTranSetIds: string[] }[] | null
}

/** A consumer finance's upfront claim, once created: OPEN (unpaid), PARTIALLY_PAID, PAID, CANCELLED. */
export type LwClaim = {
  loanId: number; loanNumber: string; claimDate: string | null; currencyCode: string; chargesAmount: number; downPaymentAmount: number
  totalAmount: number; paidAmount: number; outstandingAmount: number; statusCode: 'OPEN' | 'PARTIALLY_PAID' | 'PAID' | 'CANCELLED'; glTranSetId: string | null
}

export type LwPayment = {
  repaymentTxnId: number; repaymentNumber: string; loanNumber: string; kindCode: string; valueDate: string; method: string; receiptAmount: number
  allocatedAmount: number; statusCode: string
}

export type LwCustomerWorkspace = {
  clientId: number; clientNumber: string; clientName: string; clientNameAr: string; clientType: string; nationalId: string | null; phoneNumber: string | null
  /** An inactive customer cannot take a new finance. */
  isActive: boolean
  mobileNumber: string | null; email: string | null; relationshipManager: string | null; today: string
  summary: { activeLoans: number; outstandingPrincipal: number; overdueAmount: number; maxDaysLate: number; creditBalance: number }
  loans: LwLoan[]; payments: LwPayment[]; claims: LwClaim[]
}

const API = '/api/lnd/customers'

export const lendingWsApi = {
  customers: () => http.get<LwCustomer[]>(API),
  customer: (clientId: number) => http.get<LwCustomerWorkspace>(`${API}/${clientId}`)
}
