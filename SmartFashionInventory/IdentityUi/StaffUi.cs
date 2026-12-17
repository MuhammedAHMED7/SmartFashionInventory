using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Services;
using SmartFashionInventory.Presentation;

namespace SmartFashionInventory.IdentityUi;

internal static class StaffUi
{

    internal static TableLayoutPanel Layout(Control parent, bool themedScroll = false)
    {
        if (themedScroll)
        {
            var scroll = new XtraScrollableControl { Dock = DockStyle.Fill, AutoScroll = true };
            parent.Controls.Add(scroll);
            parent = scroll;
        }
        var layout = new TableLayoutPanel
        {
            Dock = themedScroll ? DockStyle.Top : DockStyle.Fill, Padding = new Padding(CrimsonTheme.Gutter), ColumnCount = 1,
            AutoScroll = !themedScroll, AutoSize = themedScroll
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        parent.Controls.Add(layout);
        return layout;
    }

    internal static void Add(this TableLayoutPanel layout, Control control)
    {
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        control.Dock = DockStyle.Top;
        control.Margin = new Padding(0, CrimsonTheme.Gap / 2, 0, CrimsonTheme.Gap);
        control.TabIndex = layout.RowCount;
        layout.Controls.Add(control, 0, layout.RowCount++);
    }

    internal static void Heading(TableLayoutPanel layout, string title)
    {
        layout.Add(DesktopLayout.Section(title));
    }

    internal static TextEdit Field(TableLayoutPanel layout, string label, bool password = false, int max = 160)
    {
        var edit = new TextEdit { AccessibleName = label };
        edit.Properties.MaxLength = max;
        edit.Properties.UseSystemPasswordChar = password;
        AddField(layout, label, edit);
        return edit;
    }

    internal static ComboBoxEdit Choice(TableLayoutPanel layout, string label)
    {
        var input = ChoiceEditor(label);
        AddField(layout, label, input);
        return input;
    }

    internal static ComboBoxEdit ChoiceEditor(string label)
    {
        var input = new ComboBoxEdit { AccessibleName = label };
        input.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        return input;
    }

    private static void AddField(TableLayoutPanel layout, string caption, BaseEdit editor)
    {
        var label = CrimsonTheme.Label(caption, CrimsonTheme.Strong);
        layout.Add(label);
        label.Margin = new Padding(0, CrimsonTheme.Unit, 0, 0);
        layout.Add(editor);
        editor.Margin = new Padding(0, CrimsonTheme.Unit / 2, 0, CrimsonTheme.Gap);
    }

    internal static void Fill(ComboBoxEdit input, IEnumerable<string> values)
    {
        input.Properties.Items.Clear();
        input.Properties.Items.AddRange(values.Cast<object>().ToArray());
        input.SelectedIndex = -1;
    }

    internal static SimpleButton Button(string title, bool primary = false)
    {
        var button = new SimpleButton
        {
            Text = title, AccessibleName = title, AutoSize = true,
            MinimumSize = new Size(104, CrimsonTheme.ActionHeight),
            Margin = new Padding(0, 0, CrimsonTheme.Gap, CrimsonTheme.Gap / 2)
        };
        CrimsonTheme.WithButton(button, primary);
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
        XtraMessageBox.Show(owner, text, DesktopPreferences.ApplicationName, MessageBoxButtons.OK, MessageBoxIcon.Information);

    internal static string ErrorMessage(Exception error) =>
        error is StaffApiException ? error.Message : "İşlem tamamlanamadı.";

    internal static void Error(IWin32Window owner, Exception error) =>
        XtraMessageBox.Show(owner, ErrorMessage(error), DesktopPreferences.ApplicationName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
}
