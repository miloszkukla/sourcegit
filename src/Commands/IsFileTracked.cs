using System.Threading.Tasks;

namespace SourceGit.Commands
{
    public class IsFileTracked : Command
    {
        public IsFileTracked(string repo, string path)
        {
            WorkingDirectory = repo;
            Context = repo;
            Args = $"--literal-pathspecs ls-files --error-unmatch -- {path.Quoted()}";
        }

        public async Task<bool> GetResultAsync()
        {
            var rs = await ReadToEndAsync().ConfigureAwait(false);
            return rs.IsSuccess;
        }
    }
}
