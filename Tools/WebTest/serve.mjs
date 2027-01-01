// Serves the packed site on this computer the way Cloudflare Pages does: same _headers file, same types, a real 404.
//   node Tools/WebTest/serve.mjs [folder, default Build/WebSite] [port, default 8080]
import { createReadStream } from 'node:fs';
import { readFile, stat } from 'node:fs/promises';
import { createServer } from 'node:http';
import { extname, join, normalize, resolve, sep } from 'node:path';
import { fileURLToPath } from 'node:url';

const TYPES = {
  '.html': 'text/html; charset=utf-8', '.js': 'application/javascript', '.css': 'text/css; charset=utf-8', '.svg': 'image/svg+xml',
  '.jpg': 'image/jpeg', '.webp': 'image/webp', '.png': 'image/png', '.ttf': 'font/ttf', '.woff2': 'font/woff2', '.txt': 'text/plain; charset=utf-8',
  '.json': 'application/json', '.wasm': 'application/wasm'
};

/** The rules of a _headers file: later rules add to earlier ones, and "! Name" takes one away. */
function parse(text) {
  const rules = [];
  for (const line of text.split(/\r?\n/)) {
    if (!line.trim() || line.trimStart().startsWith('#')) continue;
    if (!/^\s/.test(line)) rules.push({ match: new RegExp('^' + line.trim().split('*').map(s => s.replace(/[.+?^${}()|[\]\\]/g, '\\$&')).join('.*') + '$'), lines: [] });
    else rules.at(-1).lines.push(line.trim());
  }
  return path => {
    const headers = {};
    for (const { match, lines } of rules) if (match.test(path)) for (const line of lines) {
      if (line.startsWith('! ')) { delete headers[line.slice(2).toLowerCase()]; continue; }
      const at = line.indexOf(':'), name = line.slice(0, at).trim().toLowerCase(), value = line.slice(at + 1).trim();
      headers[name] = headers[name] ? `${headers[name]}, ${value}` : value;
    }
    return headers;
  };
}

export async function serve(folder, port = 0) {
  const root = resolve(folder);
  const headersFor = parse(await readFile(join(root, '_headers'), 'utf8').catch(() => ''));
  const server = createServer(async (request, response) => {
    let path = decodeURIComponent(new URL(request.url, 'http://localhost').pathname);
    if (path.endsWith('/')) path += 'index.html';
    let file = normalize(join(root, path)), status = 200;
    let info = file.startsWith(root + sep) && !path.startsWith('/_') ? await stat(file).catch(() => null) : null;
    if (!info?.isFile()) { file = join(root, '404.html'); info = await stat(file).catch(() => null); status = 404; }
    if (!info) { response.writeHead(404).end(); return; }
    const tag = `"${info.size.toString(16)}-${Math.floor(info.mtimeMs).toString(16)}"`;
    const headers = { 'cache-control': 'public, max-age=0, must-revalidate', ...(status === 200 ? headersFor(path) : {}), etag: tag, 'content-type': TYPES[extname(file)] ?? 'application/octet-stream' };
    if (status === 200 && request.headers['if-none-match'] === tag) { response.writeHead(304, headers).end(); return; }
    response.writeHead(status, { ...headers, 'content-length': info.size });
    if (request.method === 'HEAD') response.end();
    else createReadStream(file).on('error', () => response.destroy()).pipe(response);
  });
  await new Promise((done, fail) => server.once('error', fail).listen(port, '127.0.0.1', done));
  return { url: `http://127.0.0.1:${server.address().port}/`, close: () => new Promise(done => { server.closeAllConnections(); server.close(done); }) };
}

if (process.argv[1] === fileURLToPath(import.meta.url)) {
  const folder = process.argv[2] ?? fileURLToPath(new URL('../../Build/WebSite', import.meta.url));
  console.log((await serve(folder, Number(process.argv[3] ?? 8080))).url);
}
