// Spec 026 production-worker verification of the "new version" notice, using the
// same synthetic A/B fixtures as the 025 investigation. Local loopback only; not a
// deployment command or installed-device validation (emulation is not a device).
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
const evidence = { source: 'production build with synthetic QA public configuration (spec 026 notice)',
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



const notice = page => page.getByRole('status').filter({ hasText: 'A new version is available' });

async function becomeReady(context) {
  active = 'B';
  // A newly opened document gets cached A while its navigation check downloads B.
  const page = await context.newPage();
  await page.goto(origin + '/login');
  await expect(page).toHaveTitle('GameLibrary local PWA A');
  await page.waitForFunction(hash => window.workerEvents.some(event =>
    event.type === 'VERSION_READY' && event.latestVersion.hash === hash), manifests.B);
  return page;
}

try {
  for (const device of ['desktop', 'mobile']) {
    {
      const { context } = await setup(device);
      const page = await becomeReady(context);
      await expect(notice(page)).toBeVisible();
      await expect(page).toHaveTitle('GameLibrary local PWA A');
      const update = page.getByRole('button', { name: 'Update', exact: true });
      await expect(update).toBeEnabled();
      await update.click();
      await expect(page).toHaveTitle('GameLibrary local PWA B');
      assert.equal(new URL(page.url()).pathname, '/login');
      evidence.results.push({ device, scenario: 'B ready -> notice while A shown -> Update', pass: true });
      await context.close();
    }
    {
      const { context } = await setup(device);
      const page = await becomeReady(context);
      await expect(notice(page)).toBeVisible();
      await page.getByRole('button', { name: 'Later', exact: true }).click();
      await expect(notice(page)).toHaveCount(0);
      await new Promise(resolve => setTimeout(resolve, 1500));
      await expect(page).toHaveTitle('GameLibrary local PWA A');
      evidence.results.push({ device, scenario: 'Later keeps A and hides the notice', pass: true });
      await context.close();
    }
    {
      const { context } = await setup(device);
      active = 'B';
      const page = await context.newPage();
      await page.goto(origin + '/forgot-password'); // Unsafe recovery route (synthetic, no request sent).
      await expect(page).toHaveTitle('GameLibrary local PWA A');
      await page.waitForFunction(hash => window.workerEvents.some(event =>
        event.type === 'VERSION_READY' && event.latestVersion.hash === hash), manifests.B);
      await expect(notice(page)).toBeVisible();
      await expect(page.getByRole('button', { name: 'Update', exact: true })).toBeDisabled();
      await expect(page.getByText("Finish what you're doing to update.")).toBeVisible();
      await expect(page).toHaveTitle('GameLibrary local PWA A');
      evidence.results.push({ device, scenario: 'unsafe route -> Update disabled with hint', pass: true });
      await context.close();
    }
  }
  await writeFile(join(artifacts, 'evidence.json'), JSON.stringify(evidence, null, 2) + '\n');
  console.log(JSON.stringify(evidence.results, null, 2));
} finally {
  await browser.close();
  await new Promise(resolve => server.close(resolve));
}
