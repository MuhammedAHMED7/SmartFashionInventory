using System.Net.Http;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraTab;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Services;

using SmartFashionInventory.Presentation;

namespace SmartFashionInventory.IdentityUi;

internal sealed class StaffManagementForm : CrimsonForm
{
    private readonly StaffApiClient _client;
    private readonly StaffProfile _profile;
    private readonly XtraTabControl _tabs = new() { Dock = DockStyle.Fill };
    private readonly List<Func<Task>> _reload = [];
    private RegistrationOptions? _options;
    private int? _targetRequest;

    public StaffManagementForm()
    {
        _client = null!;
        _profile = null!;
        Text = "Çalışan Yönetimi";
        ClientSize = new Size(1040, 600);
        MinimumSize = new Size(720, 490);
        StartPosition = FormStartPosition.CenterParent;
        _tabs.Margin = new Padding(CrimsonTheme.Gap);
        var workspace = new Panel { Dock = DockStyle.Fill, Padding = new Padding(CrimsonTheme.Gutter) };
        workspace.Controls.Add(_tabs);
        Controls.Add(workspace);
    }

    public StaffManagementForm(StaffApiClient client, StaffProfile profile, int? target = null) : this()
    {
        _client = client;
        _profile = profile;
        _targetRequest = target;
        if (Has(StaffPermissions.Review)) AddRequestPage();
        if (Has(StaffPermissions.Employees)) AddEmployeePage();
        if (Has(StaffPermissions.Delegate)) AddDelegationPages();
        AddLocationsPage();
        if (Has(StaffPermissions.History)) AddHistoryPage();
        Shown += async (_, _) => await RunAsync(ReloadAsync);
    }

    private bool Has(string permission) => _profile.Permissions.Contains(permission, StringComparer.Ordinal);

    private void AddRequestPage()
    {
        var page = CreatePage<StaffRequest>("Çalışan Onayları · Bekleyen Başvurular",
            (nameof(StaffRequest.DisplayName), "Ad Soyad"), (nameof(StaffRequest.Username), "Kullanıcı Adı"),
            ("RequestedRole.Name", "Talep Edilen Görev"), ("RequestedLocation.Name", "Talep Edilen Konum"));
        page.AddStatus(nameof(StaffRequest.Status), StaffUi.RequestStatus);
        page.AddButton("Önerileri Gör", () =>
        {
            var row = page.Selected();
            var reviews = row.Reviews.Select(r => $"{r.ReviewerName} · {(r.RecommendApproval ? "Kabul" : "Ret")} · {r.Reason}");
            StaffUi.Note(this, string.Join(Environment.NewLine, new[] { StaffUi.RequestStatus(row.Status) }.Concat(reviews)));
            return Task.CompletedTask;
        });
        if (Has(StaffPermissions.Recommend))
        {
            page.AddButton("Kabul Öner", () => RecommendAsync(page.Selected(), true));
            page.AddButton("Ret Öner", () => RecommendAsync(page.Selected(), false));
        }
        if (Has(StaffPermissions.Manage))
        {
            page.AddButton("Onayla", () => DecideAsync(page.Selected(), true));
            page.AddButton("Reddet", () => DecideAsync(page.Selected(), false));
        }
        if (_targetRequest is not null)
            page.AddButton("Tüm Başvurular", () => { _targetRequest = null; return Task.CompletedTask; });
        _reload.Add(async () =>
            page.Data.DataSource = _targetRequest is int key ? new[] { await _client.GetAsync<StaffRequest>($"/staff/requests/{key}") }
                : await _client.GetAsync<StaffRequest[]>("/staff/requests"));
    }

