using System.Diagnostics;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Npgsql;

namespace SmartFashionInventory.Api.Infrastructure;

// Interactive presentation only. No production fallback, bootstrap, migrations or new records.
[SupportedOSPlatform("windows")]
internal static class AcademicShowcase
{
    private sealed record LocalStore(string Tag, int Port, string Runtime, bool UseFreeGemini);

    internal static async Task<int> RunAsync()
    {
        if (!Console.IsInputRedirected || !Console.IsOutputRedirected) return 2;
        try
        {
            var file = Path.Combine(AppContext.BaseDirectory, "showcase.host.local.json");
            var settings = JsonSerializer.Deserialize<LocalStore>(await File.ReadAllBytesAsync(file));
            if (settings is null || !Regex.IsMatch(settings.Tag, @"\A[a-f0-9]{10}\z") || settings.Port is < 1024 or > 65535) return 2;
            var name = $"sfi-v3-academic-{settings.Tag}";
            var proof = await DockerAsync("inspect", "--format",
                "{{index .Config.Labels \"sfi.academic.demo\"}} {{range .Mounts}}{{.Name}} {{end}}", name);
            if (proof != $"{settings.Tag} {name}-data") return 2;
            var endpoint = $"127.0.0.1:{settings.Port}";
            var binding = await DockerAsync("inspect", "--format",
                "{{(index (index .HostConfig.PortBindings \"5432/tcp\") 0).HostIp}}:{{(index (index .HostConfig.PortBindings \"5432/tcp\") 0).HostPort}}", name);
            if (binding != endpoint) return 2;
            await DockerAsync("start", name);
            if (await DockerAsync("port", name, "5432/tcp") != endpoint) return 2;

            var bytes = ProtectedData.Unprotect(Convert.FromHexString(settings.Runtime), null, DataProtectionScope.CurrentUser);
            try
            {
                var connection = new NpgsqlConnectionStringBuilder
                {
                    Host = "127.0.0.1", Port = settings.Port, Database = "sfi_v3_test_academic_" + settings.Tag,
                    Username = "sfi_v3_runtime", SslMode = SslMode.Disable, Password = Encoding.Unicode.GetString(bytes)
                };
                Environment.SetEnvironmentVariable("ConnectionStrings__InventoryV3", connection.ConnectionString);
            }
            finally { CryptographicOperations.ZeroMemory(bytes); }
            var args = new List<string> { "--environment=Development", "--AcademicLocalOnly=true",
                "--Kestrel:Endpoints:Https:Url=https://localhost:7247", "--Logging:LogLevel:Default=Warning" };
            if (!settings.UseFreeGemini) args.AddRange(["--Gemini:ApiKey=", "--Gemini:EnableRetailProvider=false"]);
            await using var host = ApiHost.Build(args.ToArray());
            await host.StartAsync();
            Console.WriteLine("SFI_SHOWCASE_READY");
            await Console.In.ReadLineAsync();
            await host.StopAsync();
            return 0;
        }
        catch (Exception) { return 1; } // No untrusted CLI, credential or provider messages on the client pipe.
    }

    private static async Task<string> DockerAsync(params string[] arguments)
    {
        var exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "Docker", "Docker", "resources", "bin", "docker.exe");
        var start = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add("--context");
        start.ArgumentList.Add("desktop-linux");
        foreach (var arg in arguments) start.ArgumentList.Add(arg);
        using var process = Process.Start(start)!;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
        var error = process.StandardError.ReadToEndAsync(timeout.Token);
        await process.WaitForExitAsync(timeout.Token);
        await error;
        if (process.ExitCode != 0) throw new InvalidOperationException();
        return (await output).Trim();
    }
}
