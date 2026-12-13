/**
 * Request body helpers shared by every screen that sends an OpenAPI operation.
 */

import type { DiscoveredEndpoint, ResolvedSchema } from '../types';
import { parseJson } from './json.ts';

/** Values entered in a form body, keyed by field name. File fields hold File[]. */
export type FormValues = Record<string, string | File[]>;

export interface FormField {
  name: string;
  value: string;
  /** Set for file parts; value is then a short description, never the file content. */
  fileName?: string;
}

/** Loggable copy of a form body, for the debug panel and generated cURL commands. */
export class FormSnapshot {
  readonly encoding: 'multipart' | 'urlencoded';
  readonly fields: FormField[];
  constructor(encoding: 'multipart' | 'urlencoded', fields: FormField[]) {
    this.encoding = encoding;
    this.fields = fields;
  }
}

/** True when the operation takes a form (file upload or URL-encoded) instead of JSON. */
export function isFormBody(endpoint: DiscoveredEndpoint): boolean {
  return endpoint.requestBodyContentType === 'multipart/form-data' ||
    endpoint.requestBodyContentType === 'application/x-www-form-urlencoded';
}

export function isFileSchema(schema: ResolvedSchema): boolean {
  return schema.format === 'binary' || (schema.type === 'array' && schema.items?.format === 'binary');
}

/** Initial form values: schema example, then default, then empty. */
export function initialFormValues(schema: ResolvedSchema | null): FormValues {
  const values: FormValues = {};
  for (const [name, prop] of Object.entries(schema?.properties ?? {})) {
    if (isFileSchema(prop)) {
      values[name] = [];
      continue;
    }
    const initial = prop.example ?? prop.default;
    values[name] = initial == null ? '' : typeof initial === 'object' ? JSON.stringify(initial) : String(initial);
  }
  return values;
}

/** Build the fetch body for a form operation. Empty fields are left out. */
export function buildFormBody(endpoint: DiscoveredEndpoint, values: FormValues): FormData | URLSearchParams {
  const multipart = endpoint.requestBodyContentType === 'multipart/form-data';
  const body = multipart ? new FormData() : new URLSearchParams();

  for (const [name, prop] of Object.entries(endpoint.requestBodySchema?.properties ?? {})) {
    const value = values[name];
    if (value === undefined) continue;
    if (Array.isArray(value)) {
      if (body instanceof FormData) for (const file of value) body.append(name, file, file.name);
    } else if (value !== '') {
      for (const item of prop.type === 'array' ? parseArrayField(value) : [value]) body.append(name, item);
    }
  }
  return body;
}

/** Arrays are entered as JSON (["a","b"]) and sent as repeated fields; other text is one item. */
function parseArrayField(text: string): string[] {
  try {
    const parsed = parseJson(text);
    if (Array.isArray(parsed)) {
      return parsed.map((item) => (item !== null && typeof item === 'object' ? JSON.stringify(item) : String(item)));
    }
  } catch {
    // Not JSON: send the text as a single item.
  }
  return [text];
}

/** Parse the JSON body editor text. Invalid JSON is returned as a string. */
export function parseBodyText(text: string): unknown {
  if (!text.trim()) return undefined;
  try {
    return parseJson(text);
  } catch {
    return text;
  }
}

/** Replace form bodies with a loggable snapshot; other bodies are returned unchanged. */
export function describeBody(body: unknown): unknown {
  if (body instanceof URLSearchParams) {
    return new FormSnapshot('urlencoded', [...body].map(([name, value]) => ({ name, value })));
  }
  if (body instanceof FormData) {
    return new FormSnapshot('multipart', [...body].map(([name, value]) =>
      typeof value === 'string'
        ? { name, value }
        : { name, value: `${value.size} bytes`, fileName: value.name }));
  }
  return body;
}

/**
 * Merge header sets, later ones winning. Names are compared without case: fetch would
 * otherwise send "X-Tenant" and "x-tenant" as one combined value.
 */
export function mergeHeaders(...sets: Array<Record<string, string> | undefined>): Record<string, string> {
  const merged: Record<string, string> = {};
  for (const [name, value] of sets.flatMap((set) => Object.entries(set ?? {}))) {
    removeHeader(merged, name);
    merged[name] = value;
  }
  return merged;
}

/** Return the headers with the Content-Type that matches the body. */
export function withBodyContentType(headers: Record<string, string>, body: unknown): Record<string, string> {
  if (body instanceof FormData) {
    // The browser must set this one itself, because it adds the part boundary.
    const copy = { ...headers };
    removeHeader(copy, 'Content-Type');
    return copy;
  }
  if (body instanceof URLSearchParams) {
    return mergeHeaders(headers, { 'Content-Type': 'application/x-www-form-urlencoded' });
  }
  return headers;
}

function removeHeader(headers: Record<string, string>, name: string): void {
  for (const existing of Object.keys(headers)) {
    if (existing.toLowerCase() === name.toLowerCase()) delete headers[existing];
  }
}
