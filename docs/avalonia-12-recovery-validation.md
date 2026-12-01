# Avalonia 12 recovered regression coverage

This document records the recovery validation before the xUnit v3 /
Microsoft.Testing.Platform migration. Its NUnit results remain historical
evidence. See [the current test instructions](../tests/README.md) and
[whole-suite coverage metrics](../tests/coverage.md) for the current runner and
measured coverage from all application tests.

This follow-up was validated on 2026-12-01 against the migration and whole-app
test baseline at `ab3767a9cdabb0a57a00b891192f5b784de440d0`.

The supplied partial recovery contains historical xUnit test sources, workflow
snapshots, and migration notes. It does not contain the lost application's full
production changes. All nine entries in its `SHA256SUMS` matched the extracted
files. The supplied archive's SHA256 is
`4a16f54a4777c57ef5932ac09d561a7ce45a061183c2bf53d576be1ddef0b93a`.

The recovered assertions were compared with the current NUnit suite before
adding cases. Existing arrow navigation, mouse save/cancel, confirmation
choices, and combined scroll-binding assertions already covered their respective
contracts. The additions retain NUnit and the current application/headless
harness, with no new package or framework dependency.

## Guidance used

The requested [dotnet-test](https://github.com/dotnet/skills/tree/main/plugins/dotnet-test)
and [dotnet](https://github.com/dotnet/skills/tree/main/plugins/dotnet) instructions
were downloaded and read from dotnet/skills commit
`9eaf7c5a06c28df63e70268ea9c9363c20a7ca04`, whose main-branch identity was checked
again for this follow-up. The work applied the test research/plan/implementation
workflow, .NET project/runner guidance, and per-method gap/assertion review.

The requested [Avalonia development plugin](https://github.com/wieslawsoltes/development-plugin-for-avalonia)
was available at `95cccf7118f42d9e7fbd479ccedeb3b012f4d421`. Its migration and
headless-testing guidance was checked against the actual Avalonia 12.2.0 APIs
and [official NUnit headless documentation](https://docs.avaloniaui.net/docs/testing/headless-nunit).

## Added cases

The follow-up adds **nine test methods / 16 cases** in two fixtures:

- [InputInteractionTests.cs](../tests/SourceGit.Tests/Controls/InputInteractionTests.cs)
- [ApplicationRenderingControlTests.cs](../tests/SourceGit.Tests/Controls/ApplicationRenderingControlTests.cs)

| Requirement | Evidence |
| --- | --- |
| Copy and paste through the headless clipboard; normalize spaces and tabs while preserving Unicode | `BranchName_PasteNormalizesWhitespaceAndPreservesUnicode` compares the original clipboard payload and the exact normalized control text. |
| Typed repository drag-over accepts Move; an identical plain-text value is rejected with None | `Welcome_DragOverDistinguishesRepositoryPayloadFromPlainText` has `RepositoryPayload` and `OrdinaryTextPayload` cases and checks the handled DragOver event. |
| Two selected items survive Enter, Space, and Ctrl+Space while the parent receives the key | `ListBox_ActionKeysPreserveMultipleSelectionAndBubble` has three explicitly named cases, exact selection membership, and exactly one parent key event. |
| A focused Save button responds to Space after editing a commit message | `CommitMessageEditor_FocusedSaveButtonSavesOnSpace` verifies the exact saved message, one callback, and window closure. |
| Welcome loads and renders under Light and Dark with resources and embedded fonts | `Welcome_Theme_RendersLocalizedSearchAndEmbeddedFonts` verifies the actual content brush/search background, localized placeholder, Inter and JetBrains Mono NL family names, and a nonzero printable glyph in each. |
| Confirmation labels use localized resources and contain the expected caption control | `Confirmation_ButtonMode_RendersLocalizedLabelsAndCaptionButtons` covers YesNo and OkCancel, with exactly one close-only caption control. |
| Combined and split diff presenters load the correct text and valid visual lines | `TextDiffView_Layout_RendersExactDocumentsAndVisualLines` compares complete LF-terminated documents, including old/new version text, in both modes. |
| Mouse-wheel input updates combined diff scroll state | `CombinedDiff_MouseWheel_UpdatesContextOffset` verifies a positive shared offset matching the editor after actual wheel input. |
| Either split editor drives both panes, and a shared offset moves both panes | `SplitDiff_MouseWheelFromEitherSide_SynchronizesEditorsAndSharedOffset` covers old/new wheel origins, then checks both panes at an explicitly assigned shared Y offset of 240. |

The fixtures are nonparallelizable and use the real application resources with
Skia/HarfBuzz rendering. Windows and captured frames are closed/disposed;
Welcome's theme, status-check flag, and scoped repository preferences are
restored. Clipboard and drag state are cleaned up. The tests do not start a
desktop application lifetime or operate on a user's repositories.

Per-method review found no remaining behavioral/assertion defect. The drag test
name was clarified because Welcome also intentionally accepts file drops; its
two cases specifically distinguish repository payloads from ordinary text.
The review was static mutation reasoning, not an executed mutation campaign.

## Packaging gate

Both [CI](../.github/workflows/ci.yml) and
[Release](../.github/workflows/release.yml) now call the existing reusable
[test workflow](../.github/workflows/test.yml), and each package job requires:

```yaml
needs: [build, tests, version]
```

Build, tests, and version preparation can run in parallel. Packaging waits for
all of them to succeed, including the complete Linux/Windows/macOS test matrix.
Release creation/upload remains downstream of packaging. There is no
job-level failure bypass. This follows GitHub's documented
[`needs` failure propagation](https://docs.github.com/en/actions/reference/workflows-and-actions/workflow-syntax#jobsjob_idneeds).

The test workflow retains `workflow_call` and `workflow_dispatch`. Its duplicate
develop push/PR triggers were removed because CI now invokes it for those same
events. This avoids running the matrix twice per event while preserving manual
test-only runs. The current two callers of `package.yml` both have the gate.

The existing [build workflow](../.github/workflows/build.yml) publish command now
includes `-p:TrimmerSingleWarn=false` so a completed CI publish reports individual
dependency diagnostics. Its production Native AOT settings are retained.

The workflow graph was parsed and reviewed, but **no hosted Actions run was
executed** during this follow-up. The migration branch's existing push filters
do not automatically start CI. No previous run on that branch/current baseline
was available to rerun, and authenticated workflow dispatch was unavailable in
this session.

## Fresh validation

Environment: Debian 13, Linux x64; .NET SDK 10.0.404 / runtime 10.0.15.

| Check | Result |
| --- | --- |
| Targeted run of the two new fixtures | 16 passed, 0 failed, 0 skipped; TRX parsed successfully. |
| Nonincremental Release solution build with normal AOT settings | Passed, 0 warnings, 0 errors. |
| Nonincremental Release test-project build with `DisableAOT=true` | Passed, 0 warnings, 0 errors, including the final reviewed test names. |
| Full Release NUnit suite | **519 passed, 0 failed, 0 skipped.** |
| CI-equivalent project discovery and final TRX reconciliation | All 519 identities match; all 503 baseline cases are retained and exactly 16 new cases are present. |
| Changed C# files: `dotnet format whitespace --folder --verify-no-changes` | Passed. |
| Workflow dependency review | Both package callers require the reusable three-OS test job; no failure override or duplicate test event trigger. |
| Fresh Linux x64 Native AOT publish | Blocked before AOT analysis by MSB4216/MSB4027; current IL3050 warning count remains unverified. |

The test entry point is the same SDK-style project. Current commands use
Microsoft.Testing.Platform; the validation table above records its earlier
NUnit/VSTest run:

```sh
dotnet build SourceGit.slnx -c Release --no-incremental
dotnet build tests/SourceGit.Tests/SourceGit.Tests.csproj -c Release --no-incremental -p:DisableAOT=true
dotnet test --project tests/SourceGit.Tests/SourceGit.Tests.csproj -c Release -p:DisableAOT=true --report-trx --report-trx-filename sourcegit.trx --results-directory TestResults
dotnet test --project tests/SourceGit.Tests/SourceGit.Tests.csproj -c Release -p:DisableAOT=true --list-tests
```

Local commands additionally used `-m:1 --disable-build-servers
-p:UseSharedCompilation=false` because of this host's IPC restrictions. They set
`AVALONIA_TELEMETRY_OPTOUT=1`, `DOTNET_CLI_TELEMETRY_OPTOUT=1`, and
`TESTINGPLATFORM_TELEMETRY_OPTOUT=1`. Reports were written outside the checkout.
That historical run did not collect numerical code coverage. The current
coverage report is linked above.

## DataGrid Native AOT warning investigation

### New publish outcome

A fresh ordinary publish used a new output directory and this command shape:

```sh
dotnet publish src/SourceGit.csproj -c Release -r linux-x64 -o publish-native-linux-x64 -p:TrimmerSingleWarn=false
```

`DisableAOT` was not enabled. Dependencies restored and the managed application
compiled, but the command exited 1 at ILLink's required isolated
`ComputeManagedAssemblies` task:

- `MSB4216`: MSBuild could not create or connect to its NET/x64 task host.
- `MSB4027`: the failed task then produced invalid output because its
  `MetadataLoadContext` had been disposed.

No `IL3050` diagnostic or completed native compilation result was reached.
Consequently, **the current build has not reproduced or cleared the historical
three warnings, and Native AOT output remains unvalidated**. The recovery
notes' successful publish used a local task-registration override; that
historical result was not reused as current evidence, and no SDK/package/task
registration override was applied in this follow-up.

### Current source assessment of the three historical sites

The installed DataGrid 12.1.2 package and its source tag both identify commit
`1e12211eb0c52a09e314ca57a344147c37d0a26c`.

| Historical warning site | Current dependency source and relevant conditions |
| --- | --- |
| `DataGrid.GenerateColumn` constructs a reflection-based `Binding` | [DataGridColumns.cs](https://github.com/AvaloniaUI/Avalonia.Controls.DataGrid/blob/1e12211eb0c52a09e314ca57a344147c37d0a26c/src/Avalonia.Controls.DataGrid/DataGridColumns.cs), line 1780. Column auto-generation reaches this path. |
| `TypeHelper.GetPropertyOrIndexer` constructs `IList<T>` dynamically | [ReflectionHelper.cs](https://github.com/AvaloniaUI/Avalonia.Controls.DataGrid/blob/1e12211eb0c52a09e314ca57a344147c37d0a26c/src/Avalonia.Controls.DataGrid/Utils/ReflectionHelper.cs), line 404. Requires the fallback for a bracketed indexer path with a discoverable element type. |
| The same helper constructs `IReadOnlyList<T>` dynamically | The same dependency file, line 409, in that indexer fallback. |

Current [HistoriesCommitList](../src/Views/Histories.axaml.cs) explicitly disables
automatic column generation and user sorting, is read-only, and disables
DataGrid clipboard copying. Its [five template columns](../src/Views/Histories.axaml)
use model-typed compiled templates without sort/indexer paths. The application
does not configure DataGrid sort/group descriptors. Ordinary property segments
and empty paths return before the helper's dynamic generic construction.

These observations support the recovered configuration-based explanation for
avoiding the three runtime paths. The selection-batching helper's constant-name
reflection on `NoSelectionChangeCount` is a separate operation and does not call
those indexer/generic-construction paths.

This is **source-level inference**, not evidence that a published native history
grid executes successfully. Reassess the reasoning if auto-generated or bound
columns, editing, grouping, or sort/indexer paths are introduced. Microsoft
describes [IL3050](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/warnings/il3050)
as a possible runtime dynamic-code requirement; a completed fresh publish and
native application checks are still required.

## Remaining validation boundaries

Headless clipboard and drag tests protect managed Avalonia interaction paths;
they do not exercise native OS clipboard integration or external OS drag/drop.
The rendering assertions are smoke checks, not pixel baselines. Windows/macOS
headless execution, native window-manager behavior, and a populated history
grid in the Native AOT executable remain to be checked on suitable runners or
desktops. The existing CI native publish path can supply fresh warning evidence
when run through an authenticated, enabled Actions workflow.
