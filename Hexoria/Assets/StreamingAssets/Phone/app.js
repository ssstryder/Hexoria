'use strict';
// The page of one player. It draws what the computer sends and sends back what the player asks for. It knows no rules:
// where something may be built and what is allowed comes with every update, and the computer checks everything again.

const app = document.getElementById('app'), toasts = document.getElementById('toasts');
const key = new URLSearchParams(location.search).get('k') || '';
// A seat belongs to one table, and every table has its own key.
let token = read('table') === key ? read('token') : '', view = null, source = null, lost = false, sending = false, problem = '', news = -1;
let tool = '', site = null, sheet = null;   // what this player is doing: a building tool, a chosen place, an open sheet

function read(name) { try { return localStorage.getItem('hexoria-' + name) || ''; } catch { return ''; } }
function keep(name, value) { try { localStorage.setItem('hexoria-' + name, value); } catch { /* private mode: only for now */ } }

// --- building the page -----------------------------------------------------------------------------------------------

const SVG = 'http://www.w3.org/2000/svg';
/** Names come from other players, so text is always added as text. */
function h(tag, attributes, ...children) {
  const e = document.createElement(tag);
  for (const [name, value] of Object.entries(attributes || {})) {
    if (name === 'onclick') e.addEventListener('click', value);
    else if (name === 'style') for (const [key, v] of Object.entries(value)) { if (key.startsWith('--')) e.style.setProperty(key, v); else e.style[key] = v; }
    else if (value === true) e.setAttribute(name, '');
    else if (value !== false && value != null) e.setAttribute(name, value);
  }
  e.append(...children.flat().filter(c => c != null && c !== false));
  return e;
}
function s(tag, attributes, text) {
  const e = document.createElementNS(SVG, tag);
  for (const [name, value] of Object.entries(attributes)) e.setAttribute(name, value);
  if (text != null) e.textContent = text;
  return e;
}
const sum = list => list.reduce((a, b) => a + b, 0);
const zero = () => view.kinds.map(() => 0);
// Each phone chooses its language. Never translate protocol values, file names or names supplied by players.
let portuguese = read('language') === 'pt-PT';
const t = (en, pt) => portuguese ? pt : en;
const names = { Timber: 'Madeira', Clay: 'Argila', Grain: 'Trigo', Ore: 'Minério', Wool: 'Lã',
  Patrol: 'Patrulha', Levy: 'Tributo', 'Road Crew': 'Estradas', Windfall: 'Abundância', Landmark: 'Monumento' };
const localName = name => t(name, names[name] || name);
const toolName = id => ({ road: 'estrada', city: 'cidade', settlement: 'povoação' })[id];
const descriptions = {
  Patrol: 'Move o ladrão e rouba um recurso a um jogador nesse hexágono. Três patrulhas dão-te a Guarda Noturna.',
  Levy: 'Escolhe um recurso. Cada adversário dá-te até duas unidades desse recurso.',
  'Road Crew': 'Constrói duas estradas gratuitamente.',
  Windfall: 'Recebe dois recursos à tua escolha do banco.',
  Landmark: 'Vale um ponto de vitória. Mantém-se em segredo até ganhares.'
};

function language(compact = false) {
  const next = t('Português (Portugal)', 'English');
  return h('button', { type: 'button', class: 'language', lang: t('pt-PT', 'en'), 'aria-label': next, onclick: () => {
    portuguese = !portuguese;
    keep('language', t('en', 'pt-PT'));
    parts = {};
    toasts.replaceChildren();
    render();
  } }, compact ? t('PT', 'EN') : next);
}

// The game's refusal codes stay the same in both languages.
const reasons = {
  NotYourTurn: 'Não é a tua vez.', WrongPhase: 'Não podes fazer isso agora.', NotEnoughResources: 'Não tens recursos suficientes.',
  NoPiecesLeft: 'Já não tens peças desse tipo.', Occupied: 'Esse lugar já está ocupado.', DeckEmpty: 'Já não há cartas no baralho.',
  TooCloseToBuilding: 'Tem de haver duas estradas entre povoações.', CardBoughtThisTurn: 'Só podes jogar uma carta nova no próximo turno.',
  CardAlreadyPlayed: 'Só podes jogar uma carta por turno.', BankCannotPay: 'O banco não tem esses recursos.', OfferNotFound: 'A proposta já não está disponível.',
  TooManyOffers: 'Tens demasiadas propostas em aberto.', InvalidRatio: 'As quantidades não correspondem às taxas do banco.', MatchOver: 'A partida terminou.'
};
const messages = {
  'Request declined or expired. Try again.': 'Pedido recusado ou expirado. Tenta novamente.',
  'Seat unavailable. Check your name or wait 30 seconds and try again.': 'Lugar indisponível. Confirma o nome ou espera 30 segundos e tenta novamente.',
  'Your seat is gone. Join again.': 'Perdeste o teu lugar. Volta a entrar.',
  'The computer does not answer.': 'O computador não responde.',
  'The computer does not answer. Are you on the same Wi-Fi?': 'O computador não responde. Estás na mesma rede Wi-Fi?',
  'The match has started. Wait for the next one.': 'A partida já começou. Espera pela próxima.',
  'The table is full.': 'A mesa está cheia.',
  'Scan the code on the big screen again.': 'Volta a ler o código no ecrã principal.',
  'Watch the big screen first.': 'Olha primeiro para o ecrã principal.',
  'There is no match right now.': 'Não há nenhuma partida a decorrer.',
  'It counts by itself and stays secret until you win.': 'Conta automaticamente e fica em segredo até ganhares.',
  'You can play it on your own turn.': 'Podes jogá-la no teu turno.',
  'You can play one card each turn.': reasons.CardAlreadyPlayed,
  'A new card has to wait until your next turn.': reasons.CardBoughtThisTurn,
  'Roll the dice before you play this card.': 'Lança os dados antes de jogares esta carta.',
  'The bank does not have that.': reasons.BankCannotPay,
  'You have nowhere to build a road.': 'Não há onde construir uma estrada.'
};
function message(text) {
  return t(text, messages[text] || text);
}

