// Chromium without Playwright, for the one thing Playwright hides from tests: it reports every tab as visible, always.
// Here a tab in the background really is hidden and slowed down. RawPage has the few parts of Playwright's Page that Player uses.
import { spawn } from 'node:child_process';
import { mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { chromium } from 'playwright';
import { wait } from './player.mjs';

const WEAKEST_TIMERS = '--enable-features=IntensiveWakeUpThrottling:grace_period_seconds/10'; // Chrome starts that after 5 minutes

export async function openChrome() {
  const folder = mkdtempSync(join(tmpdir(), 'hexoria-chrome-'));
  const process = spawn(chromium.executablePath(), ['--headless=new', '--mute-audio', '--remote-debugging-port=0', `--user-data-dir=${folder}`,
    '--no-first-run', '--no-default-browser-check', '--use-angle=metal', '--ignore-gpu-blocklist', '--window-size=1100,800', WEAKEST_TIMERS, 'about:blank'],
  { stdio: ['ignore', 'ignore', 'pipe'] });
  const address = await new Promise((found, failed) => {
    let said = '';
    process.stderr.on('data', data => { said += data; const at = /ws:\/\/\S+/.exec(said); if (at) found(at[0]); });
    process.on('exit', () => failed(Error(`Chromium did not start.\n${said}`)));
  });
  const socket = new WebSocket(address), answers = new Map(), pages = new Map();
  await new Promise(open => { socket.onopen = open; });
  let last = 0;
  const send = (method, params = {}, sessionId) => new Promise((done, failed) => {
    answers.set(++last, { done, failed, method });
    socket.send(JSON.stringify({ id: last, method, params, sessionId }));
  });
  socket.onmessage = ({ data }) => {
    const m = JSON.parse(data), waiting = answers.get(m.id);
    if (waiting) { answers.delete(m.id); m.error ? waiting.failed(Error(`${waiting.method}: ${m.error.message}`)) : waiting.done(m.result); }
    else pages.get(m.sessionId)?.heard(m.method, m.params);
  };
  const scripts = [];
  return {
    addInitScript: async script => { scripts.push(script); },
    async newPage() {
      const { targetId } = await send('Target.createTarget', { url: 'about:blank' });
      const { sessionId } = await send('Target.attachToTarget', { targetId, flatten: true });
      const page = new RawPage((method, params) => send(method, params, sessionId));
      pages.set(sessionId, page);
      for (const domain of ['Page', 'Runtime', 'Log', 'Network']) await page.send(`${domain}.enable`);
      for (const script of scripts) await page.addInitScript(script);
      page.bringToFront = () => send('Target.activateTarget', { targetId });
      page.close = () => send('Target.closeTarget', { targetId });
      return page;
    },
    async close() {
      const gone = new Promise(end => process.on('exit', end));
      await send('Browser.close').catch(() => {});
      await gone;
      await wait(300);
      rmSync(folder, { recursive: true, force: true }); // the profile made above
    }
  };
}

class RawPage {
  constructor(send) {
    this.send = send;
    this.listeners = {};
    this.point = { x: 0, y: 0 };
    const button = type => () => send('Input.dispatchMouseEvent', { type, ...this.point, button: 'left', buttons: type === 'mousePressed' ? 1 : 0, clickCount: 1 });
    this.mouse = {
      move: (x, y) => { this.point = { x, y }; return send('Input.dispatchMouseEvent', { type: 'mouseMoved', x, y }); },
      down: button('mousePressed'), up: button('mouseReleased')
    };
    const key = async (key, text, modifiers = 0, commands = []) => {
      const code = /[a-z]/i.test(key) ? `Key${key.toUpperCase()}` : key === ' ' ? 'Space' : '', windowsVirtualKeyCode = key.toUpperCase().charCodeAt(0);
      await send('Input.dispatchKeyEvent', { type: 'keyDown', key, code, windowsVirtualKeyCode, text, modifiers, commands });
      await send('Input.dispatchKeyEvent', { type: 'keyUp', key, code, windowsVirtualKeyCode, modifiers });
    };
    this.keyboard = {
      press: name => name.endsWith('+a') ? key('a', undefined, name.startsWith('Meta') ? 4 : 2, ['selectAll']) : key(name),
      type: async (text, { delay = 0 } = {}) => { for (const c of text) { await key(c, c); await wait(delay); } }
    };
  }

  on(event, listener) { (this.listeners[event] ??= []).push(listener); }
  tell(event, value) { for (const listener of this.listeners[event] ?? []) listener(value); }
  heard(method, p) {
    if (method === 'Runtime.consoleAPICalled') this.tell('console', { type: () => p.type, text: () => p.args.map(a => a.value ?? a.description).join(' ') });
    if (method === 'Log.entryAdded') this.tell('console', { type: () => p.entry.level, text: () => p.entry.text });
    if (method === 'Runtime.exceptionThrown') this.tell('pageerror', p.exceptionDetails.exception?.description ?? p.exceptionDetails.text);
    if (method === 'Page.javascriptDialogOpening') this.tell('dialog', { type: () => p.type, accept: () => this.send('Page.handleJavaScriptDialog', { accept: true }) });
  }

  addInitScript(script) { return this.send('Page.addScriptToEvaluateOnNewDocument', { source: `(${script})()` }); }
  goto(url) { return this.send('Page.navigate', { url }); }
  async reload() {
    await this.evaluate(() => { window.before = true; });
    await this.send('Page.reload');
    await this.waitForFunction(() => !window.before); // otherwise the old page would still answer
  }

  async evaluate(run, value) {
    const r = await this.send('Runtime.evaluate', { expression: `(${run})(${JSON.stringify(value) ?? ''})`, awaitPromise: true, returnByValue: true });
    if (r.exceptionDetails) throw Error(r.exceptionDetails.exception?.description ?? r.exceptionDetails.text);
    return r.result.value;
  }

  async waitForFunction(run, value, { timeout = 30000 } = {}) {
    for (const end = Date.now() + timeout; ; await wait(100)) {
      if (await this.evaluate(`v => Boolean((${run})(v))`, value).catch(() => false)) return; // the answer may be too large to send
      if (Date.now() > end) throw Error(`Nothing after ${timeout / 1000} s.`);
    }
  }

  textContent(selector) { return this.evaluate(s => document.querySelector(s)?.textContent, selector); }
  locator(selector) {
    return { boundingBox: () => this.evaluate(s => { const b = document.querySelector(s).getBoundingClientRect(); return { x: b.x, y: b.y, width: b.width, height: b.height }; }, selector) };
  }

  async screenshot({ path }) { writeFileSync(path, Buffer.from((await this.send('Page.captureScreenshot')).data, 'base64')); }
}
