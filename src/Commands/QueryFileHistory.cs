using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;

namespace SourceGit.Commands
{
    public class QueryFileHistory : Command
    {
        public QueryFileHistory(string repo, string path, string head)
        {
            WorkingDirectory = repo;
            Context = repo;
            RaiseError = false;

            var builder = new StringBuilder();
            builder.Append("--literal-pathspecs log --no-show-signature --date-order -n 10000 --decorate=no --format=\"@%H%x00%P%x00%aN±%aE%x00%at%x00%s%x00\" --follow --name-status -z ");
            if (!string.IsNullOrEmpty(head))
                builder.Append(head.Quoted()).Append(" ");
            builder.Append("-- ").Append(path.Quoted());

            Args = builder.ToString();
        }

        public async Task<List<Models.FileVersion>> GetResultAsync()
        {
            var versions = new List<Models.FileVersion>();
            var rs = await ReadToEndAsync().ConfigureAwait(false);
            if (!rs.IsSuccess)
                return versions;

            var records = rs.StdOut.Split('\0');
            Models.FileVersion last = null;
            for (var i = 0; i < records.Length; i++)
            {
                var record = records[i].TrimStart('\r', '\n');
                if (record.StartsWith('@') && i + 4 < records.Length)
                {
                    var parents = records[++i];
                    var author = records[++i];
                    var timestamp = records[++i];
                    var subject = records[++i];
                    if (!ulong.TryParse(timestamp, out var authorTime))
                    {
                        last = null;
                        continue;
                    }

                    last = new Models.FileVersion()
                    {
                        SHA = record.Substring(1),
                        HasParent = !string.IsNullOrEmpty(parents),
                        Author = Models.User.FindOrAdd(author),
                        AuthorTime = authorTime,
                        Subject = subject,
                    };
                    versions.Add(last);
                }
                else if (last != null && record.Length > 0)
                {
                    var state = record[0];
                    if ((state == 'R' || state == 'C') && i + 2 < records.Length)
                    {
                        last.Change.Index = Models.Change.ParseState(state);
                        last.Change.OriginalPath = records[++i];
                        last.Change.Path = records[++i];
                    }
                    else if ((state == 'M' || state == 'A' || state == 'D' || state == 'T') && i + 1 < records.Length)
                    {
                        last.Change.Index = Models.Change.ParseState(state);
                        last.Change.Path = records[++i];
                    }
                }
            }

            return versions;
        }
    }
}
