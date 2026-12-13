# Changelog

All notable changes to WebSpark.Bootswatch will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [2.6.0] - Unreleased

### Removed

- **`mom` and `texecon` themes**: the two site-specific custom themes, their CSS, scripts, and
  background images are no longer shipped. Because every asset was packed twice, the `.nupkg`
  drops from 6.2 MB to under 0.1 MB.

### Changed

- **Removed theme names resolve to Yeti**: `StyleCache.GetStyle` and `IStyleProvider.GetAsync(name)`
  return the Yeti theme for `mom` or `texecon` (any casing), so a site that still selects one gets
  a working theme instead of unstyled Bootstrap. A theme cookie set to either name keeps working.
- **Yeti is always available**: when the Bootswatch API cannot be reached, the catalog contains
  Yeti (Bootswatch 5.3.8 from jsDelivr) instead of the two embedded themes. When the API returns
  its own Yeti, no duplicate is added.

### Migration

- No code changes are required, and no public API changed (checked by package validation against
  2.5.1).
- If you relied on the look of `mom` or `texecon`, copy their CSS from the 2.5.1 package into your
  own site.
- If you list themes in your own UI, `mom` and `texecon` no longer appear.

---

## [2.5.1] - 2026-05-18

### Changed

- **Dependency Alignment**: Updated `WebSpark.HttpClientUtility` to 2.5.1 to align with the broader WebSpark ecosystem versioning
- **Version Bump**: Aligned package version with other WebSpark NuGet packages for consistency

### Notes

- **Backward Compatibility**: Fully compatible with 2.0.0 — no code changes required
- **Target Framework**: .NET 10.0 exclusively (unchanged)

---

## [2.0.0] - 2026-01-12

### 🚨 BREAKING CHANGES

- **Dropped .NET 8.0 and .NET 9.0 Support**: This library now exclusively targets .NET 10.0
- **Minimum Version Requirements**: 
  - Requires .NET 10.0 SDK or later
  - Requires WebSpark.HttpClientUtility 2.2.0 or later

### Why .NET 10 Only?

We made the strategic decision to prioritize **latest packages over broad framework compatibility**:

#### ✅ Benefits
- **Security & Performance**: Access to latest security patches and .NET 10 performance enhancements
- **Modern Dependencies**: All Microsoft.Extensions.* packages updated to 10.0.1+
- **Simplified Maintenance**: Single target framework reduces testing complexity and maintenance burden
- **Future-Ready Architecture**: Leverages latest .NET features and capabilities
- **Improved Developer Experience**: Better tooling support and IntelliSense in latest VS versions

#### ⏰ Framework Lifecycle Considerations
- **.NET 8.0**: Standard support ends November 2025 (approaching EOL)
- **.NET 9.0**: STS (Standard Term Support) with shorter lifecycle
- **.NET 10.0**: Current release with longest support timeline

### Migration Guide

#### For Existing Users (v1.x → v2.0)

**1. Update Target Framework:**
```xml
<PropertyGroup>
  <TargetFramework>net10.0</TargetFramework>
</PropertyGroup>
```

**2. Update Package References:**
```xml
<PackageReference Include="WebSpark.Bootswatch" Version="2.5.1" />
<PackageReference Include="WebSpark.HttpClientUtility" Version="2.5.1" />
```

**3. No Code Changes Required:**
All public APIs remain backward compatible. Your existing code will continue to work without modifications.

### Changed

#### Package Dependencies
- Updated `Microsoft.Extensions.FileProviders.Embedded` to 10.0.1
- Updated `Microsoft.Extensions.DependencyInjection` to 10.0.1
- Updated `Microsoft.Extensions.Logging` to 10.0.1
- Updated `Microsoft.AspNetCore.Mvc.Testing` to 10.0.0 (Tests)
- Updated `WebSpark.HttpClientUtility` requirement to 2.2.0+

#### Project Configuration
- Removed multi-targeting from all projects
- Single `<TargetFramework>net10.0</TargetFramework>` across solution
- Removed framework-specific conditional package references

