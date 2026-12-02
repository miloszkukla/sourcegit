namespace SourceGit.Tests;

public static class TestApplication
{
    public static string DataDirectory => Native.OS.BasicDirectories.ConfigDir;
}
