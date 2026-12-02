using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;

namespace SourceGit.ViewModels
{
    public class Histories : ObservableObject
    {
        public bool IsLoading
        {
            get => _isLoading;
            set => SetProperty(ref _isLoading, value);
        }

        public bool IsSearchingCommits
        {
            get => _isSearchingCommits;
            set
            {
                if (value)
                    _repo.SelectedViewIndex = 0;
                else
                    _searchCommitContext.EndSearch();

                SetProperty(ref _isSearchingCommits, value);
            }
        }

        public SearchCommitContext SearchCommitContext
        {
            get => _searchCommitContext;
        }

        public bool EnableTopoOrder
        {
            get => _repo.UIStates.EnableTopoOrderInHistory;
            set
            {
                if (value != _repo.UIStates.EnableTopoOrderInHistory)
                {
                    _repo.UIStates.EnableTopoOrderInHistory = value;
                    _repo.RefreshCommits();
                }
            }
        }

        public bool CanToggleReflog
        {
            get => !_repo.UIStates.FocusOnCurrentBranch;
        }

        public bool FocusOnCurrentBranch
        {
            get => _repo.FocusOnCurrentBranch;
            set => _repo.FocusOnCurrentBranch = value;
        }

        public bool IsAuthorColumnVisible
        {
            get => _repo.UIStates.IsAuthorColumnVisibleInHistory;
            set
            {
                if (_repo.UIStates.IsAuthorColumnVisibleInHistory != value)
                {
                    _repo.UIStates.IsAuthorColumnVisibleInHistory = value;
                    if (!value)
                        AuthorFilter = string.Empty;
                    OnPropertyChanged();
                }
            }
        }

        public bool IsSHAColumnVisible
        {
            get => _repo.UIStates.IsSHAColumnVisibleInHistory;
            set
            {
                if (_repo.UIStates.IsSHAColumnVisibleInHistory != value)
                {
                    _repo.UIStates.IsSHAColumnVisibleInHistory = value;
                    if (!value)
                        SHAFilter = string.Empty;
                    OnPropertyChanged();
                }
            }
        }

        public bool IsAuthorTimeColumnVisible
        {
            get => _repo.UIStates.IsAuthorTimeColumnVisibleInHistory;
            set
            {
                if (_repo.UIStates.IsAuthorTimeColumnVisibleInHistory != value)
                {
                    _repo.UIStates.IsAuthorTimeColumnVisibleInHistory = value;
                    if (!value)
                        AuthorTimeFilter = string.Empty;
                    OnPropertyChanged();
                }
            }
        }

        public bool IsCommitTimeColumnVisible
        {
            get => _repo.UIStates.IsCommitTimeColumnVisibleInHistory;
            set
            {
                if (_repo.UIStates.IsCommitTimeColumnVisibleInHistory != value)
                {
                    _repo.UIStates.IsCommitTimeColumnVisibleInHistory = value;
                    if (!value)
                        CommitTimeFilter = string.Empty;
                    OnPropertyChanged();
                }
            }
        }

        public bool IsColumnFilterVisible
        {
            get => _isColumnFilterVisible;
            set
            {
                if (!SetProperty(ref _isColumnFilterVisible, value))
                    return;

                OnPropertyChanged(nameof(CommitHeaderHeight));
                OnPropertyChanged(nameof(CommitGraphMargin));
                if (!value)
                {
                    _subjectFilter = string.Empty;
                    _authorFilter = string.Empty;
                    _shaFilter = string.Empty;
                    _authorTimeFilter = string.Empty;
                    _commitTimeFilter = string.Empty;
                    OnPropertyChanged(nameof(SubjectFilter));
                    OnPropertyChanged(nameof(AuthorFilter));
                    OnPropertyChanged(nameof(SHAFilter));
                    OnPropertyChanged(nameof(AuthorTimeFilter));
                    OnPropertyChanged(nameof(CommitTimeFilter));
                    ApplyColumnFilters();
                }
            }
        }

        public double CommitHeaderHeight => IsColumnFilterVisible ? 50 : 24;
        public Thickness CommitGraphMargin => new(0, CommitHeaderHeight, 0, 0);

