using DevExpress.XtraEditors;
using DevExpress.XtraGrid;

namespace SmartFashionInventory.TransferUi;

internal sealed partial class StockRequestsForm
{
    private TableLayoutPanel layout = null!;
    private FlowLayoutPanel filters = null!;
    private FlowLayoutPanel buttons = null!;
    private GridControl grid = null!;
    private LabelControl status = null!;

    private void InitializeComponent()
    {
        layout = new TableLayoutPanel();
        filters = new FlowLayoutPanel();
        buttons = new FlowLayoutPanel();
        grid = new GridControl();
        status = new LabelControl();
        SuspendLayout();
        layout.Dock = DockStyle.Fill;
        layout.Padding = new Padding(12);
        layout.ColumnCount = 1;
        layout.RowCount = 4;
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        filters.Dock = DockStyle.Fill;
        filters.AutoSize = true;
        buttons.Dock = DockStyle.Fill;
        buttons.AutoSize = true;
        grid.Dock = DockStyle.Fill;
        grid.AccessibleName = "Stok talebi sonuçları";
        status.Dock = DockStyle.Fill;
        status.AutoSizeMode = LabelAutoSizeMode.Vertical;
        status.AccessibleName = "Durum";
        layout.Controls.Add(filters, 0, 0);
        layout.Controls.Add(grid, 0, 1);
        layout.Controls.Add(buttons, 0, 2);
        layout.Controls.Add(status, 0, 3);
        Controls.Add(layout);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(1100, 650);
        MinimumSize = new Size(730, 440);
        StartPosition = FormStartPosition.CenterParent;
        Text = "Stok Talepleri";
        ResumeLayout(false);
    }
}
