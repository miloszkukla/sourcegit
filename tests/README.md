# Migration regression tests

Run the app integration suite with .NET 10 and Git installed:

```sh
dotnet test tests/SourceGit.Tests/SourceGit.Tests.csproj -c Release -p:DisableAOT=true
```

The test project remains outside the application's packaging solution. `DisableAOT=true` applies to the app reference as well as the tests, keeping test compilation separate from the native release publishing configuration.

The suite uses NUnit 4 and Avalonia's headless platform with the real SourceGit application resources, compiled XAML, fonts, and Skia renderer. It exercises:

- Both window templates, including overlay popup placement and rendered content.
- Confirmation dialog choices using pointer input.
- Enter/Space actions in `ListBoxEx`, plus arrow navigation and Shift selection.
- The real create-branch form's compiled binding, validation errors, recovery, and whitespace normalization.
- Revision editor rendering and read-only input behavior with the SourceGit AvaloniaEdit fork.
- The combined diff editor's two-way scroll binding, including replacing its data context.
- Branch descriptions loaded from a temporary Git repository in both platform-popup and overlay-popup hosts.

Configuration, cache, and test repository files are created in a unique temporary directory and removed after the suite. Tests do not start SourceGit's desktop lifetime or launcher services. Four rendered PNGs are attached to the test results and saved under the test output's `MigrationScreenshots` directory for inspection.

These are SourceGit integration tests. They complement the AvaloniaEdit submodule's existing document, editing, search, and highlighting tests. Headless checks do not replace interactive checks of native window decorations, system clipboard integration, IME input, or platform drag-and-drop.

The `Tests` workflow runs this suite on Linux, Windows, and macOS, with build and test telemetry disabled through the documented environment opt-outs.
