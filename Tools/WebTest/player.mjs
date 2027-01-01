// One player in a real browser. Everything is done with the mouse and the keyboard, as a person would; the probe inside the
// test build (WebProbe.cs) is only asked where things are on the canvas and what the match looks like.
import { mkdir } from 'node:fs/promises';
import { join } from 'node:path';
import * as playwright from 'playwright';

export const wait = ms => new Promise(done => setTimeout(done, ms));
export const shots = new URL('../../Build/Reports/web/', import.meta.url).pathname;

const ARGUMENTS = {
  // The real graphics chip also without a window, and no sound.
  chromium: ['--mute-audio', '--use-angle=metal', '--enable-gpu', '--ignore-gpu-blocklist', '--autoplay-policy=user-gesture-required'],
  webkit: [], firefox: []
};

/**
 * Tests make no sound on the computer they run on. Only Chromium has an option for that, so every page also sends its sound
 * to a silent output. The game still loads and plays it, which keeps that part tested.
 */
export const silence = context => context.addInitScript(() => {
  const connect = AudioNode.prototype.connect, silent = new WeakMap();
  AudioNode.prototype.connect = function (target, ...rest) {
    if (!(target instanceof AudioDestinationNode)) return connect.call(this, target, ...rest);
    let mute = silent.get(target);
    if (!mute) {
      mute = target.context.createGain();
      mute.gain.value = 0;
      connect.call(mute, target);
      silent.set(target, mute);
    }
    connect.call(this, mute, ...rest);
    return target;
  };
  const play = HTMLMediaElement.prototype.play;
  HTMLMediaElement.prototype.play = function () { this.muted = true; this.volume = 0; return play.call(this); };
});

export async function launch(engine = 'chromium', options = {}) {
  await mkdir(shots, { recursive: true });
  return playwright[engine].launch({ headless: true, args: ARGUMENTS[engine], firefoxUserPrefs: { 'media.volume_scale': '0.0' }, ...options });
}

export class Player {
  constructor(name, page, context) { Object.assign(this, { name, page, context, errors: [], log: [] }); }

  /** A browser context has its own storage, like another person's browser. */
  static async open(browser, name, url, { size = { width: 1280, height: 760 }, language = 'en-GB', ...options } = {}) {
    const context = await browser.newContext({ viewport: size, locale: language, ...options });
    await silence(context);
    return Player.enter(context, name, url);
  }

  static async enter(context, name, url) {
    const page = await context.newPage(), player = new Player(name, page, context);
    page.on('console', message => {
      const line = `${message.type()}: ${message.text()}`;
      player.log.push(line);
      if (message.type() === 'error') player.errors.push(line);
    });
    page.on('pageerror', error => { player.errors.push(`page: ${error.stack ?? error}`); });
    page.on('crash', () => player.errors.push('page crashed'));
    page.on('requestfailed', request => player.log.push(`failed: ${request.url()} ${request.failure()?.errorText}`));
    await page.addInitScript(() => {
      // The loader declares createUnityInstance. This runs between that and the page's own use of it.
      document.addEventListener('load', event => {
        const create = window.createUnityInstance;
        if (event.target.tagName !== 'SCRIPT' || !create || create.watched) return;
        window.createUnityInstance = async (...values) => window.hexoriaInstance = await create(...values);
        window.createUnityInstance.watched = true;
      }, true);
      const Native = window.WebSocket;
      window.hexoriaSockets = [];
      window.WebSocket = class extends Native { constructor(...values) { super(...values); window.hexoriaSockets.push(this); } };
    });
    page.on('dialog', dialog => { player.asked = dialog.type(); dialog.accept().catch(() => {}); });
    await player.load(() => page.goto(url));
    return player;
  }

  async load(start) {
    const started = Date.now();
    await start();
    await this.page.waitForFunction(() => window.hexoriaInstance || !document.getElementById('issue')?.hidden, null, { timeout: 60000 });
    this.loadSeconds = (Date.now() - started) / 1000;
    if (!await this.page.evaluate(() => !!window.hexoriaInstance)) throw Error(`${this.name}: ${await this.page.textContent('#issue')}\n${this.errors.join('\n')}`);
    await this.until(r => r.page === 'Main' || r.status !== 'Offline' || r.controls.length > 0, 'the first menu');
  }