function newsText(line) {
  const who = line.seat >= 0 ? nameOf(line.seat) : '', what = line.amounts ? words(line.amounts) : '', card = localName(line.card);
  switch (line.action) {
    case 'received': return t('You received ', 'Recebeste ') + what;
    case 'stole': return t(`You stole ${what} from ${who}`, `Roubaste ${what} a ${who}`);
    case 'robbed': return t(`${who} stole ${what} from you`, `${who} roubou-te ${what}`);
    case 'bought': return t('You bought ', 'Compraste a carta ') + card;
    case 'took': return t('You took ', 'Recebeste ') + what;
    case 'played': return who + t(' played ', ' jogou a carta ') + card;
    case 'bank': return t('The bank gave you ', 'O banco deu-te ') + what;
    case 'trade': return who + t(' gave you ', ' deu-te ') + what;
    case 'declined': return who + t(' declined', ' recusou a proposta');
    case 'road': return t('You hold the Great Road', 'Tens a Grande Estrada');
    case 'watch': return t('You hold the Night Watch', 'Tens a Guarda Noturna');
  }
}

// The original cards have an English title and Portuguese rules. Cover only the other language.
// SVG coordinates match the 492 × 800 artwork, both in the fan and on the enlarged card.
function development(c) {
  const image = h('img', { src: `/${c.picture}.webp`, alt: '' });
  const rules = {
    Patrol: ['Move the raiders.', 'Steal 1 resource from', 'a player on that tile.'],
    Levy: ['Name a resource.', 'Each rival gives you', 'up to 2 of it.'],
    'Road Crew': ['Build 2 roads', 'for free.'],
    Windfall: ['Take any 2 resources', 'from the bank.'],
    Landmark: ['Worth 1', 'victory point.']
  };
  if (!rules[c.name]) return image;
  const overlay = s('svg', { viewBox: '0 0 492 800', 'aria-hidden': 'true', fill: '#30190e', 'text-anchor': 'middle' });
  const panel = (x, y, width, height, size, lines) => {
    overlay.append(s('rect', { x, y, width, height, rx: 12, fill: '#f9e6c6' }));
    lines.forEach((text, i) => overlay.append(s('text', { x: 246, y: y + height / 2 + size * (.34 + (i - (lines.length - 1) / 2) * 1.22), 'font-size': size }, text)));
  };
  if (portuguese) panel(74, 109, 344, 64, 40, [localName(c.name)]);
  else if (c.name === 'Landmark') panel(100, 552, 292, 96, 36, rules[c.name]);
  else panel(49, 580, 394, 136, 32, rules[c.name]);
  return h('span', { class: 'development' }, image, overlay);
}

const kindCard = k => `/CARD_${view.kinds[k].name}.webp`;
const nameOf = seat => view.seats[seat].name;
const words = list => list.map((n, k) => n ? `${n} ${localName(view.kinds[k].name).toLowerCase()}` : '').filter(Boolean).join(', ');

function toast(text, bad) {
  const e = h('div', { class: bad ? 'toast problem' : 'toast' }, text);
  toasts.append(e);
  while (toasts.children.length > 2) toasts.firstChild.remove();
  setTimeout(() => e.remove(), 3200);
}

// --- talking to the computer -----------------------------------------------------------------------------------------

function connect() {
  if (source) source.close();
  source = new EventSource('/events?t=' + encodeURIComponent(token));
  source.onmessage = message => { lost = false; receive(JSON.parse(message.data)); };
  source.onerror = () => {
    lost = true;
    render();
    // A browser reopens a stream that broke, but not one that was refused.
    if (source.readyState === EventSource.CLOSED) setTimeout(check, 1500);
  };
}

async function check() {
  if (!token) return;
  try {
    const answer = await post('/here', '');
    if (answer.status === 403) { forget('Your seat is gone. Join again.'); return; }
  } catch { /* the computer is not there; try again below */ }
  if (token && source.readyState === EventSource.CLOSED) connect();
}

function forget(why) {
  token = '';
  keep('token', '');
  if (source) source.close();
  view = null; sheet = null; tool = ''; site = null; lost = false; problem = why; news = -1;
  render();
}

const post = (path, body) => fetch(path, { method: 'POST', headers: { 'X-Token': token }, body });

const refusals = {
  NotYourTurn: 'It is not your turn.', WrongPhase: 'That is not possible right now.', NotEnoughResources: 'There are not enough resources for that.',
  NoPiecesLeft: 'You have no pieces of that kind left.', Occupied: 'Something is already built there.', DeckEmpty: 'There are no cards left.',
  TooCloseToBuilding: 'Settlements need two roads between them.', CardBoughtThisTurn: 'A new card has to wait until your next turn.',
  CardAlreadyPlayed: 'You can play one card each turn.', BankCannotPay: 'The bank does not have that.', OfferNotFound: 'That offer is no longer open.',
  TooManyOffers: 'You have too many open offers.', InvalidRatio: 'Those amounts do not match the bank\'s rates.', MatchOver: 'The match is over.'
};

async function ask(command) {
  if (sending) return;
  sending = true;
  try {
    const answer = await post('/do', command);
    if (answer.status === 403) forget('Your seat is gone. Join again.');
    else if (!answer.ok) {
      const text = await answer.text();
      toast(t(refusals[text], reasons[text]) || (text.includes(' ') ? message(text) : t('That is not possible.', 'Não podes fazer isso.')), true);
    } else { tool = ''; site = null; sheet = null; }
  } catch { toast(message('The computer does not answer.'), true); }
  sending = false;
  render();
}