        public string SubjectFilter
        {
            get => _subjectFilter;
            set
            {
                if (SetProperty(ref _subjectFilter, value ?? string.Empty))
                    ApplyColumnFilters();
            }
        }

        public string AuthorFilter
        {
            get => _authorFilter;
            set
            {
                if (SetProperty(ref _authorFilter, value ?? string.Empty))
                    ApplyColumnFilters();
            }
        }

        public string SHAFilter
        {
            get => _shaFilter;
            set
            {
                if (SetProperty(ref _shaFilter, value ?? string.Empty))
                    ApplyColumnFilters();
            }
        }

        public string AuthorTimeFilter
        {
            get => _authorTimeFilter;
            set
            {
                if (SetProperty(ref _authorTimeFilter, value ?? string.Empty))
                    ApplyColumnFilters();
            }
        }

        public string CommitTimeFilter
        {
            get => _commitTimeFilter;
            set
            {
                if (SetProperty(ref _commitTimeFilter, value ?? string.Empty))
                    ApplyColumnFilters();
            }
        }

        public List<Models.Commit> Commits
        {
            get => _commits;
            set
            {
                _allCommits = value;
                ApplyColumnFilters();
            }
        }

        public Models.HistoryQuery LatestQuery
        {
            get => _latestQuery;
            private set => SetProperty(ref _latestQuery, value);
        }

        public void SetCommits(List<Models.Commit> commits, Dictionary<string, List<string>> graphParents, bool graphUnavailable, Models.HistoryQuery query)
        {
            _graphParents = graphParents;
            _graphUnavailable = graphUnavailable;
            LatestQuery = query;
            Commits = commits;
        }

        public Models.CommitGraph Graph
        {
            get => _graph;
            set => SetProperty(ref _graph, value);
        }

        public Models.CommitGraphHighlighting GraphHighlighting
        {
            get => _repo.UIStates.GraphHighlighting;
            set
            {
                if (_repo.UIStates.GraphHighlighting != value)
                {
                    _repo.UIStates.GraphHighlighting = value;
                    GenerateGraph(_commits);
                }
            }
        }

        public List<Models.Commit> SelectedCommits
        {
            get => _selectedCommits;
            set
            {
                var oldCount = _selectedCommits.Count;
                if (SetProperty(ref _selectedCommits, value) && oldCount + value.Count > 0)
                    PostSelectedCommitsChanged();
            }
        }

        public object DetailContext
        {
            get => _detailContext;
            set
            {
                if (SetProperty(ref _detailContext, value))
                    OnPropertyChanged(nameof(IsOpenAsStandaloneVisible));
            }
        }

        public Models.Bisect Bisect
        {
            get => _bisect;
            private set => SetProperty(ref _bisect, value);
        }

        public Models.Branch CurrentBranch
        {
            get => _currentBranch;
            set => SetProperty(ref _currentBranch, value);
        }

        public bool HasSingleRemote
        {
            get => _hasSingleRemote;
            set => SetProperty(ref _hasSingleRemote, value);
        }

        public AvaloniaList<Models.IssueTracker> IssueTrackers
        {
            get => _repo.IssueTrackers;
        }

        public GridLength LeftArea
        {
            get => _isMaximizeDetails ? new GridLength(0) : _leftArea;
            set
            {
                if (!_isMaximizeDetails)
                    SetProperty(ref _leftArea, value);
            }
        }

        public GridLength RightArea
        {
            get => _isMaximizeDetails ? new GridLength(1, GridUnitType.Star) : _rightArea;
            set
            {
                if (!_isMaximizeDetails)
                    SetProperty(ref _rightArea, value);
            }
        }

        public GridLength TopArea
        {
            get => _isMaximizeDetails ? new GridLength(0) : _topArea;
            set
            {
                if (!_isMaximizeDetails)
                    SetProperty(ref _topArea, value);
            }
        }

        public GridLength BottomArea
        {
            get => _isMaximizeDetails ? new GridLength(1, GridUnitType.Star) : _isCollapseDetails ? new GridLength(28, GridUnitType.Pixel) : _bottomArea;
            set
            {
                if (!Preferences.Instance.UseTwoColumnsLayoutInHistories && !_isCollapseDetails && !_isMaximizeDetails)
                    SetProperty(ref _bottomArea, value);
            }
        }