  reload() { return this.load(() => this.page.reload()); }

  async send(method, value = '') { await this.page.evaluate(([m, v]) => window.hexoriaInstance.SendMessage('HexoriaProbe', m, v), [method, String(value)]); }

  async look() {
    // Right after loading, the game runs but its first scene, and with it the probe, may not be there yet.
    for (const end = Date.now() + 20000; ; await wait(100)) {
      const answer = await this.page.evaluate(() => {
        window.hexoriaProbe = null;
        window.hexoriaInstance.SendMessage('HexoriaProbe', 'Look');
        return window.hexoriaProbe;
      });
      if (answer) return JSON.parse(answer);
      if (Date.now() > end) throw Error(`${this.name}: the game does not answer.\n${this.log.slice(-8).join('\n')}`);
    }
  }

  /** Looks until something is true and returns what was seen then. */
  async until(check, what, seconds = 30) {
    const end = Date.now() + seconds * 1000;
    let report;
    for (;;) {
      report = await this.look();
      if (check(report)) return report;
      if (Date.now() > end) {
        await this.shoot('stuck');
        const { controls, labels, spots, ...rest } = report;
        throw Error(`${this.name} waited ${seconds} s for ${what}.\n${JSON.stringify(rest)}\ncontrols: ${controls.map(c => c.name + (c.enabled ? '' : '(off)')).join(' ')}\nlabels: ${labels.slice(0, 40).join(' | ')}\n${this.errors.slice(-5).join('\n')}`);
      }
      await wait(120);
    }
  }

  async at(x, y) {
    const box = await this.page.locator('#unity-canvas').boundingBox();
    return [box.x + x * box.width, box.y + y * box.height];
  }

  /** Presses for a moment: a click between two frames could be missed. */
  async press(x, y) {
    await this.page.mouse.move(...await this.at(x, y));
    await wait(60);
    await this.page.mouse.down();
    await wait(60);
    await this.page.mouse.up();
    await wait(60);
  }

  async click(name, seconds = 20) {
    const report = await this.until(r => r.controls.some(c => c.name === name && c.enabled && c.reachable), `the button ${name}`, seconds);
    const c = report.controls.find(c => c.name === name && c.enabled && c.reachable);
    await this.press(c.x, c.y);
  }

  async write(field, text) {
    await this.click(field);
    await this.until(r => r.controls.some(c => c.name === field && c.focused), `the keyboard in ${field}`);
    await this.page.keyboard.press(process.platform === 'darwin' ? 'Meta+a' : 'Control+a');
    await wait(60);
    await this.page.keyboard.type(text, { delay: 50 });
    await wait(120);
    return (await this.look()).controls.find(c => c.name === field)?.value;
  }

  async shoot(shot) {
    const path = join(shots, `${this.name}-${shot}.png`);
    await this.page.screenshot({ path });
    return path;
  }
}

/** Runs named steps in order, says how each went and ends the process with the right status. */
export async function run(title, steps, players = []) {
  const started = Date.now();
  let failed = 0;
  for (const [name, step] of steps) {
    const at = Date.now();
    try {
      const note = await step();
      console.log(`ok    ${name}${note ? ': ' + note : ''} (${((Date.now() - at) / 1000).toFixed(1)} s)`);
    } catch (error) {
      failed++;
      console.log(`FAIL  ${name} (${((Date.now() - at) / 1000).toFixed(1)} s)\n${String(error.stack ?? error).split('\n').slice(0, 12).join('\n')}`);
      if (error.fatal !== false) break;
    }
  }
  for (const p of players) if (p?.errors.length) console.log(`errors of ${p.name}:\n  ${[...new Set(p.errors)].slice(0, 12).join('\n  ')}`);
  console.log(`${title}: ${failed ? 'FAILED' : 'passed'} in ${((Date.now() - started) / 1000).toFixed(0)} s`);
  process.exitCode = failed ? 1 : 0;
}

export function expect(condition, message) { if (!condition) throw Error(message); }
