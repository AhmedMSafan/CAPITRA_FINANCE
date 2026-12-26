// Reading a letter's scans in the browser (Ahmed, 17 Dec 2026, Preview 22). Nothing leaves the PC.
// A page with a table (the prohibition lists: #, name, national ID) is straightened, its table lines found and each cell cut out; the text is
// sharpened and made bolder so the dotted typewriter digits join up. Names are read by the OCR engine (Arabic); national IDs by matching each
// digit against the 10 Arabic-Indic digit shapes (the OCR engine cannot read them), then checked against the national ID rules.
// A page without a table (an email, a letter) is read as text.
import { DIGIT_TEMPLATES } from './digitTemplates'

export type ReadPerson = { page: number; name: string; nationalId: string; nameImage: string; idImage: string }
export type ReadFile = { fileName: string; people: ReadPerson[]; text: string; pages: number }
export type ReadProgress = { fileName: string; fileNo: number; files: number; page: number; pages: number; step: number; picture: string | null; skew: number | null; rows: number | null }

/** The reading steps, in order, as shown while reading. */
export const STEPS = ['Straighten the page', 'Find the table', 'Sharpen and bold the text', 'Read the names', 'Read and check the national IDs'] as const

const DPI = 400
type Gray = { w: number; h: number; d: Uint8Array }
type Bin = { w: number; h: number; d: Uint8Array } // 1 = ink

// ---------------------------------------------------------------- national ID check

const GOVERNORATES: Record<string, string> = {
  '01': 'Cairo', '02': 'Alexandria', '03': 'Port Said', '04': 'Suez', '11': 'Damietta', '12': 'Dakahlia', '13': 'Sharqia', '14': 'Qalyubia',
  '15': 'Kafr El Sheikh', '16': 'Gharbia', '17': 'Monufia', '18': 'Beheira', '19': 'Ismailia', '21': 'Giza', '22': 'Beni Suef', '23': 'Fayoum',
  '24': 'Minya', '25': 'Asyut', '26': 'Sohag', '27': 'Qena', '28': 'Aswan', '29': 'Luxor', '31': 'Red Sea', '32': 'New Valley', '33': 'Matrouh',
  '34': 'North Sinai', '35': 'South Sinai', '88': 'Born abroad'
}

export type IdCheck = { ok: boolean; problem: string | null; born: string | null; governorate: string | null }

/** The Egyptian national ID rules: 14 digits, the century (2: 1900s, 3: 2000s), a real birth date, a governorate code. */
export function checkNationalId(raw: string): IdCheck {
  const s = toLatin(raw).replace(/\D/g, '')
  const bad = (problem: string): IdCheck => ({ ok: false, problem, born: null, governorate: null })
  if (s.length !== 14) return bad(`${s.length} digits`)
  if (s[0] !== '2' && s[0] !== '3') return bad('century')
  const y = (s[0] === '2' ? 1900 : 2000) + Number(s.slice(1, 3))
  const m = Number(s.slice(3, 5))
  const d = Number(s.slice(5, 7))
  const date = new Date(Date.UTC(y, m - 1, d))
  if (date.getUTCFullYear() !== y || date.getUTCMonth() !== m - 1 || date.getUTCDate() !== d) return bad('birth date')
  const gov = GOVERNORATES[s.slice(7, 9)]
  if (!gov) return bad('governorate')
  return { ok: true, problem: null, born: `${s.slice(5, 7)}/${s.slice(3, 5)}/${y}`, governorate: gov }
}

const AR = '٠١٢٣٤٥٦٧٨٩'
export const toLatin = (s: string) => s.replace(/[٠-٩]/g, (c) => String(AR.indexOf(c)))
export const toArabicDigits = (s: string) => s.replace(/\d/g, (c) => AR[Number(c)]!)

// ---------------------------------------------------------------- pages