    private void AddEmployeePage()
    {
        var page = CreatePage<EmployeeRow>("Çalışanlar",
            (nameof(EmployeeRow.DisplayName), "Ad Soyad"), (nameof(EmployeeRow.Username), "Kullanıcı Adı"),
            (nameof(EmployeeRow.RoleName), "Görev"), (nameof(EmployeeRow.WorkEmail), "İş E-postası"));
        page.AddStatus(nameof(EmployeeRow.Status), StaffUi.AccountStatus);
        page.AddButton("Hesap Bilgisi", () =>
        {
            var row = page.Selected();
            StaffUi.Note(this, StaffUi.AccountStatus(row.Status) + ". " + string.Join(", ", row.Locations.Select(s => s.Name)));
            return Task.CompletedTask;
        });
        if (Has(StaffPermissions.Manage))
        {
            page.AddButton("Görev ve Konumu Değiştir", () => AssignAsync(page.Selected()));
            page.AddButton("Askıya Al", () => SuspendAsync(page.Selected(), true));
            page.AddButton("Yeniden Etkinleştir", () => SuspendAsync(page.Selected(), false));
            page.AddButton("Yönetimi Devret", () => StartTransferAsync(page.Selected()));
        }
        BindPage(page, "/staff/employees");
    }

    private void AddDelegationPages()
    {
        var assistants = CreatePage<EmployeeRow>("Yönetici Yardımcıları",
            (nameof(EmployeeRow.DisplayName), "Ad Soyad"), (nameof(EmployeeRow.Username), "Kullanıcı Adı"),
            (nameof(EmployeeRow.WorkEmail), "İş E-postası"));
        assistants.AddButton("Yetki Ver", () => GrantAsync(assistants.Selected()));
        BindPage(assistants, "/staff/employees?roleId=2");

        var grants = CreatePage<DelegationRow>("Rol ve Yetki Yönetimi", (nameof(DelegationRow.UserId), "Çalışan No"),
            (nameof(DelegationRow.Permission), "Yetki"), (nameof(DelegationRow.LocationId), "Konum No"),
            (nameof(DelegationRow.ExpiresAt), "Bitiş (UTC)"), (nameof(DelegationRow.RevokedAt), "Kaldırılma (UTC)"));
        grants.AddButton("Yetkiyi Kaldır", async () =>
            await _client.SendAsync(HttpMethod.Post, $"/staff/delegations/{grants.Selected().Id}/revocation", new { }));
        BindPage(grants, "/staff/delegations");
    }

    private void AddLocationsPage()
    {
        var page = CreatePage<WorkLocation>("Çalışma Konumları", (nameof(WorkLocation.Id), "Konum No"), (nameof(WorkLocation.Name), "Konum"));
        _reload.Add(async () => page.Data.DataSource = await _client.GetAsync<WorkLocation[]>("/me/locations"));
        page.AddButton("Yenile", () => Task.CompletedTask);
    }

    private void AddHistoryPage()
    {
        var page = CreatePage<IdentityAuditRow>("İşlem Geçmişi", (nameof(IdentityAuditRow.OccurredAt), "Zaman (UTC)"),
            (nameof(IdentityAuditRow.Action), "İşlem"), (nameof(IdentityAuditRow.ActorUserId), "İşlemi Yapan"),
            (nameof(IdentityAuditRow.LocationId), "Konum No"), (nameof(IdentityAuditRow.Reference), "Referans"));
        BindPage(page, "/staff/history");
    }

    private async Task RecommendAsync(StaffRequest row, bool approve)
    {
        using var editor = new StaffEditor("Başvuru Önerisi");
        var reason = StaffUi.Field(editor.Fields, "Gerekçe", max: 500);
        if (editor.Confirm(DialogOwner))
            await _client.SendAsync(HttpMethod.Post, $"/staff/requests/{row.Id}/recommendation", new RecommendAccount(approve, reason.Text));
    }

    private async Task DecideAsync(StaffRequest row, bool approve)
    {
        using var editor = new StaffEditor(approve ? "Başvuruyu Onayla" : "Başvuruyu Reddet");
        var reason = StaffUi.Field(editor.Fields, "Karar Gerekçesi", max: 500);
        var pick = approve ? AddAssignment(editor, row.RequestedRole.Id, row.RequestedLocation is null ? [] : [row.RequestedLocation.Id]) : null;
        if (!editor.Confirm(DialogOwner)) return;

        var assignment = pick?.Invoke();
        await _client.SendAsync(HttpMethod.Post, $"/staff/requests/{row.Id}/decision",
            new DecideAccount(approve, assignment?.RoleId, assignment?.LocationIds, reason.Text));
    }

