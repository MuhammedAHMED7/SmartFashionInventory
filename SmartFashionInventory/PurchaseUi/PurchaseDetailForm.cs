using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraTab;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.TransferUi;

namespace SmartFashionInventory.PurchaseUi;

internal sealed class PurchaseDetailForm : XtraForm
{
    private readonly PurchaseOrderDetail _detail;
    internal PurchaseAction? Selected { get; private set; }

    internal PurchaseDetailForm(PurchaseOrderDetail detail)
    {
        _detail = detail;
        Text = "Sipariş Detayları";
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(1080, 630);
        MinimumSize = new Size(730, 450);
        StartPosition = FormStartPosition.CenterParent;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(12) };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(layout);
        var order = detail.Order;
        layout.Controls.Add(new LabelControl
        {
            Dock = DockStyle.Fill, AutoSizeMode = LabelAutoSizeMode.Vertical,
            Text = $"{order.Number} · {PurchaseWorkspace.State(order.Status)} · {order.Supplier} → {order.Warehouse}\n" +
                $"Sipariş: {order.OrderDate:d} · Tahmini teslim: {order.ExpectedDate?.ToString("d") ?? "Belirtilmedi"}\n" +
                $"Oluşturan: {detail.CreatedBy} · Onaylayan: {detail.ApprovedBy ?? "—"}\n" +
                $"Toplam: {order.OrderedTotalKurus / 100m:N2} TL · Onaylanan: {order.ApprovedTotalKurus / 100m:N2} TL"
                + (detail.Note is null ? "" : $"\nAçıklama: {detail.Note}")
        }, 0, 0);

        var tabs = new XtraTabControl { Dock = DockStyle.Fill };
        layout.Controls.Add(tabs, 0, 1);
        AddGrid(tabs, "Sipariş Kalemleri", detail.Items.Select(x => new
        {
            x.Sku, x.Name, x.Requested, x.Approved, x.Received, x.Cancelled, x.Remaining, Unit = x.UnitCostKurus / 100m,
            Total = x.OrderedTotalKurus / 100m
        }).ToArray(), ("Sku", "SKU"), ("Name", "Ürün"), ("Requested", "İstenen"), ("Approved", "Onaylanan"),
            ("Received", "Teslim Alınan"), ("Cancelled", "İptal"), ("Remaining", "Kalan"), ("Unit", "Birim Alış (TL)"), ("Total", "Toplam (TL)"));
        AddGrid(tabs, "Teslimat Geçmişi", detail.Receipts.SelectMany(receipt => receipt.Items.Select(x => new
        {
            receipt.Document, x.Sku, x.Quantity, Unit = x.UnitCostKurus / 100m, Total = x.Quantity * x.UnitCostKurus / 100m,
            receipt.Employee, At = receipt.ReceivedAt.ToLocalTime(), receipt.Note, x.MovementId, x.CorrectionMovementId
        })).ToArray(), ("Document", "Belge No"), ("Sku", "SKU"), ("Quantity", "Miktar"), ("Unit", "Birim Alış (TL)"),
            ("Total", "Toplam (TL)"), ("Employee", "Alan Personel"), ("At", "Teslimat Zamanı"), ("Note", "Not / Fark"),
            ("MovementId", "Stok Hareket No"), ("CorrectionMovementId", "Karşı Hareket No"));
        AddGrid(tabs, "Karar ve İşlem Geçmişi", detail.History.Select(x => new
        {
            Action = PurchaseWorkspace.Caption(x.Action), Status = PurchaseWorkspace.State(x.Status), x.Employee,
            At = x.At.ToLocalTime(), x.Note, x.Document,
            Recommendation = x.RecommendedApproval is true ? "Onay" : x.RecommendedApproval is false ? "Ret" : "",
            Difference = string.Join(", ", x.Differences.Select(d => (detail.Items.FirstOrDefault(l => l.ProductId == d.ProductId)?.Sku ?? d.ProductId.ToString()) + ": " + d.Quantity))
        }).ToArray(), ("Action", "İşlem"), ("Status", "Durum"), ("Employee", "Personel"), ("At", "Zaman"),
            ("Recommendation", "Öneri"), ("Note", "Gerekçe"), ("Document", "Belge No"), ("Difference", "Eksik Miktar"));

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        foreach (var action in detail.Actions)
        {
            var button = StaffUi.Button(PurchaseWorkspace.Caption(action), primary: true);
            button.Click += (_, _) => { Selected = action; DialogResult = DialogResult.OK; };
            buttons.Controls.Add(button);
        }
        var close = StaffUi.Button("Kapat");
        close.DialogResult = DialogResult.Cancel;
        buttons.Controls.Add(close);
        CancelButton = close;
        layout.Controls.Add(buttons, 0, 2);
    }

    internal PurchaseOrderCommand? Command(IWin32Window owner)
    {
        if (Selected is not { } action) return null;
        using var editor = new StaffEditor(PurchaseWorkspace.Caption(action));
        editor.Fields.Add(new LabelControl { Text = _detail.Order.Number + " · " + _detail.Order.Warehouse });
        var note = StaffUi.Field(editor.Fields, "Not / Gerekçe", max: 500);
        var delivery = action is PurchaseAction.Receive or PurchaseAction.ReportDifference;
        var document = delivery ? StaffUi.Field(editor.Fields, "Teslim Belge Numarası", max: 100) : null;
        CheckEdit? recommendation = null;
        if (action == PurchaseAction.Recommend)
        {
            recommendation = new CheckEdit { Text = "Onay öneriyorum", Checked = true };
            editor.Fields.Add(recommendation);
        }
        var inputs = new List<(int Id, SpinEdit Entry)>();
        if (delivery || action == PurchaseAction.Approve)
        {
            foreach (var item in _detail.Items)
            {
                var maximum = delivery ? item.Remaining : item.Requested;
                if (maximum == 0) continue;
                editor.Fields.Add(new LabelControl { Text = $"{item.Sku} · {item.Name} (en çok {maximum})" });
                var qty = NewStockRequestForm.Quantity(0, maximum, action == PurchaseAction.Approve ? maximum : 0);
                qty.AccessibleName = item.Sku + " Miktar";
                editor.Fields.Add(qty);
                inputs.Add((item.ProductId, qty));
            }
        }
        if (!editor.Confirm(owner)) return null;
        var lines = inputs.Where(x => action == PurchaseAction.Approve || x.Entry.Value > 0)
            .Select(x => new PurchaseQuantity(x.Id, (int)x.Entry.Value)).ToArray();
        if (delivery && (lines.Length == 0 || string.IsNullOrWhiteSpace(document?.Text)))
        {
            StaffUi.Note(owner, "Belge numarası ve en az bir pozitif miktar girin.");
            return null;
        }
        return new PurchaseOrderCommand(_detail.Version, note.Text, document?.Text,
            lines.Length == 0 ? null : lines, recommendation?.Checked);
    }

    private static void AddGrid<T>(XtraTabControl tabs, string title, T[] data, params (string Field, string Label)[] columns)
    {
        var tab = new XtraTabPage { Text = title };
        var grid = new GridControl { Dock = DockStyle.Fill, AccessibleName = title };
        StockRequestsForm.ConfigureGrid(grid, new GridView(), columns);
        grid.DataSource = data;
        tab.Controls.Add(grid);
        tabs.TabPages.Add(tab);
    }
}
