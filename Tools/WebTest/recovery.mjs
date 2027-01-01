// What happens when players disappear: a guest reloads, the host leaves, the host's page closes, and an old host comes back.
// Over the real Unity Relay, like rooms.mjs.
//   node Tools/WebTest/recovery.mjs [chromium|webkit|firefox] [folder, default Build/WebSiteTest]
import { serve } from './serve.mjs';
import { launch, run, expect, wait } from './player.mjs';
import { compare, createRoom, hand, inMatch, joinByLink, open, playUntil, start } from './table.mjs';

const engine = process.argv[2] ?? 'chromium';
const site = await serve(process.argv[3] ?? new URL('../../Build/WebSiteTest', import.meta.url).pathname);
const browser = await launch(engine);
const all = [];
let ana, ben, eva, code;
const since = at => `${((Date.now() - at) / 1000).toFixed(1)} s`;
const names = r => r.seats.map(s => s.name).join();

async function refuseStranger() {
  const stranger = await open(browser, 'rec-stranger', `${site.url}#room=${code}`);
  await stranger.click('join-code');
  const r = await stranger.until(x => x.message.length > 0, 'an answer');
  expect(r.message === 'This match has already started.', r.message);
  await stranger.context.close();
}

await run(`Recovery in ${engine}`, [
  ['three players reach turn 5', async () => {
    all.push(ana = await open(browser, 'rec-ana', site.url));
    code = await createRoom(ana, 'Ana');
    all.push(ben = await open(browser, 'rec-ben', `${site.url}#room=${code}`), eva = await open(browser, 'rec-eva', `${site.url}#room=${code}`));
    await joinByLink(ben, 'Bento', code);
    await joinByLink(eva, 'Eva', code);
    await start(all);
    await playUntil(all, r => r.turn >= 5, 'turn 5');
    await compare(all);
  }],
  ['in a room the address of the page is the invitation', async () => {
    for (const p of all) expect(p.page.url() === `${site.url}#room=${code}`, `${p.name} is at ${p.page.url()}`);
  }],
  ['a stranger hears that the match has started', refuseStranger],
  ['a guest reloads the page and sits down again by itself', async () => {
    const before = hand(await ben.look()), at = Date.now();
    await ben.reload();
    await ben.until(inMatch, 'the same match', 60);
    expect(hand(await ben.look()) === before, `Another hand: ${before} became ${hand(await ben.look())}`);
    await compare(all);
    return since(at);
  }],
  ['the browser asks before it closes a match', async () => {
    const asks = await ana.page.evaluate(() => !window.dispatchEvent(new Event('beforeunload', { cancelable: true })));
    expect(asks, 'Nothing would stop an accidental close.');
  }],
  ['the host closes the page: another player takes over', async () => {
    const before = await ben.look(), at = Date.now();
    await ana.page.goto('about:blank');
    await Promise.race([ben, eva].map(p => p.until(r => inMatch(r) && r.host, 'a new host', 200)));
    const took = since(at);
    const [r] = await compare([ben, eva], 60);
    expect(r.version >= before.version && names(r) === names(before), 'Not the same match.');
    return took;
  }],
  ['the new host seals the match with a key of its own', async () => {
    for (const end = Date.now() + 20000; ![ben, eva].some(p => p.log.some(l => l.includes('ONLINE new recovery key'))); await wait(200))
      expect(Date.now() < end, 'The key of the host before is still in use.');
  }],
  ['the match goes on', async () => {
    const turn = (await ben.look()).turn;
    await playUntil([ben, eva], r => r.turn >= turn + 2, 'two more turns', 150);
    await compare([ben, eva]);
  }],
  ['a stranger still cannot enter', refuseStranger],
  ['the old host opens the page again and is back in the seat', async () => {
    const at = Date.now();
    await ana.load(() => ana.page.goto(`${site.url}#room=${code}`));
    const r = await ana.until(inMatch, 'the match', 60);
    expect(!r.host && r.seats[r.seat].name === 'Ana', `Seat ${r.seat}, host ${r.host}`);
    await compare(all);
    return since(at);
  }],
  ['the new host leaves with the button and the next one takes over', async () => {
    const reports = await Promise.all(all.map(p => p.look()));
    const host = all[reports.findIndex(r => r.host)], rest = all.filter(p => p !== host);
    const at = Date.now();
    await host.click('open-pause');
    await host.click('menu-leave');
    await host.shoot('leave');
    await host.click('confirm-leave');
    await host.until(r => r.status === 'Offline', 'being outside', 30);
    for (const end = Date.now() + 60000; ;) {
      if ((await Promise.all(rest.map(p => p.look()))).some(r => inMatch(r) && r.host)) break;
      expect(Date.now() < end, 'Nobody took over within a minute.');
      await wait(200);
    }
    const took = since(at);
    await compare(rest, 60);
    for (const p of rest) await p.until(inMatch, 'being connected again', 45);
    return `${took}, everybody back after ${since(at)}`;
  }],
  ['turns of the player who left go on without them', async () => {
    const reports = await Promise.all(all.map(p => p.look()));
    const rest = all.filter((p, i) => inMatch(reports[i]));
    expect(rest.length === 2, `${rest.length} players are left.`);
    // The game waits 1.5 s before each step it takes for somebody, so this is slow on purpose. rooms.mjs plays to the end.
    const r = await playUntil(rest, x => x.turn >= reports.find(inMatch).turn + 7, 'two more rounds', 90, 0.03);
    await compare(rest);
    return `turn ${r.turn}`;
  }]
], all);
await browser.close();
await site.close();
