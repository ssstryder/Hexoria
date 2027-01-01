// The game on an emulated phone and tablet: the hint to turn it, the layout on its side, and real touches with one and two fingers.
//   node Tools/WebTest/phone.mjs [folder, default Build/WebSiteTest]
// An emulation shows the size and the touches, not the speed or the memory of a real phone.
import { devices } from 'playwright';
import { serve } from './serve.mjs';
import { launch, Player, run, expect, wait } from './player.mjs';

const site = await serve(process.argv[2] ?? new URL('../../Build/WebSiteTest', import.meta.url).pathname);
const browser = await launch('chromium');
const { defaultBrowserType, viewport, ...phone } = devices['Pixel 7'];
const upright = { width: 412, height: 839 }, sideways = { width: 863, height: 360 }; // what the browser's own bars leave
let p, fingers;

/** Several fingers that move together from one set of places to another. */
async function touch(from, to, steps = 1, hold = 30) {
  const send = (type, points) => fingers.send('Input.dispatchTouchEvent', { type, touchPoints: points.map(([x, y], id) => ({ x, y, id })) });
  await send('touchStart', from);
  await wait(hold);
  for (let i = 1; i <= steps; i++) {
    await send('touchMove', from.map(([x, y], n) => [x + (to[n][0] - x) * i / steps, y + (to[n][1] - y) * i / steps]));
    await wait(hold);
  }
  await send('touchEnd', []);
  await wait(80);
}
async function open(name, size, options) {
  const player = await Player.open(browser, name, site.url, { size, language: 'pt-PT', ...options });
  fingers = await player.context.newCDPSession(player.page);
  player.press = async (x, y) => { const at = await player.at(x, y); await touch([at], [at], 1, 70); };
  return player;
}
const hint = () => p.page.locator('#turn').isVisible();
const mine = r => r.running && !r.busy && r.seatToAct === r.seat;
async function place(kind) {
  const before = await p.until(r => mine(r) && r.spots.some(s => s.kind === kind), `places for a ${kind}`, 60);
  for (const spot of before.spots.filter(s => s.kind === kind && s.x > .25 && s.x < .7 && s.y > .2 && s.y < .65).slice(0, 6)) {
    await p.press(spot.x, spot.y);
    for (let i = 0; i < 10; i++) { await wait(100); if ((await p.look()).version > before.version) return; }
  }
  throw Error(`No touch placed a ${kind}.`);
}
const spread = r => { const xs = r.spots.map(s => s.x); return Math.max(...xs) - Math.min(...xs); };

await run('Phone', [
  ['held upright it asks to be turned, and can be told no', async () => {
    p = await open('phone', upright, phone);
    expect(await hint(), 'There is no hint.');
    await p.shoot('upright-hint');
    await p.page.setViewportSize(sideways);
    await wait(500);
    expect(!await hint(), 'The hint stays after turning.');
    await p.page.setViewportSize(upright);
    await wait(500);
    expect(await hint(), 'The hint does not come back.');
    await p.page.locator('#turn-close').tap();
    expect(!await hint(), 'The hint cannot be refused.');
    await wait(500);
    await p.shoot('upright-menu');
    await p.page.setViewportSize(sideways);
    await wait(800);
    await p.shoot('menu');
  }],
  ['a match starts with touches', async () => {
    await p.click('menu-solo');
    await wait(400);
    await p.shoot('setup');
    await p.click('start-match');
    await p.until(r => mine(r) && r.spots.length > 0, 'the first settlement', 60);
    await p.shoot('match');
  }],
  ['one finger moves the map, two bring it closer', async () => {
    const spot = r => [r.spots[0].x, r.spots[0].y];
    const before = await p.look(), [cx, cy] = await p.at(.45, .45);
    await touch([[cx, cy]], [[cx + 70, cy]], 8);
    await wait(900);
    const moved = await p.look();
    expect(moved.version === before.version, 'Dragging built something.');
    expect(Math.abs(spot(moved)[0] - spot(before)[0]) > .02, 'One finger did not move the map.');
    await touch([[cx - 30, cy], [cx + 30, cy]], [[cx - 95, cy], [cx + 95, cy]], 10);
    await wait(900);
    const near = await p.look();
    expect(near.version === before.version, 'Pinching built something.');
    expect(spread(near) > spread(moved) * 1.1, `Two fingers did not zoom: ${spread(moved).toFixed(2)} to ${spread(near).toFixed(2)}`);
    await touch([[cx - 95, cy], [cx + 95, cy]], [[cx - 30, cy], [cx + 30, cy]], 10);
    await wait(900);
    return `${spread(moved).toFixed(2)} to ${spread(near).toFixed(2)} of the width`;
  }],
  ['both starting settlements and roads, by touch', async () => {
    for (let i = 0; i < 2; i++) { await place('settlement'); await place('road'); }
  }],
  ['the dice and a full hand', async () => {
    // Somebody else may begin, and may offer a trade first.
    for (const end = Date.now() + 90000; ;) {
      const r = await p.look(), has = name => r.controls.some(c => c.name === name && c.enabled && c.reachable);
      if (has('roll-dice') && mine(r)) break;
      if (has('decline-offer')) { await wait(700); await p.click('decline-offer'); }
      expect(Date.now() < end, 'The own turn never came.');
      await wait(300);
    }
    await wait(700); // the buttons slide in
    await p.click('roll-dice');
    await p.until(r => r.phase !== 'Roll', 'the dice', 20);
    await wait(2500);
    await p.shoot('turn');
    await p.send('Instant', '1');
    await p.send('Auto', '0.05');
    await p.until(r => r.turn >= 20 || r.phase === 'Finished', 'turn 20', 90);
    await p.send('Auto', '');
    await p.send('Instant', '');
    await wait(2000);
    await p.shoot('later');
    return `turn ${(await p.look()).turn}`;
  }],
  ['the page itself never scrolls or zooms', async () => {
    const [scroll, scale] = await p.page.evaluate(() => [window.scrollX + window.scrollY, window.visualViewport.scale]);
    expect(scroll === 0 && scale === 1, `scrolled ${scroll}, scale ${scale}`);
  }],
  ['a tablet', async () => {
    const { defaultBrowserType: a, viewport: b, ...tablet } = devices['Galaxy Tab S4 landscape'];
    const errors = p.errors;
    await p.context.close();
    p = await open('tablet', { width: 1138, height: 640 }, tablet);
    p.errors.push(...errors);
    expect(!await hint(), 'A tablet is asked to turn.');
    await p.click('menu-solo');
    await p.click('start-match');
    await p.until(r => mine(r) && r.spots.length > 0, 'the first settlement', 60);
    await p.shoot('match');
  }],
  ['no errors in the console', async () => expect(p.errors.length === 0, [...new Set(p.errors)].slice(0, 8).join('\n'))]
], [p]);
await browser.close();
await site.close();
