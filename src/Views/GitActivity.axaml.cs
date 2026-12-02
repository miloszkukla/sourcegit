using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace SourceGit.Views
{
    public partial class GitActivity : ChromelessWindow
    {
        public GitActivity()
        {
            CloseOnESC = true;
            InitializeComponent();
            ProcessList.ItemsSource = _entries;
            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _timer.Tick += (_, _) => Refresh();
        }

        protected override void OnOpened(EventArgs e)
        {
            base.OnOpened(e);
            Refresh();
            _timer.Start();
        }

        protected override void OnClosed(EventArgs e)
        {
            _timer.Stop();
            base.OnClosed(e);
        }

        private void Refresh()
        {
            var entries = Models.GitProcessMonitor.Snapshot();
            var latest = entries.Length > 0 ? entries[^1].Sequence : 0;
            if (latest == _latest && entries.Length == _count)
                return;

            var newestDisplayed = _entries.Count > 0 ? _entries[0].Sequence : 0;
            var retained = new HashSet<long>(entries.Select(x => x.Sequence));
            for (var i = _entries.Count - 1; i >= 0; i--)
            {
                if (!retained.Contains(_entries[i].Sequence))
                    _entries.RemoveAt(i);
            }
            if (_entries.Count == 0)
            {
                _entries.AddRange(entries.Reverse());
            }
            else
            {
                foreach (var entry in entries)
                {
                    if (entry.Sequence > newestDisplayed)
                        _entries.Insert(0, entry);
                }
            }
            if (ProcessList.SelectedItem == null && _entries.Count > 0)
                ProcessList.SelectedItem = _entries[0];
            _latest = latest;
            _count = entries.Length;
        }

        private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var entry = ProcessList.SelectedItem as Models.GitProcessEntry;
            DirectoryBox.Text = entry?.WorkingDirectory ?? string.Empty;
            CommandBox.Text = entry?.Command ?? string.Empty;
            CopyButton.IsEnabled = entry != null;
        }

        private void OnClear(object sender, RoutedEventArgs e)
        {
            Models.GitProcessMonitor.Clear();
            Refresh();
            e.Handled = true;
        }

        private async void OnCopy(object sender, RoutedEventArgs e)
        {
            if (ProcessList.SelectedItem is Models.GitProcessEntry entry)
                await this.CopyTextAsync(entry.Command);
            e.Handled = true;
        }

        private void OnClose(object sender, RoutedEventArgs e)
        {
            Close();
            e.Handled = true;
        }

        private readonly DispatcherTimer _timer;
        private readonly AvaloniaList<Models.GitProcessEntry> _entries = [];
        private long _latest = -1;
        private int _count = -1;
    }
}
