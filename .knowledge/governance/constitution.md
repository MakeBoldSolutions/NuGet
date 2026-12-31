# Make Bold Solutions NuGet Packages Constitution

Twelve NuGet packages, maintained and released together.

## Core Principles

### I. Stable Package Identity

- Package IDs, namespaces and signing identities MUST be preserved.
- Original licenses and third-party attribution MUST be retained.

### II. One Coordinated Release

- All packages MUST share the version in `eng/Version.props`.
- Only a reviewed commit whose tag matches that version may be published. Branch builds MUST NOT publish.
- Published versions are immutable. Fixes ship as a new version.

### III. Verify Before Merge

- `./eng/verify.ps1` MUST pass, including package tests, package content checks and the isolated consumer check.
- Warnings are errors in the projects that enable that setting. Do not turn it off to get a build through.

### IV. Independent Repository

- This repository MUST build without the other workspace repositories.
- Demonstrations belong in DemoSite. This repository MUST NOT contain a deployed sample website.

### V. Documentation Ships With the Code

- Public API changes MUST update the package guide and release notes.
- Documentation examples MUST compile.

## Technology

- .NET 10 and .NET 11 (WebSpark.Bootswatch targets .NET 10)
- Node.js 24 for the embedded API workbench, and Python 3.11+ and PowerShell 7 for build tools
- GitHub Actions with NuGet trusted publishing

## Governance

- Reviews check changes against these principles.
- The repository owner approves amendments. Record the new version and date below.

**Version**: 0.1.1 (draft, drawn from this repository's documentation) | **Ratified**: pending owner approval | **Last Amended**: 2026-12-28
