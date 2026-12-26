// CRM clients (api/crm/clients), from FINOVA_FINANCEING api/clients and its LOVs.
import { http } from '@/shared/api/http'

/** CRM_CLIENTS, as the CRM home lists them */
export type CrmClientRow = {
  clientId: number
  clientNumber: string
  clientName: string
  clientType: string
  phoneNumber: string | null
  email: string | null
  isActive: boolean
  /** the newest of the client's applications, agreements and disbursement requests; null when it has none */
  lastActivityAt: string | null
  lastActivityType: 'Application' | 'Agreement' | 'Disbursement' | null
  lastActivityRef: string | null
}

/** The fields of the client dialog */
export type CrmClientForm = {
  clientId: number | null
  clientNumber: string
  clientName: string
  clientNameAr: string
  shortName: string | null
  clientType: string
  clientRoleCode: string | null
  legalStructure: string
  registrationNumber: string | null
  taxNumber: string | null
  email: string | null
  phoneNumber: string | null
  mobileNumber: string | null
  website: string | null
  countryId: number
  baseCurrencyId: number
  statusId: number
  isActive: boolean
  isSupplier: boolean
  isRelatedParty: boolean
  /** An individual's national ID (14 digits); Consumer finance reads the age from it. */
  nationalId?: string | null
  /** An individual's details, read from both sides of the ID card (9 Dec 2026). */
  nationality?: string | null; idExpiryDate?: string | null; gender?: string | null; religion?: string | null; maritalStatus?: string | null
  occupation?: string | null; addressLine?: string | null; governorate?: string | null
  /** FRA income check (16 Dec 2026): New Finance starts from these and saves back what it used. */
  monthlyIncomeAmount?: number | null; otherLendersInstalmentsAmount?: number | null; incomeVerifiedDate?: string | null
  /** A company's details. */
  vatNumber?: string | null; businessActivity?: string | null; establishedDate?: string | null
}

export type CrmOption = { value: string; label: string }
export type CrmClientOptions = { countries: CrmOption[]; currencies: CrmOption[]; clientRoles: CrmOption[] }

const API = '/api/crm/clients'

export const crmApi = {
  clients: () => http.get<CrmClientRow[]>(API),
  options: () => http.get<CrmClientOptions>(`${API}/options`),
  client: (clientId: number) => http.get<CrmClientForm>(`${API}/${clientId}`),
  create: (form: CrmClientForm) => http.post<CrmClientForm>(API, form),
  update: (clientId: number, form: CrmClientForm) => http.put<CrmClientForm>(`${API}/${clientId}`, form),
  /** The customers the signed-in user opened last in Customer 360, newest first. */
  recent: () => http.get<CrmRecentClient[]>(`${API}/recent`),
  opened: (clientId: number) => http.post<void>(`${API}/${clientId}/opened`),
  /** Photos of an individual's national ID card, front and back (9 Dec 2026). */
  idImages: (clientId: number) => http.get<CrmIdImage[]>(`${API}/${clientId}/id-images`),
  saveIdImage: (clientId: number, side: 'FRONT' | 'BACK', file: File) => {
    const form = new FormData()
    form.append('file', file)
    form.append('side', side)
    return http.upload<CrmIdImage>(`${API}/${clientId}/id-images`, form)
  },
  idImageFile: (clientId: number, side: 'FRONT' | 'BACK') => http.blob(`${API}/${clientId}/id-images/${side}`),
  /** Reads a card side with the ID card reader on our server (tools/id-ocr); nothing is saved. */
  readIdCard: (side: 'FRONT' | 'BACK', photo: Blob) => {
    const form = new FormData()
    form.append('file', photo, 'card.jpg')
    form.append('side', side)
    return http.upload<CrmIdCardRead>(`${API}/id-read`, form)
  }
}

/** What the ID card reader found on one side: each field with a confidence from 0 to 1. */
export type CrmIdCardRead = {
  side: 'FRONT' | 'BACK'; turned: number
  fields: Record<string, { value: string | null; confidence: number } | undefined>
  lines: { text: string; confidence: number }[]
}

export type CrmIdImage = { sideCode: 'FRONT' | 'BACK'; fileName: string; mimeType: string; fileSizeBytes: number; by: string; at: string }

export type CrmRecentClient = { clientId: number; clientNumber: string; clientName: string; openedAt: string }

// ---------------------------------------------------------------- Customer 360 (api/crm/clients/{id}/360)

export type CrmBadge = { code: string; label: string; reasons: string[] }

export type CrmProfile = {
  clientId: number; clientNumber: string; clientName: string; clientNameAr: string; shortName: string | null; clientType: string
  legalStructure: string; taxNumber: string | null; registrationNumber: string | null; vatNumber: string | null; nationalId: string | null
  countryName: string | null; currencyCode: string | null; statusName: string | null; email: string | null; phoneNumber: string | null
  mobileNumber: string | null; website: string | null; groupName: string | null; isRelatedParty: boolean; isActive: boolean
}

