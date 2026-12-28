// Customer complaints (28 Dec 2026, RFP 4.I.2; FRA Decision 204/2020): the Complaints screen, Customer 360's Complaints tab and the steps on a complaint
import { http } from '@/shared/api/http'

export type ComplaintDueState = 'WAITING_DOCS' | 'ON_TIME' | 'DUE_SOON' | 'OVERDUE' | 'DONE'
export interface ComplaintRow {
  complaintId: number; complaintNumber: string; clientId: number; clientNumber: string; clientName: string; loanId: number | null; loanNumber: string | null
  channelCode: string; categoryCode: string; receivedDate: string; documentsCompleteDate: string | null; dueDate: string | null; statusCode: string
  assignedTo: string | null; isEscalatedToFra: boolean; resultCode: string | null; replyDate: string | null; closedDate: string | null
  dueState: ComplaintDueState; daysLeft: number | null; isLate: boolean; description: string
}
export interface ComplaintEvent { complaintEventId: number; eventCode: string; notes: string | null; fileName: string | null; mimeType: string | null; createdBy: string; createdAt: string }
export interface Complaint { row: ComplaintRow; fraReference: string | null; replyText: string | null; replyChannelCode: string | null; events: ComplaintEvent[] }
export interface ComplaintList { rows: ComplaintRow[]; decideDays: number; open: number; dueSoon: number; overdue: number; waitingDocs: number; answered: number; closed: number }
export interface ClientComplaints { rows: ComplaintRow[]; finances: { loanId: number; loanNumber: string; statusCode: string }[]; decideDays: number }
export interface ComplaintNew { channelCode: string; categoryCode: string; receivedDate: string; loanId: number | null; description: string; documentsComplete: boolean; fraReference: string }
export interface ComplaintAction {
  action: string; notes?: string; documentsCompleteDate?: string; fraReference?: string; resultCode?: string; replyText?: string; replyChannelCode?: string; replyDate?: string
}

export const CHANNELS: Record<string, string> = { BRANCH: 'Branch', PHONE: 'Phone', EMAIL: 'Email', WEBSITE: 'Website', WHATSAPP: 'WhatsApp', FRA: 'Referred by the FRA' }
export const CATEGORIES: Record<string, string> = { COLLECTION: 'Collection behaviour', FEES: 'Fees and charges', STATEMENT: 'Statement error', CONTRACT: 'Contract terms',
  DATA_PRIVACY: 'Data privacy', GOODS_SUPPLIER: 'Goods or supplier', OTHER: 'Other' }
export const RESULTS: Record<string, string> = { UPHELD: 'Upheld', PARTLY_UPHELD: 'Partly upheld', NOT_UPHELD: 'Not upheld' }
export const REPLY_CHANNELS: Record<string, string> = { BRANCH: 'Branch', PHONE: 'Phone', EMAIL: 'Email', WHATSAPP: 'WhatsApp', LETTER: 'Letter' }
export const STATUSES: Record<string, string> = { OPEN: 'Open', IN_PROGRESS: 'In progress', ANSWERED: 'Answered', CLOSED: 'Closed' }
export const EVENTS: Record<string, string> = { RECEIVED: 'Received', TAKE: 'Taken', NOTE: 'Note', DOCS_COMPLETE: 'Documents complete', FRA: 'Escalated to the FRA',
  ANSWER: 'Answered', CLOSE: 'Closed' }

function form(fields: Record<string, string | number | boolean | null | undefined>, file: File | null) {
  const f = new FormData()
  for (const [k, v] of Object.entries(fields)) if (v !== null && v !== undefined && v !== '') f.append(k, String(v))
  if (file) f.append('file', file)
  return f
}

export const complaintsApi = {
  list: (all: boolean) => http.get<ComplaintList>(`/api/crm/complaints${all ? '?all=true' : ''}`),
  get: (id: number) => http.get<Complaint>(`/api/crm/complaints/${id}`),
  client: (clientId: number) => http.get<ClientComplaints>(`/api/crm/clients/${clientId}/complaints`),
  create: (clientId: number, body: ComplaintNew, file: File | null) =>
    http.upload<number>(`/api/crm/clients/${clientId}/complaints`, form({ ...body }, file)),
  act: (id: number, body: ComplaintAction, file: File | null) => http.upload<void>(`/api/crm/complaints/${id}/actions`, form({ ...body }, file)),
  file: (eventId: number) => http.blob(`/api/crm/complaint-events/${eventId}/file`),
}
