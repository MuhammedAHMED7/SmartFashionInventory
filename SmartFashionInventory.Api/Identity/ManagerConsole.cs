using System.Text;
using SmartFashionInventory.Contracts;

namespace SmartFashionInventory.Api.Identity;

internal static class ManagerConsole
{
    public static async Task<int> RunAsync(string[] args)
    {
        if (args.Length != 2 || args[1] is not ("bootstrap" or "recover" or "rotate-recovery" or "issue-setup-code")
            || Console.IsInputRedirected || Console.IsOutputRedirected)
        {
            Console.Error.WriteLine("Use an interactive server console: auth-admin issue-setup-code | bootstrap | recover | rotate-recovery.");
            return 2;
        }

        try
        {
            await using var app = ApiHost.Build([]);
            using var scope = app.Services.CreateScope();
            if (!scope.ServiceProvider.GetRequiredService<DatabaseConfiguration>().IsConfigured)
                throw StaffFailure.Invalid("Sunucu veritabanı ayarı eksik veya geçersiz.");

            var identity = scope.ServiceProvider.GetRequiredService<StaffIdentity>();
            if (args[1] == "issue-setup-code")
            {
                var grant = await identity.IssueSetupGrantAsync(CancellationToken.None);
                Console.WriteLine("Bu kodu yalnızca İlk Kurulum ekranında kullanın. Önceki kurulum kodu geçersizdir.");
                Console.WriteLine(grant.Code);
                Console.WriteLine($"Son kullanım (UTC): {grant.Expires:yyyy-MM-dd HH:mm}");
                return 0;
            }

            Console.Write("Yönetici kullanıcı adı: ");
            var username = Console.ReadLine() ?? throw new OperationCanceledException();
            ManagerRecovery recovery;
            if (args[1] == "rotate-recovery")
            {
                recovery = await identity.RotateRecoveryAsync(username, ReadSecret("Geçerli parola"), CancellationToken.None);
            }
            else if (args[1] == "recover")
            {
                var code = ReadSecret("Kurtarma kodu");
                recovery = await identity.RecoverAsync(username, code, ReadSecret("Yeni parola"),
                    ReadSecret("Parola tekrarı"), CancellationToken.None);
            }
            else
            {
                Console.Write("Ad soyad: ");
                var name = Console.ReadLine() ?? throw new OperationCanceledException();
                recovery = await identity.BootstrapAsync(name, username, ReadSecret("Yeni parola"),
                    ReadSecret("Parola tekrarı"), CancellationToken.None);
            }

            Console.WriteLine("Bu tek kullanımlık kurtarma kodunu güvenli kasanıza kaydedin.");
            Console.WriteLine(recovery.Code);
            Console.WriteLine($"Son kullanım (UTC): {recovery.ExpiresAt:yyyy-MM-dd HH:mm}");
            return 0;
        }
        catch (StaffFailure error)
        {
            Console.Error.WriteLine(error.Message);
            return 1;
        }
        catch (OperationCanceledException)
        {
            Console.Error.WriteLine("İşlem iptal edildi.");
            return 1;
        }
        catch
        {
            Console.Error.WriteLine("Yönetici işlemi tamamlanamadı. Sunucu ayarlarını ve geçiş durumunu kontrol edin.");
            return 1;
        }
    }

    private static string ReadSecret(string prompt)
    {
        Console.Write(prompt + ": ");
        var input = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Escape)
                throw new OperationCanceledException();
            if (key.Key == ConsoleKey.Enter)
                break;
            if (key.Key == ConsoleKey.Backspace && input.Length > 0)
                input.Length--;
            else if (!char.IsControl(key.KeyChar) && input.Length < 512)
                input.Append(key.KeyChar);
        }

        Console.WriteLine();
        return input.ToString();
    }
}
