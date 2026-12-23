// Vercel Function: forwards the app's own /api/auth/* requests to Neon Auth, so the
// session cookie belongs to the app's domain. Browsers block it as third-party otherwise.
// A plain rewrite is not enough: Neon rejects the X-Forwarded-Host header Vercel adds.

// Only what src/app/core/auth/auth-client.ts uses. Anything else stays unreachable here.
const operations = new Map([
  ['get-session', 'GET'],
  ['sign-in/email', 'POST'],
  ['sign-up/email', 'POST'],
  ['sign-out', 'POST'],
  ['change-password', 'POST'],
  ['request-password-reset', 'POST'],
  ['reset-password', 'POST'],
]);
const requestHeaders = ['content-type', 'cookie', 'origin', 'accept', 'user-agent'];
const responseHeaders = ['content-type', 'set-auth-jwt', 'retry-after', 'x-retry-after'];
const maxBodyBytes = 16 * 1024;

export function neonAuthBaseUrl(value) {
  const url = URL.canParse(value ?? '') ? new URL(value) : null;
  if (!url || url.protocol !== 'https:' || url.username || url.password || url.search || url.hash) {
    throw new Error('NEON_AUTH_BASE_URL must be the HTTPS Auth URL of the Neon branch.');
  }
  return url.href.replace(/\/+$/, '');
}

function failure(status, code) {
  return Response.json({ code }, { status, headers: { 'cache-control': 'no-store' } });
}

export async function forward(request, baseUrl = process.env.NEON_AUTH_BASE_URL) {
  const url = new URL(request.url);
  // vercel.json passes the rest of the path as a query parameter.
  const operation = url.searchParams.get('path') ?? url.pathname.replace(/^\/api\/auth\/?/, '');
  if (operations.get(operation) !== request.method) return failure(404, 'NOT_FOUND');

  const headers = new Headers();
  for (const name of requestHeaders) {
    const value = request.headers.get(name);
    if (value !== null) headers.set(name, value);
  }
  let body;
  if (request.method === 'POST') {
    body = await request.arrayBuffer();
    if (body.byteLength > maxBodyBytes) return failure(413, 'BODY_TOO_LARGE');
  }

  let response;
  let content;
  try {
    response = await fetch(`${neonAuthBaseUrl(baseUrl)}/${operation}`, {
      method: request.method, headers, body, redirect: 'manual', signal: AbortSignal.timeout(12_000),
    });
    content = await response.arrayBuffer();
  } catch {
    // Never log or return the cause: it can include the request.
    console.error('Neon Auth is unreachable or NEON_AUTH_BASE_URL is invalid.');
    return failure(502, 'AUTH_UNAVAILABLE');
  }
  if (response.status >= 300 && response.status < 400) return failure(502, 'AUTH_UNAVAILABLE');

  const result = new Headers({ 'cache-control': 'no-store' });
  for (const name of responseHeaders) {
    const value = response.headers.get(name);
    if (value !== null) result.set(name, value);
  }
  for (const cookie of response.headers.getSetCookie()) result.append('set-cookie', cookie);
  return new Response(content.byteLength ? content : null, { status: response.status, headers: result });
}

export const GET = (request) => forward(request);
export const POST = (request) => forward(request);
