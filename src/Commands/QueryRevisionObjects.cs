using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;

namespace SourceGit.Commands
{
    public class QueryRevisionObjects : Command
    {
        public QueryRevisionObjects(string repo, string sha, string parentFolder)
        {
            WorkingDirectory = repo;
            Context = repo;

            var builder = new StringBuilder(1024);
            builder.Append("--literal-pathspecs ls-tree -z ").Append(sha.Quoted());
            if (!string.IsNullOrEmpty(parentFolder))
                builder.Append(" -- ").Append(parentFolder.Quoted());

            Args = builder.ToString();
        }

        public async Task<List<Models.Object>> GetResultAsync()
        {
            var objects = new List<Models.Object>();
            try
            {
                var result = await ReadToEndAsync().ConfigureAwait(false);
                if (!result.IsSuccess)
                    return objects;

                foreach (var record in result.StdOut.Split('\0', StringSplitOptions.RemoveEmptyEntries))
                {
                    var tab = record.IndexOf('\t');
                    if (tab < 0)
                        continue;

                    var metadata = record.Substring(0, tab).Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    if (metadata.Length != 3)
                        continue;

                    objects.Add(new Models.Object()
                    {
                        SHA = metadata[2],
                        Path = record.Substring(tab + 1),
                        Type = metadata[1] switch
                        {
                            "tree" => Models.ObjectType.Tree,
                            "tag" => Models.ObjectType.Tag,
                            "commit" => Models.ObjectType.Commit,
                            _ => Models.ObjectType.Blob,
                        },
                    });
                }
            }
            catch
            {
                // Ignore exceptions.
            }

            return objects;
        }
    }
}
