using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraTab;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.IdentityUi;

namespace SmartFashionInventory.TransferUi;

internal sealed class StockRequestDetailForm : XtraForm
{
    private readonly StockRequestDetail _detail;
    internal TransferAction? SelectedAction { get; private set; }

    internal StockRequestDetailForm(StockRequestDetail detail)
    {
        _detail = detail;
        Text = "Talep Detayları";
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(1080, 590);
        MinimumSize = new Size(700, 430);
        StartPosition = FormStartPosition.CenterParent;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(12) };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(layout);

        var row = detail.Request;
        var summary = new LabelControl
        {
            AutoSizeMode = LabelAutoSizeMode.Vertical, Dock = DockStyle.Fill,
            Text = $"{row.Number} · {StockRequestsForm.State(row.Status)}\n{row.Source} → {row.Destination} · {row.RequestedBy}\n" +
                $"Oluşturuldu: {detail.CreatedAt.ToLocalTime():g} · Güncellendi: {row.UpdatedAt.ToLocalTime():g}"
                + (string.IsNullOrWhiteSpace(detail.Note) ? "" : $"\nNot: {detail.Note}")
        };
        layout.Controls.Add(summary, 0, 0);
        var tabs = new XtraTabControl { Dock = DockStyle.Fill };
        layout.Controls.Add(tabs, 0, 1);
        AddGrid(tabs, "Talep Kalemleri", detail.Items, ("Sku", "SKU"), ("Name", "Ürün"), ("Requested", "İstenen"),
            ("Approved", "Onaylanan"), ("Reserved", "Rezerve"), ("Shipped", "Sevk"), ("Received", "Teslim Alınan"),
            ("Remaining", "Kalan"), ("InTransit", "Yolda"), ("Cancelled", "İptal"), ("Returned", "Depoya İade"), ("WrittenOff", "Kayıp"));
        AddGrid(tabs, "Sevkiyat ve Teslimatlar", detail.Batches.SelectMany(batch => batch.Items.Select(item => new
        {
            batch.Reference, Action = StockRequestsForm.Caption(batch.Kind), item.Sku, item.Quantity, item.Received,
            item.ReportedDifference, item.Settled, batch.Employee, At = batch.At.ToLocalTime(), batch.Note
        })).ToArray(), ("Reference", "Belge"), ("Action", "İşlem"), ("Sku", "SKU"), ("Quantity", "Miktar"),
            ("Received", "Teslim Alınan"), ("ReportedDifference", "Açık Fark"), ("Settled", "Çözülen"), ("Employee", "Çalışan"),
            ("At", "Zaman"), ("Note", "Gerekçe"));
        AddGrid(tabs, "Transfer Geçmişi", detail.History.Select(x => new
        {
            Action = StockRequestsForm.Caption(x.Action), Status = StockRequestsForm.State(x.Status), x.Employee, At = x.At.ToLocalTime(), x.Note
        }).ToArray(), ("Action", "İşlem"), ("Status", "Durum"), ("Employee", "Çalışan"), ("At", "Zaman"), ("Note", "Gerekçe"));

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        foreach (var action in detail.Actions)
        {
            var button = StaffUi.Button(StockRequestsForm.Caption(action), primary: true);
            button.Click += (_, _) => { SelectedAction = action; DialogResult = DialogResult.OK; };
            buttons.Controls.Add(button);
        }
        var close = StaffUi.Button("Kapat");
        close.DialogResult = DialogResult.Cancel;
        buttons.Controls.Add(close);
        CancelButton = close;
        layout.Controls.Add(buttons, 0, 2);
    }

    internal StockRequestCommand? GetCommand(IWin32Window owner)
    {
        if (SelectedAction is not { } action) return null;
        var afterShipment = action is TransferAction.Receive or TransferAction.ReportDifference or TransferAction.ReturnToSource or TransferAction.WriteOff;
        var shipment = afterShipment ? PickShipment(owner, action) : null;
        if (afterShipment && shipment is null) return null;
        using var editor = new StaffEditor(StockRequestsForm.Caption(action));
        if (shipment is not null)
            editor.Fields.Add(new LabelControl { Text = "Sevkiyat: " + shipment.Reference });
        var note = StaffUi.Field(editor.Fields, "Not / Gerekçe", max: 500);
        var reference = action == TransferAction.Ship || afterShipment ? StaffUi.Field(editor.Fields, "Belge Numarası", max: 100) : null;
        var fields = new List<(int Id, SpinEdit Value)>();
        foreach (var item in _detail.Items)
        {
            var maximum = action switch
            {
                TransferAction.Decide => item.Requested,
                TransferAction.Ship => item.Reserved,
                _ => shipment?.Items.Where(x => x.ProductId == item.ProductId).Select(x => Limit(x, action)).SingleOrDefault() ?? 0
            };
            if (maximum <= 0) continue;
            editor.Fields.Add(new LabelControl { Text = $"{item.Sku} · {item.Name} (en çok {maximum})" });
            var input = NewStockRequestForm.Quantity(0, maximum, action == TransferAction.Decide ? maximum : 0);
            input.AccessibleName = item.Sku + " Miktar";
            editor.Fields.Add(input);
            fields.Add((item.ProductId, input));
        }
        if (!editor.Confirm(owner)) return null;
        var lines = fields.Where(x => action == TransferAction.Decide || x.Value.Value > 0)
            .Select(x => new TransferQuantity(x.Id, (int)x.Value.Value)).ToArray();
        if ((action == TransferAction.Ship || afterShipment) && (lines.Length == 0 || string.IsNullOrWhiteSpace(reference?.Text)))
        {
            StaffUi.Note(owner, "Belge numarası ile en az bir pozitif miktar girin.");
            return null;
        }
        return new StockRequestCommand(_detail.Version, note.Text, reference?.Text, shipment?.Id, lines.Length == 0 ? null : lines);
    }

    private StockTransferBatch? PickShipment(IWin32Window owner, TransferAction action)
    {
        var shipments = _detail.Batches.Where(x => x.Kind == TransferAction.Ship && x.Items.Any(l => Limit(l, action) > 0)).ToArray();
        if (shipments.Length == 0) { StaffUi.Note(owner, "Bu işlem için uygun sevkiyat bulunamadı."); return null; }
        if (shipments.Length == 1) return shipments[0];
        using var editor = new StaffEditor("Sevkiyat Seç");
        var selection = StaffUi.Choice(editor.Fields, "Sevkiyat");
        StaffUi.Fill(selection, shipments.Select(x => x.Reference));
        selection.SelectedIndex = 0;
        return editor.Confirm(owner) ? shipments[selection.SelectedIndex] : null;
    }

    private static int Limit(StockTransferItem x, TransferAction action) => action switch
    {
        TransferAction.ReturnToSource or TransferAction.WriteOff => x.ReportedDifference,
        TransferAction.ReportDifference => x.Quantity - x.Received - x.Settled - x.ReportedDifference,
        _ => x.Quantity - x.Received - x.Settled
    };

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