let comparison = "";
async function join(name) {
  if (sending) return;
  sending = true;
  keep('name', name);
  try {
    let answer = await fetch('/join?k=' + encodeURIComponent(key), { method: 'POST', body: name });
    if (answer.status === 202) {
      const claim = await answer.text();
      comparison = claim.slice(0, 6).toUpperCase();
      render();
      while (answer.status === 202) {
        await new Promise(resolve => setTimeout(resolve, 1200));
        answer = await fetch('/claim?k=' + encodeURIComponent(key), { method: 'POST', headers: { 'X-Token': claim }, body: '' });
      }
    }
    const text = await answer.text();
    if (answer.ok) { token = text; keep('token', token); keep('table', key); problem = ''; connect(); }
    else problem = text || 'The computer does not answer.';
  } catch { problem = 'The computer does not answer. Are you on the same Wi-Fi?'; }
  comparison = "";
  sending = false;
  render();
}

function receive(next) {
  const before = view;
  view = next;
  if (next.stage === 'match' && news >= 0 && next.newsId !== news) next.news.forEach(line => toast(newsText(line)));
  news = next.newsId;
  if (next.stage !== 'match') { tool = ''; site = null; sheet = null; }
  else if (!before || before.turn !== next.turn || before.phase !== next.phase) {
    tool = ''; site = null;
    if (sheet && sheet.type !== 'counter') sheet = null;
    const mine = next.players[next.me].awaited, was = before && before.stage === 'match' && before.players[next.me].awaited;
    if (mine && !was && navigator.vibrate) navigator.vibrate(120);
  }
  if (site && !sites().some(x => x.id === site.id)) site = null;
  if (sheet && (sheet.type === 'trade' && !view.canTrade || sheet.offer && !view.offers.some(o => o.id === sheet.offer))) sheet = null;
  if (sheet && sheet.give) sheet.give = sheet.give.map((n, k) => Math.min(n, view.hand[k]));
  render();
}

setInterval(() => { if (token && !document.hidden) post('/here', '').catch(() => {}); }, 4000);
document.addEventListener('visibilitychange', () => { if (!document.hidden && token) { post('/here', '').catch(() => {}); if (lost) connect(); } });

// --- screens ---------------------------------------------------------------------------------------------------------

// A part of the screen is only built again when what it shows has changed. Pictures then never flicker.
let parts = {};
function part(name, shows, build) {
  const key = JSON.stringify(shows), old = parts[name];
  if (!old || old.key !== key) parts[name] = { key, node: build() };
  return parts[name].node;
}
/** Puts the parts on the page and touches only the ones that are new. */
function show(nodes) {
  nodes.forEach((node, i) => {
    const there = app.children[i];
    if (there !== node) { if (there) there.replaceWith(node); else app.append(node); }
  });
  while (app.children.length > nodes.length) app.lastChild.remove();
}

function render() {
  document.documentElement.lang = t('en', 'pt-PT');
  const input = document.getElementById('name');
  const typed = input ? input.value : read('name'), typing = input && document.activeElement === input;
  const match = token && view && view.stage === 'match';
  app.className = match ? 'match' : '';
  if (match) { matchScreen(); look(); return; }
  parts = {};
  zoom = { ...whole };
  app.replaceChildren(token ? lobby() : door(typed));
  if (typing && !token && !comparison) document.getElementById('name').focus();
}

/** A small island for the screens before the match. */
function welcome() {
  const svg = s('svg', { viewBox: '-3.15 -2.98 6.3 5.96', class: 'island', 'aria-hidden': 'true' }), r3 = Math.sqrt(3);
  const spots = [[-r3 / 2, -1.5, 'timber'], [r3 / 2, -1.5, 'ore'], [-r3, 0, 'grain'], [0, 0, 'wool'], [r3, 0, 'clay'], [-r3 / 2, 1.5, 'desert'], [r3 / 2, 1.5, 'timber']]
    .map(([x, y, id]) => ({ x, y, id }));
  shore(svg, spots);
  for (const t of spots) svg.append(region(t));
  svg.append(piece('City_0', 0, -1, .95), piece('Settlement_1', r3, 1, .8), piece('Settlement_2', -r3, 1, .8));
  return svg;
}

function door(typed) {
  if (comparison) return h('section', { class: 'door', role: 'status' },
    h('h2', {}, t('Confirm your seat', 'Confirma o teu lugar')),
    h('h1', {}, comparison),
    h('p', {}, t('Show this code to the host. Approve on the computer only if the name and code match. The request expires in one minute.',
      'Mostra este código a quem está no computador. Só deve dar acesso se o nome e o código coincidirem. O pedido expira num minuto.')), language());
  const form = h('form', { class: 'door' }, welcome(), h('h1', {}, 'Hexoria'), h('label', { for: 'name' }, t('Your name', 'O teu nome')),
    h('input', { id: 'name', maxlength: 14, autocomplete: 'off', autocapitalize: 'words', enterkeyhint: 'go', value: typed }),
    problem && h('p', { class: 'problem', role: 'alert' }, message(problem)), h('button', { class: 'primary', disabled: sending }, t('Sit down', 'Entrar')), language());
  form.addEventListener('submit', event => { event.preventDefault(); join(document.getElementById('name').value); });
  return form;
}

function lobby() {
  if (!view) return h('div', { class: 'door' }, welcome(), h('h1', {}, 'Hexoria'), h('p', {}, t('Connecting to the table.', 'A estabelecer ligação à mesa.')), language());
  return h('div', { class: 'door' }, welcome(),
    h('h1', {}, 'Hexoria'), h('p', {}, lost ? t('The connection was lost. Trying again.', 'Ligação perdida. A tentar de novo.') : view.seats.length < 2 ? t('Waiting for another player.', 'À espera de mais um jogador.') : t('Start the match on the big screen when everyone is here.', 'Quando todos estiverem à mesa, inicia a partida no ecrã principal.')),
    h('ul', { class: 'guests' }, view.seats.map((seat, i) => h('li', { style: { borderColor: seat.color } }, seat.name,
      h('small', {}, i === view.me ? t('You', 'Tu') : seat.away ? t('Away', 'Ausente') : '')))),
    h('button', { onclick: async () => { try { await post('/leave', ''); } catch { /* gone anyway */ } forget(''); } }, t('Leave the table', 'Sair da mesa')), language());
}

