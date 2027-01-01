// Three players in three separate browsers, over the real Unity Relay. It needs the internet and uses a little of the free quota.
//   node Tools/WebTest/rooms.mjs [chromium|webkit|firefox] [folder, default Build/WebSiteTest]
import { serve } from './serve.mjs';
import { launch, run, expect, wait } from './player.mjs';
import { compare, createRoom, hand, inMatch, joinByCode, joinByLink, open, playUntil, start } from './table.mjs';

const engine = process.argv[2] ?? 'chromium';
const site = await serve(process.argv[3] ?? new URL('../../Build/WebSiteTest', import.meta.url).pathname);
const browser = await launch(engine);
const players = [];
let host, ben, eva, code, link;

await run(`Rooms in ${engine}`, [
  ['the host creates a private room', async () => {
    host = await open(browser, 'host', site.url, engine === 'chromium' ? { permissions: ['clipboard-read', 'clipboard-write'] } : {});
    players.push(host);
    code = await createRoom(host, 'Ana');
    await host.shoot('room');
    return code;
  }],
  ['the invitation link is copied', async () => {
    await host.click('copy-room-link');
    await wait(400);
    link = engine === 'chromium' ? await host.page.evaluate(() => navigator.clipboard.readText()) : `${site.url}#room=${code}`;
    expect(link === `${site.url}#room=${code}`, `The clipboard holds ${link}`);
    return link;
  }],
  ['a friend opens the link, chooses a name and enters', async () => {
    ben = await open(browser, 'ben', link, { language: 'pt-PT' });
    players.push(ben);
    await ben.shoot('invited');
    await joinByLink(ben, 'Bento', code);
    const r = await ben.look();
    expect(r.language === 'pt', `The game speaks ${r.language}.`);
  }],
  ['another friend types the code', async () => {
    eva = await open(browser, 'eva', site.url);
    players.push(eva);
    await joinByCode(eva, 'Eva', code);
  }],
  ['everybody is ready and the match starts', async () => {
    const reports = await start(players);
    expect(new Set(reports.map(r => r.seat)).size === 3, 'Two players have the same seat.');
    await compare(players);
  }],
  ['settlements and roads by hand, seen by everybody', async () => {
    for (let i = 0; i < 2; i++) {
      const [{ current }] = await compare(players);
      const reports = await Promise.all(players.map(p => p.look()));
      const p = players[reports.findIndex(r => r.seat === current)];
      for (const kind of ['settlement', 'road']) {
        const before = await p.until(r => !r.busy && r.spots.some(s => s.kind === kind), `places for a ${kind}`);
        let placed = false;
        for (const s of before.spots.filter(s => s.kind === kind && s.x > .25 && s.x < .7 && s.y > .2 && s.y < .7).slice(0, 5)) {
          await p.press(s.x, s.y);
          for (let n = 0; n < 15 && !placed; n++) { await wait(100); placed = (await p.look()).version > before.version; }
          if (placed) break;
        }
        expect(placed, `No click placed a ${kind}.`);
      }
      await compare(players);
    }
  }],
  ['trades, cards and the raider up to turn 16, in step', async () => {
    await playUntil(players, r => r.turn >= 16, 'turn 16');
    const [r] = await compare(players);
    for (const p of players) await p.shoot('turn');
    return `version ${r.version}, turn ${r.turn}`;
  }],
  ['a guest loses the connection and returns to the same seat', async () => {
    const before = await ben.look();
    await ben.page.evaluate(() => window.hexoriaSockets.forEach(s => s.close()));
    await ben.until(r => r.status === 'Reconnecting', 'noticing it', 20);
    await ben.shoot('reconnecting');
    const at = Date.now();
    const after = await ben.until(inMatch, 'the match again', 60);
    expect(after.seat === before.seat, 'Another seat.');
    ben.errors = ben.errors.filter(e => !/Relay server|Transport failure|wire\.unity3d\.com/.test(e)); // what Unity says about the cut above
    await compare(players);
    return `${((Date.now() - at) / 1000).toFixed(1)} s`;
  }],
  ['plays on to a winner that everybody sees', async () => {
    const r = await playUntil(players, x => x.phase === 'Finished', 'a winner', 600, 0.03);
    await compare(players);
    for (const p of players) await p.shoot('victory');
    return `turn ${r.turn}, ${r.seats.map(s => `${s.name} ${s.points}`).join(', ')}`;
  }],
  ['back to the room and out', async () => {
    await host.click('return-to-room');
    for (const p of players) await p.until(r => r.status === 'InRoom', 'the room');
    await ben.click('leave-room');
    await host.until(r => r.members.length === 2, 'two members');
    await host.click('leave-room');
    await eva.until(r => r.status === 'Offline', 'the end of the room');
    return (await eva.look()).message;
  }],
  ['no errors in the consoles', async () => expect(players.every(p => p.errors.length === 0), players.flatMap(p => p.errors.map(e => `${p.name} ${e}`)).slice(0, 10).join('\n'))]
], players);
await browser.close();
await site.close();
