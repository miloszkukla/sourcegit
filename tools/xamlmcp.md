# Inspecting SourceGit with XamlMcp

[XamlMcp](https://github.com/trrahul/XamlMcp) can inspect the live Avalonia visual tree, properties, bindings and hit-test results in an explicitly enabled Debug build.

Install the server and register it with Codex once:

```powershell
dotnet tool install --global XamlMcp.Server --version 1.0.0-preview.3
codex mcp add xamlmcp -- "$env:USERPROFILE\.dotnet\tools\xamlmcp.exe"
```

Start a new Codex session after registering the server. Build and launch SourceGit with the agent enabled:

```powershell
$env:XAML_MCP = '1'
dotnet run --project src/SourceGit.csproj -c Debug -p:EnableXamlMcp=true
```

Ask the MCP server to list applications and attach to the diagnostic SourceGit instance. The server and app communicate through an authenticated, current-user local transport. Only the opt-in Debug build includes the agent; regular builds and Release publishing do not. The agent starts only when `XAML_MCP=1` is set at launch.

SourceGit normally allows one instance per data directory. Close the other instance first, or create a `data` directory next to the Debug executable to use a separate portable profile.
