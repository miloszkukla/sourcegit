# Application test coverage and metrics

## Current scope

The complete SourceGit application suite contains **551 cases across 273 test methods and 41 fixtures**, running on xUnit v3 and Microsoft.Testing.Platform (MTP). It covers Avalonia migration behavior, application models and workflows, Git integration, and headless interactions and rendering. The behavior map below describes the assertions protected by each fixture.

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

## Microsoft coverage configuration

The active collector is **Microsoft.Testing.Extensions.CodeCoverage 18.12.0**. The [Microsoft CI measurements below](#microsoft-ci-measurements) cover the complete **539-case suite before the `develop` merge**. The current **551-case suite** passed an unfiltered Release run with zero failures or skips using direct xUnit/MTP execution without coverage; its updated coverage remains to be measured.

### Instrumentation scope

[SourceGit.Tests/testconfig.json](SourceGit.Tests/testconfig.json) defines the Microsoft collector settings under `codeCoverage.Configuration`. The file is copied beside the test executable and loaded automatically:

- Include the entire `SourceGit` production assembly, with no test-case or fixture filter.
- Respect explicit coverage opt-outs and `GeneratedCodeAttribute`.
- Retain automatic properties and authored lambda/closure code. Do not blanket-exclude `CompilerGeneratedAttribute`.
- Replace the collector's default filter lists with explicit settings using `mergeDefaults=false`.
- Do not discard an entire assembly because a source document is missing.
- Keep compiled XAML source mappings in scope alongside C# and code-behind.

The test project's application reference retains `AvaloniaXamlIlCompactHelperNames=false`. Readable helper names resolved a Cobertura serialization problem with Avalonia's compact Release names during the earlier Coverlet run. The application build/publish workflow retains its normal Release settings.

### Collection and validation

The normal CI command is documented in [README.md](README.md). It uses the native .NET 10 MTP runner, `Microsoft.Testing.Extensions.TrxReport` 2.5.3, and `Microsoft.Testing.Extensions.CodeCoverage` 18.12.0. Each OS job is configured to write `TestResults/coverage.cobertura.xml`, a TRX report, a Markdown coverage summary, and rendered frames. The job summary derives the executed count and line/branch totals from the actual reports. Both CI and release packaging depend on the complete reusable test workflow succeeding.

### Microsoft CI measurements

[CI run 46675179741](https://github.com/miloszkukla/sourcegit/actions/runs/46675179741) on **2026-12-01** tested commit [`b9613358`](https://github.com/miloszkukla/sourcegit/commit/b961335810a4afe57031acd9b7e8d5ae5770b432). Linux and Windows each ran all 539 application tests with Microsoft coverage enabled, with zero failures or skips. Both used .NET SDK 10.0.404 / runtime 10.0.15 and the collector configuration documented above.

| CI job | Passed / total | Lines covered / coverable | Line coverage | Branches covered / coverable | Branch coverage |
| --- | ---: | ---: | ---: | ---: | ---: |
| [Linux (`ubuntu-latest`)](https://github.com/miloszkukla/sourcegit/actions/runs/46675179741/job/142796021707) | 539 / 539 | 10,220 / 63,821 | **16.01%** | 3,391 / 16,568 | **20.47%** |
| [Windows (`windows-latest`)](https://github.com/miloszkukla/sourcegit/actions/runs/46675179741/job/142796008976) | 539 / 539 | 10,212 / 63,821 | **16.00%** | 3,383 / 16,568 | **20.42%** |

The uploaded [Linux report artifact](https://github.com/miloszkukla/sourcegit/actions/runs/46675179741/artifacts/15505434208) and [Windows report artifact](https://github.com/miloszkukla/sourcegit/actions/runs/46675179741/artifacts/15504869955) each contain a Cobertura report with one production module, `SourceGit`, and source mappings for **507 C# documents and 172 XAML documents**. Each TRX contains 539 passing results across 39 fixtures and four PNG attachments. The integer coverage counts agree with the GitHub Actions summaries; percentages above are calculated from those counts and rounded to two decimals. The OS reports are separate measurements and are not averaged or added together.

The tested commit precedes the `develop` merge. Its collector configuration, test project, and reusable test workflow match the current branch, but the subsequent source and test changes require a new measurement for the 551-case suite. These CI results cover all tests at the tested commit, including unit, Git integration, and headless tests.

The [macOS test job](https://github.com/miloszkukla/sourcegit/actions/runs/46675179741/job/142795898469) was cancelled without executing any steps, and no macOS coverage artifact was produced. The run's overall conclusion is failure, and [packaging was skipped](https://github.com/miloszkukla/sourcegit/actions/runs/46675179741/job/142806889042). Linux and Windows coverage is verified; the complete three-platform CI gate has not passed in this run.

## Review-fix validation

The review fixes were validated on Linux with .NET SDK 10.0.404 on **2026-12-01**. The final non-incremental Release build completed with zero warnings and errors. The affected fixtures passed 160 cases before the additional binary-export regression; the final diff/patch fixture passed all 18 cases. The final unfiltered application run passed **539 cases, zero failed, zero skipped**. Both xUnit XML and TRX reports parsed successfully, and the TRX retained all four screenshot attachments. Report reconciliation confirmed 356 Unit, 110 Integration, and 73 Headless cases, with exactly one category per case.

Before their production fixes, five new amend-mode cases failed exact parent-tree comparisons, the corrected root-parent metadata assertion exposed the new-mode/parent-mode mismatch, and both text and empty untracked-file exports failed their success assertions. A separate binary-export regression then demonstrated that an ordinary binary diff summary could not recreate the file. The passing suite now protects parent modes for deleted, renamed, and mode-only changes; multi-file untracked export; empty and binary additions; and failure after an earlier valid patch. Binary export checks apply the patch and compare the resulting bytes.

The strengthened UI/model tests also check requested view types, automatic reparenting before a second move, nonfirst completion acceptance, omitted-line navigation, independent flags/sort preferences, frequency ordering, and existing-lane graph connectors. Git tests now distinguish no-force checkout refusal, divergent fast-forward-only refusal, and pop restoration of distinct staged and unstaged snapshots.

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

`GitPathParsingTests` checks exact ordered modified/renamed/copied path and state tuples from real Git output. It writes Git tree/blob objects directly, so quotes and control characters are tested without requiring unsupported Windows filenames on disk. `RepositoryBranchStateTests` checks both persisted and in-memory pins through public filtering, sorting, toggling, and refresh behavior. Empty or failed queries retain pins; a nonempty authoritative refresh removes only missing branches and preserves existing pins hidden by a filter. The new tests use no private reflection and start no repository watchers or timers.

Validation used Debian 13, Linux x64; .NET SDK 10.0.404 / runtime 10.0.15; xUnit 3.2.2 and MTP 2.5.3. AvaloniaEdit's dependency libraries were built, but its separate internal test suite was not run.

## Historical Coverlet baseline

The previous collector run, recorded in [commit 4f363166](https://github.com/miloszkukla/sourcegit/blob/4f36316648e739ab30c2cac83dd7a9c6a2538ee6/tests/coverage.md), used **Coverlet 10.1.1** on **2026-12-01**. Its complete, unfiltered Release run passed **519 / 519 cases**, with zero failures or skips, while collecting coverage of the production `SourceGit.dll` assembly through the standalone collector and direct MTP executable. Environment: Debian 13, Linux x64; .NET SDK 10.0.404 / runtime 10.0.15; xUnit 3.2.2; MTP 2.5.3.

| Metric | Covered | Total coverable | Historical Coverlet coverage |
| --- | ---: | ---: | ---: |
| Lines | 10,164 | 63,133 | **16.10%** |
| Branches | 3,378 | 16,647 | **20.29%** |

Percentages are calculated from the report's integer counts and rounded to two decimals. Coverlet's terminal table truncated line coverage to 16.09%; the covered/total counts were identical. The report contained one production module and source mappings for 507 C# documents and 172 XAML documents, excluding test/framework/dependency assemblies.

These historical metrics included contributions from **all 519 tests**, not just the original 12 migration cases. The earlier framework-migration validation also reconciled all 519 case identities and per-method counts with the NUnit baseline, retained all four screenshot attachments, and verified the report summary and instrumentation cleanup. The linked snapshot records that evidence.

The Microsoft settings preserve the intended production-code scope, but different instrumentation and counting rules can still change the totals. The 519-case Coverlet and 539-case Microsoft measurements also test different commits, so a percentage difference alone does not establish a coverage improvement or regression. The number of test cases is not a completeness score: many parameterized cases exercise the same method, and substantial application startup, UI lifetime, platform, and workflow code remains uncovered.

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
| [InputInteractionTests](SourceGit.Tests/Controls/InputInteractionTests.cs) | Headless clipboard paste normalizes spaces/tabs and preserves Unicode; typed repository drag-over yields `Move` while identical ordinary text yields `None`; Enter/Space/Ctrl+Space preserve both selected items and bubble once; focused Save activation with Space saves the exact message once and closes the window. |
| [ApplicationRenderingControlTests](SourceGit.Tests/Controls/ApplicationRenderingControlTests.cs) | Light/dark Welcome content/search brushes and localized placeholder; embedded Inter and JetBrains Mono NL fonts with usable glyphs; localized confirmation labels and one close-only caption control; exact combined/split diff documents and valid visual lines; combined wheel updates and split synchronization driven by either editor or the shared offset. |

These rendering assertions are smoke checks, not pixel baselines. Clipboard and drag tests exercise managed Avalonia paths; native OS clipboard integration and external drag/drop remain platform checks. The repository/text drag-over cases do not cover Welcome's separate file-drop behavior.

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

See [README.md](README.md) for run commands, isolation, retained migration coverage, and CI artifacts.
