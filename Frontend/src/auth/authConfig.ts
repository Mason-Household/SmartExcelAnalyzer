import { User } from 'oidc-client-ts';
import type { AuthProviderProps } from 'react-oidc-context';
import { getEnv } from '../utils/getEnv';

// Sign-in uses standard OpenID Connect, so the same code works against Amazon Cognito
// in AWS and against the mock sign-in server that docker compose runs locally.
export const oidcAuthority = getEnv('VITE_OIDC_AUTHORITY', 'http://localhost:8090/default');
export const oidcClientId = getEnv('VITE_OIDC_CLIENT_ID', 'smart-excel-analyzer');
const oidcScope = getEnv('VITE_OIDC_SCOPE', 'openid profile email');
// Cognito has no standard sign-out endpoint; set this to https://<your-cognito-domain>/logout.
const oidcLogoutUrl = getEnv('VITE_OIDC_LOGOUT_URL', '');

const appUrl = (): string => `${window.location.origin}/`;

export const oidcConfig: AuthProviderProps = {
  authority: oidcAuthority,
  client_id: oidcClientId,
  redirect_uri: appUrl(),
  post_logout_redirect_uri: appUrl(),
  response_type: 'code',
  scope: oidcScope,
  // Drop ?code=...&state=... from the address bar once sign-in completes.
  onSigninCallback: () => {
    window.history.replaceState({}, document.title, window.location.pathname);
  },
};

/**
 * The signed-in user's access token, for code outside React components
 * (the axios instance and the SignalR connection).
 */
export const getAccessToken = (): string | undefined => {
  const stored = window.sessionStorage.getItem(`oidc.user:${oidcAuthority}:${oidcClientId}`);
  if (!stored) return undefined;
  const user = User.fromStorageString(stored);
  return user.expired ? undefined : user.access_token;
};

/** Cognito's hosted sign-out URL, or null when the issuer supports standard sign-out. */
export const buildLogoutUrl = (): string | null =>
  oidcLogoutUrl
    ? `${oidcLogoutUrl}?client_id=${encodeURIComponent(oidcClientId)}&logout_uri=${encodeURIComponent(appUrl())}`
    : null;