function matchScreen() {
  const v = view, state = [v.busy, lost, sending, tool, site && site.id];
  const nodes = [
    part('players', [v.players, v.seats, v.me], players),
    part('prompt', [v.players, v.phase, v.current, v.dieA, v.dieB, v.winner, v.rolling, v.freeRoads, ...state], promptLine),
    part('board', [v.tiles, v.ports], board),
    part('actions', [v.phase, v.current, v.hand, v.roadSites.length, v.settlementSites.length, v.citySites.length, v.canBuy, v.canTrade, v.canRoll, v.canEnd, v.freeRoads, ...state], actions),
    part('hand', [v.hand, v.cards, innerWidth, innerHeight], hand)
  ];
  drawPieces();
  const open = currentSheet();
  if (open) {
    const old = app.querySelector('.sheet');   // it only rises when it opens, not after every tap
    const next = h('div', { class: 'shade' }, h('section', { class: old ? 'sheet' : 'sheet rises', role: 'dialog' }, open));
    const scrolled = old ? old.scrollTop : 0;
    nodes.push(next);
    show(nodes);
    next.firstChild.scrollTop = scrolled;
  } else show(nodes);
}

function players() {
  return h('div', { class: 'players' + (view.players.length > 4 ? ' many' : '') }, view.players.map((p, i) => h('div', {
    class: 'player' + (p.awaited ? ' awaited' : '') + (view.seats[i].away && i !== view.me ? ' away' : ''), style: { '--team': view.seats[i].color }
  }, view.players.length < 4 && h('img', { class: 'house', src: `/PCE_Settlement_${i}.webp`, alt: '' }),
    h('b', {}, i === view.me ? t('You', 'Tu') : nameOf(i)),
    h('span', { class: 'points', 'aria-label': p.points + t(' points', ' pontos') }, p.points),
    h('span', { class: 'held', 'aria-label': t(`${p.resources} resources, ${p.cards} cards`, `${p.resources} recursos, ${p.cards} cartas`) },
      h('img', { src: '/CARD_Back.webp', alt: '' }), p.resources, h('img', { src: '/CARD_BackDevelopment.webp', alt: '' }), p.cards),
    p.longest && h('span', { class: 'title' }, t('Great Road', 'Grande Estrada')), p.watch && h('span', { class: 'title' }, t('Night Watch', 'Guarda Noturna')),
    h('span', { class: 'track', 'aria-hidden': 'true' }, Array.from({ length: view.target }, (_, n) => h('i', { class: n < p.points ? 'got' : '' }))))));
}

const pips = { 1: [4], 2: [0, 8], 3: [0, 4, 8], 4: [0, 2, 6, 8], 5: [0, 2, 4, 6, 8], 6: [0, 2, 3, 5, 6, 8] };
function die(n) {
  const svg = s('svg', { viewBox: '0 0 30 30', class: 'die', 'aria-hidden': 'true' });
  svg.append(s('rect', { x: 1, y: 1, width: 28, height: 28, rx: 6, fill: '#f8f1e2', stroke: '#181612', 'stroke-width': 1.5 }));
  for (const at of pips[n]) svg.append(s('circle', { cx: 7.5 + at % 3 * 7.5, cy: 7.5 + Math.floor(at / 3) * 7.5, r: 2.7, fill: '#181612' }));
  return svg;
}

function promptLine() {
  const me = view.players[view.me], mine = me.awaited && !view.busy && !lost;
  let text;
  if (lost) text = t('Connection lost. Trying again.', 'Ligação perdida. A tentar de novo.');
  else if (view.rolling) text = view.current === view.me ? t('You roll the dice', 'Lanças os dados') : nameOf(view.current) + t(' rolls the dice', ' lança os dados');
  else if (view.busy) text = t('Watch the big screen', 'Olha para o ecrã principal');
  else if (view.phase === 'Finished') text = view.winner === view.me ? t('You win', 'Ganhaste') : nameOf(view.winner) + t(' wins', ' ganhou');
  else if (!me.awaited) text = t('Waiting for ', 'À espera de ') + view.players.map((p, i) => p.awaited ? nameOf(i) : '').filter(Boolean).join(t(' and ', ' e '));
  else if (site) text = activeTool() === 'raider' ? t('Send them here?', 'Mover o ladrão para aqui?') : t('Build it here?', 'Construir aqui?');
  else if ((view.phase === 'Main' || view.phase === 'Roll') && activeTool()) text = view.freeRoads ? t('Tap a place for your free road', 'Escolhe onde construir a estrada grátis') : t(`Tap a place for the ${activeTool()}`, `Escolhe onde construir a ${toolName(activeTool())}`);
  else text = { SetupSettlement: t('Tap a place for a settlement', 'Escolhe onde construir a povoação'), SetupRoad: t('Tap a road next to it', 'Toca numa estrada adjacente'), Roll: t('Your turn', 'É a tua vez'), Discard: t('Give up half of your hand', 'Descarta metade dos teus recursos'),
    MoveRaider: t('Tap a region for the raiders', 'Escolhe um hexágono para o ladrão') }[view.phase] || (view.current !== view.me ? t('Answer the offer', 'Responde à proposta') : t('Build, trade or end', 'Constrói, troca ou termina o turno'));
  return h('div', { class: 'prompt' + (mine ? ' mine' : '') }, view.dieA > 0 && h('span', { class: 'dice', 'aria-label': t('Rolled ', 'Resultado dos dados: ') + (view.dieA + view.dieB) }, die(view.dieA), die(view.dieB)), h('span', {}, text), language(true));
}

// --- board -----------------------------------------------------------------------------------------------------------

