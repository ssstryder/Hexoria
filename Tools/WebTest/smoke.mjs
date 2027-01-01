// Opens the published build, which has no probe, and looks for problems a player would meet in the first seconds.
//   node Tools/WebTest/smoke.mjs [chromium|webkit|firefox] [folder or address, default Build/WebSite]
import { join } from 'node:path';
import { serve } from './serve.mjs';
import { launch, shots, silence, wait } from './player.mjs';

const engine = process.argv[2] ?? 'chromium', target = process.argv[3] ?? new URL('../../Build/WebSite', import.meta.url).pathname;
const site = /^https?:/.test(target) ? { url: target, close() {} } : await serve(target);
const browser = await launch(engine);
const context = await browser.newContext({ viewport: { width: 1280, height: 760 }, locale: 'pt-PT' });
await silence(context);
const problems = [], sizes = [];
async function visit(name, url) {
  const page = await context.newPage();
  page.on('console', m => { if (m.type() === 'error' || m.type() === 'warning') problems.push(`${name} ${m.type()}: ${m.text().slice(0, 400)}`); });
  page.on('pageerror', e => problems.push(`${name} page: ${e.stack ?? e}`));
  page.on('requestfailed', r => problems.push(`${name} failed: ${r.url()} ${r.failure()?.errorText}`));
  page.on('response', r => { if (r.status() >= 400) problems.push(`${name} ${r.status()}: ${r.url()}`); });
  const at = Date.now();
  await page.goto(url);
  await page.screenshot({ path: join(shots, `smoke-${engine}-${name}-loading.png`) });
  await page.waitForFunction(() => document.getElementById('welcome').hidden || !document.getElementById('issue').hidden, null, { timeout: 90000 });
  const issue = await page.evaluate(() => document.getElementById('issue').hidden ? '' : document.getElementById('issue').textContent);
  const seconds = (Date.now() - at) / 1000;
  await wait(4000);
  await page.screenshot({ path: join(shots, `smoke-${engine}-${name}.png`) });
  const fromCache = await page.evaluate(() => performance.getEntriesByType('resource').filter(e => e.name.includes('/Build/')).map(e => e.transferSize === 0));
  console.log(`${engine} ${name}: ${issue || 'opened'} in ${seconds.toFixed(1)} s, ${fromCache.filter(Boolean).length} of ${fromCache.length} files from the cache`);
  if (issue) process.exitCode = 1;
  await page.close();
}
await visit('first', site.url);
await visit('again', `${site.url}#room=ABC123`);
console.log([...new Set(problems)].join('\n') || 'no warnings or errors');
await browser.close();
await site.close();
