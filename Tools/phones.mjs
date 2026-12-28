// Simulated phones for a match on the big screen. They know only what the page is told, like a real phone.
//   node Tools/phones.mjs <address from the QR code> <how many> [milliseconds between moves]
const [address, count, pace = '60'] = process.argv.slice(2);
const base = new URL(address), key = base.searchParams.get('k');
const wait = ms => new Promise(done => setTimeout(done, ms));
const pick = list => list[Math.floor(Math.random() * list.length)];
const sum = list => list.reduce((a, b) => a + b, 0);
const covers = (hand, cost) => hand.every((n, k) => n >= cost[k]);
const some = (from, total) => {   // so many random cards out of these
  const left = [...from], out = from.map(() => 0);
  while (total-- > 0) { const k = pick(left.map((n, i) => n > 0 ? i : -1).filter(i => i >= 0)); left[k]--; out[k]++; }
  return out;
};
const refusals = {};
let finished = 0;

function decide(v) {
  const zero = v.hand.map(() => 0), one = k => zero.map((_, i) => i === k ? 1 : 0);
  if (v.discard) return 'discard ' + some(v.hand, v.discard);
  const asked = v.offers.find(o => o.from !== v.me);
  if (asked) return `answer ${asked.id} ${asked.payable && Math.random() < .5 ? 1 : 0}`;
  if (v.current !== v.me) return null;
  if (v.phase === 'SetupSettlement') return 'settlement ' + pick(v.settlementSites).id;
  if (v.phase === 'SetupRoad') return 'road ' + pick(v.roadSites).id;
  if (v.phase === 'MoveRaider') { const s = pick(v.raiderSites); return `raider ${s.id} ${s.victims.length ? pick(s.victims) : -1}`; }
  const card = v.cards.find(c => !c.obstacle);
  if (card && Math.random() < .5) return `card ${card.kind} ${card.effect === 'TakeFromBank' ? some(v.bank, card.amount) : zero} ${card.effect === 'LevyResource' ? pick([0, 1, 2, 3, 4]) : -1}`;
  if (v.canRoll) return 'roll';
  if (v.offers.length) return null;
  if (v.citySites.length) return 'city ' + pick(v.citySites).id;
  if (v.settlementSites.length) return 'settlement ' + pick(v.settlementSites).id;
  if (v.roadSites.length && (v.freeRoads || Math.random() < .5)) return 'road ' + pick(v.roadSites).id;
  if (v.canBuy) return 'buy';
  const rich = v.hand.findIndex((n, k) => n >= v.ratios[k] + 1), poor = v.hand.findIndex((n, k) => n === 0 && v.bank[k] > 0);
  if (rich >= 0 && poor >= 0) return `bank ${zero.map((_, i) => i === rich ? v.ratios[i] : 0)} ${one(poor)}`;
  const spare = v.hand.findIndex(n => n > 1);
  if (spare >= 0 && poor >= 0 && Math.random() < .3) return `offer ${one(spare)} ${one(poor)} ${v.seats.map((_, i) => i).filter(i => i !== v.me)} 0`;
  return v.canEnd ? 'end' : null;
}

async function phone(name) {
  const joined = await fetch(`${base.origin}/join?k=${key}`, { method: 'POST', body: name });
  if (!joined.ok) throw new Error(`${name}: ${joined.status} ${await joined.text()}`);
  const token = await joined.text(), send = (path, body) => fetch(base.origin + path, { method: 'POST', headers: { 'X-Token': token }, body });
  const beat = setInterval(() => send('/here', '').catch(() => {}), 4000);
  const stream = await fetch(`${base.origin}/events?t=${token}`), reader = stream.body.getReader(), decoder = new TextDecoder();
  let text = '', view = null, over = false, steps = 0;
  (async () => {
    for (;;) {
      const { done, value } = await reader.read().catch(() => ({ done: true }));
      if (done) { over = true; return; }
      text += decoder.decode(value, { stream: true });
      const parts = text.split('\n\n');
      text = parts.pop();
      for (const part of parts) if (part.startsWith('data: ')) view = JSON.parse(part.slice(6));
    }
  })();
  while (!over) {
    await wait(+pace);
    if (!view || view.stage !== 'match' || view.busy) continue;
    if (view.phase === 'Finished') { finished++; break; }
    if (!view.players[view.me].awaited) continue;
    const before = view, command = decide(view);
    if (!command) continue;
    const answer = await send('/do', command).catch(() => null);
    if (!answer) break;
    steps++;
    if (!answer.ok) { const why = `${command.split(' ')[0]}: ${await answer.text()}`; refusals[why] = (refusals[why] || 0) + 1; }
    for (let i = 0; i < 40 && view === before; i++) await wait(10);
  }
  clearInterval(beat);
  console.log(`${name}: ${steps} steps`);
}

const names = ['Rita', 'Bruno', 'Clara', 'Diogo', 'Eva', 'Filipe'];
await Promise.all(names.slice(0, +count).map(phone));
console.log(`phones that saw the end: ${finished}`, 'refused:', refusals);
process.exit(finished === +count ? 0 : 1);
