using DevExpress.XtraEditors;
using DevExpress.XtraTab;

namespace SmartFashionInventory.InventoryUi;

internal sealed partial class CatalogWorkspace
{
    private XtraTabControl tabs = null!;
    private FlowLayoutPanel filters = null!;
    private FlowLayoutPanel actions = null!;
    private LabelControl status = null!;

    private void InitializeComponent()
    {
        tabs = new XtraTabControl { Dock = DockStyle.Fill };
        filters = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, AutoScroll = true, WrapContents = true };
        actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, AutoScroll = true, WrapContents = true };
        status = new LabelControl { AutoSizeMode = LabelAutoSizeMode.Vertical, Dock = DockStyle.Fill, AccessibleName = "Durum" };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(12) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(filters, 0, 0);
        layout.Controls.Add(tabs, 0, 1);
        layout.Controls.Add(actions, 0, 2);
        layout.Controls.Add(status, 0, 3);
        Controls.Add(layout);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(1100, 650);
        MinimumSize = new Size(720, 440);
        StartPosition = FormStartPosition.CenterParent;
        Text = "Katalog ve Stok";
    }
}
