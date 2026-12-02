using System.Text;
using System.Threading.Tasks;

namespace SourceGit.Commands
{
    public class Branch : Command
    {
        public Branch(string repo, string name)
        {
            WorkingDirectory = repo;
            Context = repo;
            _name = name;
        }

        public async Task<bool> CreateAsync(string basedOn, bool force)
        {
            var builder = new StringBuilder();
            builder.Append("branch ");
            if (force)
                builder.Append("-f ");
            builder.Append(_name.Quoted());
            builder.Append(" ");
            builder.Append(string.IsNullOrEmpty(basedOn) ? string.Empty : basedOn.Quoted());

            Args = builder.ToString();
            return await ExecAsync().ConfigureAwait(false);
        }

        public async Task<bool> RenameAsync(string to)
        {
            Args = $"branch -M {_name.Quoted()} {to.Quoted()}";
            return await ExecAsync().ConfigureAwait(false);
        }

        public async Task<bool> SetUpstreamAsync(Models.Branch tracking)
        {
            if (tracking == null)
                Args = $"branch {_name.Quoted()} --unset-upstream";
            else
                Args = $"branch {_name.Quoted()} -u {tracking.FriendlyName.Quoted()}";

            return await ExecAsync().ConfigureAwait(false);
        }

        public async Task<bool> DeleteLocalAsync(bool force)
        {
            Args = $"branch {(force ? "-D" : "-d")} {_name.Quoted()}";
            return await ExecAsync().ConfigureAwait(false);
        }

        public async Task<bool> DeleteRemoteAsync(string remote, bool force)
        {
            Args = $"branch {(force ? "-D" : "-d")} -r {(remote + "/" + _name).Quoted()}";
            return await ExecAsync().ConfigureAwait(false);
        }

        private readonly string _name;
    }
}