        public double HistoryAreaMinSize => _isMaximizeDetails ? 0 : 100;
        public GridLength HistorySplitterSize => new(_isMaximizeDetails ? 0 : 3);

        public bool IsMaximizeDetails
        {
            get => _isMaximizeDetails;
            set
            {
                if (value && _isCollapseDetails)
                    IsCollapseDetails = false;

                if (SetProperty(ref _isMaximizeDetails, value))
                {
                    OnPropertyChanged(nameof(HistoryAreaMinSize));
                    OnPropertyChanged(nameof(HistorySplitterSize));
                    OnPropertyChanged(nameof(LeftArea));
                    OnPropertyChanged(nameof(RightArea));
                    OnPropertyChanged(nameof(TopArea));
                    OnPropertyChanged(nameof(BottomArea));
                }
            }
        }

        public double AuthorColumnWidth
        {
            get => _repo.UIStates.AuthorColumnWidth;
            set => _repo.UIStates.AuthorColumnWidth = value;
        }

        public bool IsOpenAsStandaloneVisible
        {
            get => DetailContext is CommitDetail or RevisionCompare;
        }

        public bool IsCollapseDetails
        {
            get => _isCollapseDetails;
            set
            {
                if (value && _isMaximizeDetails && !Preferences.Instance.UseTwoColumnsLayoutInHistories)
                    IsMaximizeDetails = false;

                if ((!Preferences.Instance.UseTwoColumnsLayoutInHistories || !value) && SetProperty(ref _isCollapseDetails, value))
                {
                    OnPropertyChanged(nameof(TopArea));
                    OnPropertyChanged(nameof(BottomArea));
                }
            }
        }

        public Histories(Repository repo)
        {
            _repo = repo;
            _commitDetailSharedData = new CommitDetailSharedData();
            _searchCommitContext = new SearchCommitContext(repo.FullPath, this);
        }

        public bool HasShowFlag(Models.HistoryShowFlags flag)
        {
            return _repo.UIStates.HistoryShowFlags.HasFlag(flag);
        }

        public void ToggleShowFlag(Models.HistoryShowFlags flag)
        {
            if (HasShowFlag(flag))
                _repo.UIStates.HistoryShowFlags -= flag;
            else
                _repo.UIStates.HistoryShowFlags |= flag;
            _repo.RefreshCommits();
        }

        public Models.BisectState UpdateBisectInfo()
        {
            var test = Path.Combine(_repo.GitDir, "BISECT_START");
            if (!File.Exists(test))
            {
                Bisect = null;
                return Models.BisectState.None;
            }

            var head = new Commands.QueryRevisionByRefName(_repo.FullPath, "HEAD").GetResult();
            var info = new Models.Bisect();
            var markedHead = false;
            var dir = Path.Combine(_repo.GitDir, "refs", "bisect");
            if (Directory.Exists(dir))
            {
                var files = new DirectoryInfo(dir).GetFiles();
                foreach (var file in files)
                {
                    var sha = File.ReadAllText(file.FullName).Trim();
                    if (!markedHead)
                        markedHead = head.Equals(sha, StringComparison.Ordinal);

                    if (file.Name.StartsWith("bad"))
                        info.Bads.Add(sha);
                    else if (file.Name.StartsWith("good"))
                        info.Goods.Add(sha);
                    else if (file.Name.StartsWith("skip"))
                        info.Skipped.Add(sha);
                }
            }

            Bisect = info;

            if (info.Bads.Count == 0)
                return Models.BisectState.WaitingForFirstBad;

            if (markedHead)
                return Models.BisectState.WaitingForCheckoutAnother;

            if (info.Goods.Count == 0)
                return Models.BisectState.WaitingForFirstGood;

            return Models.BisectState.WaitingForMark;
        }

