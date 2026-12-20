using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SmartFashionInventory.Contracts;

namespace SmartFashionInventory.Configuration;

internal sealed class ShowcaseSession : IDisposable
{
    private sealed record Account(string Username, string Secret);
    private readonly Account[] _accounts;
    private readonly string _serverDirectory;
    private Process? _server;
    internal bool Ready { get; private set; }

    internal ShowcaseSession() : this(AppContext.BaseDirectory) { }

    internal ShowcaseSession(string desktopDirectory)
    {
        _serverDirectory = Path.GetFullPath(Path.Combine(desktopDirectory, "..", "Server"));
        var path = Path.Combine(desktopDirectory, "showcase.team.local.json");
        _accounts = JsonSerializer.Deserialize<Account[]>(File.ReadAllBytes(path)) ?? [];
        if (_accounts.Length != 7 || _accounts.Any(a => !a.Username.StartsWith("Demo.", StringComparison.Ordinal)))
            throw new AppConfigurationException();
    }

    internal StaffLogin Login(int index)
    {
        if (!Ready || _server is not { HasExited: false }) throw new AppConfigurationException();
        var account = _accounts[index];
        var bytes = ProtectedData.Unprotect(Convert.FromHexString(account.Secret), null, DataProtectionScope.CurrentUser);
        try { return new StaffLogin(account.Username, Encoding.Unicode.GetString(bytes)); }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }

    internal async Task StartAsync(CancellationToken stop)
    {
        if (Ready && _server is { HasExited: false }) return;
        Dispose();
        var directory = _serverDirectory;
        var start = new ProcessStartInfo(Path.Combine(directory, "SmartFashionInventory.Api.exe"), "showcase")
        {
            WorkingDirectory = directory, UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden,
            RedirectStandardInput = true, RedirectStandardOutput = true
        };
        foreach (var key in start.Environment.Keys.ToArray())
            if (key.StartsWith("ConnectionStrings__", StringComparison.OrdinalIgnoreCase) ||
                key.StartsWith("Gemini__", StringComparison.OrdinalIgnoreCase) ||
                key.StartsWith("Kestrel__", StringComparison.OrdinalIgnoreCase)) start.Environment.Remove(key);
        try
        {
            var host = _server = Process.Start(start)!;
            while (await host.StandardOutput.ReadLineAsync(stop) is { } line)
            {
                if (line != "SFI_SHOWCASE_READY") continue;
                Ready = true;
                _ = host.StandardOutput.BaseStream.CopyToAsync(Stream.Null);
                return;
            }
            throw new InvalidOperationException();
        }
        catch (Exception) when (!stop.IsCancellationRequested)
        {
            Dispose();
            throw new InvalidOperationException();
        }
    }

    public void Dispose()
    {
        Ready = false;
        if (_server is null) return;
        try { _server.StandardInput.Close(); }
        catch (IOException) { /* The child already closed its end. */ }
        finally { _server.Dispose(); _server = null; }
    }
}
