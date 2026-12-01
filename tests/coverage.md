# Application test coverage and metrics

## Current scope

The complete SourceGit application suite contains **551 cases across 273 test methods and 41 fixtures**, running on xUnit v3 and Microsoft.Testing.Platform (MTP). It retains the original 12 Avalonia migration scenarios, the subsequent whole-app expansion, and the 16 recovered interaction/rendering cases. The later test-review fixes strengthen existing assertions and add 20 cases across 12 new methods. Merging current `develop` replaces four obsolete `Change.Set` cases with five Git path-parsing cases and adds eleven pinned-branch cases.

The AvaloniaEdit submodule has its own document, undo, anchors, editing, search, highlighting, TextMate, rendering, and collection tests. Those are separate from these application metrics. SourceGit's tests exercise its own use of the editor without duplicating that internal suite.

The work follows the downloaded `dotnet-test-migration`, `dotnet-test`, and `dotnet` plugin guidance from [dotnet/skills at 9eaf7c5](https://github.com/dotnet/skills/tree/9eaf7c5a06c28df63e70268ea9c9363c20a7ca04/plugins), checked against the actual xUnit, Avalonia, MTP, and Microsoft coverage versions used here.

## Test composition

Each case has exactly one `Category` trait. Headless cases are counted separately even when they also use a local Git repository. Shares are rounded independently.

| Kind | Cases | Share of suite |
| --- | ---: | ---: |
| Unit/component | 360 | 65.3% |
| Git integration | 115 | 20.9% |
| Avalonia headless | 76 | 13.8% |
| **Total** | **551** | **100.0%** |

Unit/component includes some isolated temporary-file checks. The nine Git fixtures contribute 112 integration cases, and `ChatToolsTests` contributes three more. Headless coverage includes the original migration fixture, control fixtures, commit-graph tests, and eight UI-dependent view-model cases.

## Microsoft coverage status

The active collector is **Microsoft.Testing.Extensions.CodeCoverage 18.12.0**. Its line and branch baseline is **pending a successful coverage run on a host that permits the required named pipes**. The latest unfiltered Release test run passed **551 / 551 cases**, with zero failures or skips, using direct xUnit/MTP execution without coverage. The collector validation below records the host's named-pipe restriction; no new Microsoft coverage metrics were collected for the review fixes or the `develop` merge. The historical Coverlet measurements below are not Microsoft results.

### Instrumentation scope

[SourceGit.Tests/testconfig.json](SourceGit.Tests/testconfig.json) defines the Microsoft collector settings under `codeCoverage.Configuration`. The file is copied beside the test executable and loaded automatically:

- Include the entire `SourceGit` production assembly, with no test-case or fixture filter.
- Respect explicit coverage opt-outs and `GeneratedCodeAttribute`.
- Retain automatic properties and authored lambda/closure code. Do not blanket-exclude `CompilerGeneratedAttribute`.
- Replace the collector's default filter lists with explicit settings using `mergeDefaults=false`.
- Do not discard an entire assembly because a source document is missing.
- Keep compiled XAML source mappings in scope alongside C# and code-behind.

The test project's application reference retains `AvaloniaXamlIlCompactHelperNames=false`. Readable helper names resolved a Cobertura serialization problem with Avalonia's compact Release names during the earlier Coverlet run; the Microsoft report still needs validation. The application build/publish workflow retains its normal Release settings.

### Collection and validation

The normal CI command is documented in [README.md](README.md). It uses the native .NET 10 MTP runner, `Microsoft.Testing.Extensions.TrxReport` 2.5.3, and `Microsoft.Testing.Extensions.CodeCoverage` 18.12.0. Each OS job is configured to write `TestResults/coverage.cobertura.xml`, a TRX report, a Markdown coverage summary, and rendered frames. The job summary derives the executed count and line/branch totals from the actual reports. Both CI and release packaging depend on the complete reusable test workflow succeeding.

Collector-switch validation on **2026-12-01**, before the later review fixes, used Debian 13, Linux x64; .NET SDK 10.0.404 / runtime 10.0.15; xUnit 3.2.2; MTP 2.5.3. No application code, test scenarios, or test data rows were changed for that collector switch.

| Check | Result |
| --- | --- |
| Release test-project build | Passed with zero warnings and errors |
| Direct xUnit/MTP full-suite execution without coverage | 519 passed, zero failed/skipped |
| Category traits | Exactly 351 Unit, 98 Integration, and 70 Headless cases; no overlap |
| TRX and screenshots | 519 results and all four PNG attachments retained |
| Coverage configuration | Generated test configuration matches the source file; MTP diagnostics confirm it was loaded |
| SDK-coordinated execution and direct MTP coverage | Blocked before tests by named-pipe creation: `SocketException (13): Permission denied` |
| Standalone `dotnet-coverage` 18.12.0 | Also unable to open the required pipe; no Microsoft coverage report produced |

The Windows/macOS matrix and hosted CI workflow were not run here. Successful Microsoft collection, compiled-XAML report serialization, and the resulting summary remain to be verified on a supported host. No coverage percentage or coverage threshold is inferred from the passing test count, and no empty-test exit code is ignored. NativeAOT publishing remains a separate validation task.

## Review-fix validation

The review fixes were validated on the same Linux/.NET environment on **2026-12-01**. The final non-incremental Release build completed with zero warnings and errors. The affected fixtures passed 160 cases before the additional binary-export regression; the final diff/patch fixture passed all 18 cases. The final unfiltered application run passed **539 cases, zero failed, zero skipped**. Both xUnit XML and TRX reports parsed successfully, and the TRX retained all four screenshot attachments. Report reconciliation confirmed 356 Unit, 110 Integration, and 73 Headless cases, with exactly one category per case.

Before their production fixes, five new amend-mode cases failed exact parent-tree comparisons, the corrected root-parent metadata assertion exposed the new-mode/parent-mode mismatch, and both text and empty untracked-file exports failed their success assertions. A separate binary-export regression then demonstrated that an ordinary binary diff summary could not recreate the file. The passing suite now protects parent modes for deleted, renamed, and mode-only changes; multi-file untracked export; empty and binary additions; and failure after an earlier valid patch. Binary export checks apply the patch and compare the resulting bytes.

The strengthened UI/model tests also check requested view types, automatic reparenting before a second move, nonfirst completion acceptance, omitted-line navigation, independent flags/sort preferences, frequency ordering, and existing-lane graph connectors. Git tests now distinguish no-force checkout refusal, divergent fast-forward-only refusal, and pop restoration of distinct staged and unstaged snapshots. Native platform behavior, NativeAOT publishing, and Microsoft coverage collection remain separate checks.

## Develop merge validation

On **2026-12-01**, fork `develop` was refreshed to `db7c55832fc4fb4d1a07f803ccaa55fc21a36eb1`, matching `sourcegit-org/sourcegit` at verification, and merged into the migration branch. The amendment-query conflict was resolved by retaining both upstream's NUL-separated paths and the migration's parent-mode/parent-blob pairing. The upstream Unset Upstream action and the Avalonia popup-ownership fix both remain intact.

| Check | Result |
| --- | --- |
| Non-incremental Release solution build with normal application settings | Passed, zero warnings and errors |
| Non-incremental Release test-project build with `DisableAOT=true` | Passed, zero warnings and errors |
| Affected Git/model and pinned-branch fixtures | 139 passed, zero failed/skipped |
| Unfiltered direct xUnit/MTP application suite | 551 passed, zero failed/skipped |
| Discovery and report reconciliation | 551 discovered/executed cases; matching counts for all 273 methods across 41 fixtures; all 16 new case display names match |
| Category traits | Exactly 360 Unit, 115 Integration, and 76 Headless cases; no overlap |
| Report artifacts | xUnit XML and TRX parsed; all four TRX screenshot attachments exist as PNG files |
| SDK-coordinated execution | Blocked before tests by named-pipe creation: `SocketException (13): Permission denied` |

`GitPathParsingTests` checks exact ordered modified/renamed/copied path and state tuples from real Git output. It writes Git tree/blob objects directly, so quotes and control characters are tested without requiring unsupported Windows filenames on disk. `RepositoryBranchStateTests` checks both persisted and in-memory pins through public filtering, sorting, toggling, and refresh behavior. Empty or failed queries retain pins; a nonempty authoritative refresh removes only missing branches and preserves existing pins hidden by a filter. The new tests use no private reflection and start no repository watchers or timers.

Validation used Debian 13, Linux x64; .NET SDK 10.0.404 / runtime 10.0.15; xUnit 3.2.2 and MTP 2.5.3. AvaloniaEdit's dependency libraries were built, but its separate internal test suite was not run. Hosted CI, Windows/macOS execution, Microsoft coverage collection, and NativeAOT publishing remain separate validation steps.

## Historical Coverlet baseline

The previous collector run, recorded in [commit 4f363166](https://github.com/miloszkukla/sourcegit/blob/4f36316648e739ab30c2cac83dd7a9c6a2538ee6/tests/coverage.md), used **Coverlet 10.1.1** on **2026-12-01**. Its complete, unfiltered Release run passed **519 / 519 cases**, with zero failures or skips, while collecting coverage of the production `SourceGit.dll` assembly through the standalone collector and direct MTP executable. Environment: Debian 13, Linux x64; .NET SDK 10.0.404 / runtime 10.0.15; xUnit 3.2.2; MTP 2.5.3.

| Metric | Covered | Total coverable | Historical Coverlet coverage |
| --- | ---: | ---: | ---: |
| Lines | 10,164 | 63,133 | **16.10%** |
| Branches | 3,378 | 16,647 | **20.29%** |

Percentages are calculated from the report's integer counts and rounded to two decimals. Coverlet's terminal table truncated line coverage to 16.09%; the covered/total counts were identical. The report contained one production module and source mappings for 507 C# documents and 172 XAML documents, excluding test/framework/dependency assemblies.

These historical metrics included contributions from **all 519 tests**, not just the original 12 migration cases. The earlier framework-migration validation also reconciled all 519 case identities and per-method counts with the NUnit baseline, retained all four screenshot attachments, and verified the report summary and instrumentation cleanup. The linked snapshot records that evidence.

The Microsoft settings preserve the intended production-code scope, but different instrumentation and counting rules can still change the totals. A new Microsoft report must establish its own baseline. The number of test cases is not a completeness score: many parameterized cases exercise the same method, and substantial application startup, UI lifetime, platform, and workflow code remains uncovered.

The original 12-case and subsequent 503/519-case NUnit notes are historical snapshots that did not collect numerical line or branch coverage.

## Behavior coverage by area

Each fixture below has direct assertions on public behavior. Parameterized cases exercise distinct validation rules, state transitions, or boundary values; the number of cases is not a completeness score.

### Models, parsing, and generated output

| Fixture | Behavior protected |
| --- | --- |
| `RefNameTests` | Git reference-name rules, invalid characters/components, and the branch-only `HEAD` reservation. |
| `RemoteTests` | Remote URL forms, SSH identity/port interpretation, visit URLs, host-specific pull-request routes, and escaping. |
| `GitMetadataTests` | Commit parents/decorators, current-head and merged state, friendly names, users, and natural sorting. |
| `LfsObjectTests`, `SafeDirectoriesTests` | LFS pointer parsing and rejection; safe-directory normalization, wildcard and path-boundary behavior. |
| `TemplateEngineTests`, `IssueTrackerTests` | Template tokens, slices, escaping and regex transforms; exact issue-match offsets, ordering, and overlap handling. |
| `DiffOptionTests` | Staged/unstaged/amend/revision/root comparisons, SHA-1/SHA-256 empty-tree selection, renamed/deleted files, reversal, and file-history bases. |
| `PatchGeneratorTests` | Complete patch text and raw bytes, file modes, missing final newlines, partial selections, side/reverse choices, multiple hunks, and coordinate adjustments for omitted changes. |
| `TextInlineChangeTests` | Empty/equal, word/Unicode, and merge-gap partitions for inline change ranges. |
| `CommitGraphTests` | Merge/head dot classification, row and parent-lane placement, existing-lane connector geometry/color/highlighting, current/selected ancestry highlighting, first-parent path and highlight rules. |
| `InteractiveRebaseTests` | Every todo action code and order; last completed commit selection, abbreviated/SHA-256 hashes, exact messages, and no-op malformed/unmatched input. |
| `BinaryFileTests` | Buffer refills in both directions, 8192-byte request limit, EOF/empty/missing reads, and disposal/file ownership. |
| `RepositoryStateTests` | History filter modes and path boundaries, independent history flags and arguments, recent-message order/capacity, public save/load, and custom-action ordering. |
| `StatisticsTests` | Fixed-date author/day aggregation and frequency ordering, labels, empty samples, display-scale boundaries, and calendar transitions. |
| `ConverterTests` | Public date serialization, file-size/SHA/title/badge formatting, and escaping boundaries. |

### Git integration in disposable repositories

| Fixture | Behavior protected |
| --- | --- |
| `GitCommandTests` | Command success/failure, logs and notifications, start failures, unborn/nonrepository queries, repository path resolution, bare repositories, and configuration values. |
| `GitWorkingTreeTests` | Exact index/worktree state tuples, pathspec staging/reset, selected/all discard categories, move/remove, force-overwrite, and assume-unchanged state. |
| `GitCommitAndRefsTests` | Commit messages/signoff, amend and author selection, empty commits, amend parent index/modes including executables and symlinks, branch lifecycle, force deletion, dirty checkout refusal/override, detached HEAD, and annotated/lightweight tags. |
| `GitHistoryTests` | Commit order/parents/authors/decorators, timestamp boundaries, search modes, unmerged branches, renamed-file history, revision/blob lookups, exact stored bytes, and blame groups. |
| `GitPathParsingTests` | Exact modified/renamed/copied path and state tuples from NUL-delimited output, including Unicode, spaces, literal arrows, quotes, tabs, and newlines. |
| `GitStashTests` | Push/apply with index options, untracked and staged-only choices, selected paths, keep-index, pop restoration of distinct index/worktree snapshots, drop/clear, branch restoration, and no-change behavior. |
| `GitDiffAndPatchTests` | Text bytes and line numbers, whitespace/CR flags, missing final newline, binary/LFS-pointer/gitlink results, new/deleted/untracked files, tracked/revision/mixed untracked patch application, empty/binary additions, and failures after earlier patch output. |
| `GitConflictAndHistoryEditingTests` | Conflict classification, ours/theirs before staging, binary conflicts, fast-forward success/divergent refusal and no-commit merge, cherry-pick/revert, ancestry/patch equivalence, auto-stash rebase, and interactive-rebase messages. |
| `GitRemotesAndWorktreesTests` | Local remote metadata, fetch/push tracking and tags, stale force-with-lease rejection, merge/rebase pull, clone into a spaced path, and worktree add/lock/remove/bare/detached behavior. |

Raw Git seeds repository state and checks independent outcomes such as exact file/index contents, commit identities, reference targets, and clean/dirty status. Remotes use only local file transport. These fixtures do not test hosted-service authentication or network failure behavior.

### View models and headless controls

| Fixture | Behavior protected |
| --- | --- |
| `TreeStateTests` | Independent change/branch/tag/submodule tree implementations, folders, filtering, separate local/remote sort preferences, expansion, and selection invariants. |
| `DiffNavigationTests` | Split-side padding, selection-to-combined coordinates, hunk boundaries, context identity, block/caret navigation, and navigation after applying a chunk. |
| `RepositoryOrganizationTests` | Repository normalization/reuse/automatic move and idempotence, group sorting/removal, workspace activation/reordering/deletion, and welcome-page filtering/expansion. |
| `RepositoryBranchStateTests` | Persisted pinned-branch preservation during incomplete filter/sort/toggle rebuilds and empty/failed refreshes; stale pruning only after an authoritative nonempty refresh, with filter-independent pin retention. |
| `WorkflowTests` | Conventional commit validation/composition/prefill, remote form validation and conditional SSH keys, push-URL validation, custom-action filtering/sorting, and launcher-page dirty/popup state. |
| `MergeConflictEditorTests` | Standard conflict parsing, four resolution orders, undo, invalid/repeated operations, unresolved-save refusal, and binary/missing files. The diff3 limitation below is separate. |
| `ChangeCollectionControlTests` | Real tree/grid/list mode selection, displayed items, collapsed-state refresh, empty input, and tree keyboard navigation. |
| `CommitMessageControlTests` | Subject-length guide boundaries, trailer suggestions/replacement/caret and key behavior, nonfirst suggestion acceptance with Tab/Enter, and built-in commit editor save/cancel callbacks. |
| `NavigationControlTests` | Go-to-line preview/clamping/invalid input, Enter/Escape/focus behavior, and split/combined diff mapping for present/omitted lines across context replacement. |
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
- Headless execution and managed test builds do not validate NativeAOT publishing. A Linux run also does not establish that Windows/macOS CI has passed.

See [README.md](README.md) for run commands, isolation, retained migration coverage, and CI artifacts.
