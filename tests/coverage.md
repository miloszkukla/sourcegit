# Application test coverage map

## Scope and existing evidence

This expansion starts from the 12 migration regression cases at commit `77abadab6fd2e0368179757ff52329b666312520`. `MigrationTests.cs` is retained without edits. The existing NUnit project, package versions, test runner, and three-platform CI matrix are reused.

The AvaloniaEdit submodule already tests its document, undo, anchors, editing, search, highlighting, TextMate, rendering, and collection internals. Those tests were inventoried before adding SourceGit tests. The new editor cases below target SourceGit's own composition, completion rules, callbacks, and diff mapping.

The implementation follows the downloaded `dotnet-test` and `dotnet` plugin guidance from [dotnet/skills at 9eaf7c5](https://github.com/dotnet/skills/tree/9eaf7c5a06c28df63e70268ea9c9363c20a7ca04/plugins). In particular, it uses the existing framework, separates research from implementation, reviews behavior gaps and assertion quality, and validates actual discovered/executed cases. It does not introduce a coverage collector or claim a line-coverage percentage.

## Validation snapshot

The final Linux x64 Release run on 2026-12-01 passed **503 of 503 cases**, with zero failures, skipped cases, or unexecuted cases. The suite contains 37 fixtures: 36 new fixtures contribute 491 cases, and the original migration fixture contributes 12. The fresh build compiled SourceGit, both editor projects, and the test project; it reported zero warnings and errors.

| Area | Executed cases |
| --- | ---: |
| Models and converters, including graph/rebase/binary behavior | 293 |
| Git command integration | 95 |
| View models and additional headless controls | 89 |
| AI configuration and local tools | 14 |
| Retained migration regression cases | 12 |
| **Total** | **503** |

The NUnit/VSTest TRX was parsed as XML, all result identities and outcomes were checked, and its complete 503-case multiset matched a fresh `--list-tests --no-build` discovery. All 12 baseline identities remained present. Whitespace validation and `git diff --check` passed. Windows/macOS matrix execution and NativeAOT publishing were not part of this local validation.

## New coverage by area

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