async function pagesOf(file: Blob, fileName: string): Promise<{ count: number; render: (n: number) => Promise<HTMLCanvasElement> }> {
  if (file.type === 'application/pdf' || /\.pdf$/i.test(fileName)) {
    const pdfjs = await import('pdfjs-dist')
    const worker = await import('pdfjs-dist/build/pdf.worker.min.mjs?url')
    pdfjs.GlobalWorkerOptions.workerSrc = worker.default
    const doc = await pdfjs.getDocument({ data: new Uint8Array(await file.arrayBuffer()) }).promise
    return {
      count: doc.numPages,
      render: async (n) => {
        const page = await doc.getPage(n)
        const viewport = page.getViewport({ scale: DPI / 72 })
        const c = document.createElement('canvas')
        c.width = Math.round(viewport.width)
        c.height = Math.round(viewport.height)
        const ctx = c.getContext('2d', { willReadFrequently: true })!
        ctx.fillStyle = '#fff'
        ctx.fillRect(0, 0, c.width, c.height)
        await page.render({ canvasContext: ctx, viewport }).promise
        return c
      }
    }
  }
  const bmp = await createImageBitmap(file)
  return {
    count: 1,
    render: async () => {
      const c = document.createElement('canvas')
      c.width = bmp.width
      c.height = bmp.height
      c.getContext('2d', { willReadFrequently: true })!.drawImage(bmp, 0, 0)
      return c
    }
  }
}

function grayOf(c: HTMLCanvasElement): Gray {
  const { width: w, height: h } = c
  const px = c.getContext('2d', { willReadFrequently: true })!.getImageData(0, 0, w, h).data
  const d = new Uint8Array(w * h)
  for (let i = 0, j = 0; i < d.length; i++, j += 4) d[i] = (px[j]! * 299 + px[j + 1]! * 587 + px[j + 2]! * 114) / 1000
  return { w, h, d }
}

/** A small picture of the page to show while it is read. */
function thumbnail(c: HTMLCanvasElement, width = 620): string {
  const t = document.createElement('canvas')
  t.width = width
  t.height = Math.round(c.height * width / c.width)
  t.getContext('2d')!.drawImage(c, 0, 0, t.width, t.height)
  return t.toDataURL('image/jpeg', 0.8)
}

// ---------------------------------------------------------------- image steps

/** Box blur of radius r (three passes are close to a Gaussian). */
function boxBlur(src: Float32Array, w: number, h: number, r: number): Float32Array {
  const tmp = new Float32Array(w * h)
  const out = new Float32Array(w * h)
  const n = 2 * r + 1
  for (let y = 0; y < h; y++) {
    let s = 0
    const o = y * w
    for (let x = -r; x <= r; x++) s += src[o + Math.min(w - 1, Math.max(0, x))]!
    for (let x = 0; x < w; x++) {
      tmp[o + x] = s / n
      s += src[o + Math.min(w - 1, x + r + 1)]! - src[o + Math.max(0, x - r)]!
    }
  }
  for (let x = 0; x < w; x++) {
    let s = 0
    for (let y = -r; y <= r; y++) s += tmp[Math.min(h - 1, Math.max(0, y)) * w + x]!
    for (let y = 0; y < h; y++) {
      out[y * w + x] = s / n
      s += tmp[Math.min(h - 1, y + r + 1) * w + x]! - tmp[Math.max(0, y - r) * w + x]!
    }
  }
  return out
}

/** Sharpen (unsharp mask), then ink where the pixel is darker than its 41x41 neighbourhood by 15. */
function sharpenAndBinarize(g: Gray): Bin {
  const { w, h } = g
  const f = Float32Array.from(g.d)
  let b: Float32Array = f
  for (let k = 0; k < 3; k++) b = boxBlur(b, w, h, 2)
  const sh = new Float32Array(w * h)
  for (let i = 0; i < sh.length; i++) sh[i] = Math.min(255, Math.max(0, 1.8 * f[i]! - 0.8 * b[i]!))
  // integral image for the local mean
  const W = w + 1
  const ii = new Float64Array(W * (h + 1))
  for (let y = 0; y < h; y++) {
    let row = 0
    for (let x = 0; x < w; x++) {
      row += sh[y * w + x]!
      ii[(y + 1) * W + x + 1] = ii[y * W + x + 1]! + row
    }
  }
  const out = new Uint8Array(w * h)
  const r = 20
  for (let y = 0; y < h; y++) {
    const y0 = Math.max(0, y - r), y1 = Math.min(h, y + r + 1)
    for (let x = 0; x < w; x++) {
      const x0 = Math.max(0, x - r), x1 = Math.min(w, x + r + 1)
      const sum = ii[y1 * W + x1]! - ii[y0 * W + x1]! - ii[y1 * W + x0]! + ii[y0 * W + x0]!
      const mean = sum / ((y1 - y0) * (x1 - x0))
      out[y * w + x] = sh[y * w + x]! < mean - 15 ? 1 : 0
    }
  }
  return { w, h, d: out }
}

