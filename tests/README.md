# SourceGit application tests

Run the suite from the repository root with .NET 10, Git, and the checked-out AvaloniaEdit submodule:

```sh
git submodule update --init --recursive
dotnet test --project tests/SourceGit.Tests/SourceGit.Tests.csproj -c Release -p:DisableAOT=true --report-trx --report-trx-filename sourcegit.trx --results-directory TestResults
```

The project uses **xUnit v3 and Microsoft.Testing.Platform (MTP)**. Root `global.json` selects .NET 10 native MTP integration; the test project sets `OutputType=Exe` and `UseMicrosoftTestingPlatformRunner=true`. Pass MTP options directly, without the older `--` bridge separator. VSTest options such as `--logger`, `--collect`, and `--filter` no longer apply.

The app test project remains outside the application's packaging solution, so use the explicit `--project` entry point above. `DisableAOT=true` applies to the app reference as well as the tests, keeping test compilation separate from native release publishing. The AvaloniaEdit submodule has its own test project and runner configuration; these commands run SourceGit's application tests.

## Run with full-suite coverage

This is the same unfiltered test run used by CI, with production-code coverage enabled:

```sh
dotnet test --project tests/SourceGit.Tests/SourceGit.Tests.csproj -c Release -p:DisableAOT=true --report-trx --report-trx-filename sourcegit.trx --results-directory TestResults --coverage --coverage-output-format cobertura --coverage-output coverage.cobertura.xml
```

All application tests contribute to the report. Microsoft coverage automatically loads `SourceGit.Tests/testconfig.json`, copied beside the test executable. Its `codeCoverage.Configuration` section includes the production `SourceGit.dll` module and excludes the test assembly and dependency assemblies from the coverage denominator. It does not filter test fixtures or cases.

The explicit configuration retains automatic properties and authored lambda/closure code; it excludes code marked `GeneratedCodeAttribute` or an explicit coverage opt-out. Filter lists use `mergeDefaults=false` so additional collector defaults cannot silently change this scope. Missing source files are not used to drop entire assemblies. Test builds retain readable Avalonia XAML helper names and keep compiled markup in scope; the separate application publishing configuration keeps its normal Release names. Case counts and line/branch coverage measure different things; see [coverage.md](coverage.md) for the collector configuration, measured Microsoft CI coverage, behavior map, and test scope.

The reports are `TestResults/sourcegit.trx` and `TestResults/coverage.cobertura.xml`. The fixed coverage filename belongs to this single test-project run. Rendered PNGs remain under `tests/SourceGit.Tests/bin/Release/net10.0/TestScreenshots/` and are attached to the relevant test results. Generated results are ignored by Git.

The test project references these runner/report packages:

| Package | Version | Purpose |
| --- | --- | --- |
| `Avalonia.Headless.XUnit` | 12.2.0, shared with the app | UI dispatcher and headless fact/theory integration |
| `xunit.v3.mtp-v2` | 3.2.2 | xUnit v3 with native MTP v2 support; matches Avalonia 12.2's own test stack |
| `Microsoft.Testing.Extensions.TrxReport` | 2.5.3 | Owns `--report-trx` and the TRX filename option |
| `Microsoft.Testing.Extensions.CodeCoverage` | 18.12.0 | Owns `--coverage` and produces the configured Cobertura coverage report |

## Select or discover tests

Examples using xUnit's native MTP filters:

```sh
# One fixture.
dotnet test --project tests/SourceGit.Tests/SourceGit.Tests.csproj -c Release -p:DisableAOT=true --filter-class SourceGit.Tests.GitWorkingTreeTests

# One mutually exclusive test category: Unit, Integration, or Headless.
dotnet test --project tests/SourceGit.Tests/SourceGit.Tests.csproj -c Release -p:DisableAOT=true --filter-trait Category=Headless

# Discover the entire suite without executing it.
dotnet test --project tests/SourceGit.Tests/SourceGit.Tests.csproj -c Release -p:DisableAOT=true --list-tests
```

