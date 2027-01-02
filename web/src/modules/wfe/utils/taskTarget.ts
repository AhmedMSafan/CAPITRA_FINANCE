import type { RouteLocationRaw } from 'vue-router'
import type { WorkflowInboxTask } from '../models/workflow'

/**
 * The working screen of a task (Ahmed, 2 Jan 2027: the Inbox opens it directly, no task page in between): its route, with the step's
 * parameters. Parameters named as a page item (P209_PORTFOLIO_ID) travel in the query as copied APEX pages read them (?p209_portfolio_id=);
 * any other parameter fills the route's own path parameter. Null when the step has no screen of its own (a designer form step).
 */
export function taskTarget(task: WorkflowInboxTask): RouteLocationRaw | null {
  if (!task.route) return null
  const params: Record<string, string> = {}
  if (task.routeParameters) {
    try {
      const list = JSON.parse(task.routeParameters) as Array<{ Name?: string; Value?: string | number | null; name?: string; value?: string | number | null }>
      for (const p of list) {
        const name = (p.name ?? p.Name)?.trim()
        const value = p.value ?? p.Value
        if (name && value !== null && value !== undefined && String(value).trim() !== '') params[name] = String(value)
      }
    } catch {
      // keep navigation available even when optional route metadata is malformed
    }
  }
  const items = Object.fromEntries(Object.entries(params).filter(([n]) => /^P\d+_/i.test(n)).map(([n, v]) => [n.toLowerCase(), v]))
  const path = Object.fromEntries(Object.entries(params).filter(([n]) => !/^P\d+_/i.test(n)))
  return { name: task.route, params: Object.keys(path).length ? path : undefined, query: { ...items, inboxId: String(task.inboxId) } }
}
