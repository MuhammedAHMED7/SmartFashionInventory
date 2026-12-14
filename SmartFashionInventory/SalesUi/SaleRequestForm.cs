using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraTab;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.TransferUi;

namespace SmartFashionInventory.SalesUi;

internal sealed class SaleRequestForm : XtraForm
{
    private readonly SaleRequestDetail _detail;
    internal SalesAction? Action { get; private set; }

    internal SaleRequestForm(SaleRequestDetail detail)
    {
        _detail = detail;
        Text = "Satış Detayları";
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(1050, 600);
        MinimumSize = new Size(730, 420);
        StartPosition = FormStartPosition.CenterParent;
        var layout = Surface(this);
        var order = detail.Request;
        layout.Controls.Add(new LabelControl
        {
            Dock = DockStyle.Fill, AutoSizeMode = LabelAutoSizeMode.Vertical,
            Text = $"{order.Number} · {SalesWorkspace.StateLabel(order.Status)} · {order.Location}\nSatıcı: {order.Seller} · Toplam Tutar: {order.EstimatedKurus / 100m:N2} TL"
                + (order.Status == SaleStatus.NeedsReview ? "\nFiyat veya stok değişti. Talebi yeniden inceleyin." : "")
        }, 0, 0);
        var tabs = new XtraTabControl { Dock = DockStyle.Fill };
        layout.Controls.Add(tabs, 0, 1);
        AddGrid(tabs, "Ürün Listesi", detail.Items.Select(l => new
        {
            l.Sku, l.Name, l.Size, l.Color, l.Quantity, Quoted = l.QuotedKurus / 100m, Price = l.CurrentKurus / 100m,
            l.QuotedAvailable, l.Available, Changed = !l.Active ? "Pasif" : l.Changed ? "Değişti" : "Güncel"
        }).ToArray(), ("Sku", "SKU"), ("Name", "Ürün"), ("Size", "Beden"), ("Color", "Renk"), ("Quantity", "Adet"),
            ("Quoted", "Önceki Fiyat (TL)"), ("Price", "Güncel Fiyat (TL)"), ("QuotedAvailable", "Önceki Stok"),
            ("Available", "Kullanılabilir Stok"), ("Changed", "Ürün Durumu"));
        AddHistory(tabs, detail.History);
        var controls = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        layout.Controls.Add(controls, 0, 2);
        foreach (var action in detail.Actions)
        {
            var button = StaffUi.Button(SalesWorkspace.Caption(action), primary: action == SalesAction.Confirm);
            button.Click += (_, _) => { Action = action; DialogResult = DialogResult.OK; };
            controls.Controls.Add(button);
        }
        AddClose(this, controls);
    }

    internal SaleCommand? Command(IWin32Window owner)
    {
        if (Action is not { } action) return null;
        if (action == SalesAction.Send) return new SaleCommand(_detail.Version);
        using var editor = new StaffEditor(SalesWorkspace.Caption(action));
        editor.Fields.Add(new LabelControl { Text = _detail.Request.Number + " · " + _detail.Request.Location });
        var note = action != SalesAction.Confirm ? StaffUi.Field(editor.Fields, "Gerekçe", max: 500) : null;
        if (!editor.Confirm(owner)) return null;
        return new SaleCommand(_detail.Version, note?.Text);
    }

    internal static TableLayoutPanel Surface(Control form)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 3 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        form.Controls.Add(layout);
        return layout;
    }

    internal static void AddClose(Form form, Control panel)
    {
        var close = StaffUi.Button("Kapat");
        close.DialogResult = DialogResult.Cancel;
        form.CancelButton = close;
        panel.Controls.Add(close);
    }

    internal static void AddHistory(XtraTabControl tabs, SaleHistory[] events) =>
        AddGrid(tabs, "İşlem Geçmişi", events.Select(x => new
        {
            Action = SalesWorkspace.Caption(x.Action), x.Employee, At = x.At.ToLocalTime(), x.Note,
            Suggestion = x.Recommendation is true ? "Onay" : x.Recommendation is false ? "Ret" : ""
        }).ToArray(), ("Action", "İşlem"), ("Employee", "Personel"), ("At", "Tarih"), ("Note", "Gerekçe"), ("Suggestion", "Öneri"));

    internal static void AddGrid<T>(XtraTabControl tabs, string title, T[] rows, params (string Field, string Label)[] columns)
    {
        var tab = new XtraTabPage { Text = title };
        var grid = new GridControl { Dock = DockStyle.Fill, AccessibleName = title };
        StockRequestsForm.ConfigureGrid(grid, new GridView(), columns);
        grid.DataSource = rows;
        tab.Controls.Add(grid);
        tabs.TabPages.Add(tab);
    }
}
