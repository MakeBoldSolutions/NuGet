import { useId } from 'react';
import type { ResolvedSchema } from '../../types';
import { isFileSchema } from '../../utils';
import type { FormValues } from '../../utils';

const INPUT_CLASS =
  'flex-1 min-w-0 text-xs font-mono border border-gray-200 rounded px-2 py-1 bg-white focus:outline-none focus:ring-1 focus:ring-[#982407]';

interface FormBodyFieldsProps {
  schema: ResolvedSchema | null;
  values: FormValues;
  onChange: (name: string, value: string | File[]) => void;
}

/** One input per field of a multipart or URL-encoded request body. */
export function FormBodyFields({ schema, values, onChange }: FormBodyFieldsProps) {
  const idPrefix = useId();
  const fields = Object.entries(schema?.properties ?? {});
  if (fields.length === 0) {
    return <p className="text-xs text-gray-400 italic">The OpenAPI document does not describe any form fields.</p>;
  }

  return (
    <div className="space-y-2">
      {fields.map(([name, prop]) => {
        const id = `${idPrefix}-${name}`;
        const value = values[name];
        const required = schema?.required?.includes(name) ?? false;
        const options = prop.enum ?? (prop.type === 'boolean' ? ['true', 'false'] : undefined);
        return (
          <div key={name} className="flex items-center gap-2">
            <label htmlFor={id} className="w-28 shrink-0 text-xs font-mono text-gray-600 truncate" title={prop.description ?? name}>
              {name}
              {required && <span className="text-red-500 ml-0.5">*</span>}
            </label>
            {isFileSchema(prop) ? (
              <input
                id={id}
                type="file"
                multiple={prop.type === 'array'}
                onChange={(e) => onChange(name, Array.from(e.target.files ?? []))}
                className={INPUT_CLASS}
              />
            ) : options ? (
              <select
                id={id}
                value={typeof value === 'string' ? value : ''}
                onChange={(e) => onChange(name, e.target.value)}
                className={INPUT_CLASS}
              >
                <option value="">{required ? '— select —' : '— optional —'}</option>
                {options.filter((option) => option !== null).map((option) => (
                  <option key={option} value={option}>{option}</option>
                ))}
              </select>
            ) : (
              <input
                id={id}
                type="text"
                value={typeof value === 'string' ? value : ''}
                onChange={(e) => onChange(name, e.target.value)}
                placeholder={prop.type === 'array' ? '["one", "two"]' : (prop.format ?? prop.type)}
                className={INPUT_CLASS}
              />
            )}
          </div>
        );
      })}
    </div>
  );
}
