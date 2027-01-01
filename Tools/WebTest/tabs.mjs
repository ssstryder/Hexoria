// Two tabs of one browser: they must count as two players, and a host in a hidden tab must go on serving the others.
// Uses Chromium directly (chrome.mjs), because only there a hidden tab is really hidden. Over the real Unity Relay.
//   node Tools/WebTest/tabs.mjs [folder, default Build/WebSiteTest]
import { openChrome } from './chrome.mjs';
import { serve } from './serve.mjs';
import { Player, run, expect, silence, wait } from './player.mjs';
import { compare, createRoom, hand, inMatch, joinByLink, playUntil } from './table.mjs';

const site = await serve(process.argv[2] ?? new URL('../../Build/WebSiteTest', import.meta.url).pathname);
const context = await openChrome();
await silence(context);
const all = [];
let ana, ben, code;
const profile = p => p.page.evaluate(() => window.hexoriaPage.profile);
const hidden = p => p.page.evaluate(() => document.hidden);
const front = async p => { await p.page.bringToFront(); await wait(400); };

await run('Two tabs', [
  ['both enter one room as different players', async () => {
    all.push(ana = await Player.enter(context, 'tab-ana', site.url));
    code = await createRoom(ana, 'Ana');
    all.push(ben = await Player.enter(context, 'tab-ben', `${site.url}#room=${code}`));
    await front(ben);
    await joinByLink(ben, 'Bento', code);
    const profiles = await Promise.all(all.map(profile));
    expect(profiles.join() === ',tab2', `Profiles: ${profiles}`);
  }],
  ['the match starts', async () => {
    await front(ana);
    for (const p of all) await p.until(r => r.members.length === 2, 'two members');
    await ana.click('ready');
    await front(ben);
    await ben.click('ready');
    await front(ana);
    await ana.click('start-online');
    await Promise.all(all.map(p => p.until(r => inMatch(r), 'the match', 45)));
  }],
  ['the host tab is hidden and the match goes on', async () => {
    await front(ben);
    expect(await hidden(ana), 'The host tab is not really hidden, so this proves nothing.');
    await ana.look();
    await wait(4000);
    const beats = (await ana.look()).frames;
    const r = await playUntil([ben, ana], x => x.turn >= 6, 'turn 6', 120);
    expect(await hidden(ana), 'The host tab came back to the front.');
    await compare(all, 30);
    return `${(beats / 4).toFixed(1)} beats a second while hidden, turn ${r.turn}`;
  }],
  ['a minute later the host still answers', async () => {
    await wait(60000);
    const before = await ben.look();
    const r = await playUntil([ben, ana], x => x.version > before.version + 3, 'more moves', 60);
    expect(r.status === 'InMatch', r.status);
    await compare(all, 30);
  }],
  ['the second tab reloads and stays the second player', async () => {
    const before = hand(await ben.look());
    await ben.reload();
    expect(await profile(ben) === 'tab2', `Now it is "${await profile(ben)}".`);
    await ben.until(inMatch, 'the match', 60);
    expect(hand(await ben.look()) === before, 'Another hand.');
    await compare(all, 30);
  }],
  ['the first tab closes: the second takes over, reloads, and is still the second player', async () => {
    await ana.page.close();
    await ben.until(r => inMatch(r) && r.host, 'being the host', 200);
    await playUntil([ben], r => r.version > 0 && r.seats[r.seat].cards >= 0, 'an answer', 30);
    await ben.reload();
    expect(await profile(ben) === 'tab2', `Now it is "${await profile(ben)}".`);
  }],
  ['what the second tab stored did not delete the seat of the first', async () => {
    const seats = await ben.page.evaluate(() => Object.keys(localStorage).filter(k => k.endsWith('room-seat.txt')).sort());
    expect(seats.join() === 'hexoria.online.player.room-seat.txt,hexoria.online.tab2.room-seat.txt', `Stored seats: ${seats}`);
  }]
], all);
await context.close();
await site.close();