### Documentation

#### Updated
- README.md with breaking changes notice and migration guide
- Package description with .NET 10 requirement
- Release notes with detailed rationale
- Copilot instructions to reflect .NET 10 architecture

#### Added
- Version support matrix table
- Comprehensive migration instructions
- Framework lifecycle information

### Need .NET 8 or 9 Support?

Continue using **WebSpark.Bootswatch 1.34.0** which supports:
- ✅ .NET 8.0 (LTS)
- ✅ .NET 9.0 (STS)  
- ✅ .NET 10.0

```bash
dotnet add package WebSpark.Bootswatch --version 1.34.0
dotnet add package WebSpark.HttpClientUtility --version 2.1.1
```

## [1.34.0] - 2025-12-03

### Changed

- **Demo Site UI Improvements**: Enhanced hero section visibility across all themes
  - Added `shadow-lg` class for depth and visual prominence
  - Added explicit `text-white` class to h1 for better contrast
  - Added inline text-shadow style for improved readability: `text-shadow: 1px 1px 2px rgba(0,0,0,0.3)`
  - Changed lead text to `fw-semibold` for better visual weight
  - Enhanced link styling with `border-bottom border-2 border-white pb-1 text-decoration-none`
  - Ensures hero text remains visible and readable across all 28 Bootswatch themes (26 official + 2 custom)

### Developer Experience

- No changes to library functionality - purely visual improvements to demo site
- All improvements use Bootstrap 5 utility classes for consistency
- Changes ensure accessibility and readability in both light and dark themes

### Notes

- **Backward Compatibility**: This release is fully backward compatible with 1.33.0
- **Library Unchanged**: No changes to core library code - only demo site enhancements
- **Focus**: Improved user experience when testing themes in demo application

## [1.33.0] - 2025-12-03

### Added

- **Dependency Validation**: Automatic detection of missing WebSpark.HttpClientUtility registration
  - Throws `InvalidOperationException` with comprehensive, actionable error message
  - Includes step-by-step setup instructions in error message
  - Prevents cryptic DI errors at runtime
- **Configuration Validation Service**: New `BootswatchStartupValidation` hosted service
  - Validates required configuration sections at startup
  - Logs warnings for missing or incomplete configuration
  - Provides recommended configuration values in log messages
  - Automatically registered in `AddBootswatchThemeSwitcher()`
- **Enhanced XML Documentation**: Comprehensive IntelliSense support
  - Added `<example>` tags with code snippets to all extension methods
  - Added `<remarks>` sections explaining critical requirements
  - Documented `<exception>` conditions with helpful messages
  - Added warnings about middleware order
- **Common Errors & Solutions Section**: New README section with troubleshooting
  - Error: "Unable to resolve service for type 'IHttpRequestResultService'"
  - Error: "Themes not loading" or "404 errors for theme files"
  - Error: "Configuration section not found"
  - Error: "Theme switcher not visible"
  - Each error includes full message, cause, and step-by-step solution

### Changed

- **README.md**: Complete rewrite of setup instructions
  - Added prominent ⚠️ IMPORTANT: Required Dependencies section
  - Added Quick Setup Checklist with checkboxes
  - Rewrote Quick Start as step-by-step guide (Steps 1-6)
  - Added verification steps with expected results
  - Enhanced troubleshooting section with links to detailed errors
- **Package Description**: Enhanced with dependency warning
  - Added prominent notice about required WebSpark.HttpClientUtility package
  - Included basic setup steps in description
  - Added link to complete setup guide
- **Package Tags**: Added `bootstrap5`, `theme-switcher`, `dark-mode`, `light-mode`
- **Release Notes**: Comprehensive notes with feature categories
  - NEW FEATURES section highlighting validation and documentation
  - IMPROVEMENTS section with documentation enhancements
  - BREAKING CHANGES: None (fully backward compatible)
  - SETUP REQUIREMENTS with step-by-step instructions
- **Version**: Bumped from 1.32.0 to 1.33.0

