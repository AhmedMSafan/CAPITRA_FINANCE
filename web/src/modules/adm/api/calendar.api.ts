// Admin > Business Calendar (api/adm/calendar): weekend days and holidays for all of CAPITRA (Ahmed, 11 Dec 2026).
import { http } from '@/shared/api/http'

export type AdmHoliday = { holidayId: number; holidayDate: string; nameEn: string; nameAr: string }
export type AdmCalendar = { weekendDays: number[]; year: number; years: number[]; holidays: AdmHoliday[] }
export type AdmHolidayForm = { holidayDate: string | null; nameEn: string; nameAr: string }

const API = '/api/adm/calendar'

export const calendarApi = {
  get: (year?: number) => http.get<AdmCalendar>(year ? `${API}?year=${year}` : API),
  saveWeekend: (weekendDays: number[]) => http.put<AdmCalendar>(`${API}/weekend`, { weekendDays }),
  addHoliday: (body: AdmHolidayForm) => http.post<AdmCalendar>(`${API}/holidays`, body),
  deleteHoliday: (id: number) => http.delete<AdmCalendar>(`${API}/holidays/${id}`)
}
