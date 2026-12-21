// The changes the signed-in user made that still wait for approval (Ahmed, 21 Dec 2026), shared by every Cancel change button on a page.
import { reactive } from 'vue'
import { approvalApi, type MyRequest } from './services/approvalService'

export const myWaiting = reactive<{ list: MyRequest[] }>({ list: [] })
let loading: Promise<void> | null = null

/** Loads the list; the buttons that appear together share one call. */
export function refreshMyWaiting(): Promise<void> {
  if (loading) return loading
  loading = approvalApi.mine().then((x) => { myWaiting.list = x }).catch(() => { myWaiting.list = [] })
    .finally(() => { loading = null })
  return loading
}
