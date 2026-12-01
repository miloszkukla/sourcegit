# Application test coverage and metrics

## Current scope

The complete SourceGit application suite contains **519 cases across 257 test methods and 39 fixtures**, running on xUnit v3 and Microsoft.Testing.Platform (MTP). It retains the original 12 Avalonia migration scenarios, the subsequent whole-app expansion, and the 16 recovered interaction/rendering cases. The framework migration preserves all method names, data rows, and scenario assertions.

The AvaloniaEdit submodule has its own document, undo, anchors, editing, search, highlighting, TextMate, rendering, and collection tests. Those are separate from these application metrics. SourceGit's tests exercise its own use of the editor without duplicating that internal suite.

The work follows the downloaded `dotnet-test-migration`, `dotnet-test`, and `dotnet` plugin guidance from [dotnet/skills at 9eaf7c5](https://github.com/dotnet/skills/tree/9eaf7c5a06c28df63e70268ea9c9363c20a7ca04/plugins), checked against the actual xUnit, Avalonia, MTP, and Coverlet versions used here.

## Test composition

Each case has exactly one `Category` trait. Headless cases are counted separately even when they also use a local Git repository.

| Kind | Cases | Share of suite |
| --- | ---: | ---: |
| Unit/component | 351 | 67.6% |
| Git integration | 98 | 18.9% |
| Avalonia headless | 70 | 13.5% |
| **Total** | **519** | **100.0%** |

Unit/component includes some isolated temporary-file checks. The eight Git fixtures contribute 95 integration cases, and `ChatToolsTests` contributes three more. Headless coverage includes the original migration fixture, control fixtures, commit-graph tests, and five UI-dependent view-model cases.

## Measured whole-suite coverage

A complete, unfiltered Release run on **2026-12-01** passed **519 / 519 cases**, with zero failures or skips, while collecting coverage of the production `SourceGit.dll` assembly. Environment: Debian 13, Linux x64; .NET SDK 10.0.404 / runtime 10.0.15; xUnit 3.2.2; MTP 2.5.3; Coverlet 10.1.1.

| Metric | Covered | Total coverable | Coverage |
| --- | ---: | ---: | ---: |
| Lines | 10,164 | 63,133 | **16.10%** |
| Branches | 3,378 | 16,647 | **20.29%** |

Percentages are calculated from the report's integer counts and rounded to two decimals. Coverlet's terminal table truncates line coverage to 16.09%; the covered/total counts are identical.

These metrics include contributions from **all 519 tests**, not just the original 12 migration cases. The report contains one production module and source mappings for 507 C# documents and 172 XAML documents. Test/framework/dependency assemblies are excluded from the denominator. The number of test cases is not a completeness score: many parameterized cases exercise the same method, and substantial application startup, UI lifetime, platform, and workflow code remains uncovered.

### Instrumentation scope

[SourceGit.Tests/testconfig.json](SourceGit.Tests/testconfig.json) defines the CI collector settings:

- Include the entire `SourceGit` production assembly, with no test-case or fixture filter.
- Respect explicit coverage opt-outs and `GeneratedCodeAttribute`.
- Retain automatic properties and authored lambda/closure code. Do not blanket-exclude `CompilerGeneratedAttribute`.
- Do not discard an entire assembly because a source document is missing.
- Include compiled XAML source mappings as well as C# and code-behind.

Avalonia's Release compact XAML helper names can contain control characters that Cobertura XML cannot serialize. The test project's application reference sets `AvaloniaXamlIlCompactHelperNames=false`, using readable names for this test build. This allows markup to remain in the measured scope. The application build/publish workflow retains its normal Release settings.

### Collection and report validation

The normal CI command is documented in [README.md](README.md). It uses the native .NET 10 MTP runner, `Microsoft.Testing.Extensions.TrxReport` 2.5.3, and `coverlet.MTP` 10.1.1. Each OS job writes a Cobertura report, TRX report, Markdown coverage summary, and rendered frames; the job summary displays the actual executed count and line/branch totals. Both CI and release packaging depend on the complete reusable test workflow succeeding.

This execution host blocks named-pipe creation used by the SDK test coordinator and controller-based reporting/coverage extensions. Local validation therefore used the supported **direct MTP test executable**, xUnit's native XML/TRX report options, and **coverlet.console 10.1.1** around that full run. The standalone collector uses the same include, attribute, automatic-property, and missing-source settings as CI. It did not rebuild the target while instrumentation was active.

With the pinned console collector installed, an equivalent standalone collection command after building the test project is:

```sh
coverlet tests/SourceGit.Tests/bin/Release/net10.0/SourceGit.Tests.dll \
  --target dotnet \
  --targetargs "tests/SourceGit.Tests/bin/Release/net10.0/SourceGit.Tests.dll --report-xunit --report-xunit-filename sourcegit.xml --report-xunit-trx --report-xunit-trx-filename sourcegit.trx --results-directory TestResults" \
  --include "[SourceGit]*" \
  --format cobertura \
  --exclude-by-attribute ExcludeFromCodeCoverageAttribute GeneratedCodeAttribute \
  --exclude-assemblies-without-sources None \
  --output TestResults/coverage.cobertura.xml
```

Validation evidence:

| Check | Result |
| --- | --- |
| Fresh NUnit baseline before conversion | 519 passed; 257 methods; 39 fixtures |
| Nonincremental Release test-project build | Passed with zero warnings and errors |
| Direct xUnit/MTP full-suite execution | 519 passed, zero failed/skipped |
| Full-suite execution with instrumentation | 519 passed; valid Cobertura and JSON coverage reports produced |
| Fresh discovery and result reconciliation | All 519 identities match after report string unescaping; per-method case counts match the NUnit baseline exactly |
| Category traits | Exactly 351 Unit, 98 Integration, and 70 Headless cases; no overlap |
| TRX and screenshots | 519 results and all four PNG attachments retained |
| Instrumentation cleanup | Application DLL and PDB hashes restored exactly after collection |
| CI summary script | Executed the exact workflow PowerShell against the final TRX/Cobertura files; reported 519 / 519 and the counts above |
| Formatting and patch integrity | Changed C# whitespace verification and `git diff --check` passed |

The native SDK-coordinated CI run and Windows/macOS matrix were not executed here. The earlier NativeAOT publishing restriction remains separate from this test-runner migration. No arbitrary coverage threshold or ignored empty-test exit code is introduced.

The original 12-case and subsequent 503/519-case NUnit notes are historical snapshots. They did not collect numerical line or branch coverage; this page is the current full-suite metric baseline.

## Behavior coverage by area

Each fixture below has direct assertions on public behavior. Parameterized cases exercise distinct validation rules, state transitions, or boundary values; the number of cases is not a completeness score.

### Models, parsing, and generated output

| Fixture | Behavior protected |
| --- | --- |
| `RefNameTests` | Git reference-name rules, invalid characters/components, and the branch-only `HEAD` reservation. |
| `RemoteTests` | Remote URL forms, SSH identity/port interpretation, visit URLs, host-specific pull-request routes, and escaping. |
| `GitMetadataTests` | Commit parents/decorators, current-head and merged state, friendly names, rename/copy paths, users, and natural sorting. |
| `LfsObjectTests`, `SafeDirectoriesTests` | LFS pointer parsing and rejection; safe-directory normalization, wildcard and path-boundary behavior. |
| `TemplateEngineTests`, `IssueTrackerTests` | Template tokens, slices, escaping and regex transforms; exact issue-match offsets, ordering, and overlap handling. |
| `DiffOptionTests` | Staged/unstaged/amend/revision/root comparisons, SHA-1/SHA-256 empty-tree selection, renamed/deleted files, reversal, and file-history bases. |
| `PatchGeneratorTests` | Complete patch text and raw bytes, file modes, missing final newlines, partial selections, side/reverse choices, multiple hunks, and coordinate adjustments for omitted changes. |
| `TextInlineChangeTests` | Empty/equal, word/Unicode, and merge-gap partitions for inline change ranges. |
| `CommitGraphTests` | Merge/head dot classification, row and parent-lane placement, current/selected ancestry highlighting, first-parent path and highlight rules. |
| `InteractiveRebaseTests` | Every todo action code and order; last completed commit selection, abbreviated/SHA-256 hashes, exact messages, and no-op malformed/unmatched input. |
| `BinaryFileTests` | Buffer refills in both directions, 8192-byte request limit, EOF/empty/missing reads, and disposal/file ownership. |
| `RepositoryStateTests` | History filter modes and path boundaries, history arguments, recent-message order/capacity, public save/load, and custom-action ordering. |
| `StatisticsTests` | Fixed-date author/day aggregation, labels, empty samples, display-scale boundaries, and calendar transitions. |
| `ConverterTests` | Public date serialization, file-size/SHA/title/badge formatting, and escaping boundaries. |

### Git integration in disposable repositories

| Fixture | Behavior protected |
| --- | --- |
| `GitCommandTests` | Command success/failure, logs and notifications, start failures, unborn/nonrepository queries, repository path resolution, bare repositories, and configuration values. |
| `GitWorkingTreeTests` | Exact index/worktree state tuples, pathspec staging/reset, selected/all discard categories, move/remove, force-overwrite, and assume-unchanged state. |
| `GitCommitAndRefsTests` | Commit messages/signoff, amend and author selection, empty commits, amend index bases, branch lifecycle, force deletion, detached HEAD, and annotated/lightweight tags. |
| `GitHistoryTests` | Commit order/parents/authors/decorators, timestamp boundaries, search modes, unmerged branches, renamed-file history, revision/blob lookups, exact stored bytes, and blame groups. |
| `GitStashTests` | Push/apply with index options, untracked and staged-only choices, selected paths, keep-index, pop/drop/clear, branch restoration, and no-change behavior. |
| `GitDiffAndPatchTests` | Text bytes and line numbers, whitespace/CR flags, missing final newline, binary/LFS-pointer/gitlink results, new/deleted/untracked files, tracked/revision patch application, and patch failures. |
| `GitConflictAndHistoryEditingTests` | Conflict classification, ours/theirs before staging, binary conflicts, fast-forward and no-commit merge, cherry-pick/revert, ancestry/patch equivalence, auto-stash rebase, and interactive-rebase messages. |
| `GitRemotesAndWorktreesTests` | Local remote metadata, fetch/push tracking and tags, stale force-with-lease rejection, merge/rebase pull, clone into a spaced path, and worktree add/lock/remove/bare/detached behavior. |

Raw Git seeds repository state and checks independent outcomes such as exact file/index contents, commit identities, reference targets, and clean/dirty status. Remotes use only local file transport. These fixtures do not test hosted-service authentication or network failure behavior.

### View models and headless controls

| Fixture | Behavior protected |
| --- | --- |
| `TreeStateTests` | Independent change/branch/tag/submodule tree implementations, folders, filtering, sorting, expansion, and selection invariants. |
| `DiffNavigationTests` | Split-side padding, selection-to-combined coordinates, hunk boundaries, context identity, block/caret navigation, and navigation after applying a chunk. |
| `RepositoryOrganizationTests` | Repository normalization/reuse/move, group sorting/removal, workspace activation/reordering/deletion, and welcome-page filtering/expansion. |
| `WorkflowTests` | Conventional commit validation/composition/prefill, remote form validation and conditional SSH keys, push-URL validation, custom-action filtering/sorting, and launcher-page dirty/popup state. |
| `MergeConflictEditorTests` | Standard conflict parsing, four resolution orders, undo, invalid/repeated operations, unresolved-save refusal, and binary/missing files. The diff3 limitation below is separate. |
| `ChangeCollectionControlTests` | Real tree/grid/list mode selection, displayed items, collapsed-state refresh, empty input, and tree keyboard navigation. |
| `CommitMessageControlTests` | Subject-length guide boundaries, trailer suggestions/replacement/caret and key behavior, and built-in commit editor save/cancel callbacks. |
| `NavigationControlTests` | Go-to-line preview/clamping/invalid input, Enter/Escape/focus behavior, and split/combined diff line mapping across context replacement. |
| `InputInteractionTests` | Headless clipboard paste with whitespace normalization and Unicode, typed repository drag-over acceptance/rejection, multiselection Enter/Space/Ctrl+Space bubbling, and focused Save activation with Space. |
| `ApplicationRenderingControlTests` | Light/dark Welcome rendering, localized resources and embedded font glyphs, confirmation labels/caption controls, real diff text/visual lines, and split-diff wheel/shared-offset synchronization. |

### AI configuration and local tools

| Fixture | Behavior protected |
| --- | --- |
| `ServiceTests` | Manual/discovered model-cache transitions and serialization that excludes cached credentials/results. |
| `ApiKeyTests` | Environment lookup at read time, literal plain-text behavior, single-service update/removal, persistence, and unaffected unrelated entries using fake values only. |
| `ExtraHeadersPolicyTests` | Exact header tuples after trimming/validation, values containing colons, existing headers, and exactly-once synchronous/asynchronous pipeline continuation. |
| `ChatToolsTests` | Malformed/missing/wrong-type/unsupported tool calls, call identity, selected staged diffs, renames, and an empty tool response after a failed local Git read. |

## Known diff3 result-preview defect

A separate diagnostic reproduction found a pre-existing issue in `MergeConflictEditor.RefreshDisplayData`. For this input:

```csharp
var input = """
    prefix
    <<<<<<< HEAD
    ours
    ||||||| base
    base
    =======
    theirs
    >>>>>>> branch
    suffix
    """;
```

Constructing the editor and selecting `UseOurs` should display `prefix`, `ours`, `suffix`. The actual nonpadding `ResultLines` contain only `prefix`, `ours`. The suffix is also absent from the unresolved result preview, although it remains present in `OursLines`.

The parser removes the diff3 base section from display arrays, while refresh advances through them using original-file conflict indices. This implementation is identical before and after the Avalonia 12 migration. The separate save routine reconstructs content from `_originalContent`; the reproduction establishes a display defect, not saved-file corruption.

The test-generation scope leaves production fixes separate. No passing test encodes the missing suffix as correct, and no skipped test hides this gap. Correct diff3 preview behavior needs a production fix and a regression test together.

## Remaining boundaries

- Native window decorations, system clipboard, IME, drag/drop, OS dialogs, credential/keychain integration, and external editors/tools need platform-level validation.
- AI response streaming, remote authentication/network errors, LFS transport, and update services need controlled service seams or dedicated integration environments. Current AI tests never send an API request.
- Full launcher startup, repository watcher/timer lifecycles, background refresh races, and successful merge-editor save/stage callbacks need a managed application-lifetime fixture. The command layer and direct view-model behavior are covered independently.
- The tests cover tracked/revision patch export and untracked diff parsing. Untracked-file patch export is not included in the passing regression coverage.
- Headless execution and managed test builds do not validate NativeAOT publishing. A Linux run also does not establish that Windows/macOS CI has passed.

See [README.md](README.md) for run commands, isolation, retained migration coverage, and CI artifacts.