    private async Task AssignAsync(EmployeeRow employee)
    {
        using var editor = new StaffEditor("Görev ve Çalışma Konumları");
        var pick = AddAssignment(editor, employee.RoleId, employee.Locations.Select(l => l.Id).ToArray());
        if (editor.Confirm(DialogOwner))
            await _client.SendAsync(HttpMethod.Put, $"/staff/employees/{employee.Id}/assignment", pick());
    }

    private async Task SuspendAsync(EmployeeRow employee, bool suspended)
    {
        var verb = suspended ? "askıya alınsın mı" : "yeniden etkinleştirilsin mi";
        if (XtraMessageBox.Show(this, $"{employee.DisplayName} {verb}?", Text, MessageBoxButtons.YesNo,
                MessageBoxIcon.Question) == DialogResult.Yes)
            await _client.SendAsync(HttpMethod.Put, $"/staff/employees/{employee.Id}/suspension", new SetEmployeeSuspension(suspended));
    }

    private async Task StartTransferAsync(EmployeeRow employee)
    {
        using var editor = new StaffEditor($"{employee.DisplayName} · Yönetim Devri");
        var password = StaffUi.Field(editor.Fields, "Yönetici şifresi", password: true, max: 128);
        if (!editor.Confirm(DialogOwner)) return;

        var code = await _client.PostAsync<ManagerTransfer>("/staff/authority/transfer",
            new StartManagerTransfer(employee.Id, password.Text));
        StaffDashboard.ShowCode(this, "Devir Kodu", code.Code, code.ExpiresAt);
    }

    private async Task GrantAsync(EmployeeRow employee)
    {
        using var editor = new StaffEditor($"{employee.DisplayName} · Yetki Devri");
        var permission = StaffUi.Choice(editor.Fields, "Yetki");
        var site = StaffUi.Choice(editor.Fields, "Çalışma Konumu");
        string[] choices = [StaffPermissions.Employees, StaffPermissions.History, InventoryPermissions.CatalogRead, InventoryPermissions.InventoryRead, TransferPermissions.Review, PurchasePermissions.Review, SalesPermissions.Review];
        StaffUi.Fill(permission, choices.Select(StaffUi.PermissionName));
        StaffUi.Fill(site, employee.Locations.Select(location => location.Name));
        editor.Fields.Add(new LabelControl { Text = "Bitiş zamanı (yerel)" });
        var expiry = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "dd.MM.yyyy HH:mm", Value = DateTime.Now.AddDays(1) };
        editor.Fields.Add(expiry);
        if (!editor.Confirm(DialogOwner)) return;
        if (permission.SelectedIndex < 0 || site.SelectedIndex < 0)
            throw new InvalidOperationException("Yetki ve konum seçin.");