        public void NavigateTo(string commitSHA)
        {
            var commit = _commits.Find(x => x.SHA.StartsWith(commitSHA, StringComparison.Ordinal));
            if (commit != null)
            {
                SelectedCommits = [commit];
                return;
            }

            Task.Run(async () =>
            {
                var c = await new Commands.QuerySingleCommit(_repo.FullPath, commitSHA)
                    .GetResultAsync()
                    .ConfigureAwait(false);

                Dispatcher.UIThread.Post(() =>
                {
                    _ignoreSelectionChange = true;
                    SelectedCommits = [];

                    if (_detailContext is CommitDetail detail)
                    {
                        detail.Commit = c;
                    }
                    else
                    {
                        var commitDetail = new CommitDetail(_repo, _commitDetailSharedData);
                        commitDetail.Commit = c;
                        DetailContext = commitDetail;
                    }

                    _ignoreSelectionChange = false;
                });
            });
        }

        public async Task<Models.Commit> GetCommitAsync(string sha)
        {
            return await new Commands.QuerySingleCommit(_repo.FullPath, sha)
                .GetResultAsync()
                .ConfigureAwait(false);
        }

        public void CheckoutCommitDetached(Models.Commit c)
        {
            if (!c.IsCurrentHead && _repo.CanCreatePopup())
                _repo.ShowPopup(new CheckoutDetached(_repo, c));
        }

        public async Task<bool> CheckoutBranchByDecoratorAsync(Models.Decorator decorator)
        {
            if (decorator == null)
                return false;

            if (decorator.Type == Models.DecoratorType.CurrentBranchHead ||
                decorator.Type == Models.DecoratorType.CurrentCommitHead)
                return true;

            if (decorator.Type == Models.DecoratorType.LocalBranchHead)
            {
                var b = _repo.Branches.Find(x => x.Name == decorator.Name);
                if (b == null)
                    return false;

                await _repo.CheckoutBranchAsync(b);
                return true;
            }

            if (decorator.Type == Models.DecoratorType.RemoteBranchHead)
            {
                var rb = _repo.Branches.Find(x => x.FriendlyName == decorator.Name);
                if (rb == null)
                    return false;

                var lb = _repo.Branches.Find(x => x.IsLocal && x.Upstream == rb.FullName);
                if (lb == null || lb.Ahead.Count > 0)
                {
                    if (_repo.CanCreatePopup())
                        _repo.ShowPopup(new CreateBranch(_repo, rb));
                }
                else if (lb.Behind.Count > 0)
                {
                    if (_repo.CanCreatePopup())
                        _repo.ShowPopup(new CheckoutAndFastForward(_repo, lb, rb));
                }
                else if (!lb.IsCurrent)
                {
                    await _repo.CheckoutBranchAsync(lb);
                }

                return true;
            }

            return false;
        }

        public async Task CheckoutBranchByCommitAsync(Models.Commit commit)
        {
            if (commit.IsCurrentHead)
                return;

            Models.Branch firstRemoteBranch = null;
            foreach (var d in commit.Decorators)
            {
                if (d.Type == Models.DecoratorType.LocalBranchHead)
                {
                    var b = _repo.Branches.Find(x => x.Name == d.Name);
                    if (b == null)
                        continue;

                    await _repo.CheckoutBranchAsync(b);
                    return;
                }

                if (d.Type == Models.DecoratorType.RemoteBranchHead)
                {
                    var rb = _repo.Branches.Find(x => x.FriendlyName == d.Name);
                    if (rb == null)
                        continue;

                    var lb = _repo.Branches.Find(x => x.IsLocal && x.Upstream == rb.FullName);
                    if (lb != null && lb.Behind.Count > 0 && lb.Ahead.Count == 0)
                    {
                        if (_repo.CanCreatePopup())
                            _repo.ShowPopup(new CheckoutAndFastForward(_repo, lb, rb));
                        return;
                    }

                    firstRemoteBranch ??= rb;
                }
            }

            if (_repo.CanCreatePopup())
            {
                if (firstRemoteBranch != null)
                    _repo.ShowPopup(new CreateBranch(_repo, firstRemoteBranch));
                else if (!_repo.IsBare)
                    _repo.ShowPopup(new CheckoutDetached(_repo, commit));
            }
        }

