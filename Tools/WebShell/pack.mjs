// Turns Unity's Web build into the site that is published. Works the same on macOS and Windows.
//   node Tools/WebShell/pack.mjs [source, default Build/WebGL] [destination, default Build/WebSite] [--test]
// --test accepts the build for the browser tests, which must never be published.
// HEXORIA_SITE is the public address, used for the picture that chats show next to a link.
// The destination is replaced as a whole, so it never holds files of an older version.
import { createHash } from 'node:crypto';
import { rmSync } from 'node:fs';
import { chmod, cp, mkdir, mkdtemp, readFile, readdir, rename, rm, stat, writeFile } from 'node:fs/promises';
import { basename, dirname, join, relative, resolve, sep } from 'node:path';
import { fileURLToPath } from 'node:url';
import { gunzipSync } from 'node:zlib';

const MB = 1024 * 1024;
const PART = 16 * MB;
// Cloudflare Pages: 25 MiB a file, and 1000 files when the folder is dropped on the dashboard.
const LARGEST_FILE = 25 * MB, MOST_FILES = 1000;

const shell = dirname(fileURLToPath(import.meta.url)), root = resolve(shell, '../..');
const test = process.argv.includes('--test'), folders = process.argv.slice(2).filter(a => a !== '--test');
const source = resolve(folders[0] ?? join(root, 'Build/WebGL'));
const site = resolve(folders[1] ?? join(root, 'Build/WebSite'));
const address = new URL(process.env.HEXORIA_SITE ?? 'https://jogar.tugle.pt/').href;
const art = join(root, 'Hexoria/Assets');
const exists = path => stat(path).then(() => true, () => false);

if (site === source || site.startsWith(source + sep) || source.startsWith(site + sep)) throw Error('Keep the site apart from the Unity output.');
if (await exists(site) && (await readdir(site)).length && !await exists(join(site, 'hexoria-build.js')))
  throw Error(`${site} holds something else. Choose an empty folder or an earlier Hexoria site.`);

// Unity writes the real file names, which change with the content, into the page it generates.
const page = await readFile(join(source, 'index.html'), 'utf8');
const files = {};
for (const key of ['loaderUrl', 'dataUrl', 'frameworkUrl', 'codeUrl']) {
  const name = page.match(new RegExp(`^\\s*(?:var\\s+|const\\s+|let\\s+)?${key}\\s*[:=]\\s*buildUrl\\s*\\+\\s*"/([\\w.-]+)"`, 'm'))?.[1];
  if (!name) throw Error(`Unity's page does not name ${key}. Build with the Default template.`);
  files[key] = name;
}
const settings = {};
for (const key of ['companyName', 'productName', 'productVersion']) {
  const value = page.match(new RegExp(`^\\s*${key}\\s*:\\s*("(?:[^"\\\\]|\\\\.)*")`, 'm'))?.[1];
  if (!value) throw Error(`Unity's page does not name ${key}.`);
  settings[key] = JSON.parse(value);
}

// Made next to the site under a name nobody uses, and gone again if anything below fails.
await mkdir(dirname(site), { recursive: true });
const fresh = await mkdtemp(`${site}.new-`);
process.on('exit', () => rmSync(fresh, { recursive: true, force: true }));
await mkdir(join(fresh, 'Build'), { recursive: true });

// The page downloads and unpacks the large files itself: that works on any static host and shows real progress.
const payloads = {};
for (const key of ['frameworkUrl', 'dataUrl', 'codeUrl']) {
  const bytes = await readFile(join(source, 'Build', files[key]));
  if (bytes[0] !== 31 || bytes[1] !== 139) throw Error(`${files[key]} is not gzip. Build with Hexoria > Build Web.`);
  const content = gunzipSync(bytes), size = content.length; // also proves that the file is intact
  if (key === 'frameworkUrl' && content.includes('hexoriaProbe') !== test)
    throw Error(test ? 'This is not the build for browser tests.' : 'This build is for browser tests: it has no sound and can play by itself. Publish the one from Hexoria > Build Web.');
  const parts = [];
  for (let at = 0; at < bytes.length; at += PART) {
    const name = `Build/${files[key]}${bytes.length > PART ? `.part${parts.length}` : ''}`;
    await writeFile(join(fresh, name), bytes.subarray(at, at + PART));
    parts.push(name);
  }
  const joined = createHash('sha256');
  for (const part of parts) joined.update(await readFile(join(fresh, part)));
  if (joined.digest('hex') !== createHash('sha256').update(bytes).digest('hex')) throw Error(`The parts of ${files[key]} do not add up.`);
  payloads[key] = { parts, bytes: bytes.length, size };
}
await cp(join(source, 'Build', files.loaderUrl), join(fresh, 'Build', files.loaderUrl));

// The page for phones is served by the computer that hosts a local match, which a browser cannot do.
if (await exists(join(source, 'StreamingAssets')))
  await cp(join(source, 'StreamingAssets'), join(fresh, 'StreamingAssets'), { recursive: true, filter: path => basename(path) !== 'Phone' });

for (const name of ['hexoria.svg', 'sea.svg', 'compass.svg', 'fonts/YoungSerif-Regular.ttf', 'fonts/InstrumentSans-Regular.ttf'])
  await cp(join(root, 'Landing/assets', name), join(fresh, 'assets', name));
await cp(join(shell, 'assets'), join(fresh, 'assets'), { recursive: true });
for (const name of await readdir(join(art, 'Art/Fonts')))
  if (name.endsWith('-OFL.txt')) await cp(join(art, 'Art/Fonts', name), join(fresh, 'licenses', name));
await cp(join(art, 'TextMesh Pro/Fonts/LiberationSans - OFL.txt'), join(fresh, 'licenses/LiberationSans-OFL.txt'));
await writeFile(join(fresh, 'index.html'), (await readFile(join(shell, 'index.html'), 'utf8')).replaceAll('{{site}}', address));
for (const name of ['404.html', 'game.js', 'game.css', 'pulse.js', '_headers']) await cp(join(shell, name), join(fresh, name));

const build = { ...settings, loaderUrl: `Build/${files.loaderUrl}`, payloads };
await writeFile(join(fresh, 'hexoria-build.js'), `window.hexoriaBuild = ${JSON.stringify(build).replaceAll('<', '\\u003c')};\n`);

const all = (await readdir(fresh, { recursive: true, withFileTypes: true })).filter(f => f.isFile()).map(f => join(f.parentPath, f.name));
let total = 0;
for (const path of all) {
  const { size } = await stat(path);
  total += size;
  if (size > LARGEST_FILE) throw Error(`${relative(fresh, path)} is larger than 25 MiB. Cloudflare Pages would refuse it.`);
}
if (all.length > MOST_FILES) throw Error(`${all.length} files. The Cloudflare dashboard accepts ${MOST_FILES}.`);

await rm(site, { recursive: true, force: true });
await rename(fresh, site);
if (process.platform !== 'win32') await chmod(site, 0o755); // the temporary folder was private
const mb = bytes => (bytes / MB).toFixed(1) + ' MB';
console.log(`Hexoria ${settings.productVersion}: ${all.length} files, ${mb(total)} in ${site}`);
for (const [key, p] of Object.entries(payloads)) console.log(`  ${key.replace('Url', '').padEnd(9)} ${mb(p.bytes)} to download, ${mb(p.size)} unpacked, ${p.parts.length} part(s)`);
