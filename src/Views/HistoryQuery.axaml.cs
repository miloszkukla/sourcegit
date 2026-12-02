using Avalonia.Interactivity;

namespace SourceGit.Views
{
    public partial class HistoryQuery : ChromelessWindow
    {
        public HistoryQuery()
        {
            CloseOnESC = true;
            InitializeComponent();
        }

        private async void OnCopy(object sender, RoutedEventArgs e)
        {
            if (DataContext is Models.HistoryQuery query)
                await this.CopyTextAsync(query.Command);
            e.Handled = true;
        }

        private void OnClose(object sender, RoutedEventArgs e)
        {
            Close();
            e.Handled = true;
        }
    }
}