/** Ink pixels on horizontal (or vertical) runs at least `min` long, gaps of up to `gap` pixels bridged: the table lines. */
function runs(b: Bin, min: number, vertical: boolean, gap = 0): Uint8Array {
  const { w, h, d } = b
  const out = new Uint8Array(w * h)
  const [outer, inner] = vertical ? [w, h] : [h, w]
  for (let a = 0; a < outer; a++) {
    let start = -1, lastOn = -1
    for (let k = 0; k <= inner; k++) {
      const on = k < inner && d[vertical ? k * w + a : a * w + k] === 1
      if (on) {
        if (start < 0) start = k
        lastOn = k
      } else if (start >= 0 && (k - lastOn > gap || k === inner)) {
        if (lastOn - start + 1 >= min) for (let t = start; t <= lastOn; t++) out[vertical ? t * w + a : a * w + t] = 1
        start = -1
      }
    }
  }
  return out
}

/** The page's tilt in degrees, from its long horizontal strokes (the table lines and text baselines). */
function skewOf(b: Bin): number {
  const step = 2
  const small: Bin = { w: Math.floor(b.w / step), h: Math.floor(b.h / step), d: new Uint8Array(Math.floor(b.w / step) * Math.floor(b.h / step)) }
  for (let y = 0; y < small.h; y++) for (let x = 0; x < small.w; x++) small.d[y * small.w + x] = b.d[y * step * b.w + x * step]!
  const lines = runs(small, Math.floor(small.w / 40), false)
  const pts: [number, number][] = []
  for (let i = 0; i < lines.length; i += 3) if (lines[i]) pts.push([i % small.w, Math.floor(i / small.w)])
  if (pts.length < 200) return 0
  let best = 0, bestScore = -1
  for (let a = -4; a <= 4.0001; a += 0.1) {
    const t = Math.tan(a * Math.PI / 180)
    const hist = new Float32Array(small.h * 2 + 10)
    for (const [x, y] of pts) {
      const k = Math.round(y - x * t) + small.h
      if (k >= 0 && k < hist.length) hist[k]! += 1
    }
    let score = 0
    for (const v of hist) score += v * v
    if (score > bestScore) { bestScore = score; best = a }
  }
  return Math.round(best * 100) / 100
}

function rotated(c: HTMLCanvasElement, degrees: number): HTMLCanvasElement {
  if (Math.abs(degrees) < 0.05) return c
  const r = document.createElement('canvas')
  r.width = c.width
  r.height = c.height
  const ctx = r.getContext('2d', { willReadFrequently: true })!
  ctx.fillStyle = '#fff'
  ctx.fillRect(0, 0, r.width, r.height)
  ctx.translate(r.width / 2, r.height / 2)
  ctx.rotate(-degrees * Math.PI / 180)
  ctx.drawImage(c, -c.width / 2, -c.height / 2)
  return r
}

/** Positions where many line pixels meet, merged when within 12 pixels. */
function lineAt(mask: Uint8Array, w: number, h: number, vertical: boolean, share: number): number[] {
  const n = vertical ? w : h
  const len = vertical ? h : w
  const at: number[] = []
  for (let a = 0; a < n; a++) {
    let s = 0
    for (let k = 0; k < len; k++) s += mask[vertical ? k * w + a : a * w + k]!
    if (s > len * share) at.push(a)
  }
  const groups: number[][] = []
  for (const v of at) {
    const last = groups[groups.length - 1]
    if (last && v - last[last.length - 1]! <= 12) last.push(v)
    else groups.push([v])
  }
  return groups.map((g) => Math.round(g.reduce((s, v) => s + v, 0) / g.length))
}

