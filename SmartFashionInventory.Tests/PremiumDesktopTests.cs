using System.IO;
using DevExpress.XtraEditors;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.Presentation;
using Xunit;

namespace SmartFashionInventory.Tests;

public sealed partial class StaffWinFormsTests
{
    [InteractiveWinFormsFact]
    [Trait("Phase", "15")]
    [Trait("Area", "Desktop")]
    [Trait("Case", "V4-T15-01")]
    public async Task PremiumThemeSwitchesPersistAndKeepsEntryActionsReachableAtViewportBudgets()
    {
        await RunOnDesktopAsync(async () =>
        {
            var temporary = Path.Combine(Path.GetTempPath(), $"sfi-premium-{Guid.NewGuid():N}");
            using var appearance = DesktopAppearance.UseForTest(new DesktopAppearance(temporary));
            try
            {
                using var connection = new ServerConnectionForm();
                connection.Show();
                foreach (var dark in new[] { false, true })
                {
                    Assert.Equal(dark, CrimsonTheme.IsDark);
                    var palette = CrimsonTheme.Palette;
                    foreach (var surface in new[] { palette.Card, palette.Canvas, palette.Raised, palette.Selected })
                    {
                        foreach (var foreground in new[] { palette.Text, palette.Muted, palette.SuccessInk,
                                     palette.WarningInk, palette.InfoInk, palette.DangerInk })
                            Assert.True(Contrast(foreground, surface) >= 4.5, $"{foreground} on {surface}");
                        Assert.True(Contrast(palette.Focus, surface) >= 3, $"Focus on {surface}");
                    }

                    Assert.True(Contrast(CrimsonTheme.Ivory, CrimsonTheme.Crimson) >= 4.5);
                    Assert.True(Contrast(CrimsonTheme.SidebarText, CrimsonTheme.SidebarSelected) >= 4.5);
                    foreach (var physical in new[] { new Size(1366, 768), new Size(1920, 1080) })
                    foreach (var dpi in new[] { 96, 120, 144 })
                    {
                        var available = new Size(physical.Width * connection.DeviceDpi / dpi,
                            (physical.Height - 48) * connection.DeviceDpi / dpi);
                        connection.Size = new Size(Math.Min(available.Width, 885), Math.Min(available.Height, 480));
                        await Task.Yield();
                        Assert.False(Button(connection, "Yeniden Dene").Visible);
                        AssertControlsFit(connection,
                            dark ? "Açık temaya geç" : "Koyu temaya geç", "Çıkış");
                    }

                    var key = dark ? "Açık temaya geç" : "Koyu temaya geç";
                    var button = Field<SimpleButton>(connection, key);
                    Assert.Equal(key, button.AccessibleName);
                    Assert.True(button.Focus());
                    Assert.True(button.Focused);
                    button.PerformClick();
                    var restored = new DesktopAppearance(temporary);
                    restored.Load();
                    Assert.Equal(!dark, restored.Preferences.Dark);
                }
                connection.Close();

                using var login = new StaffLoginForm();
                login.Show();
                var username = Field<TextEdit>(login, "Kullanıcı Adı");
                var password = Field<TextEdit>(login, "Şifre");
                Assert.True(username.Focus());
                Assert.True(login.SelectNextControl(username, forward: true, tabStopOnly: true, nested: true, wrap: false));
                Assert.True(password.ContainsFocus);
                Assert.Equal(DialogResult.Cancel, login.CancelButton is SimpleButton cancel ? cancel.DialogResult : DialogResult.None);
            }
            finally
            {
                if (Directory.Exists(temporary)) Directory.Delete(temporary, recursive: true);
            }
        });
    }

    private static void AssertControlsFit(Form form, params string[] captions)
    {
        var area = form.RectangleToScreen(form.ClientRectangle);
        var occupied = new List<Rectangle>();
        foreach (var name in captions)
        {
            var button = Field<SimpleButton>(form, name);
            Assert.True(button.Visible && button.Enabled, name);
            var rectangle = button.RectangleToScreen(button.ClientRectangle);
            Assert.True(area.Contains(rectangle), $"{name}: {rectangle} outside {area}");
            Assert.DoesNotContain(occupied, other => other.IntersectsWith(rectangle));
            occupied.Add(rectangle);
        }
    }
}