/** The tool in hand. Some moments of the match put one there. */
function activeTool() {
  if (view.busy || lost) return '';
  if (view.phase === 'SetupSettlement') return view.settlementSites.length ? 'settlement' : '';
  if (view.phase === 'SetupRoad') return view.roadSites.length ? 'road' : '';
  if (view.raiderSites.length) return 'raider';
  if (!tool && view.freeRoads && view.roadSites.length) return 'road';
  return tool;
}
const sites = () => ({ road: view.roadSites, settlement: view.settlementSites, city: view.citySites, raider: view.raiderSites })[activeTool()] || [];

const SPAN = 2.2;   // how much of the board a picture of a region covers; see Blender/scripts/phone_art.py
const picture = (href, x, y, size) => s('image', { href, x: x - size / 2, y: y - size / 2, width: size, height: size });
const region = t => picture(`/HEX_${t.id || 'desert'}.webp`, t.x, t.y, SPAN);
/** A piece stands on its place, so its foot is there and not its middle. */
const piece = (name, x, y, size) => picture(`/PCE_${name}.webp`, x, y - size * .18, size);
const outline = (t, r) => [0, 1, 2, 3, 4, 5].map(i => `${(t.x + r * Math.sin(i * Math.PI / 3)).toFixed(3)},${(t.y - r * Math.cos(i * Math.PI / 3)).toFixed(3)}`).join(' ');

/** Shallow water and a beach around all regions together. */
function shore(svg, tiles) {
  for (const [color, r] of [['#2a7f92', 1.42], ['#3da3a8', 1.27], ['#efdcb0', 1.12]])
    for (const t of tiles) svg.append(s('polygon', { points: outline(t, r), fill: color, stroke: color, 'stroke-width': .16, 'stroke-linejoin': 'round' }));
}

let area = [0, 0, 1, 1], pieces = null, drawn = '';
const whole = { k: 1, x: 0, y: 0 };   // how far the player has zoomed in, and where the middle is
let zoom = { ...whole };

function look() {
  const svg = parts.board && parts.board.node.querySelector('svg');
  if (!svg) return;
  const [left, top, width, height] = area, w = width / zoom.k, tall = height / zoom.k;
  const limit = (at, room) => Math.max(-room, Math.min(room, at));
  zoom.x = limit(zoom.x, (width - w) / 2);
  zoom.y = limit(zoom.y, (height - tall) / 2);
  svg.setAttribute('viewBox', `${left + (width - w) / 2 + zoom.x} ${top + (height - tall) / 2 + zoom.y} ${w} ${tall}`);
  parts.board.node.classList.toggle('near', zoom.k > 1.02);
}

function board() {
  const xs = [...view.tiles.flatMap(t => [t.x - 1.15, t.x + 1.15]), ...view.ports.flatMap(p => [p.x - .42, p.x + .42])];
  const ys = [...view.tiles.flatMap(t => [t.y - 1.3, t.y + 1.3]), ...view.ports.flatMap(p => [p.y - .42, p.y + .42])];
  area = [Math.min(...xs), Math.min(...ys), Math.max(...xs) - Math.min(...xs), Math.max(...ys) - Math.min(...ys)];
  const svg = s('svg', { viewBox: area.join(' '), role: 'img', 'aria-label': t('The board', 'Tabuleiro') });
  shore(svg, view.tiles);
  for (const p of view.ports)
    for (const [x, y] of [[p.x1, p.y1], [p.x2, p.y2]])
      for (const [color, width] of [['#5b3d24', .15], ['#a87a4c', .09]]) svg.append(s('line', { x1: p.x, y1: p.y, x2: x, y2: y, stroke: color, 'stroke-width': width }));
  for (const t of [...view.tiles].sort((a, b) => a.y - b.y)) svg.append(region(t));
  for (const t of view.tiles) {
    if (!t.number) continue;
    const hot = t.number === 6 || t.number === 8 ? '#a8261c' : '#181612', dots = 6 - Math.abs(7 - t.number);
    svg.append(s('circle', { cx: t.x, cy: t.y + .03, r: .35, fill: 'rgba(24,22,18,.35)' }), s('circle', { cx: t.x, cy: t.y, r: .335, fill: '#f8f1e2', stroke: '#c9a36b', 'stroke-width': .045 }),
      s('text', { x: t.x, y: t.y + .07, class: 'number', fill: hot }, t.number));
    for (let i = 0; i < dots; i++) svg.append(s('circle', { cx: t.x + (i - (dots - 1) / 2) * .085, cy: t.y + .21, r: .028, fill: hot }));
  }
  for (const p of view.ports) {
    svg.append(s('circle', { cx: p.x, cy: p.y, r: .36, fill: '#f8f1e2', stroke: '#7a5636', 'stroke-width': .06 }));
    if (p.kind >= 0) svg.append(picture(`/ICO_${view.kinds[p.kind].name}.webp`, p.x, p.y - .1, .4));
    svg.append(s('text', { x: p.x, y: p.y + (p.kind >= 0 ? .27 : .1), class: 'port' }, p.ratio + ':1'));
  }
  pieces = s('g', {});
  drawn = '';
  svg.append(pieces);
  const box = h('div', { class: 'board' }, svg, h('button', { class: 'whole', onclick: () => { zoom = { ...whole }; look(); } }, t('Whole island', 'Ver a ilha')));
  touch(svg);
  return box;
}

