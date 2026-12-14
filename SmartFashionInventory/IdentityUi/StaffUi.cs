using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Services;

namespace SmartFashionInventory.IdentityUi;

internal static class StaffUi
{
    internal static readonly Color Accent = Color.FromArgb(153, 25, 55);
    internal static readonly Color Ink = Color.FromArgb(28, 29, 33);

    internal static TableLayoutPanel Layout(Control parent)
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(20), ColumnCount = 1,
            AutoScroll = true, AutoSize = false
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        parent.Controls.Add(layout);
        return layout;
    }

    internal static void Add(this TableLayoutPanel layout, Control control)
    {
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        control.Dock = DockStyle.Top;
        control.Margin = new Padding(0, 3, 0, 6);
        layout.Controls.Add(control, 0, layout.RowCount++);
    }

    internal static void Heading(TableLayoutPanel layout, string title)
    {
        var label = new LabelControl { Text = title, AutoSizeMode = LabelAutoSizeMode.Vertical };
        label.Appearance.Font = new Font("Segoe UI", 14, FontStyle.Bold);
        label.Appearance.ForeColor = Ink;
        layout.Add(label);
    }

    internal static TextEdit Field(TableLayoutPanel layout, string label, bool password = false, int max = 160)
    {
        var edit = new TextEdit { AccessibleName = label };
        edit.Properties.MaxLength = max;
        edit.Properties.UseSystemPasswordChar = password;
        layout.Add(new LabelControl { Text = label });
        layout.Add(edit);
        return edit;
    }

    internal static ComboBoxEdit Choice(TableLayoutPanel layout, string label)
    {
        var input = new ComboBoxEdit { AccessibleName = label };
        input.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        layout.Add(new LabelControl { Text = label });
        layout.Add(input);
        return input;
    }

    internal static void Fill(ComboBoxEdit input, IEnumerable<string> values)
    {
        input.Properties.Items.Clear();
        input.Properties.Items.AddRange(values.Cast<object>().ToArray());
        input.SelectedIndex = -1;
    }

    internal static SimpleButton Button(string title, bool primary = false)
    {
        var button = new SimpleButton { Text = title, AutoSize = true, MinimumSize = new Size(120, 32) };
        if (primary)
        {
            button.Appearance.ForeColor = Accent;
            button.Appearance.Font = new Font("Segoe UI", 9, FontStyle.Bold);
        }

        return button;
    }

    internal static FlowLayoutPanel Actions(TableLayoutPanel layout)
    {
        var panel = new FlowLayoutPanel { AutoSize = true, WrapContents = true };
        layout.Add(panel);
        return panel;
    }

    internal static string AccountStatus(int status) => status switch
    {
        0 => "Onay Bekliyor", 1 => "Aktif", 2 => "Askıya Alındı", 3 => "Reddedildi", _ => "Bilinmiyor"
    };

    internal static string RequestStatus(int status) => status switch
    {
        0 => "Onay Bekliyor", 1 => "Onaylandı", 2 => "Reddedildi", _ => "Bilinmiyor"
    };

    internal static string PermissionName(string permission) => permission switch
    {
        StaffPermissions.Review => "Başvuruları görüntüle",
        StaffPermissions.Recommend => "Başvuruya öneri yaz",
        StaffPermissions.Employees => "Çalışanları görüntüle",
        StaffPermissions.History => "İşlem geçmişini görüntüle",
        StaffPermissions.Manage => "Hesap ve görev yönetimi",
        StaffPermissions.Delegate => "Yetki devri",
        InventoryPermissions.CatalogRead => "Ürünleri görüntüle",
        InventoryPermissions.InventoryRead => "Konum stoklarını görüntüle",
        _ => permission
    };

    internal static bool CanWorkAt(int role, WorkLocation location) => role switch
    {
        3 or 4 or 5 => location.Kind == 2,
        6 => location.Kind == 1,
        _ => true
    };

    internal static void Note(IWin32Window owner, string text) =>
        XtraMessageBox.Show(owner, text, "SmartFashionInventory", MessageBoxButtons.OK, MessageBoxIcon.Information);

    internal static void Error(IWin32Window owner, Exception error) =>
        XtraMessageBox.Show(owner, error is StaffApiException
                ? error.Message : "İşlem tamamlanamadı.", "SmartFashionInventory", MessageBoxButtons.OK, MessageBoxIcon.Warning);
}
