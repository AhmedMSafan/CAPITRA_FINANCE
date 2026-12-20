<script setup lang="ts">
// Sign-in page, rebuilt from APEX App 100 page 9999 (LOGIN): each application's sign-in scene
// plays in turn behind the card, with a rail to pick one, show-password, a Caps Lock warning
// and "Remember username".
import { computed, onMounted, onUnmounted, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { login, loginCompany, loginCompanyLogoUrl, type LoginCompany } from '@/modules/sec/api/auth.api'
import { useFeedback } from '@/shared/feedback/useFeedback'
import { language, switchLanguage, tr } from '@/shared/layout/language'

const SCENES = [
  { key: 'portfolio', label: 'Portfolio', title: 'Portfolio Acquisition' },
  { key: 'mortgage', label: 'Mortgage', title: 'Personal Mortgage' },
  { key: 'workflow', label: 'Workflow', title: 'Workflow Engine' },
  { key: 'ledger', label: 'Ledger', title: 'General Ledger' },
  { key: 'wallet', label: 'Wallet', title: 'Cheques Wallet' }
] as const
const REMEMBER_KEY = 'capitra.login.userName'

const router = useRouter()
const route = useRoute()

const remembered = readRemembered()
// after activating or resetting from an e-mailed link, the user name comes along
const userName = ref(typeof route.query.user === 'string' && route.query.user ? route.query.user : remembered)
const password = ref('')
const remember = ref(remembered !== '')
const showPassword = ref(false)
const capsLock = ref(false)
const errorMessage = ref('')
const loading = ref(false)
useFeedback({ errors: [errorMessage] })

// ---------- the company (primary legal entity): badge at the top and the welcome title ----------
const company = ref<LoginCompany | null>(null)
const companyName = computed(() => (company.value ? (rtl.value && company.value.nameAr) || company.value.shortName || company.value.nameEn : ''))
const companyInitials = computed(() =>
  (company.value?.shortName || company.value?.nameEn || '')
    .split(/\s+/)
    .filter((w) => /^[A-Za-z]/.test(w))
    .slice(0, 2)
    .map((w) => w[0]!.toUpperCase())
    .join('')
)
const companyLogo = computed(() => (company.value?.logoVersion ? loginCompanyLogoUrl(company.value.logoVersion) : null))
const welcome = computed(() => (companyName.value ? `${tr('Welcome to')} ${companyName.value}` : tr('Welcome to Capitra')))
loginCompany()
  .then((c) => (company.value = c))
  .catch(() => (company.value = null))

// ---------- rotating application scenes ----------
const reduceMotion = window.matchMedia?.('(prefers-reduced-motion: reduce)').matches ?? false
const narrow = window.matchMedia?.('(max-width: 900px)').matches ?? false
// each application's scene plays for 8 seconds: long enough for its journey to finish
const sceneMs = reduceMotion ? 12000 : 8000
const current = ref(-1)
const loaded = ref<boolean[]>(SCENES.map(() => false))
const sources = ref<string[]>(SCENES.map(() => ''))
let swapTimer: number | undefined
let preloadTimer: number | undefined
let halted = false

// The scenes behind the card are drawn left to right, so the page keeps that layout in Arabic too;
// only the card itself turns right to left.
const rtl = computed(() => language.value === 'AR')

const stageStyle = computed(() => ({ '--fm-ms': `${sceneMs}ms` }))

function sceneUrl(k: number): string {
  return `${import.meta.env.BASE_URL}login-scenes/login-scene-${SCENES[k]!.key}.html`
}

function prepare(k: number): void {
  if (!sources.value[k]) sources.value[k] = sceneUrl(k)
}

function onSceneLoad(k: number): void {
  loaded.value[k] = true
  if (pending === k) show(k)
}

let pending = -1
function go(k: number): void {
  if (halted && current.value >= 0) return
  window.clearTimeout(swapTimer)
  window.clearTimeout(preloadTimer)
  if (loaded.value[k]) show(k)
  else {
    pending = k
    prepare(k)
  }
}

function show(k: number): void {
  pending = -1
  const previous = current.value
  current.value = k
  const next = (k + 1) % SCENES.length
  if (previous >= 0 && previous !== k && previous !== next) {
    // Stop the hidden scene once it has faded out.
    window.setTimeout(() => {
      if (current.value !== previous) {
        sources.value[previous] = ''
        loaded.value[previous] = false
      }
    }, 900)
  }
  if (halted) return
  preloadTimer = window.setTimeout(() => prepare(next), Math.max(0, sceneMs - 1200))
  swapTimer = window.setTimeout(() => go(next), sceneMs)
}

function pick(k: number): void {
  halted = false
  go(k)
}

/** Sign-in started (typing, autofill, Windows Hello): the scene stays still so the browser can fill the fields. */
function halt(): void {
  halted = true
  window.clearTimeout(swapTimer)
  window.clearTimeout(preloadTimer)
}

/** Another window took the focus: the scenes pause, and carry on when the page is back (unless sign-in started). */
function pause(): void {
  window.clearTimeout(swapTimer)
  window.clearTimeout(preloadTimer)
}

function resume(): void {
  if (current.value >= 0 && !halted) go((current.value + 1) % SCENES.length)
}

function onVisibility(): void {
  if (document.hidden) {
    window.clearTimeout(swapTimer)
    window.clearTimeout(preloadTimer)
  } else if (current.value >= 0 && !halted) {
    go((current.value + 1) % SCENES.length)
  }
}

onMounted(() => {
  if (narrow) return
  document.addEventListener('visibilitychange', onVisibility)
  window.addEventListener('blur', pause)
  window.addEventListener('focus', resume)
  go(0)
})

onUnmounted(() => {
  window.clearTimeout(swapTimer)
  window.clearTimeout(preloadTimer)
  document.removeEventListener('visibilitychange', onVisibility)
  window.removeEventListener('blur', pause)
  window.removeEventListener('focus', resume)
})

// ---------- sign-in ----------
function readRemembered(): string {
  try {
    return localStorage.getItem(REMEMBER_KEY) ?? ''
  } catch {
    return ''
  }
}

function storeRemembered(): void {
  try {
    if (remember.value) localStorage.setItem(REMEMBER_KEY, userName.value.trim())
    else localStorage.removeItem(REMEMBER_KEY)
  } catch {
    // Storage blocked: the username simply is not remembered.
  }
}

function checkCaps(event: KeyboardEvent): void {
  if (typeof event.getModifierState === 'function') capsLock.value = event.getModifierState('CapsLock')
}

async function submitLogin(): Promise<void> {
  halt()
  errorMessage.value = ''
  if (!userName.value.trim() || !password.value) {
    errorMessage.value = tr('Enter your username and password.')
    return
  }

  try {
    loading.value = true
    const result = await login(userName.value.trim(), password.value)
    storeRemembered()
    const redirect = typeof route.query.redirect === 'string' && route.query.redirect.startsWith('/') && !route.query.redirect.startsWith('//')
      ? route.query.redirect
      : '/'
    // the account signs in with an authenticator app: its code (or its set-up) comes next
    if (result.secondStep) await router.push({ name: 'sign-in-code', query: redirect === '/' ? {} : { redirect } })
    else await router.push(redirect)
  } catch (error) {
    errorMessage.value = error instanceof Error ? tr(error.message) : tr('Sign-in failed.')
  } finally {
    loading.value = false
  }
}
</script>

<template>
  <main class="lg-page" dir="ltr" :style="stageStyle">
    <div class="fm-stage" aria-hidden="true">
      <iframe
        v-for="(scene, k) in SCENES"
        :key="scene.key"
        tabindex="-1"
        :title="scene.title"
        :src="sources[k] || undefined"
        :class="{ on: current === k }"
        @load="sources[k] && onSceneLoad(k)"
      ></iframe>
    </div>

    <div v-if="company" class="lg-co">
      <span class="lg-co-logo" aria-hidden="true"><img v-if="companyLogo" :src="companyLogo" alt=""><template v-else>{{ companyInitials }}</template></span>
      <span class="lg-co-name" :dir="rtl ? 'rtl' : 'ltr'">{{ companyName }}</span>
    </div>

    <nav class="fm-rail" aria-label="Capitra applications">
      <button
        v-for="(scene, k) in SCENES"
        :key="scene.key"
        type="button"
        :title="scene.title"
        :class="{ on: current === k, done: current > k }"
        :aria-current="current === k ? 'true' : 'false'"
        @click="pick(k)"
      >
        <span>{{ scene.label }}</span><i><b :key="current === k ? `on-${current}` : 'off'"></b></i>
      </button>
    </nav>

    <div class="lg-side">
      <form class="lg-card" :dir="rtl ? 'rtl' : 'ltr'" :lang="rtl ? 'ar' : 'en'" novalidate @submit.prevent="submitLogin" @focusin="halt" @pointerdown="halt">
        <header class="lg-head">
          <span class="lg-mob" aria-hidden="true"></span>
          <button type="button" class="lg-lang" :title="rtl ? 'English' : 'العربية'" @click="switchLanguage(rtl ? 'EN' : 'AR')">{{ rtl ? 'EN' : 'ع' }}</button>
          <h1 class="lg-hello">{{ welcome }}</h1>
        </header>

        <div class="lg-field">
          <label for="lg-user">{{ tr('Username') }}</label>
          <div class="lg-input lg-input--user">
            <input
              id="lg-user"
              v-model="userName"
              type="text"
              autocomplete="username"
              :placeholder="tr('Enter your username')"
              autocapitalize="off"
              spellcheck="false"
            />
          </div>
        </div>

        <div class="lg-field">
          <label for="lg-password">{{ tr('Password') }}</label>
          <div class="lg-input lg-input--password">
            <input
              id="lg-password"
              v-model="password"
              :type="showPassword ? 'text' : 'password'"
              autocomplete="current-password"
              :placeholder="tr('Enter your password')"
              @keydown="checkCaps"
              @keyup="checkCaps"
              @blur="capsLock = false"
            />
            <button
              type="button"
              class="lg-eye"
              :aria-label="tr(showPassword ? 'Hide password' : 'Show password')"
              :aria-pressed="showPassword"
              @click="showPassword = !showPassword"
            >
              <svg v-if="!showPassword" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M2 12s3.5-7 10-7 10 7 10 7-3.5 7-10 7S2 12 2 12z" /><circle cx="12" cy="12" r="3" /></svg>
              <svg v-else width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M17.9 17.9A10.4 10.4 0 0 1 12 19c-6.5 0-10-7-10-7a18.5 18.5 0 0 1 5.1-5.9" /><path d="M9.9 4.2A9.6 9.6 0 0 1 12 4c6.5 0 10 7 10 7a18.6 18.6 0 0 1-2.2 3.2" /><path d="m2 2 20 20" /></svg>
            </button>
          </div>
        </div>
        <div v-if="capsLock" class="lg-caps" role="status">{{ tr('Caps Lock is on') }}</div>

        <div class="lg-row">
          <label class="lg-remember" for="lg-remember">
            <input id="lg-remember" v-model="remember" type="checkbox" />
            <span>{{ tr('Remember username') }}</span>
          </label>
          <RouterLink class="lg-forgot" :to="{ name: 'forgot-password', query: userName ? { user: userName } : {} }">{{ tr('Forgot password?') }}</RouterLink>
        </div>

        <button type="submit" class="lg-button" :disabled="loading">
          <span>{{ tr(loading ? 'Signing in…' : 'Sign in') }}</span>
          <i :class="loading ? 'pi pi-spin pi-spinner' : (rtl ? 'pi pi-arrow-left' : 'pi pi-arrow-right')"></i>
        </button>

      </form>
    </div>

    <div class="lg-foot" :dir="rtl ? 'rtl' : 'ltr'"><b>CAPITRA</b> {{ tr('powered by') }} <b class="lg-foot-by">CARI-TECH</b> · {{ tr('Release 1.0') }}</div>
  </main>
</template>

<style scoped>
/* Colours: Capitra Navy (theme option A). */
.lg-page {
  --lg-scene: #081c1f;
  --lg-ink: #14213a;
  --lg-muted: #5b6880;
  --lg-label: #2a3b57;
  --lg-line: #d3dbe6;
  --lg-field: #f5f7fb;
  --lg-primary: #2b4c7e;
  --lg-primary-dark: #1e3a63;
  --lg-accent: #e0b04a;
  position: relative;
  min-height: 100vh;
  overflow: hidden;
  background: var(--lg-scene);
  color: var(--lg-ink);
  font-family: Inter, 'Segoe UI', Arial, sans-serif;
  -webkit-font-smoothing: antialiased;
}

/* ---------- application scenes ---------- */
.fm-stage {
  position: fixed;
  inset: 0;
  z-index: 0;
  overflow: hidden;
  pointer-events: none;
  background: radial-gradient(120% 120% at 0% 0%, #14524c 0%, #0d2a2e 50%, #081c1f 100%);
}
.fm-stage iframe {
  position: absolute;
  inset: 0;
  width: 100%;
  height: 100%;
  border: 0;
  opacity: 0;
  transition: opacity 0.8s ease;
  pointer-events: none;
  background: transparent;
}
.fm-stage iframe.on { opacity: 0.55; }

.fm-rail {
  position: fixed;
  top: 22px;
  inset-inline-end: 32px;
  z-index: 3;
  display: flex;
  gap: 4px;
  padding: 5px;
  border-radius: 14px;
  background: rgba(6, 16, 31, 0.55);
  backdrop-filter: blur(10px);
  border: 1px solid rgba(255, 255, 255, 0.14);
  box-shadow: 0 10px 30px -18px rgba(0, 0, 0, 0.6);
  animation: fmRise 0.7s cubic-bezier(0.2, 0.8, 0.2, 1) 0.2s both;
}
.fm-rail button {
  appearance: none;
  border: 0;
  margin: 0;
  background: transparent;
  color: rgba(255, 255, 255, 0.66);
  font: 600 12px/1.2 Inter, 'Segoe UI', Arial, sans-serif;
  padding: 7px 10px 8px;
  border-radius: 10px;
  cursor: pointer;
  display: flex;
  flex-direction: column;
  align-items: stretch;
  gap: 6px;
  min-width: 84px;
  text-align: start;
  transition: background 0.2s, color 0.2s;
}
.fm-rail button:hover { color: #fff; background: rgba(255, 255, 255, 0.07); }
.fm-rail button.on { color: #fff; background: rgba(255, 255, 255, 0.11); }
.fm-rail button:focus-visible { outline: 2px solid var(--lg-accent); outline-offset: 1px; }
.fm-rail i { display: block; height: 3px; border-radius: 3px; background: rgba(255, 255, 255, 0.18); overflow: hidden; }
.fm-rail b { display: block; height: 100%; width: 0; border-radius: inherit; background: linear-gradient(90deg, #e0b04a, #c08a1e); }
.fm-rail button.on b { animation: fmFill var(--fm-ms, 8000ms) linear forwards; }
.fm-rail button.done b { width: 100%; background: rgba(255, 255, 255, 0.45); }
@keyframes fmFill { from { width: 0; } to { width: 100%; } }

/* ---------- sign-in side ---------- */
.lg-side {
  position: relative;
  z-index: 2;
  min-height: 100vh;
  margin-inline-start: 58vw;
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  padding: 72px clamp(20px, 3vw, 48px) 52px;
}
.lg-card {
  position: relative;
  width: 100%;
  max-width: 420px;
  overflow: hidden;
  background: rgba(255, 255, 255, 0.96);
  border: 1px solid rgba(255, 255, 255, 0.7);
  border-radius: 24px;
  padding: 30px 34px 26px;
  backdrop-filter: blur(20px);
  box-shadow: 0 0 0 1px rgba(255, 255, 255, 0.08), 0 40px 90px -20px rgba(0, 0, 0, 0.6), 0 12px 30px -10px rgba(0, 0, 0, 0.35);
  animation: clCard 0.7s 0.15s cubic-bezier(0.2, 0.8, 0.2, 1) both;
}
@keyframes clCard { from { opacity: 0; transform: translateY(24px) scale(0.98); } to { opacity: 1; transform: none; } }

.lg-head { position: relative; margin: 0 0 22px; }
.lg-lang {
  position: absolute;
  top: 0;
  inset-inline-end: 0;
  z-index: 1;
  min-width: 34px;
  height: 30px;
  padding: 0 9px;
  border: 1px solid var(--lg-line);
  border-radius: 9px;
  background: #fff;
  color: var(--lg-primary-dark);
  font: 700 13px/1 Inter, 'Segoe UI', Arial, sans-serif;
  cursor: pointer;
  transition: background 0.2s, border-color 0.2s;
}
.lg-lang:hover { background: var(--lg-field); border-color: var(--lg-primary); }
.lg-card[dir='rtl'] { font-family: 'Segoe UI', Tahoma, Arial, sans-serif; }
.lg-card[dir='rtl'] .lg-hello { letter-spacing: 0; }
.lg-head > * { animation: fmRise 0.6s cubic-bezier(0.2, 0.8, 0.2, 1) both; }
.lg-head > :nth-child(3) { animation-delay: 0.3s; }
.lg-head > :nth-child(4) { animation-delay: 0.38s; }
.lg-mob { display: none; }
.lg-hello { display: block; margin: 0; padding-inline-end: 44px; font-size: 26px; font-weight: 700; letter-spacing: -0.02em; color: var(--lg-ink); line-height: 1.2; }

.lg-error {
  display: flex;
  align-items: center;
  gap: 8px;
  margin: 0 0 14px;
  padding: 10px 12px;
  border-radius: 12px;
  border: 1px solid #f2c4c4;
  background: #fff3f3;
  color: #b42318;
  font-size: 13px;
}

.lg-field { margin: 0 0 14px; animation: fmRise 0.6s cubic-bezier(0.2, 0.8, 0.2, 1) 0.55s both; }
.lg-field + .lg-field { animation-delay: 0.63s; }
.lg-field label { display: block; padding: 0 0 6px; font-size: 13px; font-weight: 600; color: var(--lg-label); line-height: 1.2; }
.lg-input {
  display: flex;
  align-items: center;
  height: 48px;
  border: 1px solid var(--lg-line);
  border-radius: 13px;
  background: var(--lg-field);
  overflow: hidden;
  transition: border-color 0.15s, box-shadow 0.15s, background 0.15s;
}
.lg-input:hover { border-color: #b5c3d8; }
.lg-input:focus-within { border-color: var(--lg-primary); background: #fff; box-shadow: 0 0 0 4px rgba(43, 76, 126, 0.13); }
.lg-input::before {
  content: '';
  flex: 0 0 18px;
  width: 18px;
  height: 18px;
  margin-inline-start: 15px;
  background: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='%235B6880' stroke-width='2' stroke-linecap='round' stroke-linejoin='round'%3E%3Ccircle cx='12' cy='8' r='4'/%3E%3Cpath d='M4 21a8 8 0 0 1 16 0'/%3E%3C/svg%3E") center/18px 18px no-repeat;
}
.lg-input--password::before {
  background-image: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='%235B6880' stroke-width='2' stroke-linecap='round' stroke-linejoin='round'%3E%3Crect x='4' y='11' width='16' height='10' rx='2'/%3E%3Cpath d='M8 11V7a4 4 0 0 1 8 0v4'/%3E%3C/svg%3E");
}
.lg-input input {
  flex: 1 1 auto;
  min-width: 0;
  height: 46px;
  margin: 0;
  border: 0;
  outline: 0;
  font: inherit;
  font-size: 15px;
  color: var(--lg-ink);
  padding: 0 12px 0 11px;
  background: transparent;
}
.lg-input input::placeholder { color: #8e9ab0; }
.lg-input input:-webkit-autofill,
.lg-input input:-webkit-autofill:focus {
  -webkit-box-shadow: 0 0 0 100px var(--lg-field) inset;
  -webkit-text-fill-color: var(--lg-ink);
  caret-color: var(--lg-ink);
}
.lg-eye {
  flex: 0 0 auto;
  width: 44px;
  height: 46px;
  display: grid;
  place-items: center;
  border: 0;
  background: transparent;
  color: var(--lg-muted);
  cursor: pointer;
}
.lg-eye:hover { color: var(--lg-primary); }
.lg-eye:focus-visible { outline: 2px solid rgba(43, 76, 126, 0.4); outline-offset: -4px; border-radius: 10px; }
.lg-caps { margin: -6px 0 12px; font-size: 12.5px; font-weight: 600; color: #a5650a; }

.lg-row { display: flex; align-items: center; justify-content: space-between; gap: 12px; flex-wrap: wrap; }
.lg-forgot { color: var(--lg-primary); font-size: 13px; font-weight: 600; text-decoration: none; }
.lg-forgot:hover, .lg-forgot:focus-visible { text-decoration: underline; }
.lg-remember {
  display: flex;
  align-items: center;
  gap: 10px;
  margin: 2px 0 4px;
  font-size: 14px;
  font-weight: 500;
  color: var(--lg-label);
  cursor: pointer;
  animation: fmRise 0.6s cubic-bezier(0.2, 0.8, 0.2, 1) 0.71s both;
}
.lg-remember input {
  appearance: none;
  width: 38px;
  height: 22px;
  flex: 0 0 38px;
  margin: 0;
  border-radius: 99px;
  cursor: pointer;
  background: radial-gradient(circle at 11px 50%, #fff 0 7.5px, transparent 8.5px), #c9d2e0;
  transition: background 0.15s;
}
.lg-remember input:checked { background: radial-gradient(circle at 27px 50%, #fff 0 7.5px, transparent 8.5px), var(--lg-primary); }
.lg-remember input:focus-visible { outline: 3px solid rgba(43, 76, 126, 0.25); outline-offset: 2px; }

.lg-button {
  position: relative;
  overflow: hidden;
  width: 100%;
  height: 46px;
  margin: 20px 0 0;
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 10px;
  border: 0;
  border-radius: 13px;
  font: inherit;
  font-size: 15.5px;
  font-weight: 600;
  color: #fff;
  letter-spacing: 0.01em;
  cursor: pointer;
  background: #e87722;
  box-shadow: 0 12px 24px -10px rgba(232, 119, 34, 0.6), inset 0 1px 0 rgba(255, 255, 255, 0.25);
  transition: transform 0.15s, box-shadow 0.15s, filter 0.15s;
  animation: fmRise 0.6s cubic-bezier(0.2, 0.8, 0.2, 1) 0.8s both;
}
.lg-button::after {
  content: '';
  position: absolute;
  top: 0;
  bottom: 0;
  width: 60%;
  left: -80%;
  background: linear-gradient(100deg, transparent, rgba(255, 255, 255, 0.35), transparent);
  transform: skewX(-20deg);
  animation: clShine 5.5s 1.2s ease-in-out infinite;
}
@keyframes clShine { 0%, 70% { left: -80%; } 100% { left: 130%; } }
.lg-button:hover:not(:disabled) { transform: translateY(-1px); background: #d0661a; box-shadow: 0 16px 28px -10px rgba(232, 119, 34, 0.7); }
.lg-button:focus-visible { outline: 3px solid rgba(232, 119, 34, 0.35); outline-offset: 2px; }
.lg-button:disabled { cursor: progress; filter: saturate(0.8); }
.lg-button i { transition: transform 0.2s; }
.lg-button:hover i.pi-arrow-right { transform: translateX(3px); }
.lg-button:hover i.pi-arrow-left { transform: translateX(-3px); }


.lg-foot {
  position: fixed;
  bottom: 16px;
  inset-inline: 0;
  z-index: 2;
  text-align: center;
  font-size: 13px;
  color: rgba(255, 255, 255, 0.72);
}
.lg-foot b { font-weight: 600; color: #fff; }
.lg-foot .lg-foot-by { color: #f0b44c; }

/* the company (primary legal entity) next to the applications rail */
.lg-co {
  position: fixed;
  top: 22px;
  right: 490px;
  z-index: 3;
  display: flex;
  align-items: center;
  gap: 9px;
  padding: 6px 14px 6px 6px;
  border-radius: 12px;
  background: rgba(255, 255, 255, 0.94);
  box-shadow: 0 6px 18px -8px rgba(0, 0, 0, 0.45);
  animation: fmRise 0.7s cubic-bezier(0.2, 0.8, 0.2, 1) 0.2s both;
}
.lg-co-logo {
  display: grid;
  place-items: center;
  width: 32px;
  height: 32px;
  border-radius: 8px;
  border: 1px solid #cfd8e3;
  background: #fff;
  color: #b4560c;
  font-size: 13px;
  font-weight: 600;
  overflow: hidden;
}
.lg-co-logo img { width: 100%; height: 100%; object-fit: contain; }
.lg-co-name { font-size: 14px; font-weight: 600; color: #10223a; white-space: nowrap; }

@keyframes fmRise { from { opacity: 0; transform: translateY(12px); } to { opacity: 1; transform: none; } }

@media (max-height: 620px) { .lg-side { padding-top: 60px; } }
@media (max-width: 1100px) { .lg-co { right: 400px; } .fm-rail button { min-width: 64px; padding: 6px 8px 7px; } .fm-rail span { font-size: 11px; } }
@media (max-width: 900px) {
  .fm-stage iframe, .fm-rail { display: none; }
  .lg-co { right: auto; left: 16px; top: 12px; }
  .lg-foot { position: static; padding: 0 16px 16px; }
  .fm-stage { background: linear-gradient(180deg, #0d2a2e, #081c1f); }
  .lg-side { margin-inline-start: 0; justify-content: flex-start; padding: 56px 16px 40px; }
  .lg-card { padding: 24px 22px 22px; }
  .lg-mob {
    display: block;
    height: 52px;
    border-radius: 12px;
    margin-bottom: 20px;
    background: url('/login-scenes/capitra-logo.svg') 14px center/auto 28px no-repeat, linear-gradient(135deg, #0d2a2e, #134e4a);
  }
}
@media (prefers-reduced-motion: reduce) {
  .fm-stage iframe { transition: none; }
  .fm-rail button.on b { animation: none; width: 100%; }
  .lg-card, .lg-head > *, .lg-field, .lg-remember, .lg-button, .lg-button::after, .fm-rail, .lg-co { animation: none !important; }
}
</style>
