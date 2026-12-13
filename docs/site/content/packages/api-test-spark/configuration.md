---
layout: layouts/doc.njk
title: "Configure the API workbench"
package: api-test-spark
tags: [docs]
order: 10
---

Install ApiTestSpark at version **{{ site.version }}**. For the OpenAPI example below, also install `Microsoft.AspNetCore.OpenApi` at a version matching your host framework.

<!-- snippet:workbench -->

The compiled example constructs and maps the application without starting a server. In your application, call `app.Run()` after mapping its endpoints. Visit `/api-test-spark/` or the host API view.

## Environments and access

The workbench is enabled for Development by default. Use `Environments` for an explicit environment list, or choose `AllowAllEnvironments` deliberately. `RequireAuthenticatedUser` can require your host's authenticated identity.

Default headers are public configuration delivered to the browser. Do not put client secrets or long-lived credentials in them.

## Remote API profiles

Use `RemoteApiProfiles` to describe multiple named APIs. Server-configured credentials and OAuth settings can be applied by the remote-call proxy without exposing secrets to browser profiles. The [overview](/packages/api-test-spark/#server-side-remote-call-proxy) includes complete profile examples.

## Reverse proxies

Call `UseForwardedHeaders()` before `MapApiTestSpark()` so generated URLs use the external scheme and host.

## Full options reference

The [package overview](/packages/api-test-spark/#options-reference) documents defaults. The [generated API reference](/api/api-test-spark/) contains every exported options/profile type.