        await _client.SendAsync(HttpMethod.Post, "/staff/delegations", new GrantDelegation(employee.Id,
            choices[permission.SelectedIndex], employee.Locations[site.SelectedIndex].Id, new DateTimeOffset(expiry.Value)));
    }

    private Func<AssignEmployee> AddAssignment(StaffEditor editor, int? initialRole, int[] selectedIds)
    {
        var options = _options ?? throw new InvalidOperationException("Görev seçenekleri hazır değil.");
        var role = StaffUi.Choice(editor.Fields, "Atanacak Görev");
        StaffUi.Fill(role, options.Roles.Select(item => item.Name));
        editor.Fields.Add(new LabelControl { Text = "Çalışma Konumları" });
        var choices = new CheckedListBoxControl { CheckOnClick = true, Height = 115, AccessibleName = "Çalışma Konumları" };
        editor.Fields.Add(choices);
        WorkLocation[] filtered = [];
        role.SelectedIndexChanged += (_, _) =>
        {
            choices.Items.Clear();
            filtered = role.SelectedIndex < 0 ? [] : options.Locations.Where(item =>
                StaffUi.CanWorkAt(options.Roles[role.SelectedIndex].Id, item)).ToArray();
            foreach (var location in filtered)
                choices.Items.Add(location.Name, selectedIds.Contains(location.Id) ? CheckState.Checked : CheckState.Unchecked);
        };
        role.SelectedIndex = Array.FindIndex(options.Roles, item => item.Id == initialRole);
        return () =>
        {
            if (role.SelectedIndex < 0)
                throw new InvalidOperationException("Atanacak görevi seçin.");

            int[] locations = Enumerable.Range(0, filtered.Length).Where(index => choices.GetItemChecked(index))
                .Select(index => filtered[index].Id).ToArray();
            return new AssignEmployee(options.Roles[role.SelectedIndex].Id, locations);
        };
    }

    private async Task ReloadAsync()
    {
        _options ??= await _client.RegistrationOptionsAsync();
        foreach (var refresh in _reload)
            await refresh();
    }

    private async Task RunAsync(Func<Task> action)
    {
        if (!_tabs.Enabled) return;

        _tabs.Enabled = false;
        try { await action(); }
        catch (Exception error)
        {
            if (!IsDisposed) StaffUi.Error(this, error);
        }
        finally
        {
            if (!IsDisposed) _tabs.Enabled = true;
        }
    }

    private void BindPage<T>(ManagementPage<T> page, string url) where T : class
    {
        var offset = 0;
        var pageSize = 100;
        var separator = url.Contains('?') ? '&' : '?';
        T[] rows = [];
        async Task Read()
        {
            rows = await _client.GetAsync<T[]>($"{url}{separator}offset={offset}");
            page.Data.DataSource = rows;
        }

        _reload.Add(Read);
        page.AddButton("Yenile", () => Task.CompletedTask);
        page.AddButton("Önceki Sayfa", () =>
        {
            offset = Math.Max(0, offset - pageSize);
            return Task.CompletedTask;
        });
        page.AddButton("Sonraki Sayfa", () =>
        {
            if (rows.Length == pageSize) offset += pageSize;
            return Task.CompletedTask;
        });
    }

    private ManagementPage<T> CreatePage<T>(string text, params (string Field, string Caption)[] columns) where T : class
    {
        var page = new XtraTabPage { Text = text };
        var grid = new GridControl { Dock = DockStyle.Fill };
        var view = new GridView(grid);
        grid.MainView = view;
        grid.ViewCollection.Add(view);
        view.OptionsBehavior.Editable = false;
        view.OptionsView.ShowGroupPanel = false;
        view.OptionsView.ShowAutoFilterRow = true;
        foreach (var (field, caption) in columns)
            view.Columns.AddVisible(field, caption);
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(6) };
        var host=Studio.Line(100);
        page.Controls.Add(host);
        host.Controls.Add(grid,0,0);
        Studio.Pair(host,grid,0,Studio.Inspector(grid,view,"Seçili kayıt","staff"),29);
        page.Controls.Add(bar);
        _tabs.TabPages.Add(page);
        return new ManagementPage<T>(grid, view, bar, async work => await RunAsync(async () =>
        {
            await work();
            await ReloadAsync();
        }));
    }

    private sealed record ManagementPage<T>(GridControl Data, GridView View, FlowLayoutPanel Buttons, Func<Func<Task>, Task> Execute)
        where T : class
    {
        public T Selected() => View.GetFocusedRow() as T ?? throw new InvalidOperationException("Bir kayıt seçin.");

        public void AddStatus(string field, Func<int, string> label)
        {
            var column = View.Columns.AddVisible(field, "Durum");
            View.CustomColumnDisplayText += (_, args) =>
            {
                if (args.Column == column && args.Value is int status)
                    args.DisplayText = label(status);
            };
        }

        public void AddButton(string title, Func<Task> handler)
        {
            var button = StaffUi.Button(title);
            button.Click += async (_, _) => await Execute(handler);
            Buttons.Controls.Add(button);
        }
    }
}
