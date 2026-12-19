// قيادة تطبيق MAUI (WebView2) عبر CDP والتقاط لقطات لكل خطوة في المسار:
// شاشة تسجيل الدخول → الرئيسية → الأصناف → شاشة إضافة صنف جديد
import { createRequire } from 'node:module'
import { mkdirSync, existsSync } from 'node:fs'
import { join, resolve } from 'node:path'

const require = createRequire(join(process.cwd(), 'node_modules', 'x.js'))
const { chromium } = require(
  process.env.PATCHRIGHT_PATH || 'patchright',
)

const OUT = resolve(process.argv[2] || 'tools/capture/raw')
const CDP = 'http://127.0.0.1:9222'
mkdirSync(OUT, { recursive: true })

const browser = await chromium.connectOverCDP(CDP)
const context = browser.contexts()[0]
let page = context.pages().find((p) => !p.isClosed()) || (await context.newPage())

const shot = async (name) => {
  await page.waitForTimeout(600)
  const file = join(OUT, name + '.png')
  await page.screenshot({ path: file })
  console.log('shot  ' + file)
  return file
}

const log = (...a) => console.log(...a)

// 1) شاشة البداية (بطاقة تسجيل الدخول مطلوب)
log('url', page.url())
await shot('01-start-login-required')

// 2) الضغط على زر «دخول» للوصول لشاشة تسجيل الدخول
await page.getByRole('button', { name: /^دخول$/ }).first().click()
await page.waitForTimeout(1500)
log('login url', page.url())
await shot('02-login-form')

// 3) إدخال بيانات الدخول
const captureUser = process.env.CLEVER_CAPTURE_USER;
const capturePassword = process.env.CLEVER_CAPTURE_PASSWORD;
if (!captureUser || !capturePassword) {
  throw new Error('عيّن CLEVER_CAPTURE_USER و CLEVER_CAPTURE_PASSWORD قبل تشغيل سكربت اللقطات.');
}
await page.locator('input[placeholder="admin"]').first().fill(captureUser)
await page.locator('input[type=password]').first().fill(capturePassword)
await shot('03-login-filled')

// 4) الضغط على زر دخول
await page.getByRole('button', { name: /دخول/ }).first().click()
await page.waitForLoadState('networkidle').catch(() => {})
await page.waitForTimeout(3000)
log('after login url', page.url())
await shot('04-home')

// 4) الانتقال إلى شاشة الأصناف من القائمة الجانبية
const itemsLink = page.getByRole('link', { name: /الأصناف/ }).first()
if (await itemsLink.count()) {
  await itemsLink.click()
  await page.waitForTimeout(2500)
} else {
  log('WARN: nav link not found, navigating directly')
  await page.evaluate(() => {
    const a = [...document.querySelectorAll('a')].find((x) =>
      (x.getAttribute('href') || '').includes('items'),
    )
    a && a.click()
  })
  await page.waitForTimeout(2500)
}
log('items url', page.url())
await shot('05-items')

// 5) زر «مضافة» للانتقال لشاشة إضافة صنف جديد
await page.evaluate(() => {
  const a = [...document.querySelectorAll('a')].find((x) =>
    (x.getAttribute('href') || '').endsWith('items/new'),
  )
  a && a.click()
})
await page.waitForTimeout(3000)
log('itemnew url', page.url())
await shot('06-item-new')

// 6) تعبئة أول خانة في نموذج إضافة الصنف لإظهار الشاشة действиية
const code = page.locator('#item-code')
if (await code.count()) {
  await code.fill('1001')
  await page.locator('#item-name').fill('شامبو للشعر 400مل')
  await page.locator('#sell-price').fill('85.00')
  await page.locator('#purchase-cost').fill('55.00')
}
await shot('07-item-new-filled')

// قراءة عنوان الصفحة للتأكد
log('title', await page.title())
log('bodyChars', (await page.evaluate(() => document.body.innerText.length)))
log('DONE')
process.exit(0)
