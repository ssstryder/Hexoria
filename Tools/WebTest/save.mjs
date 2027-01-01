// The host saves and closes, every page is closed, and the match goes on later from personal invitations. Over the real Relay.
//   node Tools/WebTest/save.mjs [chromium|webkit|firefox] [folder, default Build/WebSiteTest]
import { serve } from './serve.mjs';
import { launch, run, expect, wait } from './player.mjs';
import { compare, createRoom, hand, inMatch, joinByLink, open, playUntil, start } from './table.mjs';

const engine = process.argv[2] ?? 'chromium';
const site = await serve(process.argv[3] ?? new URL('../../Build/WebSiteTest', import.meta.url).pathname);
const browser = await launch(engine);
const all = [], hands = [];
let ana, ben, eva, version;

await run(`Save in ${engine}`, [
  ['three players reach turn 4', async () => {
    all.push(ana = await open(browser, 'save-ana', site.url));
    const code = await createRoom(ana, 'Ana');
    all.push(ben = await open(browser, 'save-ben', `${site.url}#room=${code}`), eva = await open(browser, 'save-eva', `${site.url}#room=${code}`));
    await joinByLink(ben, 'Bento', code);
    await joinByLink(eva, 'Eva', code);
    await start(all);
    await playUntil(all, r => r.turn >= 4, 'turn 4');
    await wait(1500); // the last move may still be on its way
    const reports = await compare(all);
    version = reports[0].version;
    hands.push(...reports.map(hand));
  }],
  ['the host saves and closes the room', async () => {
    await ana.click('open-pause');
    await ana.click('menu-leave');
    await ana.click('save-online');
    for (const p of all) await p.until(r => r.status === 'Offline', 'being outside', 30);
    return (await ben.look()).message;
  }],
  ['all pages are closed and opened again', async () => {
    await Promise.all(all.map(p => p.load(() => p.page.goto('about:blank').then(() => p.page.goto(site.url)))));
    for (const p of all) expect((await p.look()).page === 'Main', `${p.name} did not come to the menu.`);
  }],
  ['the host opens the saved match', async () => {
    await ana.click('menu-online');
    await ana.click('resume-saved');
    await ana.click('resume-relay');
    await ana.until(r => r.restoring && r.status === 'InRoom' && r.controls.filter(c => c.name.startsWith('copy-seat-') && c.enabled).length === 2, 'two invitations', 45);
    await ana.shoot('resume');
  }],
  ['each player enters with a personal invitation', async () => {
    const buttons = (await ana.look()).controls.filter(c => c.name.startsWith('copy-seat-')).map(c => c.name);
    const guests = [ben, eva];
    for (let i = 0; i < 2; i++) {
      await ana.page.evaluate(() => { navigator.clipboard.writeText = async text => { window.copiedText = text; }; });
      await ana.click(buttons[i]);
      const invite = await ana.page.evaluate(() => window.copiedText);
      expect(/^HR-[0-9A-F]{32}\./i.test(invite), `The invitation is ${invite}`);
      await guests[i].click('menu-online');
      await guests[i].click('choose-join');
      await guests[i].write('room-code', invite);
      await guests[i].click('join-code');
      await guests[i].until(r => r.status === 'InRoom', 'the room', 45);
    }
  }],
  ['the match goes on with the same hands', async () => {
    await ana.click('continue-saved', 30);
    const reports = await Promise.all(all.map(p => p.until(inMatch, 'the match', 30)));
    expect(reports[0].version === version, `Version ${reports[0].version} instead of ${version}.`);
    reports.forEach((r, i) => expect(hand(r) === hands[i], `${all[i].name} has another hand.`));
    await compare(all);
    await playUntil(all, r => r.turn >= 7, 'turn 7');
    await compare(all);
  }]
], all);
await browser.close();
await site.close();
