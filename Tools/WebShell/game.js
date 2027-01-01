// The page around the game: downloads it, shows progress and problems, and does the few things only a page can do.
(() => {
  'use strict';
  const $ = id => document.getElementById(id);
  const canvas = $('unity-canvas');
  const toggles = document.querySelectorAll('[data-lang]');
  const LANGUAGE = 'hexoria.page.language'; // the game reads and writes it too (HexoriaBrowser.jslib)
  const labels = {
    loading: ['Loading the island…', 'A carregar a ilha…'],
    opening: ['Opening the game…', 'A abrir o jogo…'],
    invited: ['You are invited to room {0}.', 'Tens um convite para a sala {0}.'],
    retry: ['Try again', 'Tentar novamente'],
    fullscreen: ['Full screen', 'Ecrã inteiro'],
    share: ['Copy this invitation', 'Copia este convite'],
    copy: ['Copy', 'Copiar'],
    copied: ['Copied', 'Copiado'],
    close: ['Close', 'Fechar'],
    turn: ['Turn your phone on its side. The board and your cards need the width.', 'Roda o telemóvel. O tabuleiro e as tuas cartas precisam da largura.'],
    stay: ['Go on like this', 'Continuar assim'],
    file: ['Open the game through its website. A local file cannot start the game.', 'Abre o jogo através do site. Um ficheiro local não permite iniciar o jogo.'],
    unsupported: ['This browser needs WebGL 2 and WebAssembly. Try an up-to-date desktop browser with hardware acceleration enabled.', 'É necessário ter WebGL 2 e WebAssembly. Usa um navegador atualizado num computador com aceleração gráfica ativa.'],
    assets: ['Could not download the game. Check your connection and try again.', 'Não foi possível descarregar o jogo. Verifica a ligação e tenta novamente.'],
    launch: ['The game could not start. Close other tabs and try again. If this continues, contact the host.', 'Não foi possível iniciar o jogo. Fecha outros separadores e tenta novamente. Se o problema persistir, contacta o anfitrião.'],
    crashed: ['The game stopped. Reload the page to come back.', 'O jogo parou. Recarrega a página para voltares.']
  };
  let issue = null, opening = false;
  let language = /^pt\b/i.test(navigator.language) ? 'pt-PT' : 'en';
  try { language = { en: 'en', pt: 'pt-PT', 'pt-PT': 'pt-PT' }[localStorage.getItem(LANGUAGE)] ?? language; } catch {}
  const text = key => labels[key][language === 'pt-PT' ? 1 : 0];

  const room = /^#room=([A-Za-z0-9]{1,12})$/.exec(location.hash)?.[1].toUpperCase();
  function translate() {
    document.documentElement.lang = language;
    for (const button of toggles) button.setAttribute('aria-pressed', String(button.dataset.lang === language));
    $('status').textContent = text(opening ? 'opening' : 'loading');
    $('invited').hidden = !room;
    if (room) $('invited').textContent = text('invited').replace('{0}', room);
    $('fullscreen').textContent = text('fullscreen');
    $('retry').textContent = text('retry');
    $('share-title').textContent = text('share');
    $('share-copy').textContent = text('copy');
    $('share-close').textContent = text('close');
    $('turn-text').textContent = text('turn');
    $('turn-close').textContent = text('stay');
    if (issue) $('issue').textContent = text(issue);
  }
  function choose(next) {
    language = next;
    try { localStorage.setItem(LANGUAGE, language); } catch {}
    translate();
  }
  for (const button of toggles) button.onclick = () => choose(button.dataset.lang);
  choose(language); // the game starts in the same language

  function fail(key) {
    if (issue) return;
    issue = key;
    $('welcome').hidden = false;
    $('loading').hidden = true;
    $('issue').hidden = false;
    $('retry').hidden = key === 'file';
    translate();
  }
  $('retry').onclick = () => location.reload();
  if (location.protocol === 'file:') return fail('file');
  if (!window.hexoriaBuild) return fail('assets');
  if (!window.WebAssembly || !window.WebGL2RenderingContext || !window.DecompressionStream) return fail('unsupported');

  // --- a hidden tab goes on playing -----------------------------------------------------------------------------------
  // Unity draws and plays in animation frames, and browsers give none to a hidden tab. A match hosted there would stop for
  // everybody, so a worker provides the beat instead. Timers get the same help, because Unity uses them with a frame limit.
  const HIDDEN_PAUSE = 200; // milliseconds: enough for messages and clocks, little work for the computer
  const LONGEST_HELPED_TIMER = 1000;
  const frame = window.requestAnimationFrame.bind(window), noFrame = window.cancelAnimationFrame.bind(window);
  const later = window.setTimeout.bind(window), notLater = window.clearTimeout.bind(window);
  const frames = new Map(), timers = new Map();
  let lastFrame = 0;
  function play(time) {
    const due = [...frames.values()];
    frames.clear();
    for (const { run, real } of due) { noFrame(real); run(time); }
  }
  window.requestAnimationFrame = run => {
    const id = ++lastFrame;
    frames.set(id, { run, real: frame(time => { if (frames.delete(id)) run(time); }) });
    return id;
  };
  window.cancelAnimationFrame = id => {
    const waiting = frames.get(id);
    if (waiting) noFrame(waiting.real);
    frames.delete(id);
  };
  window.setTimeout = (run, pause = 0, ...values) => {
    if (typeof run !== 'function' || !(pause <= LONGEST_HELPED_TIMER)) return later(run, pause, ...values);
    const id = later(() => { timers.delete(id); run(...values); }, pause);
    timers.set(id, { at: performance.now() + pause, run: () => run(...values) });
    return id;
  };
  window.clearTimeout = id => { timers.delete(id); notLater(id); };
  const pulse = new Worker('pulse.js');
  pulse.onmessage = () => {
    if (!document.hidden) return;
    const now = performance.now();
    for (const [id, timer] of [...timers]) if (timer.at <= now && timers.delete(id)) { notLater(id); timer.run(); }
    play(now);
  };
  const beat = () => pulse.postMessage(document.hidden ? HIDDEN_PAUSE : 0);
  document.addEventListener('visibilitychange', beat);
  beat();

  // --- what the game asks the page for --------------------------------------------------------------------------------
  // Another invitation pasted into this tab changes only the part after "#", which does not load anything by itself.
  window.addEventListener('hashchange', () => { if (/^#room=\w+$/.test(location.hash)) location.reload(); });
  let matchRuns = false, inRoom = false;
  function guard() {
    window.removeEventListener('beforeunload', ask);
    if (matchRuns || inRoom) window.addEventListener('beforeunload', ask);
  }
  const ask = event => { event.preventDefault(); event.returnValue = ''; }; // the browser shows its own question
  let farewell = null;
  window.hexoriaPage = {
    /** Empty for the first tab. Others get a name, because the tabs of one browser share what the game stores. */
    profile: '',
    /** In a room the address of the page is its invitation, so a reload leads back and the address can be sent to friends. */
    room(code) {
      history.replaceState(null, '', code ? `#room=${code}` : location.pathname);
      inRoom = !!code;
      guard();
    },
    /** What to ask the room service when the page closes: that it chooses another host at once. */
    farewell(url, token) { farewell = url ? { url, token } : null; },
    /** A match is running. Leaving the page by accident would interrupt it, and a room closes without its last player. */
    playing(on) { matchRuns = on; guard(); },
    /** Shown when the browser does not let the game write to the clipboard. A real button always may. */
    share(content) {
      $('share-text').value = content;
      $('share-copy').textContent = text('copy');
      if (!$('share').open) $('share').showModal();
      $('share-text').select();
    },
    language(code) { choose(code === 'pt' ? 'pt-PT' : 'en'); }
  };
  window.addEventListener('pagehide', () => {
    if (farewell) fetch(farewell.url, { method: 'DELETE', headers: { Authorization: `Bearer ${farewell.token}` }, keepalive: true }).catch(() => {});
  });
  const TABS = 8, TAB = 'hexoria.tab', RELEASE = 1500; // milliseconds for a page that is being reloaded to let go of its lock
  /** The lock lasts as long as the tab. True when this tab has it now. */
  const takeTab = (tab, options) => new Promise(done => navigator.locks.request(`hexoria-tab-${tab}`, options, lock => {
    done(!!lock);
    return lock && new Promise(() => {});
  }).catch(() => done(false)));
  /** A reload takes the same place again, also when an earlier one is free by now. A copied tab finds it taken and gets another. */
  async function takeProfile() {
    if (!navigator.locks) return '';
    let own = 0;
    try { own = +sessionStorage.getItem(TAB) || 0; } catch {}
    let mine = own && await takeTab(own, { signal: AbortSignal.timeout(RELEASE) }) ? own : 0;
    for (let tab = 1; !mine && tab <= TABS; tab++) if (await takeTab(tab, { ifAvailable: true })) mine = tab;
    try { sessionStorage.setItem(TAB, mine || 1); } catch {}
    return mine > 1 ? `tab${mine}` : '';
  }
  $('share-copy').onclick = async () => {
    $('share-text').select();
    try { await navigator.clipboard.writeText($('share-text').value); }
    catch { if (!document.execCommand('copy')) return; }
    $('share-copy').textContent = text('copied');
    later(() => $('share').close(), 700);
  };
  $('share-close').onclick = () => $('share').close();
  $('share').onclose = () => canvas.focus();
  // Unity listens on the window. Typing and copying in the dialog is not meant for the game.
  for (const type of ['keydown', 'keyup', 'keypress']) $('share').addEventListener(type, event => event.stopPropagation());

  // --- phones held upright --------------------------------------------------------------------------------------------
  // The hint covers the game only once it runs, goes away when the phone is turned, and can be refused.
  const upright = window.matchMedia('(orientation: portrait) and (max-width: 600px) and (pointer: coarse)');
  let refused = false;
  const hint = () => { $('turn').hidden = refused || !upright.matches || !$('welcome').hidden; };
  upright.addEventListener('change', hint);
  $('turn-close').onclick = () => { refused = true; hint(); canvas.focus(); };

  // Unity 6000.7 fails on every touch where the browser can pause WebAssembly (issuetracker.unity.com/issues/28227). Without
  // that ability it works as it does in Safari and Firefox, and this game needs nothing else from it.
  delete WebAssembly.promising;

  // --- loading ---------------------------------------------------------------------------------------------------------
  const { loaderUrl, payloads, ...config } = window.hexoriaBuild;
  const DOWNLOAD = 0.85; // share of the progress bar
  const TYPES = { codeUrl: 'application/wasm', frameworkUrl: 'application/javascript' };
  const ATTEMPTS = 3;
  Object.assign(config, {
    arguments: [], streamingAssetsUrl: 'StreamingAssets', autoSyncPersistentDataPath: true,
    fullscreenElementID: 'unity-fullscreen-container',
    // The browser keeps the downloaded files itself. Unity's own store would save a second copy on every visit, because the
    // unpacked files have a new address each time.
    cacheControl: () => 'no-store',
    devicePixelRatio: Math.min(window.devicePixelRatio || 1, 2),
    showBanner: (message, type) => {
      if (type !== 'error') return;
      // Unity can include HTML and request URLs in diagnostics. Never echo those in the page.
      console.error(message);
      if (/webgl|webassembly.*support/i.test(message)) fail('unsupported');
      else if (/download|fetch|decompress|content-encoding|404/i.test(message)) fail('assets');
      else fail(opening ? 'crashed' : 'launch');
    }
  });
  $('version').textContent = config.productVersion;

  const total = Object.values(payloads).reduce((sum, payload) => sum + payload.bytes, 0);
  let loaded = 0;
  function show(share) {
    $('progress').value = share;
    $('percent').textContent = Math.floor(share * 100) + '%';
  }

  async function download(url) {
    for (let attempt = 1; ; attempt++) {
      let received = 0;
      try {
        const response = await fetch(url);
        if (!response.ok) throw Error(`${response.status} ${url}`);
        const pieces = [], reader = response.body.getReader();
        for (;;) {
          const { done, value } = await reader.read();
          if (done) return new Blob(pieces);
          pieces.push(value);
          received += value.length;
          loaded += value.length;
          show(DOWNLOAD * Math.min(1, loaded / total));
        }
      } catch (error) {
        loaded -= received;
        if (attempt === ATTEMPTS) throw error;
        await new Promise(done => later(done, 1000 * attempt));
      }
    }
  }

  async function unpack(key, { parts, bytes, size }) {
    const packed = new Blob(await Promise.all(parts.map(download)));
    if (packed.size !== bytes) throw Error(`${key}: ${packed.size} of ${bytes} bytes`);
    const stream = packed.stream().pipeThrough(new DecompressionStream('gzip'));
    const content = await new Response(stream, { headers: { 'Content-Type': TYPES[key] ?? 'application/octet-stream' } }).blob();
    if (content.size !== size) throw Error(`${key}: unpacked to ${content.size} of ${size} bytes`);
    return [key, URL.createObjectURL(content)];
  }

  const script = new Promise((done, failed) => {
    const loader = document.createElement('script');
    loader.src = loaderUrl;
    loader.onload = done;
    loader.onerror = () => failed(Error('loader'));
    document.head.appendChild(loader);
  });

  (async () => {
    let addresses = [];
    try {
      addresses = await Promise.all(Object.entries(payloads).map(([key, payload]) => unpack(key, payload)));
      await script;
      window.hexoriaPage.profile = await takeProfile();
    } catch (error) {
      console.error('Game files', error);
      return fail('assets');
    }
    Object.assign(config, Object.fromEntries(addresses));
    opening = true;
    translate();
    try {
      const instance = await createUnityInstance(canvas, config, value => show(DOWNLOAD + value * (1 - DOWNLOAD)));
      if (issue) return;
      $('welcome').hidden = true;
      hint();
      document.querySelector('footer').hidden = false;
      $('expand').hidden = !document.fullscreenEnabled;
      $('expand').onclick = () => { canvas.focus(); instance.SetFullscreen(1); };
      canvas.focus();
    } catch (error) {
      console.error('Unity startup', error);
      fail('launch');
    } finally {
      for (const [, address] of addresses) URL.revokeObjectURL(address);
    }
  })();
})();