`--filter-method` accepts a fully qualified method name. Different filter types combine with AND; do not combine filters unless their intersection is intended. xUnit also supports [query filters](https://xunit.net/docs/query-filter-language) via `--filter-query` for more complex selections. A successful discovery run does not replace execution, and an accidental empty test selection remains an error.

After building, the test executable can also run directly:

```sh
dotnet tests/SourceGit.Tests/bin/Release/net10.0/SourceGit.Tests.dll --filter-trait Category=Headless
```

For xUnit XML and TRX reports from direct execution:

```sh
dotnet tests/SourceGit.Tests/bin/Release/net10.0/SourceGit.Tests.dll --report-xunit --report-xunit-filename sourcegit.xml --report-xunit-trx --report-xunit-trx-filename sourcegit.trx --results-directory TestResults
```

## Suite composition

The 551 expanded cases are classified once each through `Category` traits (shares are rounded independently):

| Kind | Cases | Share |
| --- | ---: | ---: |
| Unit/component | 360 | 65.3% |
| Git integration | 115 | 20.9% |
| Avalonia headless | 76 | 13.8% |
| **Total** | **551** | **100.0%** |

Unit/component tests include pure calculations and isolated temporary-file component checks. Git integration tests invoke SourceGit's command classes against disposable local repositories. Headless tests load the real application resources, compiled XAML, fonts, and Skia renderer; some also use local Git, but are counted in Headless to avoid overlap.

Application UI tests cover window templates and popups, confirmation choices, list selection, validation bindings, revision text, and diff scrolling. The suite also includes parsing, generated patches, diff coordinates, graphs, rebase files, binary reads, statistics, converters, preferences, validation, message composition, local AI configuration/tools, and Git workflows. Interaction and rendering tests cover clipboard paste, typed repository drag-over, theme/font loading, synchronized split-diff scrolling, and keyboard variants.

The latest `develop` integration replaces four tests for the removed `Change.Set` API with five Git command cases covering modified, renamed, and copied paths. These include literal arrows, quotes, tabs, newlines, Unicode, and spaces; Git objects are written directly so the cases do not require checking out Windows-incompatible filenames. Eleven further cases protect pinned branches during empty/incomplete view rebuilds, failed/empty refreshes, and successful refreshes that prune genuinely deleted branches.

The AvaloniaEdit submodule already tests document storage and lines, anchors, undo, editing/read-only sections, search, highlighting, TextMate, rendering, and collections. SourceGit tests exercise its own use of those components rather than repeating the editor's internal suite.

## Isolation and repeatability

An xUnit assembly fixture configures unique temporary config/cache directories and the isolated Git environment before ordinary or headless tests run. All application tests run serially because preferences, environment variables, and Avalonia state are shared. The fixture stops the shared headless dispatcher before restoring the environment and deleting owned temporary files. Culture-specific fixtures restore their original formatting culture; individual tests restore changed preferences and close their windows.

The Git environment uses a private configuration, fixed test identity and timestamps, empty hooks/templates, disabled signing and interactive prompts, and file-only transport. It clears inherited Git overrides for the duration of the suite and restores them afterward. Git objects marked read-only on Windows are made writable during cleanup. No test uses an existing user repository.

AI fixtures use fake values in the temporary configuration, uniquely named temporary environment variables, and in-memory policy requests. They do not use the system keychain or send AI requests. Integration remotes are local bare repositories; no network service is needed after package restore.

The tests do not start SourceGit's desktop lifetime, repository watchers, or launcher services. Headless checks do not replace native window, clipboard, IME, drag/drop, credential helper, or external-tool validation.

## CI and guidance

The reusable [Tests workflow](../.github/workflows/test.yml) runs the entire project with coverage on Linux, Windows, and macOS and uploads the TRX report, Cobertura report, Markdown coverage summary, and rendered frames. Each job also displays its actual test count and line/branch totals in the GitHub Actions summary. Its environment disables Avalonia, .NET CLI, and test-platform telemetry using their documented opt-outs.

The [recorded CI run on 2026-12-02](https://github.com/miloszkukla/sourcegit/actions/runs/46789194614) at [`e4e6d576`](https://github.com/miloszkukla/sourcegit/commit/e4e6d5769f2ec712de9334e9ca8dfd59420855af) passed **551 / 551 tests on each OS** with coverage and completed Native AOT publishing and packaging for all six runtimes. See the [coverage measurements](coverage.md#microsoft-ci-measurements) and [publish and packaging results](../docs/avalonia-12-migration.md#ci-publish-validation) for job and artifact links.

Both [CI](../.github/workflows/ci.yml) and [Release](../.github/workflows/release.yml) invoke this workflow. Their package jobs require `needs: [build, tests, version]`: build, tests, and version preparation can run in parallel, but packaging waits for all three to succeed, including the complete test matrix. Release creation and asset upload follow successful packaging.

CI runs on pushes to `develop` and pull requests targeting `develop`; Release runs on `v*` tag pushes. The Tests workflow exposes `workflow_call` and `workflow_dispatch`, so it supports manual test-only runs without duplicating CI's push/PR triggers.

The test setup follows the downloaded [dotnet-test-migration plugin](https://github.com/dotnet/skills/tree/9eaf7c5a06c28df63e70268ea9c9363c20a7ca04/plugins/dotnet-test-migration), the `dotnet-test`/`dotnet` guidance from the same commit, and official [xUnit MTP](https://xunit.net/docs/getting-started/v3/microsoft-testing-platform), [Avalonia headless xUnit](https://docs.avaloniaui.net/docs/testing/headless-xunit), and [MTP coverage](https://learn.microsoft.com/en-us/dotnet/core/testing/microsoft-testing-platform-code-coverage) documentation.