function dilate(d: Uint8Array, w: number, h: number, size: number): Uint8Array {
  if (size <= 1) return d
  const out = new Uint8Array(w * h)
  const lo = -Math.floor((size - 1) / 2), hi = Math.ceil((size - 1) / 2)
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
    if (!d[y * w + x]) continue
    for (let dy = lo; dy <= hi; dy++) for (let dx = lo; dx <= hi; dx++) {
      const yy = y + dy, xx = x + dx
      if (yy >= 0 && yy < h && xx >= 0 && xx < w) out[yy * w + xx] = 1
    }
  }
  return out
}

/** The cleaned cell (no table lines, bolder text, a white margin of 30) as ink, and as a picture. */
function cell(text: Uint8Array, w: number, x0: number, y0: number, x1: number, y1: number): Bin {
  const cw = x1 - x0 + 60, ch = y1 - y0 + 60
  const d = new Uint8Array(cw * ch)
  for (let y = y0; y < y1; y++) for (let x = x0; x < x1; x++) d[(y - y0 + 30) * cw + (x - x0 + 30)] = text[y * w + x]!
  return { w: cw, h: ch, d }
}

/** Rows top..bottom of a cell, with a white margin. */
function slice(b: Bin, top: number, bottom: number): Bin {
  const h = bottom - top + 40
  const d = new Uint8Array(b.w * h)
  d.set(b.d.subarray(top * b.w, bottom * b.w), 20 * b.w)
  return { w: b.w, h, d }
}

function pictureOf(b: Bin): HTMLCanvasElement {
  const c = document.createElement('canvas')
  c.width = b.w
  c.height = b.h
  const ctx = c.getContext('2d')!
  const img = ctx.createImageData(b.w, b.h)
  for (let i = 0; i < b.d.length; i++) {
    const v = b.d[i] ? 0 : 255
    img.data[i * 4] = img.data[i * 4 + 1] = img.data[i * 4 + 2] = v
    img.data[i * 4 + 3] = 255
  }
  ctx.putImageData(img, 0, 0)
  return c
}

/** The ink's bounding box, for a tight thumbnail. */
function trimmedPicture(b: Bin, height = 34): string {
  let x0 = b.w, y0 = b.h, x1 = 0, y1 = 0
  for (let y = 0; y < b.h; y++) for (let x = 0; x < b.w; x++) if (b.d[y * b.w + x]) { x0 = Math.min(x0, x); x1 = Math.max(x1, x); y0 = Math.min(y0, y); y1 = Math.max(y1, y) }
  const src = pictureOf(b)
  if (x1 <= x0) return src.toDataURL('image/png')
  const pad = 6
  x0 = Math.max(0, x0 - pad); y0 = Math.max(0, y0 - pad); x1 = Math.min(b.w - 1, x1 + pad); y1 = Math.min(b.h - 1, y1 + pad)
  const t = document.createElement('canvas')
  t.height = height
  t.width = Math.max(1, Math.round((x1 - x0) * height / (y1 - y0)))
  const ctx = t.getContext('2d')!
  ctx.imageSmoothingQuality = 'high'
  ctx.drawImage(src, x0, y0, x1 - x0, y1 - y0, 0, 0, t.width, t.height)
  return t.toDataURL('image/png')
}

// ---------------------------------------------------------------- the digits of a national ID

type Comp = { x: number; y: number; w: number; h: number; area: number; mask: Uint8Array }

function components(b: Bin): Comp[] {
  const { w, h, d } = b
  const label = new Int32Array(w * h)
  const comps: Comp[] = []
  const stack: number[] = []
  let next = 0
  for (let i = 0; i < d.length; i++) {
    if (!d[i] || label[i]) continue
    next++
    let x0 = w, y0 = h, x1 = 0, y1 = 0, area = 0
    const pix: number[] = []
    stack.push(i)
    label[i] = next
    while (stack.length) {
      const p = stack.pop()!
      const px = p % w, py = (p - px) / w
      pix.push(p); area++
      x0 = Math.min(x0, px); x1 = Math.max(x1, px); y0 = Math.min(y0, py); y1 = Math.max(y1, py)
      for (let dy = -1; dy <= 1; dy++) for (let dx = -1; dx <= 1; dx++) {
        const xx = px + dx, yy = py + dy
        if (xx < 0 || yy < 0 || xx >= w || yy >= h) continue
        const q = yy * w + xx
        if (d[q] && !label[q]) { label[q] = next; stack.push(q) }
      }
    }
    if (area < 30) continue
    const cw = x1 - x0 + 1, ch = y1 - y0 + 1
    const mask = new Uint8Array(cw * ch)
    for (const p of pix) mask[(Math.floor(p / w) - y0) * cw + (p % w) - x0] = 1
    comps.push({ x: x0, y: y0, w: cw, h: ch, area, mask })
  }
  return comps.sort((a, b2) => a.x - b2.x)
}

