(() => {
  'use strict';
  const $ = id => document.getElementById(id);
  const canvas = $('unity-canvas');
  const toggles = document.querySelectorAll('[data-lang]');
  const labels = {
    loading: ['Loading the island…', 'A carregar a ilha…'],
    opening: ['Opening the game…', 'A abrir o jogo…'],
    retry: ['Try again', 'Tentar novamente'],
    fullscreen: ['Full screen', 'Ecrã inteiro'],
    file: ['Open the game through its website. A local file cannot start the game.', 'Abre o jogo através do site. Um ficheiro local não permite iniciar o jogo.'],
    unsupported: ['This browser needs WebGL 2 and WebAssembly. Try an up-to-date desktop browser with hardware acceleration enabled.', 'É necessário ter WebGL 2 e WebAssembly. Usa um navegador atualizado num computador com aceleração gráfica ativa.'],
    assets: ['Could not download the game. Check your connection and try again.', 'Não foi possível descarregar o jogo. Verifica a ligação e tenta novamente.'],
    launch: ['The game could not start. Close other tabs and try again. If this continues, contact the host.', 'Não foi possível iniciar o jogo. Fecha outros separadores e tenta novamente. Se o problema persistir, contacta o anfitrião.']
  };
  let issue = null;
  let language = 'en';
  try { if (localStorage.getItem('hexoria.page.language') === 'pt-PT') language = 'pt-PT'; } catch {}

  function translate() {
    document.documentElement.lang = language;
    for (const button of toggles) button.setAttribute('aria-pressed', String(button.dataset.lang === language));
    const text = key => labels[key][language === 'pt-PT' ? 1 : 0];
    $('status').textContent = text($('progress').value >= .9 ? 'opening' : 'loading');
    $('fullscreen').textContent = text('fullscreen');
    $('retry').textContent = text('retry');
    if (issue) $('issue').textContent = text(issue);
  }
  for (const button of toggles) {
    button.onclick = () => {
      language = button.dataset.lang;
      try { localStorage.setItem('hexoria.page.language', language); } catch {}
      translate();
    };
  }
  translate();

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
  if (!window.WebAssembly || !window.WebGL2RenderingContext) return fail('unsupported');

  const {loaderUrl, chunks = {}, ...config} = window.hexoriaBuild;
  config.arguments = [];
  config.streamingAssetsUrl = 'StreamingAssets';
  config.fullscreenElementID = 'unity-fullscreen-container';
  config.autoSyncPersistentDataPath = true;
  config.showBanner = (message, type) => {
    if (type !== 'error') return;
    // Unity can include HTML and request URLs in diagnostics. Never echo those in the page.
    if (/webgl|webassembly.*support/i.test(message)) fail('unsupported');
    else if (/download|fetch|decompress|content-encoding|404/i.test(message)) fail('assets');
    else fail('launch');
  };
  $('version').textContent = config.productVersion;
  const loader = document.createElement('script');
  loader.src = loaderUrl;
  loader.onerror = () => fail('assets');
  loader.onload = async () => {
    const temporary = [];
    const payloads = Object.entries(chunks);
    const reserved = payloads.length ? 0.4 : 0;
    try {
      if (payloads.length && !window.DecompressionStream) return fail('unsupported');
      let loaded = 0;
      const total = payloads.reduce((sum, [, spec]) => sum + spec.bytes, 0);
      for (const [key, spec] of payloads) {
        const parts = await Promise.all(spec.parts.map(async url => {
          const response = await fetch(url);
          if (!response.ok) throw Error('Missing build part');
          const part = await response.blob();
          loaded += part.size;
          $('progress').value = reserved * loaded / total;
          $('percent').textContent = Math.floor($('progress').value * 100) + '%';
          return part;
        }));
        const packed = new Blob(parts);
        if (packed.size !== spec.bytes) throw Error('Incomplete build');
        const stream = packed.stream().pipeThrough(new DecompressionStream('gzip'));
        const type = key === 'codeUrl' ? 'application/wasm' : 'application/octet-stream';
        const blob = await new Response(stream, {headers: {'Content-Type': type}}).blob();
        config[key] = URL.createObjectURL(blob);
        temporary.push(config[key]);
      }
    } catch (e) {
      temporary.forEach(url => URL.revokeObjectURL(url));
      console.error('Game payload', e);
      return fail('assets');
    }
    try {
      const instance = await createUnityInstance(canvas, config, value => {
        value = reserved + value * (1 - reserved);
        $('progress').value = value;
        $('percent').textContent = Math.floor(value * 100) + '%';
        if (value >= .9) translate();
      });
      if (issue) return;
      $('welcome').hidden = true;
      document.querySelector('footer').hidden = false;
      $('expand').hidden = !document.fullscreenEnabled;
      $('expand').onclick = () => { canvas.focus(); instance.SetFullscreen(1); };
      canvas.focus();
    } catch (e) { console.error('Unity startup', e); fail('launch'); }
    finally { temporary.forEach(url => URL.revokeObjectURL(url)); }
  };
  document.head.appendChild(loader);
})();