        public async Task CherryPickAsync(Models.Commit commit)
        {
            if (_repo.CanCreatePopup())
            {
                if (commit.Parents.Count <= 1)
                {
                    _repo.ShowPopup(new CherryPick(_repo, [commit]));
                }
                else
                {
                    var parents = new List<Models.Commit>();
                    foreach (var sha in commit.Parents)
                    {
                        var parent = _commits.Find(x => x.SHA.Equals(sha, StringComparison.Ordinal));
                        if (parent == null)
                            parent = await new Commands.QuerySingleCommit(_repo.FullPath, sha).GetResultAsync();

                        if (parent != null)
                            parents.Add(parent);
                    }

                    _repo.ShowPopup(new CherryPick(_repo, commit, parents));
                }
            }
        }

        public async Task<string> GetCommitFullMessageAsync(Models.Commit commit)
        {
            return await new Commands.QueryCommitFullMessage(_repo.FullPath, commit.SHA)
                .GetResultAsync()
                .ConfigureAwait(false);
        }

        public async Task<Models.Commit> CompareWithHeadAsync(Models.Commit commit)
        {
            var head = _commits.Find(x => x.IsCurrentHead);
            if (head == null)
            {
                _searchCommitContext.Selected = null;
                head = await new Commands.QuerySingleCommit(_repo.FullPath, "HEAD").GetResultAsync();
                if (head != null)
                    DetailContext = new RevisionCompare(_repo, commit, head);

                return null;
            }

            return head;
        }

        public void CompareWithWorktree(Models.Commit commit)
        {
            DetailContext = new RevisionCompare(_repo, commit, null);
        }

        private void ApplyColumnFilters()
        {
            var subject = _subjectFilter.Trim();
            var author = _authorFilter.Trim();
            var sha = _shaFilter.Trim();
            var authorTime = _authorTimeFilter.Trim();
            var commitTime = _commitTimeFilter.Trim();
            _hasColumnFilters = subject.Length > 0 || author.Length > 0 || sha.Length > 0 || authorTime.Length > 0 || commitTime.Length > 0;

            var commits = _allCommits;
            if (_hasColumnFilters)
            {
                commits = new List<Models.Commit>();
                foreach (var commit in _allCommits)
                {
                    if (subject.Length > 0 && !commit.Subject.Contains(subject, StringComparison.OrdinalIgnoreCase) &&
                        !commit.Decorators.Exists(d => d.Name.Contains(subject, StringComparison.OrdinalIgnoreCase)))
                        continue;

                    if (!commit.Author.Name.Contains(author, StringComparison.OrdinalIgnoreCase) ||
                        !commit.SHA.Contains(sha, StringComparison.OrdinalIgnoreCase) ||
                        (authorTime.Length > 0 && !MatchesTime(commit.AuthorTime, authorTime)) ||
                        (commitTime.Length > 0 && !MatchesTime(commit.CommitterTime, commitTime)))
                        continue;

                    commits.Add(commit);
                }
            }

            var firstParentOnly = _repo.UIStates.HistoryShowFlags.HasFlag(Models.HistoryShowFlags.FirstParentOnly);
            _displayGraphParents = _hasColumnFilters
                ? Models.FilteredCommitGraph.GetParents(_allCommits, commits, _graphParents, firstParentOnly)
                : _graphParents;
            GenerateGraph(commits);
            if (SetProperty(ref _commits, commits, nameof(Commits)))
                PostCommitsChanged();
        }

        private static bool MatchesTime(ulong timestamp, string filter)
        {
            return Models.DateTimeFormat.Format(timestamp).Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                   (Preferences.Instance.DisplayTimeAsPeriodInHistories &&
                    Models.DateTimeFormat.FormatRelative(timestamp).Contains(filter, StringComparison.OrdinalIgnoreCase));
        }

        private void PostCommitsChanged()
        {
            if (_selectedCommits.Count == 0)
                return;

            if (_commits.Count == 0 || _selectedCommits.Count > 20)
            {
                SelectedCommits = [];
                return;
            }

            var set = new HashSet<string>();
            foreach (var c in _selectedCommits)
                set.Add(c.SHA);

            var selected = new List<Models.Commit>();
            foreach (var c in _commits)
            {
                if (set.Contains(c.SHA))
                {
                    selected.Add(c);
                    set.Remove(c.SHA);
                    if (set.Count == 0)
                        break;
                }
            }

            SelectedCommits = selected;
        }