export type CrmCompliance = {
  riskGrade: string | null; kycStatus: string | null; kycExpiryDate: string | null; amlStatus: string | null; amlCheckDate: string | null
  sanctionsStatus: string | null; isPep: boolean; isBlacklisted: boolean; blacklistReason: string | null; nextReviewDate: string | null
  notes: string | null
}

export type CrmComplianceState = {
  profile: CrmCompliance; changedBy: string | null; changedAt: string | null; verifiedBy: string | null; verifiedAt: string | null
  canVerify: boolean; verifyBlockedReason: string | null
}

export type CrmComplianceHistory = {
  complianceHistoryId: number; actionCode: string; kycStatus: string | null; kycExpiryDate: string | null; amlStatus: string | null
  sanctionsStatus: string | null; isPep: boolean; isBlacklisted: boolean; riskGrade: string | null; nextReviewDate: string | null
  notes: string | null; by: string; at: string
}

export type CrmRole = {
  clientRoleId: number; roleCode: string; roleLabel: string; statusCode: string; activeSinceDate: string | null; notes: string | null
  activationBlockers: string[]
  /** FACTORING or CONSUMER_FINANCE for a supplier. */
  businessLineCode: string | null
  /** A Consumer Finance supplier: activated by its approval workflow, not by hand. */
  byWorkflow: boolean
}

export type CrmBankAccount = {
  bankAccountId: number; bankName: string; branchName: string | null; swiftCode: string | null; accountNumber: string | null; iban: string | null
  accountHolderName: string; accountHolderNameAr: string | null; currencyId: number; currencyCode: string; accountTypeCode: string
  isPrimary: boolean; statusCode: string; changedBy: string; changedAt: string; verifiedBy: string | null; verifiedAt: string | null
  verificationMethodCode: string | null; notes: string | null; payableFromAt: string; isPayable: boolean
  /** where its verification waits in the Inbox (22 Dec 2026) */
  waiting: string | null
}

export type CrmBankAccountHistory = {
  bankAccountHistoryId: number; bankAccountId: number; actionCode: string; bankName: string; accountNumber: string | null; iban: string | null
  currencyCode: string; isPrimary: boolean; statusCode: string; verificationMethodCode: string | null; notes: string | null; by: string; at: string
}

export type CrmProgram = {
  agreementId: number; agreementNumber: string; programRole: string; factoringType: string | null; statusCode: string | null
  currencyCode: string | null; approvedLimit: number | null; utilizedAmount: number | null; availableAmount: number | null
}

export type CrmCustomer360 = {
  profile: CrmProfile; complianceBadge: CrmBadge; bankBadge: CrmBadge; readyToPay: CrmBadge; compliance: CrmComplianceState
  complianceHistory: CrmComplianceHistory[]; roles: CrmRole[]; bankAccounts: CrmBankAccount[]; bankAccountHistory: CrmBankAccountHistory[]
  programs: CrmProgram[]; bankAccountWaitingDays: number
  /** Module Settings: whether a second user must verify a bank account change / a compliance change. */
  bankAccountMakerChecker: boolean; complianceMakerChecker: boolean
  /** Owners, managers and authorised signatories, with their screening (part of the compliance). */
  parties: CrmParty[]
}

export type CrmParty = {
  partyId: number; partyTypeCode: string; fullName: string; nationalIdNo: string | null; nationality: string | null; ownershipPct: number | null
  screeningResultCode: string | null; screenedBy: string | null; screenedAt: string | null
}
export type CrmPartyForm = { partyTypeCode: string; fullName: string; nationalIdNo: string | null; nationality: string | null; ownershipPct: number | null }

export type CrmBankAccountForm = {
  bankName: string; branchName: string | null; swiftCode: string | null; accountNumber: string | null; iban: string | null
  accountHolderName: string; accountHolderNameAr: string | null; currencyId: number; accountTypeCode: string; isPrimary: boolean; notes: string | null
  /** how the account was confirmed with the customer, said by the user who enters it (22 Dec 2026) */
  verificationMethodCode: string | null; pickedApprover: string | null
}

const c360 = (id: number) => `${API}/${id}`

export type CrmOverviewRole = { clientRoleId: number; roleLabel: string; statusCode: string; detail: string; step: string | null; since: string | null; tab: string }
export type CrmOverviewOpen = { kind: string; label: string; reference: string; detail: string; step: string | null; since: string; tab: string; id: number | null }
export type CrmOverviewEvent = { at: string; by: string | null; subject: string; reference: string | null; text: string; detail: string | null }
export type CrmCustomerOverview = {
  roles: CrmOverviewRole[]; open: CrmOverviewOpen[]; activity: CrmOverviewEvent[]; workspaces: { code: string; label: string }[]
}

/** The customer's account with us and what made it (Collection; 11 Dec 2026). */
export type CrmCustomerMovement = { movementId: number; movementDate: string; sourceCode: string; description: string | null; sourceRef: string | null
  amount: number; balanceAfterAmount: number; glTranSetId: string | null }
export type CrmCustomerSource = { repaymentTxnId: number; repaymentNumber: string; repaymentMethod: string; reference: string | null; valueDate: string
  amount: number; usedAmount: number; remainingAmount: number | null; statusCode: string; refundedAmount: number }
