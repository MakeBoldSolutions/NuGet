import type { RemoteApiProfile } from '../types';

export function usesServerRemoteCallProxy(profile: RemoteApiProfile): boolean {
  return profile.source === 'server' && profile.proxyMode === 'server' && !!profile.remoteCallProxyEnabled;
}

/**
 * Build the proxy URL for a remote call. The server appends `path` to the profile's base URL,
 * so the path sent here is relative to baseUrl.
 */
export function buildRemoteCallProxyUrl(profileId: string, baseUrl: string, remoteUrl: string): string {
  const target = new URL(remoteUrl);
  const base = new URL(baseUrl);
  const basePath = base.pathname.replace(/\/+$/, '');
  if (target.origin !== base.origin || (target.pathname !== basePath && !target.pathname.startsWith(`${basePath}/`))) {
    throw new Error(`Request URL is outside the remote base URL ${baseUrl}.`);
  }
  const proxyUrl = new URL('/api-test-spark/remote-call', window.location.origin);
  proxyUrl.searchParams.set('profileId', profileId);
  proxyUrl.searchParams.set('path', `${target.pathname.slice(basePath.length) || '/'}${target.search}`);
  return proxyUrl.toString();
}
