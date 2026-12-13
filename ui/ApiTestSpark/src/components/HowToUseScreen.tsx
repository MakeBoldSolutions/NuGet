import React from "react";
import { Link } from "react-router-dom";
import { BRANDING } from "../utils";

// ── Shared primitives ─────────────────────────────────────────────────────────

function Card({ children, className = '' }: { children: React.ReactNode; className?: string }) {
  return (
    <div className={`brand-card rounded-md p-6 ${className}`}>
      {children}
    </div>
  );
}

function H2({ children }: { children: React.ReactNode }) {
  return <h2 className="text-lg font-black text-[#040605] mb-3">{children}</h2>;
}

function H3({ children }: { children: React.ReactNode }) {
  return <h3 className="text-sm font-black text-stone-800 mt-4 mb-1.5">{children}</h3>;
}

function Code({ children }: { children: React.ReactNode }) {
  return (
    <code className="text-xs bg-gray-100 text-gray-800 px-1.5 py-0.5 rounded font-mono">
      {children}
    </code>
  );
}

function InlineCode({ children }: { children: React.ReactNode }) {
  return (
    <code className="text-xs bg-[#fff7f5] text-[#982407] px-1.5 py-0.5 rounded font-mono">
      {children}
    </code>
  );
}

function Step({ n, children }: { n: number; children: React.ReactNode }) {
  return (
    <div className="flex gap-3">
      <span className="shrink-0 w-6 h-6 rounded-full bg-[#982407] text-white text-xs font-bold flex items-center justify-center mt-0.5">
        {n}
      </span>
      <p className="text-sm text-stone-700 leading-relaxed">{children}</p>
    </div>
  );
}

function Callout({ color = 'blue', title, children }: { color?: 'blue' | 'amber' | 'green' | 'purple'; title: string; children: React.ReactNode }) {
  const styles = {
    blue:  'bg-[#fff7f5] border-[#d9aaa0] text-[#741b05]',
    amber: 'bg-amber-50 border-amber-200 text-amber-900',
    green: 'bg-green-50 border-green-200 text-green-900',
    purple: 'bg-purple-50 border-purple-200 text-purple-900',
  };
  return (
    <div className={`rounded-lg border p-4 ${styles[color]}`}>
      <p className="text-xs font-bold uppercase tracking-wide mb-1">{title}</p>
      <div className="text-sm leading-relaxed">{children}</div>
    </div>
  );
}

// ── Screen ────────────────────────────────────────────────────────────────────

