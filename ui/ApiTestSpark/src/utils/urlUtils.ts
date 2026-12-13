/**
 * URL joining helpers.
 *
 * Guards against double slashes when a base URL (often user-configured with a
 * trailing slash) is combined with an endpoint path (often starting with a
 * leading slash from an OpenAPI import).
 */

/** Join a base URL and a path, collapsing any redundant slashes at the seam. */
export function joinUrl(base: string, path: string): string {
  const trimmedBase = (base ?? '').replace(/\/+$/, '');
  const trimmedPath = (path ?? '').replace(/^\/+/, '');
  if (!trimmedPath) return trimmedBase || '/';
  return `${trimmedBase}/${trimmedPath}`;
}

/**
 * Build a request URL from a base URL and an OpenAPI path that has its parameters filled in.
 * A path in the base URL is kept: https://host/tenant-a + /pets = https://host/tenant-a/pets.
 */
export function buildRequestUrl(
  baseUrl: string,
  resolvedPath: string,
  queryParams: Record<string, string> = {},
): string {
  const url = new URL(joinUrl(baseUrl, resolvedPath));
  for (const [key, value] of Object.entries(queryParams)) {
    if (value !== '') url.searchParams.set(key, value);
  }
  return url.toString();
}
