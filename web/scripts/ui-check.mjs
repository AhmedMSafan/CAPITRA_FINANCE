// The CAPITRA screen standard, checked before a change is shown or merged (Ahmed, 23 Dec 2026: "we spend most of the time
// pulling and rebuilding to fix what we agreed on before"). It looks only at the lines a branch adds, so old screens do not
// block a change; each finding names the file, the line and the rule.
//   node scripts/ui-check.mjs            compare with origin/develop
//   node scripts/ui-check.mjs <base>     compare with another branch or commit
import { execSync } from 'node:child_process'
import { readFileSync } from 'node:fs'
import { fileURLToPath } from 'node:url'
import { dirname, resolve } from 'node:path'
import { createJiti } from 'jiti'

const web = resolve(dirname(fileURLToPath(import.meta.url)), '..')
const base = process.argv[2] ?? 'origin/develop'
const sh = (c) => execSync(c, { cwd: web, encoding: 'utf8', maxBuffer: 64 * 1024 * 1024 })
try { sh(`git rev-parse --verify -q ${base}`) } catch { sh(`git fetch -q --depth=200 origin ${base.replace('origin/', '')}`) }

// the lines this branch adds, by file
const diff = sh(`git diff -U0 ${base}...HEAD -- src`)
const added = []
let file = null
let line = 0
for (const l of diff.split('\n')) {
  if (l.startsWith('+++ ')) file = l.slice(4).replace(/^b\//, '').replace(/^web\//, '')
  else if (l.startsWith('@@')) line = Number(/\+(\d+)/.exec(l)[1])
  else if (l.startsWith('+') && file) added.push({ file, line: line++, text: l.slice(1) })
}

const RULES = [
  // the agreed look
  { test: /text-transform:\s*uppercase/i, css: true, msg: 'no capital letters in titles or headers' },
  { test: /font-weight:\s*(700|800|900|bold)\b/i, css: true, msg: 'no heavy bold (use 500 or 600 at most)' },
  { test: /#(1e7a4f|16a34a|22c55e|2e7d32|28a745|198754|15803d|166534|4caf50)\b|\bcolor:\s*green\b/i, css: true,
    msg: 'no green (only the OCR scanning line, Book visit and WhatsApp)' },
  { test: /border(-color)?:[^;]*#(cfd8e3|d7dfe6|e3e8ec|e5e7eb|dde3ea)\b/i, css: true, field: true,
    msg: 'a field box needs the clear border #9fb0c3' },
  // wording
  { test: /tr\(\s*'[^']*\b(Loan|loan|owed|Owed|owes|Owes)\b[^']*'\s*\)/, msg: 'say Finance, not Loan; say due, not owed' },
  // one dialog shell, so every dialog gets the form style by itself
  { test: /role="dialog"/, vue: true, msg: 'use Crm360Dialog for a new dialog, so it gets the agreed form style' },
]

const isCss = (f, t) => f.endsWith('.css') || /^\s*[.#@a-z[:*][^{]*\{|^\s*[a-z-]+\s*:/i.test(t)
const findings = []
for (const a of added) {
  if (/scripts\/ui-check|form-style\.css|grid-style\.css/.test(a.file)) continue
  for (const r of RULES) {
    if (r.vue && !a.file.endsWith('.vue')) continue
    if (r.css && !isCss(a.file, a.text)) continue
    if (r.field && !/(input|select|textarea|search|field|-in\b|box)/i.test(a.text)) continue
    if (r.test.test(a.text)) findings.push(`${a.file}:${a.line}  ${r.msg}\n      ${a.text.trim().slice(0, 140)}`)
  }
}

// every text the branch adds through tr('...') has its Arabic, and arabic.ts has no key twice
const jiti = createJiti(import.meta.url, { alias: { '@': resolve(web, 'src') } })
const { AR } = await jiti.import(resolve(web, 'src/shared/layout/arabic.ts'))
const missing = new Set()
for (const a of added) {
  for (const m of a.text.matchAll(/\btr\(\s*'((?:[^'\\]|\\.)+)'\s*[,)]/g)) {
    const key = m[1].replace(/\\'/g, "'")
    if (!Object.hasOwn(AR, key)) missing.add(`${a.file}:${a.line}  no Arabic for '${key}'`)
  }
}
findings.push(...missing)
const arFiles = sh('git ls-files src/shared/layout/arabic.ts "src/modules/*/arabic.ts"').split('\n').filter(Boolean)
for (const f of arFiles) {
  const seen = new Map()
  readFileSync(resolve(web, f), 'utf8').split('\n').forEach((t, i) => {
    const m = /^\s*(?:'((?:[^'\\]|\\.)*)'|"([^"]*)"|([A-Za-z_][\w]*))\s*:\s*['"`]/.exec(t)
    if (!m) return
    const key = m[1] ?? m[2] ?? m[3]
    if (seen.has(key)) findings.push(`${f}:${i + 1}  '${key}' is already at line ${seen.get(key)}`)
    else seen.set(key, i + 1)
  })
}

if (findings.length) {
  console.log(`The CAPITRA screen standard: ${findings.length} to fix\n`)
  console.log(findings.join('\n'))
  process.exit(1)
}
console.log(`The CAPITRA screen standard: ${added.length} added lines checked, all good`)
