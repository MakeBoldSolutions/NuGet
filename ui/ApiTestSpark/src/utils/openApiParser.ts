import type {
  ApiInfo,
  DiscoveredEndpoint,
  EndpointParameter,
  OpenApiV3Doc,
  OpenApiV3Operation,
  OpenApiV3PathItem,
  ResponseCode,
  OpenApiV3Parameter,
  OpenApiV3Ref,
  ResolvedSchema,
} from '../types';

const HTTP_METHODS = ['get', 'post', 'put', 'patch', 'delete'] as const;
type HttpMethod = typeof HTTP_METHODS[number];

/** Resolve a $ref like "#/components/schemas/Product" to its raw schema object. */
function resolveRef(ref: string, doc: OpenApiV3Doc): unknown | null {
  const parts = ref.replace(/^#\//, '').split('/');
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  let node: any = doc;
  for (const part of parts) {
    if (node == null || typeof node !== 'object') return null;
    node = node[part.replace(/~1/g, '/').replace(/~0/g, '~')];
  }
  return node ?? null;
}

/** Follow a $ref on a parameter, request body or response object. */
function deref<T extends object>(node: T | OpenApiV3Ref | undefined, doc: OpenApiV3Doc): T | undefined {
  let current: unknown = node;
  for (let hops = 0; hops < 5 && current != null && typeof current === 'object'; hops++) {
    if (!('$ref' in current) || typeof current.$ref !== 'string') return current as T;
    current = resolveRef(current.$ref, doc);
  }
  return undefined;
}

/** Combine allOf parts: fields and required names are unioned, later keywords win. */
function mergeSchemas(parts: ResolvedSchema[]): ResolvedSchema {
  const merged: ResolvedSchema = Object.assign({}, ...parts);
  const properties = Object.assign({}, ...parts.map((part) => part.properties));
  const required = [...new Set(parts.flatMap((part) => part.required ?? []))];
  if (Object.keys(properties).length > 0) {
    merged.properties = properties;
    merged.type ??= 'object';
  }
  if (required.length > 0) merged.required = required;
  return merged;
}

/** Recursively resolve a raw schema node, following $ref and oneOf/anyOf once per level. */
function resolveSchema(raw: unknown, doc: OpenApiV3Doc, depth = 0): ResolvedSchema | null {
  if (depth > 5 || raw == null || typeof raw !== 'object') return null;
  const node = raw as Record<string, unknown>;

  if ('$ref' in node && typeof node['$ref'] === 'string') {
    return resolveSchema(resolveRef(node['$ref'], doc), doc, depth + 1);
  }

  if (Array.isArray(node['allOf'])) {
    const { allOf, ...siblings } = node;
    const parts = [...(allOf as unknown[]), siblings]
      .map((part) => resolveSchema(part, doc, depth + 1))
      .filter((part) => part !== null);
    return mergeSchemas(parts);
  }

  const combiner = node['oneOf'] ?? node['anyOf'];
  if (Array.isArray(combiner)) {
    // For oneOf/anyOf, pick the first non-null branch (handles .NET 10 nullable wrappers)
    const hasNullBranch = combiner.some(
      (b) => b != null && typeof b === 'object' && (b as Record<string, unknown>)['type'] === 'null',
    );
    for (const branch of combiner) {
      const resolved = resolveSchema(branch, doc, depth + 1);
      if (resolved !== null) {
        // OAS 3.1 nullable reference: oneOf: [{ type: 'null' }, { $ref }]
        if (hasNullBranch) resolved.nullable = true;
        return resolved;
      }
    }
    return null;
  }

  const result: ResolvedSchema = {};

  // Normalise type — .NET 10 emits nullable as ["null", "string"]
  const rawType = node['type'];
  if (typeof rawType === 'string') {
    if (rawType === 'null') return null; // bare null type — skip
    result.type = rawType;
  } else if (Array.isArray(rawType)) {
    const nonNull = (rawType as string[]).filter((t) => t !== 'null');
    result.type = nonNull[0] ?? 'string';
    if ((rawType as string[]).includes('null')) result.nullable = true;
  }

  if (typeof node['format'] === 'string')      result.format      = node['format'];
  // OAS 3.1 marks file content with contentMediaType instead of format: binary
  else if (typeof node['contentMediaType'] === 'string' && node['contentEncoding'] === undefined) result.format = 'binary';
  if (typeof node['description'] === 'string') result.description = node['description'];
  if (node['example'] !== undefined)           result.example     = node['example'];
  // OAS 3.1 / JSON Schema form: `examples` array — .NET 10 + Microsoft.OpenApi 2.12+ emits this
  else if (Array.isArray(node['examples']) && node['examples'].length > 0) result.example = node['examples'][0];
  if (node['default'] !== undefined)           result.default     = node['default'];
  if (node['nullable'] === true)               result.nullable    = true;
  if (Array.isArray(node['enum']))             result.enum        = node['enum'] as string[];
  if (Array.isArray(node['required']))         result.required    = node['required'] as string[];
  if (typeof node['minimum'] === 'number')     result.minimum     = node['minimum'];
  if (typeof node['maximum'] === 'number')     result.maximum     = node['maximum'];
  if (typeof node['minLength'] === 'number')   result.minLength   = node['minLength'];
  if (typeof node['maxLength'] === 'number')   result.maxLength   = node['maxLength'];

  if (node['properties'] != null && typeof node['properties'] === 'object') {
    result.properties = {};
    for (const [key, val] of Object.entries(node['properties'] as Record<string, unknown>)) {
      const resolved = resolveSchema(val, doc, depth + 1);
      if (resolved) result.properties[key] = resolved;
    }
  }

  if (node['items'] != null) {
    const resolved = resolveSchema(node['items'], doc, depth + 1);
    if (resolved) result.items = resolved;
  }

  return result;
}

/**
 * Build a JSON scaffold string from a resolved schema.
 * Priority order for each field value: example → default → enum[0] → type-based placeholder.
 */
export function buildJsonScaffold(schema: ResolvedSchema | null): string {
  if (!schema) return '{}';
  if (!schema.properties) return JSON.stringify(scaffoldWithoutProperties(schema), null, 2);
  const obj: Record<string, unknown> = {};
  for (const [key, prop] of Object.entries(schema.properties)) {
    if (prop.example !== undefined) {
      obj[key] = prop.example;
    } else if (prop.default !== undefined) {
      obj[key] = prop.default;
    } else if (prop.enum?.length) {
      obj[key] = prop.enum[0];
    } else if (prop.type === 'object' && prop.properties) {
      // Recursively scaffold nested objects
      try { obj[key] = JSON.parse(buildJsonScaffold(prop)); } catch { obj[key] = {}; }
    } else if (prop.type === 'array' && prop.items?.properties) {
      try { obj[key] = [JSON.parse(buildJsonScaffold(prop.items))]; } catch { obj[key] = []; }
    } else {
      switch (prop.type) {
        case 'integer':
        case 'number':  obj[key] = 0; break;
        case 'boolean': obj[key] = false; break;
        case 'array':   obj[key] = []; break;
        case 'object':  obj[key] = {}; break;
        default:        obj[key] = prop.nullable ? null : '';
      }
    }
  }
  return JSON.stringify(obj, null, 2);
}

/** Scaffold for a body that is an array, a single value or a free-form object. */
function scaffoldWithoutProperties(schema: ResolvedSchema): unknown {
  const preset = schema.example ?? schema.default ?? schema.enum?.[0];
  if (preset !== undefined) return preset;
  switch (schema.type) {
    case 'array':   return schema.items ? [JSON.parse(buildJsonScaffold(schema.items))] : [];
    case 'integer':
    case 'number':  return 0;
    case 'boolean': return false;
    case 'string':  return '';
    default:        return {};
  }
}

/** OpenAPI says these header parameters are ignored; they are described elsewhere. */
const IGNORED_HEADER_PARAMETERS = ['accept', 'content-type', 'authorization'];

function parseParameters(
  path: string,
  shared: OpenApiV3PathItem['parameters'],
  own: OpenApiV3Operation['parameters'],
  doc: OpenApiV3Doc,
): EndpointParameter[] {
  // Operation parameters override path-level ones with the same name and location.
  const byKey = new Map<string, OpenApiV3Parameter>();
  for (const raw of [...(shared ?? []), ...(own ?? [])]) {
    const p = deref(raw, doc);
    if (!p?.name) continue;
    if (p.in === 'header' && IGNORED_HEADER_PARAMETERS.includes(p.name.toLowerCase())) continue;
    byKey.set(`${p.in}:${p.name}`, p);
  }

  // A {placeholder} the document does not describe still needs a value.
  for (const [, name] of path.matchAll(/\{([^}]+)\}/g)) {
    if (!byKey.has(`path:${name}`)) byKey.set(`path:${name}`, { name, in: 'path', required: true });
  }

  return [...byKey.values()].map((p) => {
    const schema = resolveSchema(p.schema, doc);
    return {
      name: p.name,
      in: (['path', 'query', 'header', 'cookie'].includes(p.in)
        ? p.in
        : 'query') as EndpointParameter['in'],
      required: p.required ?? false,
      schema: {
        type: schema?.type ?? 'string',
        format: schema?.format,
        enum: schema?.enum?.filter((v) => v !== null).map(String),
        minimum: schema?.minimum,
        maximum: schema?.maximum,
        minLength: schema?.minLength,
        maxLength: schema?.maxLength,
        default: schema?.default,
        nullable: schema?.nullable ?? false,
      },
      description: p.description ?? '',
      example: p.example != null ? String(p.example) : undefined,
    };
  });
}

