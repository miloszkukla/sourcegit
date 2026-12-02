using System.Text.Json.Serialization;

using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;

namespace SourceGit.ViewModels
{
    public class LayoutInfo : ObservableObject
    {
        public double LauncherWidth
        {
            get;
            set;
        } = 1280;

        public double LauncherHeight
        {
            get;
            set;
        } = 720;

        public int LauncherPositionX
        {
            get;
            set;
        } = int.MinValue;

        public int LauncherPositionY
        {
            get;
            set;
        } = int.MinValue;

        public WindowState LauncherWindowState
        {
            get;
            set;
        } = WindowState.Normal;

        public double RepositorySidebarWidth
        {
            get;
            set;
        } = 250;

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public double? RepositoryWorkingCopySidebarWidth
        {
            get;
            set;
        }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public double? RepositoryStashesSidebarWidth
        {
            get;
            set;
        }

        public double RepositorySearchCommitWidth
        {
            get;
            set;
        } = 250;

        public bool IsSidebarCollapsedInHistories
        {
            get => _isSidebarCollapsedInHistories;
            set => SetProperty(ref _isSidebarCollapsedInHistories, value);
        }

        public bool IsSidebarCollapsedInLocalChanges
        {
            get => _isSidebarCollapsedInLocalChanges;
            set => SetProperty(ref _isSidebarCollapsedInLocalChanges, value);
        }

        public bool IsSidebarCollapsedInStashes
        {
            get => _isSidebarCollapsedInStashes;
            set => SetProperty(ref _isSidebarCollapsedInStashes, value);
        }

        public GridLength WorkingCopyLeftWidth
        {
            get => _workingCopyLeftWidth;
            set
            {
                if (SetProperty(ref _workingCopyLeftWidth, value))
                    OnPropertyChanged(nameof(VisibleWorkingCopyLeftWidth));
            }
        }

        public bool IsWorkingCopyPaneCollapsed
        {
            get => _isWorkingCopyPaneCollapsed;
            set
            {
                if (SetProperty(ref _isWorkingCopyPaneCollapsed, value))
                {
                    OnPropertyChanged(nameof(VisibleWorkingCopyLeftWidth));
                    OnPropertyChanged(nameof(WorkingCopyLeftMinWidth));
                    OnPropertyChanged(nameof(WorkingCopyDividerWidth));
                }
            }
        }

        [JsonIgnore]
        public GridLength VisibleWorkingCopyLeftWidth
        {
            get => IsWorkingCopyPaneCollapsed ? new GridLength(0) : WorkingCopyLeftWidth;
            set
            {
                if (!IsWorkingCopyPaneCollapsed)
                    WorkingCopyLeftWidth = value;
            }
        }

        [JsonIgnore]
        public double WorkingCopyLeftMinWidth => IsWorkingCopyPaneCollapsed ? 0 : 300;

        [JsonIgnore]
        public GridLength WorkingCopyDividerWidth => new GridLength(IsWorkingCopyPaneCollapsed ? 0 : 4);

        public GridLength WorkingCopyCommitHeight
        {
            get => _workingCopyCommitHeight;
            set
            {
                if (SetProperty(ref _workingCopyCommitHeight, value))
                    OnPropertyChanged(nameof(VisibleWorkingCopyCommitHeight));
            }
        }

        public bool IsWorkingCopyCommitPaneCollapsed
        {
            get => _isWorkingCopyCommitPaneCollapsed;
            set
            {
                if (SetProperty(ref _isWorkingCopyCommitPaneCollapsed, value))
                {
                    OnPropertyChanged(nameof(VisibleWorkingCopyCommitHeight));
                    OnPropertyChanged(nameof(WorkingCopyCommitMinHeight));
                    OnPropertyChanged(nameof(WorkingCopyCommitSplitterHeight));
                    OnPropertyChanged(nameof(WorkingCopyCommitOptionsHeight));
                }
            }
        }

        [JsonIgnore]
        public GridLength VisibleWorkingCopyCommitHeight
        {
            get => IsWorkingCopyCommitPaneCollapsed ? new GridLength(0) : WorkingCopyCommitHeight;
            set
            {
                if (!IsWorkingCopyCommitPaneCollapsed)
                    WorkingCopyCommitHeight = value;
            }
        }

        [JsonIgnore]
        public double WorkingCopyCommitMinHeight => IsWorkingCopyCommitPaneCollapsed ? 0 : 100;

        [JsonIgnore]
        public GridLength WorkingCopyCommitSplitterHeight => new GridLength(IsWorkingCopyCommitPaneCollapsed ? 0 : 4);

        [JsonIgnore]
        public GridLength WorkingCopyCommitOptionsHeight => new GridLength(IsWorkingCopyCommitPaneCollapsed ? 28 : 40);

        public GridLength StashesLeftWidth
        {
            get => _stashesLeftWidth;
            set
            {
                if (SetProperty(ref _stashesLeftWidth, value))
                    OnPropertyChanged(nameof(VisibleStashesLeftWidth));
            }
        }

        public bool IsStashesPaneCollapsed
        {
            get => _isStashesPaneCollapsed;
            set
            {
                if (SetProperty(ref _isStashesPaneCollapsed, value))
                {
                    OnPropertyChanged(nameof(VisibleStashesLeftWidth));
                    OnPropertyChanged(nameof(StashesLeftMinWidth));
                    OnPropertyChanged(nameof(StashesDividerWidth));
                }
            }
        }

        [JsonIgnore]
        public GridLength VisibleStashesLeftWidth
        {
            get => IsStashesPaneCollapsed ? new GridLength(0) : StashesLeftWidth;
            set
            {
                if (!IsStashesPaneCollapsed)
                    StashesLeftWidth = value;
            }
        }

        [JsonIgnore]
        public double StashesLeftMinWidth => IsStashesPaneCollapsed ? 0 : 300;

        [JsonIgnore]
        public GridLength StashesDividerWidth => new GridLength(IsStashesPaneCollapsed ? 0 : 4);

        public GridLength CommitDetailChangesLeftWidth
        {
            get => _commitDetailChangesLeftWidth;
            set => SetProperty(ref _commitDetailChangesLeftWidth, value);
        }

        public GridLength CommitDetailFilesLeftWidth
        {
            get => _commitDetailFilesLeftWidth;
            set => SetProperty(ref _commitDetailFilesLeftWidth, value);
        }

        private GridLength _workingCopyLeftWidth = new GridLength(300, GridUnitType.Pixel);
        private GridLength _workingCopyCommitHeight = new GridLength(128, GridUnitType.Pixel);
        private GridLength _stashesLeftWidth = new GridLength(300, GridUnitType.Pixel);
        private GridLength _commitDetailChangesLeftWidth = new GridLength(256, GridUnitType.Pixel);
        private GridLength _commitDetailFilesLeftWidth = new GridLength(256, GridUnitType.Pixel);
        private bool _isSidebarCollapsedInHistories = false;
        private bool _isSidebarCollapsedInLocalChanges = false;
        private bool _isSidebarCollapsedInStashes = false;
        private bool _isWorkingCopyPaneCollapsed = false;
        private bool _isStashesPaneCollapsed = false;
        private bool _isWorkingCopyCommitPaneCollapsed = false;
    }
}
