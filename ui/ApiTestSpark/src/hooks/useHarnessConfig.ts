/**
 * useHarnessConfig — fetch harness config + OpenAPI endpoints on app startup.
 * MUST be called at app root level (e.g. in App.tsx or a top-level provider),
 * NOT inside lazy-loaded route components, to ensure it runs exactly once per session.
 *
 * If the OpenAPI document requires authentication, it must be publicly accessible
 * or credentials must be embedded in the openApiUrl (e.g. via query string).
 * defaultHeaders are NOT sent on the OpenAPI fetch — only on host endpoint requests.
 */
import { useQuery } from '@tanstack/react-query';
import useDebugStore from '../store/debugStore';
import { useHarnessConfigStore } from '../store/harnessConfigStore';
import { normalizeRemoteProfile, useRemoteConfigStore } from '../store/remoteConfigStore';
import { HostApiClient } from '../api/hostApiClient';
import { buildDebugCallbacks } from './hookUtils';
import { parseOpenApiV3, parseApiInfo } from '../utils/openApiParser';
import type { HarnessBootstrapConfig, HarnessConfig, OpenApiV3Doc } from '../types';

const HARNESS_CONFIG_QUERY_KEY = ['harness-config'] as const;
const FETCH_TIMEOUT_MS = 5000;

function fetchWithTimeout(url: string, signal: AbortSignal): Promise<Response> {
  const timeoutId = setTimeout(() => {
    // AbortController.abort() already handled by caller's timeout logic
  }, FETCH_TIMEOUT_MS);
  return fetch(url, { signal }).finally(() => clearTimeout(timeoutId));
}

function toHostConfig(config: HarnessBootstrapConfig): HarnessConfig {
  return {
    baseUrl: config.baseUrl,
    openApiUrl: config.openApiUrl,
    authScheme: config.authScheme,
    defaultHeaders: config.defaultHeaders,
    enableDemoIntegrations: config.enableDemoIntegrations,
    userName: config.userName,
    userEmail: config.userEmail,
    userId: config.userId,
    harnessVersion: config.harnessVersion,
    harnessBuiltAt: config.harnessBuiltAt,
  };
}

export function useHarnessConfig() {
  const { addRequest, addResponse, addError } = useDebugStore();
  const {
    setConfig,
    setApiInfo,
    setEndpoints,
    setConfigStatus,
    setOpenApiStatus,
    setConfigError,
    setOpenApiError,
  } = useHarnessConfigStore();
  return useQuery({
    queryKey: HARNESS_CONFIG_QUERY_KEY,
    staleTime: Infinity,
    retry: 1,
    queryFn: async () => {
      setConfigStatus('loading');

      const callbacks = buildDebugCallbacks(addRequest, addResponse, addError);
      const client = new HostApiClient(window.location.origin, { callbacks });

      // Fetch config with 5s timeout
      const configController = new AbortController();
      const configTimeout = setTimeout(() => configController.abort(), FETCH_TIMEOUT_MS);
      let config;
      try {
        config = await client.fetchConfig();
        clearTimeout(configTimeout);
      } catch (err) {
        clearTimeout(configTimeout);
        const msg = err instanceof Error ? err.message : 'Config fetch failed';
        setConfigError(msg);
        setConfigStatus('error');
        setOpenApiStatus('skipped');
        throw err;
      }

      setConfigStatus('ready');

      // Seed server profiles from Program.cs, preserving legacy single-remote options.
      // Browser-created profiles stay local and are merged for display/navigation.
      // Must run inside queryFn (not onSuccess — removed in TanStack Query v5).
      {
        const remote = useRemoteConfigStore.getState();
        const serverProfiles = (config.remoteApiProfiles?.length
          ? config.remoteApiProfiles
          : config.remoteBaseUrl || config.remoteOpenApiUrl
            ? [{
                id: 'legacy-remote-api',
                name: 'Remote API',
                description: 'Configured from Program.cs.',
                remoteBaseUrl: config.remoteBaseUrl ?? '',
                remoteOpenApiUrl: config.remoteOpenApiUrl ?? '',
                remoteOpenApiApiKeyHeader: config.remoteOpenApiApiKeyHeader ?? '',
                remoteOpenApiApiKeyValue: '',
                remoteOpenApiBearerToken: '',
                remoteOpenApiApiKeyConfigured: false,
                remoteOpenApiBearerTokenConfigured: false,
                remoteCallProxyEnabled: false,
                remoteDefaultHeaders: config.remoteDefaultHeaders ?? {},
                source: 'server' as const,
                proxyMode: 'server' as const,
              }]
            : []
        ).map(normalizeRemoteProfile);

        remote.setServerProfiles(serverProfiles);
        setConfig(toHostConfig(config));
      }

      // Skip OpenAPI fetch if no URL configured
      if (!config.openApiUrl) {
        setOpenApiStatus('skipped');
        return config;
      }

      // Fetch OpenAPI document with 5s timeout — no defaultHeaders on this fetch
      setOpenApiStatus('loading');
      const openApiController = new AbortController();
      const openApiTimeout = setTimeout(() => openApiController.abort(), FETCH_TIMEOUT_MS);
      try {
        const resp = await fetchWithTimeout(config.openApiUrl, openApiController.signal);
        clearTimeout(openApiTimeout);
        if (!resp.ok) {
          throw new Error(`${resp.status} ${resp.statusText}`.trim());
        }
        const doc = await resp.json() as OpenApiV3Doc;
        const endpoints = parseOpenApiV3(doc);
        setApiInfo(parseApiInfo(doc));

        if (!doc.paths || Object.keys(doc.paths).length === 0) {
          addError({
            id: crypto.randomUUID(),
            category: 'API',
            message: `OpenAPI document at ${config.openApiUrl} has no paths defined`,
            timestamp: new Date(),
            context: { url: config.openApiUrl },
          });
        }

        setEndpoints(endpoints);
        setOpenApiStatus('ready');
      } catch (err) {
        clearTimeout(openApiTimeout);
        const reason = err instanceof Error ? err.message : 'request failed';
        const msg = `Could not load the OpenAPI document from ${config.openApiUrl}: ${reason}. ` +
          'Set OpenApiUrl in MapApiTestSpark to the URL your app serves it from.';
        setOpenApiError(msg);
        setOpenApiStatus('error');
        // Graceful degradation — don't rethrow; config was successful
        addError({
          id: crypto.randomUUID(),
          category: 'Network',
          message: msg,
          timestamp: new Date(),
          context: { url: config.openApiUrl },
        });
      }

      return config;
    },
  });
}
