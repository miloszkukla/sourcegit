using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SourceGit.Commands
{
    public class QueryRevisionFileNames : Command
    {
        public QueryRevisionFileNames(string repo, string revision)
        {
            WorkingDirectory = repo;
            Context = repo;
            Args = $"ls-tree -r -z --name-only {revision.Quoted()}";
        }

        public async Task<List<string>> GetResultAsync()
        {
            try
            {
                var result = await ReadToEndAsync().ConfigureAwait(false);
                if (result.IsSuccess)
                    return new List<string>(result.StdOut.Split('\0', StringSplitOptions.RemoveEmptyEntries));
            }
            catch
            {
                // Ignore exceptions.
            }

            return [];
        }
    }
}
