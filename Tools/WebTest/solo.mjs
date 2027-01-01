// A match against the computer in a real browser: loading, languages, menus, camera, building by hand, and then on to the end.
//   node Tools/WebTest/solo.mjs [chromium|webkit|firefox] [folder, default Build/WebSiteTest]
import { serve } from './serve.mjs';
import { launch, Player, run, expect, wait } from './player.mjs';

const engine = process.argv[2] ?? 'chromium';
const site = await serve(process.argv[3] ?? new URL('../../Build/WebSiteTest', import.meta.url).pathname);
const browser = await launch(engine);
let p;

/** The seat's own turn, with nothing in front of the board. */
const mine = r => r.running && !r.busy && r.seatToAct === r.seat;
/** Clicks the first legal place that the match then really changes. Some may lie under a panel. */
async function place(kind) {
  const before = await p.until(r => mine(r) && r.spots.some(s => s.kind === kind), `places for a ${kind}`, 60);
  const spots = before.spots.filter(s => s.kind === kind && s.x > .25 && s.x < .7 && s.y > .2 && s.y < .7);
  for (const spot of spots.slice(0, 6)) {
    await p.press(spot.x, spot.y);
    for (let i = 0; i < 10; i++) { await wait(100); if ((await p.look()).version > before.version) return spot; }
  }
  throw Error(`No click placed a ${kind}.`);
}

await run(`Solo in ${engine}`, [
  ['loads and opens the menu', async () => {
    p = await Player.open(browser, `solo-${engine}`, site.url);
    const r = await p.look();
    expect(r.page === 'Main', `The page is ${r.page}.`);
    await wait(1500);
    await p.shoot('menu');
    return `${p.loadSeconds.toFixed(1)} s`;
  }],
  ['rules and settings open and close', async () => {
    await p.click('menu-help');
    await p.until(r => r.page === 'Help', 'the rules');
    await p.click('menu-back');
    await p.click('menu-settings');
    await p.until(r => r.page === 'Settings', 'the settings');
    await p.shoot('settings');
    await p.click('menu-back');
    await p.until(r => r.page === 'Main', 'the menu');
  }],
  ['a name can be typed', async () => {
    await p.click('menu-solo');
    const typed = await p.write('player-name-0', 'Ana Sousa');
    expect(typed === 'Ana Sousa', `The field holds "${typed}".`);
  }],
  ['starts against two computers', async () => {
    await p.click('opponents-2');
    await p.click('difficulty-Hard');
    await wait(300);
    await p.click('start-match');
    const r = await p.until(x => x.running && !x.busy, 'the match', 30);
    expect(r.seats.length === 3 && r.seats[0].name === 'Ana Sousa', JSON.stringify(r.seats.map(s => s.name)));
    await p.shoot('match');
  }],
  ['the camera moves, turns and zooms', async () => {
    const spot = async () => { const s = (await p.look()).spots[0]; return s && [s.x, s.y]; };
    await p.until(r => mine(r) && r.spots.length > 0, 'the first settlement', 60);
    const before = await spot();
    await p.page.mouse.move(...await p.at(.4, .4));
    await p.page.mouse.wheel(0, -600);
    await wait(900);
    const zoomed = await spot();
    expect(Math.hypot(before[0] - zoomed[0], before[1] - zoomed[1]) > .005, 'The wheel did nothing.');
    await p.page.mouse.down();
    for (let i = 1; i <= 8; i++) { await p.page.mouse.move(...await p.at(.4 + i * .012, .4)); await wait(30); }
    await p.page.mouse.up();
    await wait(900);
    const moved = await spot();
    expect(Math.hypot(moved[0] - zoomed[0], moved[1] - zoomed[1]) > .01, 'Dragging did nothing.');
    await p.page.keyboard.press('r', { delay: 80 });
    await wait(1500);
    const back = await spot();
    expect(Math.hypot(back[0] - before[0], back[1] - before[1]) < .02, 'R did not bring the camera back.');
  }],
  ['both starting settlements and roads, placed by hand', async () => {
    for (let i = 0; i < 2; i++) { await place('settlement'); await place('road'); }
  }],
  ['rolls and ends a turn by hand', async () => {
    await p.click('roll-dice', 60);
    await p.until(r => r.phase !== 'Roll', 'the dice', 20);
    await p.shoot('rolled');
    const r = await p.until(x => !x.busy && (x.phase === 'Main' || x.phase === 'MoveRaider' || x.phase === 'Discard'), 'the result');
    return r.phase;
  }],
  ['frame rate', async () => {
    await p.look();
    await wait(5000);
    const r = await p.look();
    return `${(r.frames / 5).toFixed(0)} a second, longest ${(r.longestFrame * 1000).toFixed(0)} ms, ${(r.memory / 1048576).toFixed(0)} MB in Unity`;
  }],
  ['plays on to a winner', async () => {
    await p.send('Instant', '1');
    await p.send('Auto', '0.01');
    const r = await p.until(x => x.phase === 'Finished', 'a winner', 420);
    await p.send('Auto', '');
    await wait(800);
    await p.shoot('victory');
    return `turn ${r.turn}, ${r.seats.map(s => `${s.name} ${s.points}`).join(', ')}`;
  }],
  ['back to the map and to the menu', async () => {
    await p.click('leave-finished');
    await p.until(r => !r.running, 'the map');
  }],
  ['no errors in the console', async () => expect(p.errors.length === 0, [...new Set(p.errors)].slice(0, 8).join('\n'))]
], [p]);
await browser.close();
await site.close();