/** The shape as the templates have it: centred in a square, averaged down to 20x20, then width and height against the line height. */
function feature(c: Comp, lineH: number): number[] {
  const s = Math.max(c.w, c.h)
  const ox = Math.floor((s - c.w) / 2), oy = Math.floor((s - c.h) / 2)
  const f: number[] = Array.from({ length: 402 }, () => 0)
  const cellSize = s / 20
  for (let y = 0; y < c.h; y++) for (let x = 0; x < c.w; x++) {
    if (!c.mask[y * c.w + x]) continue
    const fx = Math.min(19, Math.floor((x + ox) / cellSize)), fy = Math.min(19, Math.floor((y + oy) / cellSize))
    f[fy * 20 + fx]! += 1 / (cellSize * cellSize)
  }
  for (let i = 0; i < 400; i++) f[i] = Math.min(1, f[i]!)
  f[400] = c.w / lineH * 2
  f[401] = c.h / lineH * 2
  return f
}

function nearestDigit(f: number[]): string {
  let best = '', bestD = Infinity
  for (const t of DIGIT_TEMPLATES) {
    let s = 0
    for (let i = 0; i < f.length; i++) { const v = f[i]! - t.f[i]!; s += v * v }
    if (s < bestD) { bestD = s; best = t.d }
  }
  return best
}

const median = (a: number[]) => { const s = [...a].sort((x, y) => x - y); return s.length ? s[Math.floor(s.length / 2)]! : 0 }

/** The national IDs written in a cell (usually one; two when a table line is missing between rows). */
function readIds(b: Bin): { id: string; y: number }[] {
  const comps = components(b)
  if (comps.length < 8) return []
  const H = median(comps.map((c) => c.h))
  const digits = comps.map((c) => ({ c, d: nearestDigit(feature(c, H)) })).filter((x) => x.d !== '')
  if (!digits.length) return []
  // lines of text by the vertical centre
  const ys = digits.map((x) => x.c.y + x.c.h / 2).sort((a, b2) => a - b2)
  const lines: number[][] = [[ys[0]!]]
  for (const v of ys.slice(1)) {
    const last = lines[lines.length - 1]!
    if (v - last[last.length - 1]! > H * 1.2) lines.push([v]); else last.push(v)
  }
  const out: { id: string; y: number }[] = []
  for (const ln of lines) {
    const mid = median(ln)
    let row = digits.filter((x) => Math.abs(x.c.y + x.c.h / 2 - mid) <= H * 0.6)
    // specks: a 0 much smaller than the line's other zeros
    const zeros = row.filter((x) => x.d === '0').map((x) => x.c.area)
    const za = median(zeros)
    row = row.filter((x) => !(x.d === '0' && x.c.area < za * 0.35))
    const s = row.sort((a, b2) => a.c.x - b2.c.x).map((x) => x.d).join('')
    if (s.length >= 12) out.push({ id: s, y: mid })
  }
  return out
}

// ---------------------------------------------------------------- the OCR engine

type Worker = Awaited<ReturnType<typeof import('tesseract.js')['createWorker']>>

/** The OCR engine: Arabic and English for a page's text, Arabic only for the names (one line each). */
async function engine(langs: string[], line = false): Promise<Worker> {
  const { createWorker } = await import('tesseract.js')
  // the engine and its English and Arabic data are served by CAPITRA itself (public/ocr)
  const base = `${import.meta.env.BASE_URL}ocr`
  const w = await createWorker(langs, 1, { workerPath: `${base}/worker.min.js`, corePath: base, langPath: base })
  if (line) await w.setParameters({ tessedit_pageseg_mode: '7' as never })
  return w
}

