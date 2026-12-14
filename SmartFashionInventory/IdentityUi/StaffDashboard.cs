using System.Net.Http;
using DevExpress.XtraEditors;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Services;

namespace SmartFashionInventory.IdentityUi;

internal sealed class StaffDashboard : XtraForm
{
    public StaffDashboard(StaffApiClient client, StaffProfile profile)
    {
        Text = profile.Role.Code switch
        {
            "manager" => "Yönetim Paneli",
            "assistant-manager" => "Yönetici Yardımcısı Paneli",
            "department-supervisor" => "Reyon Paneli",
            "salesperson" => "Satıcı Paneli",
            "cashier" => "Kasa Paneli",
            "warehouse-supervisor" => "Depo Paneli",
            "purchasing-officer" => "Satın Alma Paneli",
            _ => "Personel Paneli"
        };
        ClientSize = new Size(720, 440);
        MinimumSize = new Size(540, 350);
        StartPosition = FormStartPosition.CenterParent;
        var layout = StaffUi.Layout(this);
        StaffUi.Heading(layout, Text);
        layout.Add(new LabelControl { Text = $"Çalışan: {profile.DisplayName}" });
        layout.Add(new LabelControl { Text = $"Görev: {profile.Role.Name}" });
        var sites = profile.Locations.Select(location => location.Name).ToArray();
        layout.Add(new LabelControl
        {
            Text = "Çalışma Konumları: " + (sites.Length == 0 ? "Atama yok" : string.Join(", ", sites)),
            AutoSizeMode = LabelAutoSizeMode.Vertical
        });
        var actions = StaffUi.Actions(layout);
        AttachOperations(client, actions);
        if (profile.Permissions.Any(p => p is InventoryPermissions.CatalogRead or InventoryPermissions.InventoryRead))
        {
            var inventory = StaffUi.Button("Katalog ve Stok", primary: true);
            inventory.Click += (_, _) =>
            {
                using var window = new InventoryUi.CatalogWorkspace(client, profile);
                window.ShowDialog(this);
            };
            actions.Controls.Add(inventory);
        }
        if (profile.Permissions.Any(p => p is TransferPermissions.Request or TransferPermissions.Warehouse or TransferPermissions.Review))
        {
            var transfers = StaffUi.Button("Stok Talepleri", primary: true);
            transfers.Click += (_, _) =>
            {
                using var window = new TransferUi.StockRequestsForm(client, profile);
                window.ShowDialog(this);
            };
            actions.Controls.Add(transfers);
        }
        if (profile.Permissions.Any(p => p is PurchasePermissions.Manage or PurchasePermissions.Review or PurchasePermissions.Receive or PurchasePermissions.Decide))
        {
            var purchasing = StaffUi.Button("Satın Alma", primary: true);
            purchasing.Click += (_, _) =>
            {
                using var window = new PurchaseUi.PurchaseWorkspace(client, profile);
                window.ShowDialog(this);
            };
            actions.Controls.Add(purchasing);
        }
        if (profile.Permissions.Any(p => p is SalesPermissions.Sell or SalesPermissions.Checkout or SalesPermissions.Review or SalesPermissions.DecideReturn))
        {
            var sales = StaffUi.Button("Satış ve Kasa", primary: true);
            sales.Click += (_, _) =>
            {
                using var window = new SalesUi.SalesWorkspace(client, profile);
                window.ShowDialog(this);
            };
            actions.Controls.Add(sales);
        }
        if (profile.Permissions.Any(p => p is StaffPermissions.Review or StaffPermissions.Employees or StaffPermissions.History or StaffPermissions.Delegate))
        {
            var manage = StaffUi.Button("Çalışan Yönetimi", primary: true);
            manage.Click += (_, _) =>
            {
                using var window = new StaffManagementForm(client, profile);
                window.ShowDialog(this);
            };
            actions.Controls.Add(manage);
        }

        if (profile.Role.Code != "manager")
        {
            var accept = StaffUi.Button("Yönetim Devrini Kabul Et");
            accept.Click += async (_, _) =>
            {
                using var editor = new StaffEditor("Yönetim Devrini Kabul Et");
                var code = StaffUi.Field(editor.Fields, "Tek kullanımlık devir kodu", password: true, max: 64);
                var password = StaffUi.Field(editor.Fields, "Geçerli şifre", password: true, max: 128);
                if (!editor.Confirm(this)) return;

                try
                {
                    var recovery = await client.PostAsync<ManagerRecovery>("/staff/authority/acceptance",
                        new AcceptManagerTransfer(code.Text.Trim(), password.Text));
                    ShowCode(this, "Yeni Kurtarma Kodu", recovery.Code, recovery.ExpiresAt);
                    client.ForgetSession();
                    Close();
                }
                catch (Exception error) { StaffUi.Error(this, error); }
            };
            actions.Controls.Add(accept);
        }

        var change = StaffUi.Button("Şifreyi Değiştir");
        change.Click += async (_, _) =>
        {
            using var editor = new StaffEditor("Şifreyi Değiştir");
            var current = StaffUi.Field(editor.Fields, "Geçerli şifre", password: true, max: 128);
            var next = StaffUi.Field(editor.Fields, "Yeni şifre", password: true, max: 128);
            var repeat = StaffUi.Field(editor.Fields, "Şifre Tekrarı", password: true, max: 128);
            if (!editor.Confirm(this)) return;

            try
            {
                await client.SendAsync(HttpMethod.Post, "/auth/password", new ChangeStaffPassword(current.Text, next.Text, repeat.Text));
                client.ForgetSession();
                StaffUi.Note(this, "Şifreniz değiştirildi. Yeniden giriş yapın.");
                Close();
            }
            catch (Exception error) { StaffUi.Error(this, error); }
        };
        actions.Controls.Add(change);

        var signOut = StaffUi.Button("Çıkış Yap");
        signOut.Click += (_, _) => Close();
        actions.Controls.Add(signOut);
    }

