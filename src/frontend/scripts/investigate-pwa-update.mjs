// Local diagnosis of the EXISTING production worker. Not a dev-server E2E test,
// installed-device simulation, update UI, or deployment command.
import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import { cp, mkdir, mkdtemp, readFile, writeFile } from 'node:fs/promises';
import { createServer } from 'node:http';
import { extname, join, relative, resolve } from 'node:path';
import { spawnSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import { chromium, devices, expect } from '@playwright/test';

const frontend = fileURLToPath(new URL('../', import.meta.url));
const artifactArgument = process.argv.indexOf('--artifacts');
assert.ok(artifactArgument >= 0 && process.argv[artifactArgument + 1],
  'Pass --artifacts <private local directory>; fixtures and evidence stay outside the source tree.');
const artifacts = resolve(process.argv[artifactArgument + 1]);
await mkdir(artifacts, { recursive: true });
const fixtures = await mkdtemp(join(artifacts, 'shell-versions-'));
const build = join(frontend, 'dist/game-library/browser');
const host = JSON.parse(await readFile(join(frontend, 'vercel.json'), 'utf8'));
const headers = Object.fromEntries(host.headers.find(rule => rule.source === '/(.*)').headers
  .map(header => [header.key, header.value]));
const config = JSON.parse(await readFile(join(frontend, 'ngsw-config.json'), 'utf8'));
assert.equal(config.dataGroups, undefined);
assert.ok(config.assetGroups.every(group => !group.resources.urls));
// Only synthetic build inputs may be used for this local investigation.
const generated = await readFile(join(frontend, 'src/environments/environment.qa.generated.ts'), 'utf8');
assert.ok(generated.includes('https://api.pwa-local.invalid'));
assert.ok(generated.includes('sb_publishable_synthetic-pwa-investigation-only'));
await readFile(join(build, 'ngsw-worker.js'));

const manifests = {};
for (const version of ['A', 'B']) {
  const directory = join(fixtures, version);
  await cp(build, directory, { recursive: true });
  const index = await readFile(join(directory, 'index.html'), 'utf8');
  assert.ok(index.includes('<title>GameLibrary</title>'));
  await writeFile(join(directory, 'index.html'), index.replace('<title>GameLibrary</title>',
    `<title>GameLibrary local PWA ${version}</title>`));
  // Use Angular's own generator after the output-only title change. Hand editing
  // ngsw.json/hashTable would not exercise a valid production app version.
  const result = spawnSync(process.execPath,
    ['node_modules/@angular/service-worker/ngsw-config.js', relative(frontend, directory), 'ngsw-config.json'],
    { cwd: frontend, encoding: 'utf8' });
  assert.equal(result.status, 0, result.stderr);
  const manifest = JSON.parse(await readFile(join(directory, 'ngsw.json'), 'utf8'));
  assert.equal(manifest.navigationRequestStrategy, 'performance');
  assert.equal(manifest.hashTable['/index.html'], createHash('sha1')
    .update(await readFile(join(directory, 'index.html'))).digest('hex'));
  manifests[version] = createHash('sha1').update(JSON.stringify(manifest)).digest('hex');
}
assert.notEqual(manifests.A, manifests.B);

let active = 'A';
let failManifest = false;
let failNewIndex = false;
const requests = [];
const types = { '.html': 'text/html', '.js': 'application/javascript', '.json': 'application/json',
  '.css': 'text/css', '.png': 'image/png', '.ico': 'image/x-icon', '.webmanifest': 'application/manifest+json' };
const server = createServer(async (request, response) => {
  const url = new URL(request.url, 'http://127.0.0.1');
  requests.push({ path: url.pathname, version: active, time: Date.now() });
  for (const [name, value] of Object.entries(headers)) response.setHeader(name, value);
  if ((failManifest && url.pathname === '/ngsw.json') ||
      (failNewIndex && active === 'B' && url.pathname === '/index.html')) {
    response.writeHead(503); response.end('Synthetic local update failure'); return;
  }
  let path = decodeURIComponent(url.pathname);
  if (!path.split('/').pop().includes('.')) path = '/index.html';
  const file = resolve(join(fixtures, active), '.' + path);
  if (!file.startsWith(join(fixtures, active) + '/')) {
    response.writeHead(400); response.end(); return;
  }
  try {
    const bytes = await readFile(file);
    response.setHeader('Content-Type', types[extname(file)] ?? 'application/octet-stream');
    response.writeHead(200); response.end(bytes);
  } catch {
    response.writeHead(404); response.end();
  }
});
await new Promise(resolve => server.listen(0, '127.0.0.1', resolve));
const origin = `http://127.0.0.1:${server.address().port}`;
const browser = await chromium.launch({
  ...(process.env.PLAYWRIGHT_CHROMIUM_PATH ? { executablePath: process.env.PLAYWRIGHT_CHROMIUM_PATH } : {}),
  args: [
  '--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE localhost, EXCLUDE 127.0.0.1',
] });
const evidence = { source: 'unchanged production build with synthetic QA public configuration',
  manifests, headers, fixtures, results: [] };

async function setup(device) {
  active = 'A'; failManifest = false; failNewIndex = false;
  const context = await browser.newContext(device === 'mobile' ? devices['Pixel 7'] : {});
  await context.route('**/*', route => new URL(route.request().url()).origin === origin
    ? route.continue() : route.abort());
  await context.addInitScript(() => {
    window.workerEvents = [];
    navigator.serviceWorker.addEventListener('message', event => window.workerEvents.push(event.data));
  });
  const page = await context.newPage();
  await page.goto(origin + '/login');
  await expect(page.getByRole('heading', { name: 'Sign in', exact: true })).toBeVisible();
  await page.evaluate(async () => {
    await navigator.serviceWorker.ready;
    if (!navigator.serviceWorker.controller) {
      await new Promise(resolve => navigator.serviceWorker.addEventListener('controllerchange', resolve, { once: true }));
    }
  });
  // Assign this document to A and finish any startup/navigation idle check before
  // changing the server. This is an actual controlled client, not only a registration.
  await page.reload();
  await expect(page).toHaveTitle('GameLibrary local PWA A');
  await page.waitForFunction(hash => window.workerEvents.some(event =>
    event.type === 'NO_NEW_VERSION_DETECTED' && event.version.hash === hash), manifests.A);
  return { context, page };
}

async function check(page) {
  return page.evaluate(() => new Promise((resolve, reject) => {
    const nonce = Math.floor(Math.random() * 1e9);
    const timeout = setTimeout(() => { navigator.serviceWorker.removeEventListener('message', listener); reject(new Error('Worker check timed out')); }, 20000);
    const listener = event => {
      if (event.data.type !== 'OPERATION_COMPLETED' || event.data.nonce !== nonce) return;
      clearTimeout(timeout); navigator.serviceWorker.removeEventListener('message', listener);
      resolve(event.data);
    };
    navigator.serviceWorker.addEventListener('message', listener);
    navigator.serviceWorker.controller.postMessage({ action: 'CHECK_FOR_UPDATES', nonce });
  }));
}

try {
  for (const device of ['desktop', 'mobile']) {
    // Warm document: no OS-installed-mode claim. Synthetic resume events test
    // only the absence of an application listener. Bounded observation, not a SLA.
    {
      const { context, page } = await setup(device);
      active = 'B';
      const checksBefore = requests.filter(request => request.path === '/ngsw.json').length;
      await page.getByLabel('Password', { exact: true }).fill('synthetic-unsaved-input');
      await page.evaluate(() => {
        document.dispatchEvent(new Event('visibilitychange'));
        window.dispatchEvent(new PageTransitionEvent('pageshow', { persisted: true }));
      });
      await new Promise(resolve => setTimeout(resolve, 2500));
      assert.equal(requests.filter(request => request.path === '/ngsw.json').length, checksBefore);
      await expect(page).toHaveTitle('GameLibrary local PWA A');
      const operation = await check(page); // Diagnostic equivalent of SwUpdate.checkForUpdate().
      assert.equal(operation.result, true);
      await page.waitForFunction(hash => window.workerEvents.some(event =>
        event.type === 'VERSION_READY' && event.latestVersion.hash === hash), manifests.B);
      await expect(page).toHaveTitle('GameLibrary local PWA A');
      await expect(page.getByLabel('Password', { exact: true })).toHaveValue('synthetic-unsaved-input');
      // Spec 026: a notice offers Update; the app itself never reloads.
      await expect(page.getByRole('button', { name: 'Update', exact: true })).toBeVisible();
      await page.reload(); // Deliberate diagnostic navigation, NOT an automatic app action.
      await expect(page).toHaveTitle('GameLibrary local PWA B');
      evidence.results.push({ device, scenario: 'warm document and diagnostic check', pass: true,
        resume: 'synthetic events; no manifest request in bounded 2.5s window',
        ready: 'B ready while A remains displayed and input is retained', navigation: 'explicit reload serves B' });
      await context.close();
    }
    // A newly opened document can receive A while a navigation-triggered check
    // downloads B. Keep a different tab alive so this is not a worker-restart test.
    {
      const { context, page } = await setup(device);
      active = 'B';
      const opened = await context.newPage();
      const navigation = await opened.goto(origin + '/login');
      assert.equal(navigation.fromServiceWorker(), true);
      await expect(opened).toHaveTitle('GameLibrary local PWA A');
      await opened.waitForFunction(hash => window.workerEvents.some(event =>
        event.type === 'VERSION_READY' && event.latestVersion.hash === hash), manifests.B);
      await expect(opened).toHaveTitle('GameLibrary local PWA A');
      await opened.reload();
      await expect(opened).toHaveTitle('GameLibrary local PWA B');
      // The old live document is not forcibly reloaded by the worker.
      await expect(page).toHaveTitle('GameLibrary local PWA A');
      const network = await context.request.get(origin + '/index.html');
      assert.equal(network.headers()['cache-control'], headers['Cache-Control']);
      assert.ok((await network.text()).includes('GameLibrary local PWA B'));
      evidence.results.push({ device, scenario: 'new document with cached A', pass: true,
        initial: 'A from service worker; B downloaded in background', refresh: 'B after explicit reload',
        networkControl: 'direct HTTP serves B with committed revalidation header' });
      await context.close();
    }
    {
      const { context, page } = await setup(device);
      active = 'B'; failManifest = true;
      assert.equal((await check(page)).result, false);
      await expect(page).toHaveTitle('GameLibrary local PWA A');
      failManifest = false; failNewIndex = true;
      assert.equal((await check(page)).result, false);
      await page.waitForFunction(() => window.workerEvents.some(event => event.type === 'VERSION_INSTALLATION_FAILED'));
      await expect(page).toHaveTitle('GameLibrary local PWA A');
      failNewIndex = false;
      assert.equal((await check(page)).result, true);
      await page.reload();
      await expect(page).toHaveTitle('GameLibrary local PWA B');
      evidence.results.push({ device, scenario: 'manifest/asset failure then recovery', pass: true,
        failures: 'A retained; failed checks do not imply B is ready', recovery: 'successful check then reload serves B' });
      await context.close();
    }
  }
  await writeFile(join(artifacts, 'evidence.json'), JSON.stringify(evidence, null, 2) + '\n');
  console.log(JSON.stringify(evidence, null, 2));
} finally {
  await browser.close();
  await new Promise(resolve => server.close(resolve));
}