export const HowToUseScreen: React.FC = () => {
  return (
    <div className="min-h-screen bg-transparent">
      {/* Hero */}
      <div className="bg-white/90 border-b border-[#ded8d4] px-6 py-5">
        <div className="max-w-4xl mx-auto">
          <p className="text-xs font-black uppercase tracking-[0.16em] text-[#982407]">{BRANDING.productFamily}</p>
          <h1 className="text-2xl font-black text-[#040605] mt-1">{BRANDING.productName} — How to Use</h1>
          <p className="text-stone-500 mt-1 text-sm">
            A complete guide to testing local and remote REST APIs with the harness.
          </p>
        </div>
      </div>

      <div className="max-w-4xl mx-auto px-6 py-8 space-y-6">

        {/* ── Overview ── */}
        <Card>
          <H2>Overview</H2>
          <p className="text-sm text-stone-700 leading-relaxed">
            {BRANDING.productName} is embedded in your .NET application at{' '}
            <Code>/api-test-spark/</Code>. It autodiscovers your app's OpenAPI endpoints and
            lets you call them interactively — plus it can connect to named remote API profiles
            so you can test integrations between your local service and external services, all
            from the same browser tab.
          </p>
          <div className="mt-4 grid grid-cols-1 md:grid-cols-2 gap-3 text-sm">
            <div className="rounded-md bg-[#fbfaf8] border border-[#ded8d4] p-3">
              <p className="font-semibold text-stone-800 mb-1">Host API Explorer</p>
              <p className="text-stone-600 text-xs leading-relaxed">
                Tests endpoints from your own .NET app. Reads the spec from the URL you set in{' '}
                <Code>options.OpenApiUrl</Code>.
              </p>
            </div>
            <div className="rounded-md bg-[#fbfaf8] border border-[#ded8d4] p-3">
              <p className="font-semibold text-stone-800 mb-1">Remote API Explorer</p>
              <p className="text-stone-600 text-xs leading-relaxed">
                Tests endpoints from one or more separate APIs. Server-configured specs are
                fetched by profile id; browser-created profiles fetch specs directly.
              </p>
            </div>
            <div className="rounded-md bg-[#fbfaf8] border border-[#ded8d4] p-3">
              <p className="font-semibold text-stone-800 mb-1">API Doc Builder</p>
              <p className="text-stone-600 text-xs leading-relaxed">
                Select endpoints, capture live responses, add notes, and export markdown
                documentation for your local or remote API.
              </p>
            </div>
            <div className="rounded-md bg-[#fbfaf8] border border-[#ded8d4] p-3">
              <p className="font-semibold text-stone-800 mb-1">Debug Panel</p>
              <p className="text-stone-600 text-xs leading-relaxed">
                Captures every outbound HTTP call with full headers, body, status, and timing.
                Resizable and collapsible — always visible alongside the current screen.
              </p>
            </div>
          </div>
        </Card>

        {/* ── Host API ── */}
        <Card>
          <H2>Testing Your Host API</H2>
          <p className="text-sm text-stone-700 leading-relaxed mb-4">
            The Host API Explorer reads <Code>/openapi/v1.json</Code>, the document that{' '}
            <Code>app.MapOpenApi()</Code> serves. If yours is at another URL, set it in{' '}
            <Code>Program.cs</Code>:
          </p>
          <pre className="text-xs bg-gray-900 text-green-300 rounded p-4 overflow-x-auto font-mono leading-relaxed">
{`app.MapApiTestSpark(options =>
{
    // default: /openapi/v1.json
    options.OpenApiUrl = "/swagger/v1/swagger.json";
});`}
          </pre>
          <div className="mt-4 space-y-3">
            <Step n={1}>
              Navigate to <strong>Host API Explorer</strong> from the home screen.
            </Step>
            <Step n={2}>
              The endpoint list on the left is populated automatically from your OpenAPI document.
              Endpoints are grouped by tag namespace and version prefix.
            </Step>
            <Step n={3}>
              Click any endpoint to open the tester. Fill in the path, query and header parameters
              and the body, then click <strong>Send</strong>. File uploads and form bodies have their
              own fields and file pickers. A required list that shows <strong>select</strong> has no
              value until you pick one.
            </Step>
            <Step n={4}>
              Inspect the response in the right pane and the full request/response in the Debug Panel.
            </Step>
          </div>
        </Card>

        {/* ── Remote API ── */}
        <Card>
          <H2>Remote API Configuration</H2>
          <p className="text-sm text-stone-700 leading-relaxed mb-4">
            The remote API feature lets you point the harness at one or more APIs — typically
            services you are integrating with. There are two places to set them up: server-side in{' '}
            <Code>Program.cs</Code> (permanent, shared across all users of the harness) or
            browser-side on the <Link to="/config" className="text-[#982407] hover:underline">Config page</Link>{' '}
            (persisted in <Code>localStorage</Code>, personal to your browser).
          </p>

          <H3>Option A — Configure in Program.cs</H3>
          <p className="text-xs text-gray-500 mb-2">
            Permanent defaults. Every developer who opens the harness gets these profiles pre-loaded.
          </p>
          <pre className="text-xs bg-gray-900 text-green-300 rounded p-4 overflow-x-auto font-mono leading-relaxed">
{`app.MapApiTestSpark(options =>
{
    options.OpenApiUrl = "/openapi/v1.json";         // host API spec

    options.RemoteApiProfiles.Add(new RemoteApiProfile
    {
        Id = "orders-api",
        Name = "Orders API",
        Description = "Order management endpoints.",
        // the /v2 path is added to every call
        RemoteBaseUrl = "https://api.example.com/v2",
        RemoteOpenApiUrl = "https://api.example.com/openapi.json",
        RemoteOpenApiApiKeyHeader = "x-api-key",
        RemoteOpenApiApiKeyValue = "your-key-here",
        RemoteDefaultHeaders =
        {
            ["bsw-CorrelationId"] = "{request-guid}",
            ["bsw-SessionId"] = "{session-guid}",
        },
    });
});`}
          </pre>

          <H3>Option B — Configure in the Browser</H3>
          <p className="text-xs text-gray-500 mb-2">
            Personal profiles stored in <Code>localStorage</Code>. Useful when you need
            different credentials or a temporary remote API without changing shared defaults.
          </p>
          <div className="space-y-2 text-sm text-gray-700">
            <Step n={1}>
              Open the <Link to="/config" className="text-[#982407] hover:underline font-medium">Config page</Link> from the top navigation bar.
            </Step>
            <Step n={2}>
              Click <strong>Add remote</strong>, then fill in a <strong>Name</strong>, optional{' '}
              <strong>Description</strong>, <strong>Remote Base URL</strong> (where API calls are sent), and{' '}
              <strong>OpenAPI Spec URL</strong> (where the spec JSON is fetched from — these
              can be the same host or different).
            </Step>
            <Step n={3}>
              Add your <strong>API Key Header</strong> + <strong>API Key Value</strong>, or a{' '}
              <strong>Bearer Token</strong>. Credential fields are masked. They are stored only
              in your browser's <Code>localStorage</Code> — they never leave your machine except
              as request headers. If the remote API uses OAuth2 instead, configure a token on the{' '}
              <Link to="/config" className="text-[#982407] hover:underline font-medium">Config page's</Link>{' '}
              OAuth panel for the current Environment, then check <strong>Use environment OAuth
              token</strong> on the profile instead of setting a static Bearer Token.
            </Step>
            <Step n={4}>
              Add any <strong>Default Request Headers</strong> that every call needs (e.g.
              correlation IDs, session tokens, tenant identifiers).
            </Step>
            <Step n={5}>
              The Remote API Explorer and Doc Builder entries are now available on the home screen.
            </Step>
          </div>

          <div className="mt-4 space-y-3">
            <Callout color="amber" title="How the spec fetch works">
              When you open a server-configured Remote API Explorer, the browser calls{' '}
              <InlineCode>GET /api-test-spark/remote-spec?profileId=...</InlineCode>. That proxy
              resolves the server profile id, forwards the request to the remote server, and
              injects the API key or Bearer token server-side. Browser-created profiles do not use
              this proxy; they fetch their OpenAPI documents directly from the browser.
            </Callout>

            <Callout color="blue" title="How API calls work">
              By default, endpoint calls (e.g. <InlineCode>GET /conversations</InlineCode>) go
              directly from the browser to the <strong>Remote Base URL</strong>, so the remote API
              must allow CORS. Set <InlineCode>EnableRemoteCallProxy = true</InlineCode> in Program.cs
              to send calls for server-configured profiles through your .NET app instead. Your app then
              adds the API key or token. It only calls URLs under the Remote Base URL and rejects
              requests from other websites unless they are listed in{' '}
              <InlineCode>CorsOrigins</InlineCode>.
            </Callout>

            <Callout color="green" title="Server profiles stay authoritative">
              Program.cs profiles keep their server-side proxy behavior. If you use <strong>Copy to browser</strong>{' '}
              on the Config page, the app creates a separate browser-only profile instead of overriding
              the Program.cs entry. Hiding a server profile stores only that hidden id in the browser.
            </Callout>

            <Callout color="purple" title="OAuth tokens — two independent options">
              <strong>Browser-side:</strong> configure a <InlineCode>client_credentials</InlineCode> or{' '}
              <InlineCode>password</InlineCode> grant per Environment on the OAuth panel at the top of
              the Config page. Tokens are cached per Environment and any profile can opt in to using
              that token instead of a static Bearer Token. <strong>Server-side:</strong> a Program.cs
              profile can instead set <InlineCode>RemoteApiProfile.OAuth</InlineCode> so the server
              acquires and caches a <InlineCode>client_credentials</InlineCode> token itself — the
              client secret and token never reach the browser. These profiles show <InlineCode>oauth:
              configured on server</InlineCode> on the Config page with no editable OAuth fields.
            </Callout>
          </div>
        </Card>

        {/* ── Remote API Fields reference ── */}
        <Card>
          <H2>Remote Config Field Reference</H2>
          <div className="overflow-x-auto">
            <table className="w-full text-xs border-collapse">
              <thead>
                <tr className="bg-gray-50">
                  <th className="text-left px-3 py-2 font-semibold text-gray-700 border border-gray-200">Field</th>
                  <th className="text-left px-3 py-2 font-semibold text-gray-700 border border-gray-200">Program.cs property</th>
                  <th className="text-left px-3 py-2 font-semibold text-gray-700 border border-gray-200">What it does</th>
                </tr>
              </thead>
              <tbody className="font-mono">
                {[
                  ['Name',                  'RemoteApiProfile.Name',     'Display name used on the home screen, explorer, and generated documentation.'],
                  ['Description',           'RemoteApiProfile.Description', 'Short display description for the remote API.'],
                  ['Remote Base URL',       'RemoteApiProfile.RemoteBaseUrl', 'Base URL for all remote API endpoint calls. A path such as /v2 is added to every call, so leave it out if the paths in the OpenAPI document already include it.'],
                  ['OpenAPI Spec URL',      'RemoteApiProfile.RemoteOpenApiUrl', 'URL of the remote OpenAPI JSON document. Server profiles fetch by profile id; browser profiles fetch directly.'],
                  ['API Key Header',        'RemoteApiProfile.RemoteOpenApiApiKeyHeader', 'Name of the header to send the API key in, e.g. x-api-key.'],
                  ['API Key Value',         'RemoteApiProfile.RemoteOpenApiApiKeyValue', 'Value of the API key. Server profile values are redacted from config.'],
                  ['Bearer Token',          'RemoteApiProfile.RemoteOpenApiBearerToken', 'Token sent as Authorization: Bearer <value>. Alternative to API key.'],
                  ['Use environment OAuth token', 'RemoteApiProfile.remoteUseOAuthToken', 'Browser-side opt-in: use the current Environment\'s cached OAuth token instead of a static Bearer Token. Requests block rather than fall back if no valid token is available.'],
                  ['OAuth (server-configured)', 'RemoteApiProfile.OAuth (RemoteApiProfileOAuth)', 'Server-only client_credentials config (TokenEndpointUrl/ClientId/ClientSecret). Token is acquired and cached server-side and never sent to the browser; shown as read-only \'configured on server\'.'],
                  ['Default Request Headers','RemoteDefaultHeaders',      'Key-value pairs injected into every remote API call (not the spec fetch). Good for correlation IDs, session tokens, tenant IDs.'],
                ].map(([field, prop, desc]) => (
                  <tr key={field} className="border-b border-gray-100 hover:bg-gray-50">
                    <td className="px-3 py-2 border border-gray-200 font-semibold text-gray-800 not-italic font-sans text-xs">{field}</td>
                    <td className="px-3 py-2 border border-gray-200 text-[#982407]">{prop}</td>
                    <td className="px-3 py-2 border border-gray-200 text-gray-600 font-sans not-italic">{desc}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </Card>

        {/* ── Doc Builder ── */}
        <Card>
          <H2>API Doc Builder</H2>
          <p className="text-sm text-gray-700 leading-relaxed mb-4">
            Both the host API and the remote API have a Doc Builder. It generates markdown
            documentation including live-captured curl commands and response bodies — ready to
            paste into a context window for a front-end developer agent.
          </p>
          <div className="space-y-3">
            <Step n={1}>Open <strong>API Doc Builder</strong> (host) or <strong>Remote API Doc Builder</strong> (remote) from the home screen.</Step>
            <Step n={2}>Click endpoints in the left panel to add them to the document. They appear in the builder area on the right.</Step>
            <Step n={3}>Optionally add a developer note above each endpoint (appears as a paragraph in the final markdown).</Step>
            <Step n={4}>Fill in the parameters and body, then click <strong>Capture Live Response</strong>. The curl command and truncated response body are stored in the document.</Step>
            <Step n={5}>Switch to <strong>Preview</strong> to see the rendered markdown. Use <strong>Copy MD</strong> or <strong>↓ Download .md</strong> to export.</Step>
          </div>
        </Card>

        {/* ── Debug Panel ── */}
        <Card>
          <H2>Debug Panel</H2>
          <p className="text-sm text-gray-700 leading-relaxed mb-3">
            The resizable panel on the right captures every HTTP call made by the harness.
            Drag the divider to resize it, or click the collapse arrow to hide it.
          </p>
          <div className="grid grid-cols-2 gap-3 text-xs text-gray-700">
            {[
              ['Requests',  'Outbound call URL, method, headers, and body.'],
              ['Responses', 'Status code, response body, and duration (ms).'],
              ['Metrics',   'Per-call latency chart — useful for spotting slow endpoints.'],
              ['Errors',    'Categorised network and configuration errors with stack traces.'],
            ].map(([tab, desc]) => (
              <div key={tab} className="rounded bg-gray-50 border border-gray-100 p-3">
                <p className="font-semibold text-gray-800 mb-0.5">{tab}</p>
                <p className="text-gray-500">{desc}</p>
              </div>
            ))}
          </div>
        </Card>

        {/* ── Extending ── */}
        <Card className="border-[#d9aaa0] bg-[#fff7f5]">
          <H2>Adding a New API Integration (for developers)</H2>
          <p className="text-sm text-[#741b05] leading-relaxed mb-4">
            Follow the six-step pattern to add a new sample integration to the harness:
          </p>
          <div className="space-y-2.5">
            {[
              [<><Code>src/types/my-api.ts</Code> — domain types; re-export from <Code>src/types/index.ts</Code></>, '1'],
              [<><Code>src/api/myApiClient.ts</Code> — extends <Code>ApiClient</Code>; re-export from <Code>src/api/index.ts</Code></>, '2'],
              [<><Code>src/hooks/useMyApi.ts</Code> — TanStack Query <Code>useMutation</Code>; re-export from <Code>src/hooks/index.ts</Code></>, '3'],
              [<><Code>src/components/my-api/MyApiScreen.tsx</Code> + barrel; re-export from <Code>src/components/index.ts</Code></>, '4'],
              [<>Route in <Code>src/App.tsx</Code></>, '5'],
              [<>Nav card in <Code>SECTIONS</Code> in <Code>src/components/HomeScreen.tsx</Code></>, '6'],
            ].map(([label, n]) => (
              <Step key={String(n)} n={Number(n)}>{label}</Step>
            ))}
          </div>
        </Card>

      </div>
    </div>
  );
};