### Fixed

- None (no bug fixes in this release - focus on developer experience)

### Developer Experience Improvements

- **Prevents Common Mistakes**: Validation catches setup issues early
- **Self-Service Troubleshooting**: Comprehensive error messages and documentation
- **Better IntelliSense**: XML docs provide guidance directly in IDE
- **Faster Onboarding**: Step-by-step setup guide reduces confusion
- **Reduced Support Burden**: Clear documentation and error messages

### Notes

- **Backward Compatibility**: This release is fully backward compatible with 1.32.0
- **No Migration Required**: Existing applications will continue to work without changes
- **Benefits for Existing Users**: Better error messages and startup validation
- **Based on Real Usage**: Improvements based on AsyncDemo.Web implementation feedback

## [1.32.0] - 2025-01-13

### Added

- GitHub Actions workflow for automated NuGet publishing
- Multi-framework build validation in CI/CD pipeline
- Comprehensive package validation during build process
- Automated GitHub release creation with package attachments
- Test result summaries in GitHub Actions

### Changed

- Updated package tags to include net8, net9, net10, multi-targeting
- Enhanced package description to highlight multi-framework support
- Improved GitHub Actions to setup all .NET versions (8.0, 9.0, 10.0)
- Upgraded to latest GitHub Actions versions (checkout@v4, setup-dotnet@v4, etc.)
- Enhanced release notes template with framework-specific information

### Fixed

- Package validation now checks all three target frameworks
- Build process verifies assembly presence for each framework
- Improved error messages during package validation

## [1.31.0] - 2025-01-13

### Added

- Multi-framework targeting support for .NET 8.0, 9.0, and 10.0
- Comprehensive multi-framework test suite (WebSpark.Bootswatch.Tests)
- GitHub Actions workflow for separate framework testing
- PowerShell script (`run-multi-framework-tests.ps1`) for local multi-framework testing
- Framework-specific package versions for Microsoft.Extensions.FileProviders.Embedded
- Test documentation in WebSpark.Bootswatch.Tests/README.md
- Multi-framework testing summary documentation

### Changed

- Updated `TargetFramework` to `TargetFrameworks` (net8.0;net9.0;net10.0)
- Microsoft.Extensions.FileProviders.Embedded: 9.0.9 ? Framework-specific versions (8.0.11, 9.0.9, 10.0.0)
- WebSpark.HttpClientUtility: 1.2.0 ? 2.1.1
- Bumped package version from 1.30.0 to 1.31.0
- Updated package release notes with multi-targeting details
- Enhanced README.md with multi-framework documentation

### Removed

- System.Text.RegularExpressions package reference (now included in framework)
- Redundant package dependencies across all target frameworks

### Fixed

- Package version conflicts across different target frameworks
- Transitive dependency issues with multi-targeting

## [1.30.0] - 2025-01-07

### Changed

- Updated all NuGet dependencies to latest stable versions
- Enhanced repository with GitHub NuGet best practices
- Added comprehensive README.md with badges and quick links
- Created community health files (CONTRIBUTING.md, SECURITY.md, CODE_OF_CONDUCT.md)
- Structured changelog documentation
- Professional issue templates for bug reports and feature requests
- Improved documentation organization

### Security

- Updated dependencies to address potential security vulnerabilities
- Enhanced package metadata with security policies

## [1.20.0] - 2025-01-07

### Changed

- Updated Microsoft.Extensions.FileProviders.Embedded to version 9.0.9
- Updated WebSpark.HttpClientUtility to version 1.2.0
- Refreshed package dependencies to latest compatible versions
- Improved package stability and compatibility

### Security

- Applied latest security patches through dependency updates

## [1.10.3] - 2025-05-20

### Fixed

- Minor bug fixes and stability improvements
- Enhanced error handling in theme loading
- Improved logging and diagnostics

### Changed

- Optimized StyleCache initialization performance
- Enhanced HTTP client resilience with better retry policies

## [1.10.0] - 2025-05-15

### Added