/** Tap to choose, two fingers to come closer, one finger to move while close. */
function touch(svg) {
  const down = new Map();
  let moved = false;
  const middle = () => { const p = [...down.values()]; return p.length < 2 ? { ...p[0], d: 0 } : { x: (p[0].x + p[1].x) / 2, y: (p[0].y + p[1].y) / 2, d: Math.hypot(p[0].x - p[1].x, p[0].y - p[1].y) }; };
  const point = (x, y) => new DOMPoint(x, y).matrixTransform(svg.getScreenCTM().inverse());
  svg.addEventListener('pointerdown', e => { if (!down.size) moved = false; else moved = true; down.set(e.pointerId, { x: e.clientX, y: e.clientY, x0: e.clientX, y0: e.clientY }); });
  svg.addEventListener('pointermove', e => {
    const p = down.get(e.pointerId);
    if (!p) return;
    if (Math.hypot(e.clientX - p.x0, e.clientY - p.y0) > 9) moved = true;
    const before = middle(), under = point(before.x, before.y);
    p.x = e.clientX; p.y = e.clientY;
    if (!moved) return;
    const after = middle();
    if (before.d && after.d) zoom.k = Math.max(1, Math.min(3.5, zoom.k * after.d / before.d));
    look();
    const now = point(after.x, after.y);   // what was under the fingers stays there
    zoom.x += under.x - now.x;
    zoom.y += under.y - now.y;
    look();
  });
  for (const end of ['pointerup', 'pointercancel', 'pointerleave']) svg.addEventListener(end, e => down.delete(e.pointerId));
  svg.addEventListener('click', e => { if (!moved) choose(point(e.clientX, e.clientY)); });
}

/** The nearest place, so a finger need not be exact. */
function choose(at) {
  const using = activeTool();
  let best = null, limit = using === 'raider' ? .95 : .62;
  for (const p of sites()) {
    const d = using === 'road' ? Math.hypot(at.x - (p.x + p.x2) / 2, at.y - (p.y + p.y2) / 2) : Math.hypot(at.x - p.x, at.y - p.y);
    if (d < limit) { limit = d; best = p; }
  }
  if (best) { site = best; render(); }
}

const shorten = r => ({ x1: r.x + (r.x2 - r.x) * .2, y1: r.y + (r.y2 - r.y) * .2, x2: r.x + (r.x2 - r.x) * .8, y2: r.y + (r.y2 - r.y) * .8 });

function road(r, color) {
  // The dark line keeps a road clear on every ground; the paving on it is a picture of the real piece seen from above.
  const team = view.seats.findIndex(p => p.color === color), x = (r.x + r.x2) / 2, y = (r.y + r.y2) / 2;
  const paving = picture(`/PCE_Road_${team}.webp`, x, y, .86);
  paving.setAttribute('transform', `rotate(${Math.atan2(r.y2 - r.y, r.x2 - r.x) * 180 / Math.PI} ${x} ${y})`);
  return [s('line', { ...shorten(r), stroke: '#181612', 'stroke-width': .25, 'stroke-linecap': 'round' }), paving];
}

function drawPieces() {
  const using = activeTool(), places = sites(), key = JSON.stringify([view.roads, view.buildings, view.raiderX, view.raiderY, using, places, site && site.id]);
  if (key === drawn) return;
  drawn = key;
  const all = [], mine = view.seats[view.me].color;
  for (const r of view.roads) all.push(...road(r, view.seats[r.seat].color));
  if (using === 'raider') for (const p of places) all.push(s('polygon', { points: outline(p, .8), class: 'site-region' + (site && site.id === p.id ? ' on' : '') }));
  if (using === 'road') for (const p of places) if (!site || site.id !== p.id) all.push(s('line', { ...shorten(p), class: 'site-road' }));
  if (using === 'road' && site) all.push(...road(site, mine));
  const standing = view.buildings.map(b => [b.y, piece(`${b.city ? 'City' : 'Settlement'}_${b.seat}`, b.x, b.y, b.city ? .92 : .74)]);
  const robber = using === 'raider' && site ? site : { x: view.raiderX, y: view.raiderY };
  standing.push([robber.y + .2, piece('Raider', robber.x + .5, robber.y + .3, .95)]);
  all.push(...standing.sort((a, b) => a[0] - b[0]).map(x => x[1]));
  if (using === 'settlement' || using === 'city') {
    for (const p of places) if (!site || site.id !== p.id) all.push(s('circle', { cx: p.x, cy: p.y, r: using === 'city' ? .42 : .17, class: using === 'city' ? 'site-ring' : 'site' }));
    if (site) all.push(s('circle', { cx: site.x, cy: site.y, r: .46, class: 'site-ring on' }), piece(`${using === 'city' ? 'City' : 'Settlement'}_${view.me}`, site.x, site.y, using === 'city' ? .92 : .74));
  }
  pieces.replaceChildren(...all);
}

function place() {
  const using = activeTool();
  if (using !== 'raider') ask(`${using} ${site.id}`);
  else if (site.victims.length > 1) { sheet = { type: 'victim' }; render(); }
  else ask(`raider ${site.id} ${site.victims.length ? site.victims[0] : -1}`);
}

// --- actions and hand ------------------------------------------------------------------------------------------------

/** What it costs. What is missing in the hand stands back. */
function cost(amounts) {
  return h('span', { class: 'cost' }, amounts.flatMap((n, k) => Array.from({ length: n }, (_, i) => h('img', { src: `/ICO_${view.kinds[k].name}.webp`, alt: '', class: i < view.hand[k] ? '' : 'missing' }))));
}

function actions() {
  const free = !view.busy && !lost && !sending, main = view.phase === 'Main' && view.current === view.me, using = activeTool();
  const build = (id, label, image, amounts, possible, act) => h('button', { class: 'build' + (main && using === id ? ' on' : ''), disabled: !free || !main || !possible, onclick: act },
    h('img', { class: 'model', src: image, alt: '' }), h('span', {}, label), cost(amounts));
  const take = id => () => { tool = tool === id ? '' : id; site = null; render(); };
  const row = site ? [h('button', { onclick: () => { site = null; render(); } }, t('Elsewhere', 'Mudar local')),
      h('button', { class: 'primary', disabled: sending, onclick: place }, using === 'raider' ? t('Send the raiders', 'Mover o ladrão') : t(`Build the ${using}`, `Construir ${toolName(using)}`))]
    : view.canRoll ? [h('button', { class: 'primary', disabled: !free, onclick: () => ask('roll') }, die(3), die(5), t('Roll the dice', 'Lançar os dados'))]
    : [h('button', { disabled: !free || !view.canTrade, onclick: () => openTrade(-1) }, t('Trade', 'Trocar')), h('button', { class: 'primary', disabled: !free || !view.canEnd, onclick: () => ask('end') }, t('End turn', 'Terminar turno'))];
  return h('div', { class: 'actions' }, h('div', { class: 'builds' },
    build('road', t('Road', 'Estrada'), '/ICO_Road.webp', view.roadCost, view.roadSites.length, take('road')),
    build('settlement', t('Settlement', 'Povoação'), `/PCE_Settlement_${view.me}.webp`, view.settlementCost, view.settlementSites.length, take('settlement')),
    build('city', t('City', 'Cidade'), `/PCE_City_${view.me}.webp`, view.cityCost, view.citySites.length, take('city')),
    build('card', t('Card', 'Carta'), '/CARD_BackDevelopment.webp', view.cardCost, view.canBuy, () => ask('buy'))), h('div', { class: 'row' }, row));
}

