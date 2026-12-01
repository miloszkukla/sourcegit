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

All application tests contribute to the report. Microsoft coverage automatically loads `SourceGit.Tests/testconfig.json`, copied beside the test executable. Its `codeCoverage.Configuration` section includes the production `SourceGit.dll` module and excludes the test assembly and dependency assemblies from the coverage denominator. It does not filter test fixtures or select only `MigrationTests`.

The explicit configuration retains automatic properties and authored lambda/closure code; it excludes code marked `GeneratedCodeAttribute` or an explicit coverage opt-out. Filter lists use `mergeDefaults=false` so additional collector defaults cannot silently change this scope. Missing source files are not used to drop entire assemblies. Test builds retain readable Avalonia XAML helper names and keep compiled markup in scope; the separate application publishing configuration keeps its normal Release names. Case counts and line/branch coverage measure different things; see [coverage.md](coverage.md) for the current collection status, historical baseline, behavior map, and limitations.

The reports are `TestResults/sourcegit.trx` and `TestResults/coverage.cobertura.xml`. The fixed coverage filename belongs to this single test-project run. Rendered PNGs remain under `tests/SourceGit.Tests/bin/Release/net10.0/MigrationScreenshots/` and are attached to the relevant test results. Generated results are ignored by Git.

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

## Suite composition

The 551 expanded cases are classified once each through `Category` traits (shares are rounded independently):

| Kind | Cases | Share |
| --- | ---: | ---: |
| Unit/component | 360 | 65.3% |
| Git integration | 115 | 20.9% |
| Avalonia headless | 76 | 13.8% |
| **Total** | **551** | **100.0%** |

Unit/component tests include pure calculations and isolated temporary-file component checks. Git integration tests invoke SourceGit's command classes against disposable local repositories. Headless tests load the real application resources, compiled XAML, fonts, and Skia renderer; some also use local Git, but are counted in Headless to avoid overlap.

The original 12 Avalonia 12 migration cases remain, ported to xUnit. The expanded suite includes parsing, generated patches, diff coordinates, graphs, rebase files, binary reads, statistics, converters, preferences, validation, message composition, local AI configuration/tools, and Git workflows. The later recovered scenarios cover clipboard paste, typed repository drag-over, theme/font loading, synchronized split-diff scrolling, and keyboard variants.

The latest `develop` integration replaces four tests for the removed `Change.Set` API with five Git command cases covering modified, renamed, and copied paths. These include literal arrows, quotes, tabs, newlines, Unicode, and spaces; Git objects are written directly so the cases do not require checking out Windows-incompatible filenames. Eleven further cases protect pinned branches during empty/incomplete view rebuilds, failed/empty refreshes, and successful refreshes that prune genuinely deleted branches.

The AvaloniaEdit submodule already tests document storage and lines, anchors, undo, editing/read-only sections, search, highlighting, TextMate, rendering, and collections. SourceGit tests exercise its own use of those components rather than repeating the editor's internal suite.

## Isolation and repeatability

An xUnit assembly fixture configures unique temporary config/cache directories and the isolated Git environment before ordinary or headless tests run. All application tests run serially because preferences, environment variables, and Avalonia state are shared. The fixture stops the shared headless dispatcher before restoring the environment and deleting owned temporary files. Culture-specific fixtures restore their original formatting culture; individual tests restore changed preferences and close their windows.

The Git environment uses a private configuration, fixed test identity and timestamps, empty hooks/templates, disabled signing and interactive prompts, and file-only transport. It clears inherited Git overrides for the duration of the suite and restores them afterward. Git objects marked read-only on Windows are made writable during cleanup. No test uses an existing user repository.

AI fixtures use fake values in the temporary configuration, uniquely named temporary environment variables, and in-memory policy requests. They do not use the system keychain or send AI requests. Integration remotes are local bare repositories; no network service is needed after package restore.

The tests do not start SourceGit's desktop lifetime, repository watchers, or launcher services. Headless checks do not replace native window, clipboard, IME, drag/drop, credential helper, or external-tool validation. Successful NativeAOT publishing is also a separate packaging check.

## Restricted execution environments

The .NET 10 test coordinator, Microsoft TRX extension, and MTP coverage controller use named pipes. If an execution host blocks pipe creation, direct MTP execution with xUnit's own report options can still run the tests:

```sh
dotnet tests/SourceGit.Tests/bin/Release/net10.0/SourceGit.Tests.dll --report-xunit --report-xunit-filename sourcegit.xml --report-xunit-trx --report-xunit-trx-filename sourcegit.trx --results-directory TestResults
```

This command runs tests without coverage. See [coverage.md](coverage.md) for the collector validation status and historical measurements. A successful direct run does not establish that the SDK-coordinated CI command has run successfully on the same host.

## CI and guidance

The reusable `Tests` workflow runs the entire project with coverage on Linux, Windows, and macOS and uploads the TRX report, Cobertura report, Markdown coverage summary, and rendered frames. Each job also displays its actual test count and line/branch totals in the GitHub Actions summary. Both CI and release packaging depend on this test workflow succeeding. Its environment disables Avalonia, .NET CLI, and test-platform telemetry using their documented opt-outs. Local execution on one operating system does not establish that the other matrix jobs have passed.

The migration follows the downloaded [dotnet-test-migration plugin](https://github.com/dotnet/skills/tree/9eaf7c5a06c28df63e70268ea9c9363c20a7ca04/plugins/dotnet-test-migration), the `dotnet-test`/`dotnet` guidance from the same commit, and official [xUnit MTP](https://xunit.net/docs/getting-started/v3/microsoft-testing-platform), [Avalonia headless xUnit](https://docs.avaloniaui.net/docs/testing/headless-xunit), and [MTP coverage](https://learn.microsoft.com/en-us/dotnet/core/testing/microsoft-testing-platform-code-coverage) documentation.