/** The name as read, without what is not part of a name: Latin letters, digits, marks, and single letters (no Arabic name part is one letter). */
const cleanName = (s: string) => s.replace(/[\u200e\u200f\u202a-\u202e]/g, '').replace(/[^\u0621-\u064a\u0671-\u06d3\s]/g, ' ')
  .split(/\s+/).filter((t) => t.length > 1).join(' ').trim()

// ---------------------------------------------------------------- a page

async function readPage(canvas: HTMLCanvasElement, page: number, worker: Worker, names: Worker, step: (n: number, extra?: Partial<ReadProgress>) => void,
  cancelled: () => boolean): Promise<{ people: ReadPerson[]; text: string; blank: boolean }> {
  const first = sharpenAndBinarize(grayOf(canvas))
  let ink = 0
  for (const v of first.d) ink += v
  if (ink < first.d.length * 0.003) return { people: [], text: '', blank: true }

  step(0)
  const skew = skewOf(first)
  const straight = rotated(canvas, skew)
  const bw = Math.abs(skew) < 0.05 ? first : sharpenAndBinarize(grayOf(straight))
  const { w, h } = bw
  step(1, { skew })
  const hor = runs(bw, Math.floor(w / 15), false, 4)
  const ver = runs(bw, Math.floor(h / 40), true, 4)
  const ys = lineAt(hor, w, h, false, 0.3)
  const xs = lineAt(ver, w, h, true, 0.15)
  if (ys.length < 3 || xs.length < 3) {
    // no table: the page's text
    step(3, { rows: 0 })
    const text = (await worker.recognize(straight)).data.text
    return { people: [], text, blank: false }
  }
  step(2, { rows: ys.length - 1 })
  const lines = new Uint8Array(w * h)
  for (let i = 0; i < lines.length; i++) lines[i] = hor[i]! | ver[i]!
  const lineMask = dilate(lines, w, h, 5)
  const text0 = new Uint8Array(w * h)
  for (let i = 0; i < text0.length; i++) text0[i] = bw.d[i]! && !lineMask[i] ? 1 : 0
  const text = dilate(text0, w, h, 2) // bolder strokes join the dotted digits

  const cols: [number, number][] = []
  for (let j = 0; j + 1 < xs.length; j++) if (xs[j + 1]! - xs[j]! >= 60) cols.push([xs[j]! + 8, xs[j + 1]! - 8])
  const people: ReadPerson[] = []
  step(3)
  for (let i = 0; i + 1 < ys.length; i++) {
    if (cancelled()) break
    const y0 = ys[i]! + 8, y1 = ys[i + 1]! - 8
    if (y1 - y0 < 44) continue
    const cells = cols.map(([x0, x1]) => cell(text, w, x0, y0, x1, y1))
    // the national ID cell: the one with the most digits; the name: the widest of the others
    let idAt = -1, ids: { id: string; y: number }[] = []
    cells.forEach((c, k) => { const r = readIds(c); if (r.length && (r[0]!.id.length > (ids[0]?.id.length ?? 0))) { idAt = k; ids = r } })
    if (idAt < 0) continue
    const nameAt = cols.map((c, k) => ({ k, wd: c[1] - c[0] })).filter((c) => c.k !== idAt).sort((a, b2) => b2.wd - a.wd)[0]?.k ?? -1
    // two people in one cell (a table line is missing): the name cell is cut at the middle between their IDs
    const idImage = trimmedPicture(cells[idAt]!, 28)
    for (let k = 0; k < ids.length; k++) {
      let name = ''
      let nameImage = ''
      if (nameAt >= 0) {
        const nc = cells[nameAt]!
        const top = k === 0 ? 0 : Math.round((ids[k - 1]!.y + ids[k]!.y) / 2)
        const bottom = k === ids.length - 1 ? nc.h : Math.round((ids[k]!.y + ids[k + 1]!.y) / 2)
        const part = ids.length === 1 ? nc : slice(nc, top, bottom)
        name = cleanName((await names.recognize(pictureOf(part))).data.text)
        // nothing read: a second try on the text as scanned (not made bolder)
        if (name.length < 3) {
          const raw = cell(text0, w, cols[nameAt]![0], y0, cols[nameAt]![1], y1)
          name = cleanName((await names.recognize(pictureOf(ids.length === 1 ? raw : slice(raw, top, bottom)))).data.text)
        }
        nameImage = trimmedPicture(part)
      }
      people.push({ page, name, nationalId: ids[k]!.id, nameImage, idImage: ids.length === 1 ? idImage : trimmedPicture(slice(cells[idAt]!,
        k === 0 ? 0 : Math.round((ids[k - 1]!.y + ids[k]!.y) / 2), k === ids.length - 1 ? cells[idAt]!.h : Math.round((ids[k]!.y + ids[k + 1]!.y) / 2)), 28) })
    }
  }
  step(4)
  return { people, text: '', blank: false }
}