/** Pick the media type to send: JSON when offered, then a form, then whatever is listed first. */
function chooseContentType(content: Record<string, unknown>): string | null {
  const types = Object.keys(content);
  return types.find((t) => /^application\/([\w.-]+\+)?json/i.test(t)) ??
    types.find((t) => t === 'multipart/form-data') ??
    types.find((t) => t === 'application/x-www-form-urlencoded') ??
    types[0] ?? null;
}

function parseOperation(
  method: HttpMethod,
  path: string,
  op: OpenApiV3Operation,
  sharedParameters: OpenApiV3PathItem['parameters'],
  doc: OpenApiV3Doc,
): DiscoveredEndpoint {
  const parameters = parseParameters(path, sharedParameters, op.parameters, doc);

  let requestBodySchema: ResolvedSchema | null = null;
  const requestBody = deref(op.requestBody, doc);
  const requestBodyRequired = requestBody?.required ?? false;
  const requestBodyDescription = requestBody?.description ?? '';
  const requestBodyContentType = requestBody?.content ? chooseContentType(requestBody.content) : null;
  if (requestBodyContentType) {
    requestBodySchema = resolveSchema(requestBody?.content?.[requestBodyContentType]?.schema, doc);
  }

  // Parse all documented response codes, sorted numerically
  const responseCodes: ResponseCode[] = [];
  let responseSchema: ResolvedSchema | null = null;

  if (op.responses) {
    for (const [status, rawResponse] of Object.entries(op.responses)) {
      const resp = deref(rawResponse, doc);
      let schema: ResolvedSchema | null = null;
      if (resp?.content) {
        const firstContent = Object.values(resp.content)[0];
        if (firstContent?.schema) {
          schema = resolveSchema(firstContent.schema, doc);
        }
      }
      responseCodes.push({ status, description: resp?.description ?? '', schema });
      if ((status === '200' || status === '201') && schema) {
        responseSchema = schema;
      }
    }
    responseCodes.sort((a, b) => Number(a.status) - Number(b.status));
  }

  const operationId = op.operationId ?? '';

  return {
    method: method.toUpperCase() as DiscoveredEndpoint['method'],
    path,
    operationId,
    summary: op.summary ?? (operationId || `${method.toUpperCase()} ${path}`),
    description: op.description ?? '',
    deprecated: op.deprecated ?? false,
    tags: op.tags ?? [],
    parameters,
    requestBodySchema,
    requestBodyRequired,
    requestBodyDescription,
    requestBodyContentType,
    responseSchema,
    responseCodes,
  };
}

export function parseOpenApiV3(doc: OpenApiV3Doc): DiscoveredEndpoint[] {
  if (!doc.openapi?.startsWith('3.')) return [];
  if (!doc.paths || typeof doc.paths !== 'object') return [];

  const endpoints: DiscoveredEndpoint[] = [];

  for (const [path, pathItem] of Object.entries(doc.paths)) {
    if (!pathItem) continue;
    for (const method of HTTP_METHODS) {
      const op = pathItem[method];
      if (!op) continue;
      try {
        endpoints.push(parseOperation(method, path, op, pathItem.parameters, doc));
      } catch {
        // Skip malformed operations — never throw from the parser
      }
    }
  }

  return endpoints;
}

/** Extract API metadata from the OpenAPI info block. */
export function parseApiInfo(doc: OpenApiV3Doc): ApiInfo {
  return {
    title: doc.info.title,
    version: doc.info.version,
    description: doc.info.description,
    contactName: doc.info.contact?.name,
    contactUrl: doc.info.contact?.url,
    contactEmail: doc.info.contact?.email,
    licenseName: doc.info.license?.name,
    licenseUrl: doc.info.license?.url,
  };
}