export type CrmCustomerPayment = { paymentDate: string; paidFor: string; fromSource: string | null; amount: number; glTranSetId: string | null; kind: string
  /** a consumer finance claim's split (26 Dec 2026) */
  feesAmount?: number | null; insuranceAmount?: number | null; downPaymentAmount?: number | null }
export type CrmCustomerCollection = { balance: number; currencyCode: string; lastMovementDate: string | null; totalIn: number; totalOut: number
  movements: CrmCustomerMovement[]; sources: CrmCustomerSource[]; payments: CrmCustomerPayment[] }

/** Customer consents (26 Dec 2026, RFP 4.B.2). */
export type CrmConsentType = { consentTypeId: number; consentCode: string; nameEn: string; nameAr: string; wordingEn: string; wordingAr: string
  versionNo: number; effectiveDate: string; isRequiredForFinance: boolean; isActive: boolean; sortOrder: number; customersOnOldVersion: number
  rowVersion: number }
export type CrmConsentTypeForm = { consentCode: string | null; nameEn: string; nameAr: string; wordingEn: string; wordingAr: string
  isRequiredForFinance: boolean; isActive: boolean; sortOrder: number }
export type CrmClientConsentRow = { clientConsentId: number; actionCode: string; actionDate: string; versionNo: number; methodCode: string
  notes: string | null; fileName: string | null; createdBy: string; createdAt: string; mimeType: string | null }
/** state: GIVEN (current version), GIVEN_OLD_VERSION, WITHDRAWN or NONE */
export type CrmClientConsent = { consentTypeId: number; nameEn: string; nameAr: string; wordingAr: string; versionNo: number
  isRequiredForFinance: boolean; state: string; latest: CrmClientConsentRow | null; history: CrmClientConsentRow[] }
export type CrmConsentRecord = { consentTypeId: number; actionCode: string; actionDate: string; methodCode: string; notes: string | null }

export const crmConsentsApi = {
  types: () => http.get<CrmConsentType[]>('/api/crm/consent-types'),
  addType: (body: CrmConsentTypeForm) => http.post<void>('/api/crm/consent-types', body),
  saveType: (id: number, body: CrmConsentTypeForm) => http.put<void>(`/api/crm/consent-types/${id}`, body),
  client: (clientId: number) => http.get<CrmClientConsent[]>(`/api/crm/clients/${clientId}/consents`),
  record: (clientId: number, body: CrmConsentRecord, file: File | null) => {
    const form = new FormData()
    form.append('consentTypeId', String(body.consentTypeId))
    form.append('actionCode', body.actionCode)
    form.append('actionDate', body.actionDate)
    form.append('methodCode', body.methodCode)
    if (body.notes) form.append('notes', body.notes)
    if (file) form.append('file', file)
    return http.upload<void>(`/api/crm/clients/${clientId}/consents`, form)
  },
  file: (clientConsentId: number) => http.blob(`/api/crm/consents/${clientConsentId}/file`),
}

export const crm360Api = {
  get: (id: number) => http.get<CrmCustomer360>(`${c360(id)}/360`),
  collection: (id: number) => http.get<CrmCustomerCollection>(`${c360(id)}/360/collection`),
  /** The Overview tab: roles, open work, latest activity and the customer's workspaces. */
  overview: (id: number) => http.get<CrmCustomerOverview>(`${c360(id)}/360/overview`),
  saveCompliance: (id: number, body: CrmCompliance) => http.put<void>(`${c360(id)}/compliance`, body),
  addParty: (id: number, form: CrmPartyForm) => http.post<void>(`${c360(id)}/parties`, form),
  removeParty: (id: number, partyId: number) => http.post<void>(`${c360(id)}/parties/${partyId}/remove`),
  screenParty: (id: number, partyId: number, resultCode: string | null) => http.post<void>(`${c360(id)}/parties/${partyId}/screening`, { resultCode }),
  addRole: (id: number, roleCode: string, notes: string | null, businessLineCode: string | null = null) =>
    http.post<void>(`${c360(id)}/roles`, { roleCode, notes, businessLineCode }),
  activateRole: (id: number, roleId: number) => http.post<void>(`${c360(id)}/roles/${roleId}/activate`, {}),
  suspendRole: (id: number, roleId: number, notes: string) => http.post<void>(`${c360(id)}/roles/${roleId}/suspend`, { notes }),
  addBankAccount: (id: number, body: CrmBankAccountForm) => http.post<number>(`${c360(id)}/bank-accounts`, body),
  updateBankAccount: (id: number, accountId: number, body: CrmBankAccountForm) => http.put<number>(`${c360(id)}/bank-accounts/${accountId}`, body),
  suspendBankAccount: (id: number, accountId: number, notes: string) => http.post<void>(`${c360(id)}/bank-accounts/${accountId}/suspend`, { notes }),
  reactivateBankAccount: (id: number, accountId: number) => http.post<void>(`${c360(id)}/bank-accounts/${accountId}/reactivate`, {})
}