/** The cards as a hand holds them: a fan that closes up when there are many. */
function hand() {
  const cards = [];
  view.hand.forEach((n, k) => { for (let i = 0; i < n; i++) cards.push({ src: kindCard(k), name: localName(view.kinds[k].name), count: i === 0 && n > 1 ? n : 0, open: () => { if (view.canTrade && !view.busy) openTrade(k); } }); });
  for (const c of view.cards) for (let i = 0; i < c.count; i++)
    cards.push({ development: c, name: localName(c.name), count: 0, open: () => { sheet = { type: 'card', kind: c.kind, take: zero() }; render(); } });
  if (!cards.length) return h('div', { class: 'hand' }, h('span', { class: 'empty' }, t('No cards in hand yet', 'Ainda não tens cartas')));

  const tall = innerHeight < 700 ? 118 : 156, wide = tall * .75, n = cards.length, bend = Math.min(15, n * 2.2);
  const swing = tall * .8 * Math.sin(bend * .6 * Math.PI / 180);   // turning moves the outer cards outwards
  const room = Math.min(app.clientWidth, 560) - wide - 36 - 2 * swing;
  const step = n > 1 ? Math.min(wide * .62, room / (n - 1)) : 0;
  return h('div', { class: 'hand' }, cards.map((c, i) => {
    const side = n > 1 ? i / (n - 1) * 2 - 1 : 0, w = c.development ? tall * .615 : wide;   // -1 at the left end, 1 at the right
    return h('button', { class: 'card', 'aria-label': c.name, onclick: c.open, style: {
      width: w + 'px', height: tall + 'px', marginLeft: -w / 2 + 'px', transform: `translate(${(i - (n - 1) / 2) * step}px, ${side * side * bend * 1.1}px) rotate(${side * bend * .6}deg)`
    } }, c.development ? development(c.development) : h('img', { src: c.src, alt: '' }), c.count > 0 && h('span', { class: 'badge' }, c.count));
  }));
}

addEventListener('resize', () => { if (parts.hand) render(); });

// --- sheets ----------------------------------------------------------------------------------------------------------

const close = () => { sheet = null; render(); };

/** What the match asks for comes before what the player opened. */
function currentSheet() {
  if (view.busy) return null;
  if (view.phase === 'Finished') return victory();
  if (view.discard > 0) {
    if (!sheet || sheet.type !== 'discard') sheet = { type: 'discard', take: zero() };
    return discard();
  }
  if (sheet && sheet.type === 'counter') return trade();
  const asked = view.offers.find(o => o.from !== view.me), own = view.offers.find(o => o.from === view.me);
  if (asked) return offer(asked);
  if (own) return waiting(own);
  if (!sheet) return null;
  if (sheet.type === 'trade') return trade();
  if (sheet.type === 'card') return card();
  if (sheet.type === 'victim' && site) return victim();
  return null;
}

function picker(amounts, limit, note) {
  return h('div', { class: 'picks' }, view.kinds.map((kind, k) => h('div', { class: 'pick' },
    h('button', { class: 'face', 'aria-label': t(`One more ${kind.name}`, `Mais uma unidade de ${localName(kind.name)}`), disabled: amounts[k] >= limit(k), onclick: () => { amounts[k]++; render(); } }, h('img', { src: kindCard(k), alt: '' })),
    amounts[k] > 0 && h('span', { class: 'badge' }, amounts[k]), note(k),
    h('button', { class: amounts[k] ? 'less' : 'less gone', 'aria-label': t(`One ${kind.name} less`, `Menos uma unidade de ${localName(kind.name)}`), onclick: () => { amounts[k]--; render(); } }, '−'))));
}
const pile = amounts => h('div', { class: 'deal' }, amounts.flatMap((n, k) => n ? [h('div', { class: 'pick' }, h('img', { src: kindCard(k), alt: localName(view.kinds[k].name) }), h('span', { class: 'badge' }, n))] : []));

function discard() {
  const picked = sum(sheet.take);
  return [h('h2', {}, t(`Give up ${view.discard} resources`, `Descarta ${view.discard} recursos`)), h('p', {}, t('You held too many when the raiders came.', 'Tinhas demasiados recursos quando o ladrão chegou.')),
    picker(sheet.take, k => picked >= view.discard ? 0 : view.hand[k], k => view.hand[k] + t(' in hand', ' na mão')),
    h('button', { class: 'primary', disabled: sending || picked !== view.discard, onclick: () => ask('discard ' + sheet.take) }, t(`Give up (${picked} of ${view.discard})`, `Descartar (${picked} de ${view.discard})`))];
}

function openTrade(k) {
  const give = zero();
  if (k >= 0) give[k] = 1;
  sheet = { type: 'trade', give, take: zero(), to: view.seats.map((_, i) => i).filter(i => i !== view.me) };
  render();
}

