namespace SourceGit.Models
{
    public record HistoryQuery(string WorkingDirectory, string Arguments)
    {
        public string Command => $"git {Arguments}";
    }
}
