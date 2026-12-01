# SourceGit application tests

Run the suite with .NET 10, Git, and the checked-out AvaloniaEdit submodule:

```sh
git submodule update --init --recursive
dotnet test tests/SourceGit.Tests/SourceGit.Tests.csproj -c Release -p:DisableAOT=true --logger "trx;LogFileName=sourcegit.trx" --results-directory TestResults
```

The project uses the existing NUnit 4 / VSTest runner. It remains outside the application's packaging solution. `DisableAOT=true` applies to the app reference as well as the tests, keeping test compilation separate from native release publishing. No mocking framework or coverage collector is required.

To run one fixture, append a filter such as `--filter FullyQualifiedName~GitWorkingTreeTests`. To inspect discovered cases, use the same command with `--list-tests` instead of the logger/result arguments. A successful discovery run does not replace execution.

## Coverage

The suite combines three kinds of tests:

- **Unit tests** exercise parsing, generated patches, diff options and coordinates, commit graphs, rebase files, binary reads, statistics, converters, preferences, validation, message composition, and AI configuration.
- **Git integration tests** create disposable local repositories and call SourceGit's command classes. They check command errors, index/worktree state, commits and history, branches/tags, stashes, diffs and patches, conflict resolution, local remotes, and worktrees. Raw Git seeds fixtures and provides independent state checks.
- **Headless Avalonia tests** load the real application resources, compiled XAML, fonts, and Skia renderer. They exercise SourceGit controls and view-model composition with actual keyboard/pointer input where appropriate.

See [coverage.md](coverage.md) for the behavior map and coverage boundaries. These are behavioral regression tests; their case count is not a line-coverage percentage.

### Existing coverage retained

The original 12 Avalonia 12 migration cases in `MigrationTests.cs` remain intact. They cover both window templates and overlay placement, confirmation dialog choices, Enter/Space and arrow/Shift selection in `ListBoxEx`, compiled branch-form binding/validation, the read-only revision editor, diff scroll binding and context replacement, and branch descriptions in platform/overlay popup hosts. Four rendered PNGs remain attached to results and saved in `MigrationScreenshots` under the test output directory.

The AvaloniaEdit submodule already has tests for document storage and lines, anchors, undo, editing/read-only sections, search, highlighting, TextMate, rendering, and collections. SourceGit tests exercise its own use of those components rather than repeating the editor's internal suite. The command above does not run AvaloniaEdit's separate test project.

## Isolation and repeatability

An assembly setup configures unique temporary config/cache directories before either ordinary NUnit fixtures or headless tests run. Cleanup removes only directories owned by the current test process. Fixtures that touch shared application state run without parallel execution and restore changed preferences.

The Git environment uses a private configuration, fixed test identity and timestamps, empty hooks/templates, disabled signing and interactive prompts, and file-only transport. It clears inherited Git overrides for the duration of the suite and restores them afterward. Git objects marked read-only on Windows are made writable during cleanup. No test uses an existing user repository.

AI fixtures use fake values in the temporary configuration, uniquely named temporary environment variables, and in-memory policy requests. They do not use the system keychain or send AI requests. Integration remotes are local bare repositories; no network service is needed after package restore.

The tests do not start SourceGit's desktop lifetime, repository watchers, or launcher services. Headless checks do not replace native window, clipboard, IME, drag/drop, credential helper, or external-tool validation. Successful NativeAOT publishing is also a separate packaging check.

## CI

The `Tests` workflow runs this project on Linux, Windows, and macOS and uploads the TRX report and migration screenshots. Its environment disables Avalonia, .NET CLI, and test-platform telemetry using their documented opt-outs. Local execution on one operating system does not establish that the other matrix jobs have passed.