        private void PostSelectedCommitsChanged()
        {
            if (_ignoreSelectionChange)
                return;

            if (_selectedCommits.Count == 0)
            {
                _searchCommitContext.Selected = null;
                DetailContext = Models.Null.Instance;
            }
            else if (_selectedCommits.Count == 1)
            {
                var c = _selectedCommits[0];
                if (_isSearchingCommits)
                {
                    if (_searchCommitContext.Selected == null || !_searchCommitContext.Selected.SHA.Equals(c.SHA, StringComparison.Ordinal))
                        _searchCommitContext.Selected = _searchCommitContext.Results?.Find(x => x.SHA.Equals(c.SHA, StringComparison.Ordinal));
                }

                if (_detailContext is CommitDetail detail)
                    detail.Commit = c;
                else
                    DetailContext = new CommitDetail(_repo, _commitDetailSharedData) { Commit = c };
            }
            else if (_selectedCommits.Count == 2)
            {
                _searchCommitContext.Selected = null;

                if (_detailContext is RevisionCompare compare)
                    compare.SetTargets(_selectedCommits[1], _selectedCommits[0]);
                else
                    DetailContext = new RevisionCompare(_repo, _selectedCommits[1], _selectedCommits[0]);
            }
            else
            {
                _searchCommitContext.Selected = null;
                DetailContext = new Models.Count(_selectedCommits.Count);
            }

            if (_repo.UIStates.GraphHighlighting >= Models.CommitGraphHighlighting.SelectedCommitsOnly)
                GenerateGraph(_commits);
        }

        private void GenerateGraph(List<Models.Commit> commits)
        {
            if (_graphUnavailable)
            {
                foreach (var commit in commits)
                {
                    commit.LeftMargin = 0;
                    commit.IsHighlightedInGraph = true;
                }
                Graph = null;
                return;
            }

            var firstParentOnly = _repo.UIStates.HistoryShowFlags.HasFlag(Models.HistoryShowFlags.FirstParentOnly);
            var highlighting = _repo.UIStates.GraphHighlighting;
            var extraHeads = new HashSet<string>();

            if (highlighting >= Models.CommitGraphHighlighting.SelectedCommitsOnly)
            {
                foreach (var c in _selectedCommits)
                    extraHeads.Add(c.SHA);
            }

            Graph = Models.CommitGraph.Generate(commits, firstParentOnly, highlighting, extraHeads, _displayGraphParents);
        }

        private Repository _repo = null;
        private Models.Branch _currentBranch = null;
        private bool _hasSingleRemote = false;
        private CommitDetailSharedData _commitDetailSharedData = null;
        private bool _isLoading = true;
        private List<Models.Commit> _allCommits = [];
        private List<Models.Commit> _commits = [];
        private Dictionary<string, List<string>> _graphParents = null;
        private Dictionary<string, List<string>> _displayGraphParents = null;
        private bool _graphUnavailable = false;
        private Models.HistoryQuery _latestQuery = null;
        private bool _isColumnFilterVisible = false;
        private bool _hasColumnFilters = false;
        private string _subjectFilter = string.Empty;
        private string _authorFilter = string.Empty;
        private string _shaFilter = string.Empty;
        private string _authorTimeFilter = string.Empty;
        private string _commitTimeFilter = string.Empty;
        private Models.CommitGraph _graph = null;
        private List<Models.Commit> _selectedCommits = [];
        private Models.Bisect _bisect = null;
        private object _detailContext = Models.Null.Instance;
        private bool _ignoreSelectionChange = false;

        private bool _isSearchingCommits = false;
        private SearchCommitContext _searchCommitContext = null;

        private GridLength _leftArea = new(1, GridUnitType.Star);
        private GridLength _rightArea = new(1, GridUnitType.Star);
        private GridLength _topArea = new(1, GridUnitType.Star);
        private GridLength _bottomArea = new(1, GridUnitType.Star);
        private bool _isCollapseDetails = false;
        private bool _isMaximizeDetails = false;
    }
}
