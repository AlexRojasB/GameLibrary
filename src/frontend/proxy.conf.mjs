// `ng serve` counterpart of api/auth.mjs. Start with NEON_AUTH_BASE_URL set to the Auth
// URL of a development Neon branch that allows localhost. Never use the QA branch.
import { neonAuthBaseUrl } from './api/auth.mjs';

const value = process.env.NEON_AUTH_BASE_URL;
const auth = value ? new URL(neonAuthBaseUrl(value)) : null;

export default auth ? {
  '/api/auth': {
    target: auth.origin,
    changeOrigin: true,
    secure: true,
    rewrite: (path) => path.replace(/^\/api\/auth/, auth.pathname),
  },
} : {};
