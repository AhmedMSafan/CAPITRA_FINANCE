// Copies the OCR engine and its English and Arabic data into public/ocr (12 Dec 2026, reading the proof of payment), so the browser
// reads a proof without fetching anything from the internet. Runs before dev and build; public/ocr is not kept in git.
import { copyFileSync, existsSync, mkdirSync } from 'node:fs'
import { dirname, join } from 'node:path'
import { fileURLToPath } from 'node:url'

const root = join(dirname(fileURLToPath(import.meta.url)), '..')
const out = join(root, 'public', 'ocr')
mkdirSync(out, { recursive: true })
const files = [
  ['node_modules/tesseract.js/dist/worker.min.js', 'worker.min.js'],
  ['node_modules/tesseract.js-core/tesseract-core-simd-lstm.wasm.js', 'tesseract-core-simd-lstm.wasm.js'],
  ['node_modules/tesseract.js-core/tesseract-core-lstm.wasm.js', 'tesseract-core-lstm.wasm.js'],
  ['node_modules/@tesseract.js-data/eng/4.0.0_best_int/eng.traineddata.gz', 'eng.traineddata.gz'],
  ['node_modules/@tesseract.js-data/ara/4.0.0_best_int/ara.traineddata.gz', 'ara.traineddata.gz'],
]
for (const [from, to] of files) {
  const src = join(root, from)
  if (!existsSync(src)) throw new Error(`OCR file missing: ${from}. Run npm install.`)
  copyFileSync(src, join(out, to))
}
