// Regulatory Reports (30 Dec 2026): the iScore monthly data file, and the FRA reports later.
import { http } from '@/shared/api/http'

export interface RegIscoreFile {
  iscoreFileId: number; periodMonth: string; dueDate: string; fileName: string; consumerFinanceRows: number; factoringRows: number; madeBy: string; madeAt: string
}
export interface RegIscoreScreen { today: string; months: string[]; files: RegIscoreFile[] }

export const regApi = {
  iscore: () => http.get<RegIscoreScreen>('/api/reg/iscore-files'),
  makeIscore: (month: string) => http.post<number>(`/api/reg/iscore-files?month=${month}`),
  iscoreFile: (id: number) => http.blob(`/api/reg/iscore-files/${id}/file`)
}