function trade() {
  const { give, take, to } = sheet, counter = sheet.type === 'counter', complete = sum(give) > 0 && sum(take) > 0;
  const bought = give.every((n, k) => n % view.ratios[k] === 0) ? sum(give.map((n, k) => n / view.ratios[k])) : -1;
  const bank = !counter && complete && bought === sum(take) && take.every((n, k) => n <= view.bank[k]);
  return [h('h2', {}, counter ? t('Your answer to ', 'A tua resposta a ') + nameOf(sheet.to[0]) : t('Trade', 'Trocar')),
    h('h3', {}, t('You give', 'Dás')), picker(give, k => take[k] ? 0 : view.hand[k], k => [view.hand[k] + t(' in hand', ' na mão'), h('br'), !counter && t('Bank ', 'Banco ') + `${view.ratios[k]}:1`]),
    h('h3', {}, t('You get', 'Recebes')), picker(take, k => give[k] ? 0 : 19, () => null),
    !counter && h('div', { class: 'partners' }, view.seats.map((seat, i) => i !== view.me && h('button', {
      class: to.includes(i) ? 'on' : '', 'aria-pressed': String(to.includes(i)), style: { borderColor: seat.color },
      onclick: () => { sheet.to = to.includes(i) ? to.filter(x => x !== i) : [...to, i]; render(); }
    }, seat.name))),
    h('div', { class: 'row' }, h('button', { onclick: close }, t('Close', 'Fechar')),
      !counter && h('button', { class: bank ? 'primary' : '', disabled: sending || !bank, onclick: () => ask(`bank ${give} ${take}`) }, t('Bank', 'Banco')),
      h('button', { class: bank ? '' : 'primary', disabled: sending || !complete || !to.length, onclick: () => ask(`offer ${give} ${take} ${sheet.to} ${sheet.offer || 0}`) }, t('Offer', 'Propor')))];
}

function offer(o) {
  return [h('h2', {}, nameOf(o.from) + t(' offers a trade', ' propõe uma troca')), h('h3', {}, t('You get', 'Recebes')), pile(o.give), h('h3', {}, t('You give', 'Dás')), pile(o.want),
    !o.payable && h('p', { class: 'problem' }, t('You do not have what they ask for.', 'Não tens os recursos pedidos.')),
    h('div', { class: 'row' }, h('button', { disabled: sending, onclick: () => ask(`answer ${o.id} 0`) }, t('Decline', 'Recusar')),
      h('button', { disabled: sending || !sum(view.hand), onclick: () => {
        sheet = { type: 'counter', offer: o.id, give: o.want.map((n, k) => Math.min(n, view.hand[k])), take: [...o.give], to: [o.from] }; render();
      } }, t('Change', 'Alterar')),
      h('button', { class: 'primary', disabled: sending || !o.payable, onclick: () => ask(`answer ${o.id} 1`) }, t('Accept', 'Aceitar')))];
}

function waiting(o) {
  return [h('h2', {}, t('Your offer is on the table', 'Proposta enviada')), h('p', {}, words(o.give) + t(' for ', ' por ') + words(o.want) + t('. Still thinking: ', '. À espera de resposta de ') + o.waiting.map(nameOf).join(', ') + '.'),
    h('button', { disabled: sending, onclick: () => ask('cancel ' + o.id) }, t('Withdraw', 'Retirar proposta'))];
}

function card() {
  const c = view.cards.find(x => x.kind === sheet.kind);
  if (!c) return null;
  const play = (take, kind) => ask(`card ${c.kind} ${take} ${kind}`), picked = sum(sheet.take);
  const parts = [h('div', { class: 'showcard' }, development(c),
    h('div', {}, h('h2', {}, localName(c.name)), h('p', {}, t(c.text, descriptions[c.name] || c.text)), c.obstacle && h('p', { class: 'problem' }, message(c.obstacle))))];
  const keepIt = h('button', { onclick: close }, c.obstacle ? t('Close', 'Fechar') : t('Keep the card', 'Guardar carta'));
  if (c.obstacle) return [...parts, keepIt];
  if (c.effect === 'TakeFromBank') return [...parts, picker(sheet.take, k => picked >= c.amount ? 0 : view.bank[k], k => view.bank[k] + t(' in bank', ' no banco')),
    h('div', { class: 'row' }, keepIt, h('button', { class: 'primary', disabled: sending || picked !== c.amount, onclick: () => play(sheet.take, -1) }, t(`Play (${picked} of ${c.amount})`, `Jogar (${picked} de ${c.amount})`)))];
  if (c.effect === 'LevyResource') return [...parts, h('h3', {}, t('Which resource do you name?', 'Que recurso escolhes?')), h('div', { class: 'picks' }, view.kinds.map((kind, k) => h('div', { class: 'pick' },
    h('button', { class: 'face', 'aria-label': localName(kind.name), disabled: sending, onclick: () => play(zero(), k) }, h('img', { src: kindCard(k), alt: '' }))))), keepIt];
  return [...parts, h('div', { class: 'row' }, keepIt, h('button', { class: 'primary', disabled: sending, onclick: () => play(zero(), -1) }, t('Play', 'Jogar')))];
}

function victim() {
  return [h('h2', {}, t('Who do the raiders rob?', 'A quem queres roubar?')), ...site.victims.map(v => h('button', { style: { borderLeft: `6px solid ${view.seats[v].color}` }, disabled: sending,
    onclick: () => ask(`raider ${site.id} ${v}`) }, `${nameOf(v)}, ${view.players[v].resources}` + t(' in hand', ' na mão'))), h('button', { onclick: close }, t('Choose another region', 'Escolher outro hexágono'))];
}

function victory() {
  const order = view.players.map((p, i) => i).sort((a, b) => view.players[b].points - view.players[a].points);
  return [h('h2', {}, view.winner === view.me ? t('You win', 'Ganhaste') : nameOf(view.winner) + t(' wins', ' ganhou')),
    ...order.map(i => h('div', { class: 'standing', style: { borderColor: view.seats[i].color } }, nameOf(i), h('b', {}, view.players[i].points + t(' points', ' pontos')))),
    h('p', {}, t('Stay here to play again.', 'Fica aqui para voltares a jogar.'))];
}

if (token) connect();
render();
