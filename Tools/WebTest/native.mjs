// The Mac app and browsers at one table, over the real Unity Relay. Build the app first:
//   Tools/unity.sh run Hexoria.Editor.HexoriaBuild.MacDevelopment
//   node Tools/WebTest/native.mjs [chromium|webkit|firefox] [folder, default Build/WebSiteTest] [app, default Build/Dev/Hexoria.app]
import { spawn } from 'node:child_process';
import { existsSync, mkdtempSync, readFileSync, readdirSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { serve } from './serve.mjs';
import { launch, run, expect, wait } from './player.mjs';
import { compare, createRoom, inMatch, joinByLink, open, playUntil } from './table.mjs';

const root = new URL('../../', import.meta.url).pathname;
const engine = process.argv[2] ?? 'chromium';
const site = await serve(process.argv[3] ?? join(root, 'Build/WebSiteTest'));
const program = join(process.argv[4] ?? join(root, 'Build/Dev/Hexoria.app'), 'Contents/MacOS');
const folder = mkdtempSync(join(tmpdir(), 'hexoria-native-'));
const browser = await launch(engine);
const all = [], apps = [];
let ana, eva;

/** Without a window and without sound. Its log says what it sees. */
function app(name, ...options) {
  const log = join(folder, `${name}.log`);
  apps.push(spawn(join(program, readdirSync(program)[0]), ['-batchmode', '-nographics', '-logFile', log, '-hexoriaProfile', `${name}-${process.pid}`,
    '-hexoriaPlayers', '3', ...options], { stdio: 'ignore' }));
  return () => existsSync(log) ? readFileSync(log, 'utf8') : '';
}
async function until(check, what, seconds) {
  for (const end = Date.now() + seconds * 1000; ; await wait(200)) {
    const found = await check();
    if (found) return found;
    expect(Date.now() < end, `No ${what} after ${seconds} s.`);
  }
}
async function ready() {
  for (const p of all) await p.until(r => r.members.length === 3, 'three members', 40);
  for (const p of all) await p.click('ready');
}

await run(`Mac app and ${engine}`, [
  ['the app joins a room made in the browser', async () => {
    all.push(ana = await open(browser, 'mix-ana', site.url), eva = await open(browser, 'mix-eva', site.url, { language: 'pt-PT' }));
    const code = await createRoom(ana, 'Ana');
    await eva.load(() => eva.page.goto('about:blank').then(() => eva.page.goto(`${site.url}#room=${code}`)));
    await joinByLink(eva, 'Eva', code);
    writeFileSync(join(folder, 'web-room.txt'), code);
    ana.app = app('guest', '-hexoriaOnline', 'join', '-hexoriaRelayFile', join(folder, 'web-room.txt'));
    await ready();
    await ana.click('start-online');
    await Promise.all(all.map(p => p.until(inMatch, 'the match', 45)));
  }],
  ['they play to a result that all three agree on', async () => {
    const r = await playUntil(all, x => x.phase === 'Finished', 'a winner', 240, 0.03);
    await compare(all);
    const said = await until(() => /ONLINE finished: version (\d+), winner (\d+), points ([\d,]+), seat (\d)/.exec(ana.app()), 'result of the app', 20);
    expect(+said[1] === r.version && +said[2] === r.winner, `The app saw ${said[0]}, the browser version ${r.version}, winner ${r.winner}`);
    return `turn ${r.turn}, ${r.seats.map(s => `${s.name.slice(0, 8)} ${s.points}`).join(', ')}`;
  }],
  ['the browsers join a room made in the app', async () => {
    for (const p of all) await p.load(() => p.page.goto('about:blank').then(() => p.page.goto(site.url)));
    const file = join(folder, 'app-room.txt');
    ana.app = app('host', '-hexoriaOnline', 'host', '-hexoriaMigration', 'leave', '-hexoriaRelayFile', file);
    const code = await until(() => existsSync(file) && readFileSync(file, 'utf8'), 'room', 40);
    for (const p of all) {
      await p.load(() => p.page.goto('about:blank').then(() => p.page.goto(`${site.url}#room=${code}`)));
      await joinByLink(p, p === ana ? 'Ana' : 'Eva', code);
    }
    await ready();
    await Promise.all(all.map(p => p.until(inMatch, 'the match', 45)));
  }],
  ['the app leaves and a browser takes over its match', async () => {
    for (const p of all) { await p.send('Instant', '1'); await p.send('Auto', 0.3); }
    await until(async () => (await Promise.all(all.map(p => p.look()))).some(r => inMatch(r) && r.host), 'browser as host', 90);
    for (const p of all) await p.send('Auto', '');
    const before = (await ana.look()).turn;
    const r = await playUntil(all, x => x.turn >= before + 3, 'three more turns', 60);
    await compare(all);
    return `turn ${r.turn}`;
  }]
], all);
for (const a of apps) a.kill(); // only the copies started here
await browser.close();
await site.close();
console.log(`Logs of the app: ${folder}`);