    private void AttachOperations(StaffApiClient client, FlowLayoutPanel actions)
    {
        var inbox = StaffUi.Button("Bildirimler", primary: true);
        var reports = StaffUi.Button("Raporlar");
        var metrics = StaffUi.Button("Gösterge Paneli");
        actions.Controls.AddRange([inbox, reports, metrics]);
        OperationsUi.NoticeForm? open = null;
        var updating = false;
        void Refresh()
        {
            if (IsDisposed || !IsHandleCreated) return;
            try
            {
                BeginInvoke((Action)(async () =>
                {
                    if (updating) return;
                    updating = true;
                    try
                    {
                        var count = await client.GetAsync<NoticeCount>("/notifications/count");
                        if (!IsDisposed) inbox.Text = count.Unread == 0 ? "Bildirimler" : $"Bildirimler ({count.Unread})";
                        open?.RefreshFromSignal();
                    }
                    catch (Exception) { }
                    finally { updating = false; }
                }));
            }
            catch (InvalidOperationException) when (IsDisposed || !IsHandleCreated) { }
        }
        OperationsUi.RealtimeNotices? live = null;
        Shown += (_, _) => { live = new OperationsUi.RealtimeNotices(client, Refresh); live.Start(); };
        FormClosed += async (_, _) => { if (live is not null) await live.DisposeAsync(); };
        inbox.Click += (_, _) =>
        {
            using var center = new OperationsUi.NoticeForm(client, Refresh);
            open = center;
            try { center.ShowDialog(this); }
            finally { open = null; }
        };
        reports.Click += (_, _) =>
        {
            using var window = new OperationsUi.ReportForm(client);
            window.ShowDialog(this);
        };
        metrics.Click += (_, _) =>
        {
            using var window = new OperationsUi.ReportForm(client, dashboard: true);
            window.ShowDialog(this);
        };
    }

    internal static void ShowCode(IWin32Window owner, string title, string value, DateTimeOffset expiry)
    {
        using var editor = new StaffEditor(title);
        var code = StaffUi.Field(editor.Fields, title, max: 100);
        code.Text = value;
        code.Properties.ReadOnly = true;
        editor.Fields.Add(new LabelControl { Text = $"Son kullanım: {expiry.ToLocalTime():g}. Kodu güvenli olarak saklayın." });
        editor.Confirm(owner);
        code.Text = string.Empty;
    }
}

internal sealed class StaffEditor : XtraForm
{
    public StaffEditor(string title)
    {
        Text = title;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(570, 460);
        Fields = StaffUi.Layout(this);
    }

    public TableLayoutPanel Fields { get; }

    public bool Confirm(IWin32Window owner)
    {
        var actions = StaffUi.Actions(Fields);
        var ok = StaffUi.Button("Tamam", primary: true);
        ok.DialogResult = DialogResult.OK;
        var cancel = StaffUi.Button("Vazgeç");
        cancel.DialogResult = DialogResult.Cancel;
        actions.Controls.Add(ok);
        actions.Controls.Add(cancel);
        AcceptButton = ok;
        CancelButton = cancel;
        return ShowDialog(owner) == DialogResult.OK;
    }
}
