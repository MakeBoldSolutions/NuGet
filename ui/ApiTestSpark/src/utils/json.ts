/**
 * JSON helpers that keep 64-bit integers exact.
 *
 * JSON.parse rounds integers above Number.MAX_SAFE_INTEGER (9007199254740993 becomes
 * ...992). parseJson returns those as BigInt, and stringifyJson writes them back as plain
 * JSON numbers. Plain JSON.stringify throws on BigInt, so use stringifyJson for any value
 * that came from a request or response body.
 *
 * Both rely on JSON source text access (Chrome 114, Firefox 135, Safari 18.4). In older
 * browsers parseJson behaves like JSON.parse.
 */

type SourceReviver = (key: string, value: unknown, context?: { source?: string }) => unknown;

// Not yet in TypeScript's ES2022 lib.
const rawJSON = (JSON as unknown as { rawJSON?: (text: string) => unknown }).rawJSON;

const keepLargeIntegers: SourceReviver = (_key, value, context) =>
  typeof value === 'number' &&
  !Number.isSafeInteger(value) &&
  context?.source !== undefined &&
  /^-?\d+$/.test(context.source)
    ? BigInt(context.source)
    : value;

export function parseJson(text: string): unknown {
  return rawJSON ? JSON.parse(text, keepLargeIntegers) : JSON.parse(text);
}

export function stringifyJson(value: unknown, space?: number): string {
  return JSON.stringify(
    value,
    (_key, v: unknown) => (typeof v === 'bigint' ? (rawJSON ? rawJSON(v.toString()) : v.toString()) : v),
    space,
  );
}
