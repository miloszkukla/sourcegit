using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SourceGit.Commands
{
    public class Config : Command
    {
        public Config(string repository)
        {
            if (string.IsNullOrEmpty(repository))
            {
                WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            }
            else
            {
                WorkingDirectory = repository;
                Context = repository;
                _isLocal = true;
            }
        }

        public Dictionary<string, string> ReadAll()
        {
            Args = "config -l";

            var output = ReadToEnd();
            var rs = new Dictionary<string, string>(_keyComparer);
            if (output.IsSuccess)
            {
                var lines = output.StdOut.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
                foreach (var line in lines)
                {
                    var parts = line.Split('=', 2);
                    if (parts.Length == 2)
                        rs[parts[0]] = parts[1];
                }
            }

            return rs;
        }

        public async Task<Dictionary<string, string>> ReadAllAsync()
        {
            Args = "config -l";

            var output = await ReadToEndAsync().ConfigureAwait(false);
            var rs = new Dictionary<string, string>(_keyComparer);
            if (output.IsSuccess)
            {
                var lines = output.StdOut.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
                foreach (var line in lines)
                {
                    var parts = line.Split('=', 2);
                    if (parts.Length == 2)
                    {
                        var key = parts[0];
                        var value = parts[1];
                        rs[key] = value;
                    }
                }
            }

            return rs;
        }

        public string Get(string key)
        {
            Args = $"config {key.Quoted()}";
            return ReadToEnd().StdOut.Trim();
        }

        public async Task<string> GetAsync(string key)
        {
            Args = $"config {key.Quoted()}";

            var rs = await ReadToEndAsync().ConfigureAwait(false);
            return rs.StdOut.Trim();
        }

        public async Task<bool> SetAsync(string key, string value, bool allowEmpty = false)
        {
            var scope = _isLocal ? "--local" : "--global";

            if (!allowEmpty && string.IsNullOrWhiteSpace(value))
                Args = $"config {scope} --unset {key.Quoted()}";
            else
                Args = $"config {scope} {key.Quoted()} {value.Quoted()}";

            return await ExecAsync().ConfigureAwait(false);
        }

        // Git folds section and variable names, but subsection names are case-sensitive.
        private sealed class KeyComparer : IEqualityComparer<string>
        {
            public bool Equals(string x, string y)
            {
                if (ReferenceEquals(x, y))
                    return true;
                if (x == null || y == null)
                    return false;

                var xFirst = x.IndexOf('.');
                var yFirst = y.IndexOf('.');
                if (xFirst < 0 || yFirst < 0)
                    return StringComparer.OrdinalIgnoreCase.Equals(x, y);

                var xLast = x.LastIndexOf('.');
                var yLast = y.LastIndexOf('.');
                return x.AsSpan(0, xFirst).Equals(y.AsSpan(0, yFirst), StringComparison.OrdinalIgnoreCase) &&
                    x.AsSpan(xFirst, xLast - xFirst).Equals(y.AsSpan(yFirst, yLast - yFirst), StringComparison.Ordinal) &&
                    x.AsSpan(xLast + 1).Equals(y.AsSpan(yLast + 1), StringComparison.OrdinalIgnoreCase);
            }

            public int GetHashCode(string key)
            {
                var first = key.IndexOf('.');
                if (first < 0)
                    return StringComparer.OrdinalIgnoreCase.GetHashCode(key);

                var last = key.LastIndexOf('.');
                return HashCode.Combine(
                    string.GetHashCode(key.AsSpan(0, first), StringComparison.OrdinalIgnoreCase),
                    string.GetHashCode(key.AsSpan(first, last - first), StringComparison.Ordinal),
                    string.GetHashCode(key.AsSpan(last + 1), StringComparison.OrdinalIgnoreCase));
            }
        }

        private static readonly KeyComparer _keyComparer = new();
        private bool _isLocal = false;
    }
}
