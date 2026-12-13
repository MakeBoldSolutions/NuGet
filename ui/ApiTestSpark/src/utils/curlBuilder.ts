import { stringifyJson } from './json.ts';
import { FormSnapshot } from './requestBody.ts';

export interface CurlArgs {
  method: string;
  url: string;
  headers: Record<string, string>;
  body?: unknown;
}

/** cURL options for a form body. File parts refer to the file by name, not content. */
export function curlFormArgs(snapshot: FormSnapshot): string[] {
  const quote = (text: string) => `'${text.replace(/'/g, `'\\''`)}'`;
  return snapshot.fields.map(({ name, value, fileName }) => {
    if (fileName !== undefined) return `-F ${quote(`${name}=@${fileName}`)}`;
    return snapshot.encoding === 'multipart'
      ? `--form-string ${quote(`${name}=${value}`)}`
      : `--data-urlencode ${quote(`${name}=${value}`)}`;
  });
}

export function buildCurl(args: CurlArgs): string {
  const lines: string[] = [`curl -X ${args.method} "${args.url}"`];
  for (const [k, v] of Object.entries(args.headers)) {
    lines.push(`  -H "${k}: ${v}"`);
  }
  if (args.body instanceof FormSnapshot) {
    lines.push(...curlFormArgs(args.body).map((arg) => `  ${arg}`));
  } else if (args.body !== undefined) {
    lines.push(`  -d '${stringifyJson(args.body)}'`);
  }
  return lines.join(' \\\n');
}
