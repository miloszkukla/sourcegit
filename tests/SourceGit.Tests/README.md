# SourceGit tests

Run the suite from the repository root:

```sh
dotnet test tests/SourceGit.Tests/SourceGit.Tests.csproj -c Release -p:DisableAOT=true
```

The suite uses Avalonia's headless platform with the application's theme and fonts. It does not require a display server. Git must be installed and available on `PATH` and discoverable by SourceGit.

Tests use a temporary SourceGit configuration and do not read or modify the user's SourceGit settings or global Git configuration. Tests that need Git create a new repository under the test process's temporary directory, initialize its commit with a test-only identity, and remove it after the test. No Git database or setup/cleanup script is required in the checkout. If a process is interrupted before cleanup, an owned temporary directory may remain under `sourcegit-headless-tests` in the system temporary directory.

The suite exercises the custom History filters, details layout and sidebar toolbar; working-copy and stash panel folding, resizing and persisted layout; the commit-message guide; the untracked-files filter and Git refresh loading indicator; and diff-gutter coloring. The gutter rendering test checks actual pixels in combined mode, while the side-by-side test checks the live preference binding. These are focused regression tests, not comprehensive application coverage.