/** Reads the files one by one, page by page, telling the progress. */
export async function readScans(files: { fileName: string; blob: Blob }[], onProgress: (p: ReadProgress) => void,
  cancelled: () => boolean = () => false): Promise<ReadFile[]> {
  const worker = await engine(['ara', 'eng'])
  const names = await engine(['ara'], true)
  const out: ReadFile[] = []
  try {
    for (let f = 0; f < files.length && !cancelled(); f++) {
      const { fileName, blob } = files[f]!
      const pages = await pagesOf(blob, fileName)
      const result: ReadFile = { fileName, people: [], text: '', pages: pages.count }
      for (let n = 1; n <= pages.count && !cancelled(); n++) {
        const canvas = await pages.render(n)
        const base: ReadProgress = { fileName, fileNo: f + 1, files: files.length, page: n, pages: pages.count, step: 0, picture: thumbnail(canvas), skew: null, rows: null }
        let last = base
        onProgress(base)
        // let the screen draw the page before the heavy work
        await new Promise((r) => setTimeout(r, 30))
        const r = await readPage(canvas, n, worker, names, (step, extra) => { last = { ...last, ...extra, step }; onProgress(last) }, cancelled)
        result.people.push(...r.people)
        if (r.text.trim()) result.text += (result.text ? '\n\n' : '') + r.text.trim()
      }
      out.push(result)
    }
  } finally {
    await worker.terminate()
    await names.terminate()
  }
  return out
}

// ---------------------------------------------------------------- Excel

export async function downloadExcel(fileName: string, letterNo: string, files: { fileName: string; people: { page: number; name: string; nationalId: string }[] }[]) {
  const ExcelJS = (await import('exceljs')).default
  const wb = new ExcelJS.Workbook()
  wb.creator = 'CAPITRA'
  const ws = wb.addWorksheet('People', { views: [{ state: 'frozen', ySplit: 1, rightToLeft: false }] })
  ws.columns = [
    { header: 'Letter', key: 'letter', width: 18 }, { header: 'File', key: 'file', width: 36 }, { header: 'Page', key: 'page', width: 7 },
    { header: '#', key: 'no', width: 6 }, { header: 'Name', key: 'name', width: 40 }, { header: 'National ID', key: 'id', width: 18 },
    { header: 'Check', key: 'check', width: 16 }, { header: 'Born', key: 'born', width: 12 }, { header: 'Governorate', key: 'gov', width: 16 }
  ]
  for (const f of files) f.people.forEach((p, i) => {
    const c = checkNationalId(p.nationalId)
    const row = ws.addRow({
      letter: letterNo, file: f.fileName, page: p.page, no: i + 1, name: p.name, id: toLatin(p.nationalId), check: c.ok ? 'Valid' : `To correct: ${c.problem}`,
      born: c.born ?? '', gov: c.governorate ?? ''
    })
    row.getCell('name').alignment = { horizontal: 'right', readingOrder: 'rtl' }
    row.getCell('id').numFmt = '@'
    if (!c.ok) row.getCell('check').font = { color: { argb: 'FFB4231A' }, bold: true }
  })
  const head = ws.getRow(1)
  head.font = { bold: true, color: { argb: 'FF2B4C7E' } }
  head.fill = { type: 'pattern', pattern: 'solid', fgColor: { argb: 'FFEEF2F8' } }
  ws.autoFilter = { from: 'A1', to: 'I1' }
  const buf = await wb.xlsx.writeBuffer()
  const url = URL.createObjectURL(new Blob([buf], { type: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet' }))
  const a = document.createElement('a')
  a.href = url
  a.download = fileName
  a.click()
  setTimeout(() => URL.revokeObjectURL(url), 2000)
}