- **Bootswatch Theme Switcher Tag Helper** - New `<bootswatch-theme-switcher />` component
- Sample layout file (BootswatchLayout.cshtml) included in NuGet package
- Comprehensive integration documentation
- Theme switching JavaScript component
- Cookie-based theme persistence
- Light/dark mode support with `data-bs-theme` attribute

### Changed

- Improved documentation with step-by-step integration guide
- Enhanced StyleCache with better initialization patterns
- Updated demo application with theme switcher examples

### Fixed

- Static file serving issues with embedded resources
- Theme persistence across page navigations
- JavaScript compatibility with Bootstrap 5

## [1.0.0] - Initial Release

### Added

- Initial release of WebSpark.Bootswatch
- Complete Bootswatch theme integration
- StyleCache service for theme caching
- BootswatchStyleProvider for theme management
- Static file middleware for embedded resources
- Support for all official Bootswatch themes
- Custom theme support (Mom and Texecon themes)
- Bootstrap 5 compatibility
- ASP.NET Core Razor Pages and MVC support
- Comprehensive XML documentation
- Demo application showcasing all features

### Features

- ?? All Bootswatch themes included
- ? High-performance caching
- ?? Easy integration with extension methods
- ?? Responsive design support
- ?? Tag helper support
- ?? Production-ready error handling
- ?? Full IntelliSense documentation

---

## Migration Guides

### Migrating to 1.32.0 from 1.31.0

The 1.32.0 release includes enhanced CI/CD automation:

#### What's New

- Automated NuGet publishing via GitHub Actions
- Enhanced package validation
- Automatic GitHub release creation
- No code changes required for consumers

#### For Maintainers

To publish a new version:

1. Update version in `WebSpark.Bootswatch.csproj`
2. Commit and push changes
3. Create and push a git tag: `git tag v1.32.0 && git push origin v1.32.0`
4. GitHub Actions will automatically build, test, and publish

### Migrating to 1.31.0 from 1.30.0

The 1.31.0 release is fully backward compatible. The main change is the addition of multi-framework support:

#### What's New

- Your project can now target .NET 8.0, 9.0, or 10.0
- NuGet will automatically select the appropriate assembly version
- No code changes required

#### Recommendations

1. Update to the latest version:

   ```bash
   dotnet add package WebSpark.Bootswatch --version 1.31.0
   ```

2. Verify your application runs correctly:

   ```bash
   dotnet build
   dotnet run
   ```

3. Run tests if you have them:

   ```bash
   dotnet test
   ```

### Migrating to 1.30.0 from 1.20.0

No breaking changes. Update packages and verify functionality:

```bash
dotnet add package WebSpark.Bootswatch --version 1.30.0
dotnet add package WebSpark.HttpClientUtility --version 1.2.0
```

### Migrating to 1.10.0 from 1.0.0

The 1.10.0 release introduces the theme switcher tag helper:

1. Add tag helper registration to `_ViewImports.cshtml`:

   ```csharp
   @addTagHelper *, WebSpark.Bootswatch
   ```

2. Use the new theme switcher in your layout:

   ```html
   <bootswatch-theme-switcher />
   ```

3. Update middleware configuration:

   ```csharp
   app.UseBootswatchAll(); // Simplified configuration
   ```

---

## Support

For issues, questions, or contributions:

- ?? **Bug Reports**: [GitHub Issues](https://github.com/MarkHazleton/WebSpark.Bootswatch/issues)
- ?? **Discussions**: [GitHub Discussions](https://github.com/MarkHazleton/WebSpark.Bootswatch/discussions)
- ?? **Email**: <mark@markhazleton.com>

## Links

- [NuGet Package](https://www.nuget.org/packages/WebSpark.Bootswatch/)
- [GitHub Repository](https://github.com/MarkHazleton/WebSpark.Bootswatch)
- [Demo Site](https://bootswatch.makeboldspark.com/)
- [Documentation](https://github.com/MarkHazleton/WebSpark.Bootswatch/wiki)
