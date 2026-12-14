using DevExpress.XtraEditors;
using DevExpress.XtraTab;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.TransferUi;

using SmartFashionInventory.Presentation;

namespace SmartFashionInventory.SalesUi;

internal sealed class SaleReturnEditor : CrimsonForm
{
    internal OpenSaleReturn? Result { get; private set; }

    internal SaleReturnEditor(SaleReceipt receipt)
    {
        Text = "İade Talebi";
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(710, 650);
        MinimumSize = new Size(620, 500);
        StartPosition = FormStartPosition.CenterParent;
        var layout = StaffUi.Layout(this);
        StaffUi.Heading(layout, $"Satış Fişi · {receipt.Number}");
        var reason = StaffUi.Field(layout, "İade Gerekçesi", max: 500);
        var controls = new List<(SoldItem Line, SpinEdit Good, SpinEdit Damaged)>();
        foreach (var line in receipt.Items.Where(x => x.Quantity > x.Returned))
        {
            var limit = line.Quantity - line.Returned;
            layout.Add(new LabelControl { Text = $"{line.Sku} · {line.Name} · En çok {limit}" });
            var good = NewStockRequestForm.Quantity(0, limit, 0);
            var damaged = NewStockRequestForm.Quantity(0, limit, 0);
            good.AccessibleName = $"{line.Sku} Satılabilir Adet";
            damaged.AccessibleName = $"{line.Sku} Hasarlı Adet";
            var panel = StaffUi.Actions(layout);
            panel.Controls.AddRange([new LabelControl { Text = "Satılabilir Adet" }, good,
                new LabelControl { Text = "Hasarlı Adet" }, damaged]);
            controls.Add((line, good, damaged));
        }

        var actions = StaffUi.Actions(layout);
        var send = StaffUi.Button("İade Talebini Gönder", primary: true);
        send.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(reason.Text) || controls.Any(x => x.Good.Value + x.Damaged.Value > x.Line.Quantity - x.Line.Returned))
            { StaffUi.Note(this, "Gerekçe ve iade edilebilir miktarlar kontrol edilmelidir."); return; }
            var items = controls.SelectMany(x => new[]
            {
                new ReturnLineInput(x.Line.Id, (int)x.Good.Value, ReturnCondition.Sellable),
                new ReturnLineInput(x.Line.Id, (int)x.Damaged.Value, ReturnCondition.Damaged)
            }).Where(x => x.Quantity > 0).ToArray();
            if (items.Length == 0) { StaffUi.Note(this, "En az bir ürün ve miktar girin."); return; }
            Result = new OpenSaleReturn(items, reason.Text);
            DialogResult = DialogResult.OK;
        };
        actions.Controls.Add(send);
        SaleRequestForm.AddClose(this, actions);
    }
}

internal sealed class SaleReturnReviewForm : CrimsonForm
{
    private readonly SaleReturnDetail _detail;
    internal SalesAction? Action { get; private set; }

    internal SaleReturnReviewForm(SaleReturnDetail detail)
    {
        _detail = detail;
        Text = "İade Detayları";
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(960, 560);
        MinimumSize = new Size(715, 430);
        StartPosition = FormStartPosition.CenterParent;
        var layout = SaleRequestForm.Surface(this);
        var row = detail.Return;
        layout.Controls.Add(new LabelControl
        {
            AutoSizeMode = LabelAutoSizeMode.Vertical, Dock = DockStyle.Fill,
            Text = $"Fiş: {row.ReceiptNumber} · İade: {row.Number ?? "—"} · {SalesWorkspace.RefundLabel(row.Status)}\n" +
                $"{row.Location} · {row.Employee} · {row.TotalKurus / 100m:N2} TL\nGerekçe: {detail.Reason}"
        }, 0, 0);
        var tabs = new XtraTabControl { Dock = DockStyle.Fill };
        layout.Controls.Add(tabs, 0, 1);
        SaleRequestForm.AddGrid(tabs, "İade Kalemleri", detail.Items.Select(l => new
        {
            l.Sku, l.Name, l.Quantity, Condition = SalesWorkspace.ConditionLabel(l.Condition), Unit = l.UnitKurus / 100m, Total = l.TotalKurus / 100m
        }).ToArray(), ("Sku", "SKU"), ("Name", "Ürün"), ("Quantity", "Adet"), ("Condition", "Ürün Durumu"),
            ("Unit", "Özgün Fiyat (TL)"), ("Total", "Toplam (TL)"));
        SaleRequestForm.AddHistory(tabs, detail.History);
        var controls = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        layout.Controls.Add(controls, 0, 2);
        foreach (var action in detail.Actions)
        {
            var button = StaffUi.Button(SalesWorkspace.Caption(action), primary: action == SalesAction.ApproveReturn);
            button.Click += (_, _) => { Action = action; DialogResult = DialogResult.OK; };
            controls.Controls.Add(button);
        }
        SaleRequestForm.AddClose(this, controls);
    }

    internal SaleCommand? Command(IWin32Window owner)
    {
        if (Action is not { } action) return null;
        using var editor = new StaffEditor(SalesWorkspace.Caption(action));
        var reason = StaffUi.Field(editor.Fields, "Gerekçe", max: 500);
        CheckEdit? suggestion = null;
        if (action == SalesAction.RecommendReturn)
        {
            suggestion = new CheckEdit { Text = "Onay öneriyorum", Checked = true };
            editor.Fields.Add(suggestion);
        }
        return editor.Confirm(owner) ? new SaleCommand(_detail.Version, reason.Text, suggestion?.Checked) : null;
    }
}
