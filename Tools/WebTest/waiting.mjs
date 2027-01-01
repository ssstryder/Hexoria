// Reloading the page before the match starts: nobody may be locked out of a room they were just in.
// Over the real Unity Relay, like rooms.mjs.
//   node Tools/WebTest/waiting.mjs [chromium|webkit|firefox] [folder, default Build/WebSiteTest]
import { serve } from './serve.mjs';
import { launch, run, expect } from './player.mjs';
import { compare, createRoom, joinByLink, open, start } from './table.mjs';

const engine = process.argv[2] ?? 'chromium';
const site = await serve(process.argv[3] ?? new URL('../../Build/WebSiteTest', import.meta.url).pathname);
const browser = await launch(engine);
const all = [];
let ana, ben, code;
const two = () => Promise.all(all.map(p => p.until(r => r.status === 'InRoom' && r.members.length === 2, 'two members', 45)));

await run(`The waiting room in ${engine}`, [
  ['two players meet', async () => {
    all.push(ana = await open(browser, 'wait-ana', site.url));
    code = await createRoom(ana, 'Ana');
    all.push(ben = await open(browser, 'wait-ben', `${site.url}#room=${code}`));
    await joinByLink(ben, 'Bento', code);
    await two();
  }],
  ['the browser asks before it closes a room', async () => {
    const asks = await ana.page.evaluate(() => !window.dispatchEvent(new Event('beforeunload', { cancelable: true })));
    expect(asks, 'Nothing would stop an accidental close.');
  }],
  ['a guest reloads and enters again', async () => {
    await ben.reload();
    const r = await ben.until(x => x.controls.some(c => c.name === 'online-name'), 'the invitation');
    expect(r.controls.find(c => c.name === 'online-name').value === 'Bento', 'The name was forgotten.');
    await ben.click('join-code');
    await two();
  }],
  ['the host reloads: the guest keeps the room and the host enters again', async () => {
    await ana.reload();
    await ben.until(r => r.status === 'InRoom' && r.host, 'being the host', 60);
    await joinByLink(ana, 'Ana', code);
    await two();
  }],
  ['the service missed the farewell: the guest enters all the same', async () => {
    await ana.page.evaluate(() => {
      const real = window.fetch;
      window.fetch = (url, options) => options?.method === 'DELETE' ? Promise.reject(Error('lost')) : real(url, options);
    });
    ana.log.length = 0;
    await ana.reload();
    await joinByLink(ana, 'Ana', code);
    await two();
    expect(ana.log.some(l => l.includes('409')), 'The service had not kept the old place, so this proves nothing.');
    ana.errors = ana.errors.filter(e => !e.includes('409')); // that answer was the point
  }],
  ['and the match starts', async () => {
    const host = (await ben.look()).host;
    await start(host ? [ben, ana] : [ana, ben]);
    await compare(all);
  }],
  ['a host who was alone hears that the room is gone', async () => {
    const eva = await open(browser, 'wait-eva', site.url);
    await createRoom(eva, 'Eva');
    await eva.reload();
    await eva.click('join-code');
    const r = await eva.until(x => x.message.length > 0 && x.status === 'Offline', 'an answer');
    await eva.shoot('gone');
    await eva.context.close();
    return r.message;
  }]
], all);
await browser.close();
await site.close();
