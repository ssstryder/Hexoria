// What the multiplayer tests share: opening a room through the interface, and comparing what the players see.
import { Player, expect, wait } from './player.mjs';

export const inMatch = r => r.running && r.status === 'InMatch';

/** Creates a private room with the buttons and returns its code. */
export async function createRoom(host, name) {
  await host.click('menu-online');
  await host.write('online-name', name);
  await host.click('choose-create'); // in a browser this is all it takes
  return (await host.until(r => r.status === 'InRoom' && r.code.length > 3, 'the room code', 45)).code;
}

export async function joinByCode(guest, name, code) {
  await guest.click('menu-online');
  await guest.click('choose-join');
  await guest.write('online-name', name);
  await guest.write('room-code', code);
  await guest.click('join-code');
  await guest.until(r => r.status === 'InRoom', 'the room', 45);
}

/** The page opens with the invitation: only the name is left to choose. */
export async function joinByLink(guest, name, code) {
  const r = await guest.until(x => x.controls.some(c => c.name === 'join-code'), 'the invitation page');
  expect(r.labels.includes(code), `The page does not show the room ${code}: ${r.labels.join(' | ')}`);
  await guest.write('online-name', name);
  await guest.click('join-code');
  await guest.until(x => x.status === 'InRoom', 'the room', 45);
}

export async function start(players) {
  for (const p of players) await p.until(r => r.members.length === players.length, `${players.length} members`, 30);
  for (const p of players) {
    await p.click('ready');
    await p.until(r => r.members.some(m => m.startsWith(r.member + ':') && m.endsWith(':ready')), 'being ready');
  }
  await players[0].click('start-online', 30);
  return Promise.all(players.map(p => p.until(r => inMatch(r) && !r.busy, 'the match', 45)));
}

/** Everybody at the same point of the same match, each knowing only their own hand. */
export async function compare(players, seconds = 20) {
  const end = Date.now() + seconds * 1000;
  let reports;
  do {
    reports = await Promise.all(players.map(p => p.look()));
    if (reports.every(r => r.running && r.version === reports[0].version)) break;
    await wait(150);
  } while (Date.now() < end);
  const common = r => JSON.stringify([r.boardSeed, r.version, r.turn, r.phase, r.current, r.roads, r.buildings, r.bank, r.deck, r.seats.map(s => [s.name, s.cards, s.roads, s.settlements, s.cities])]);
  for (const r of reports) expect(common(r) === common(reports[0]), `Different copies:\n${reports.map(common).join('\n')}`);
  for (const r of reports) if (r.phase !== 'Finished') r.seats.forEach((s, i) => {
    const known = s.hand.reduce((a, b) => a + b, 0);
    if (i === r.seat) expect(known === s.cards, `Seat ${i} does not see its own hand.`);
    else expect(known === 0 && s.secrets === 0, `Seat ${r.seat} can read the hand of seat ${i}: ${JSON.stringify(s)}`);
  });
  return reports;
}

/** Lets the computer play every seat until something is true for the first player. */
export async function playUntil(players, check, what, seconds = 240, pace = 0.05) {
  for (const p of players) { await p.send('Instant', '1'); await p.send('Auto', pace); }
  try { return await players[0].until(check, what, seconds); }
  finally { for (const p of players) await p.send('Auto', ''); }
}

export const hand = r => JSON.stringify([r.seat, r.seats[r.seat].hand, r.seats[r.seat].secrets]);

export async function open(browser, name, url, options) { return Player.open(browser, name, url, options); }
