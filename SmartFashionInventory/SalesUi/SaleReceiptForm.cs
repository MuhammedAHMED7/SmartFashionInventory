using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraPrinting;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.TransferUi;

using SmartFashionInventory.Presentation;

namespace SmartFashionInventory.SalesUi;

internal sealed class SaleReceiptForm : CrimsonForm
{
    private readonly SaleReceipt _receipt;
    private readonly GridControl _grid;
    private readonly Image? _logo;
    private readonly string _header;

    internal SaleReceiptForm(SaleReceipt receipt, Image? logo = null)
    {
        _receipt = receipt;
        _logo = logo;
        _header = $"{receipt.StoreName}\nSatış Fişi · {receipt.Number}\n{receipt.SoldAt.ToLocalTime():g} · {receipt.Location}\n" +
            $"Satıcı: {receipt.Seller} · Kasiyer: {receipt.Cashier}";
        Text = "Satış Fişi";
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(1030, 590);
        MinimumSize = new Size(730, 430);
        StartPosition = FormStartPosition.CenterParent;
        var layout = SaleRequestForm.Surface(this);
        layout.Controls.Add(new LabelControl { Dock = DockStyle.Fill, AutoSizeMode = LabelAutoSizeMode.Vertical, Text = _header }, 0, 0);
        _grid = new GridControl { Dock = DockStyle.Fill, AccessibleName = "Fiş Ürünleri" };
        var view = new GridView();
        StockRequestsForm.ConfigureGrid(_grid, view, ("Name", "Ürün Adı"), ("Sku", "SKU"), ("Size", "Beden"), ("Color", "Renk"),
            ("Quantity", "Miktar"), ("Unit", "Birim Fiyat"), ("Total", "Satır Toplamı"));
        view.OptionsPrint.AutoWidth = true;
        _grid.DataSource = receipt.Items.Select(l => new
        {
            l.Name, l.Sku, l.Size, l.Color, l.Quantity, Unit = l.UnitKurus / 100m, Total = l.TotalKurus / 100m
        }).ToArray();
        layout.Controls.Add(_grid, 0, 1);

        var controls = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        layout.Controls.Add(controls, 0, 2);
        controls.Controls.Add(new LabelControl
        {
            Text = $"Genel Toplam: {receipt.GrossKurus / 100m:N2} TL · İade: {receipt.ReturnedKurus / 100m:N2} TL · Net: {receipt.NetKurus / 100m:N2} TL",
            Padding = new Padding(0, 7, 6, 0), AccessibleName = "Fiş Toplamları"
        });
        AddButton("Baskı Önizleme", link => link.ShowPreviewDialog(this));
        AddButton("Yazdır", link => { link.CreateDocument(); link.PrintDlg(); });
        if (receipt.CanRequestReturn)
        {
            var refund = StaffUi.Button("İade Talebi", primary: true);
            refund.DialogResult = DialogResult.OK;
            controls.Controls.Add(refund);
        }
        SaleRequestForm.AddClose(this, controls);

        void AddButton(string title, Action<PrintableComponentLink> action)
        {
            var button = StaffUi.Button(title);
            controls.Controls.Add(button);
            button.Click += (_, _) =>
            {
                try
                {
                    using var system = new PrintingSystem();
                    using var link = CreatePrintLink(system);
                    action(link);
                }
                catch (Exception e) { StaffUi.Error(this, e); }
            };
        }
    }

    internal PrintableComponentLink CreatePrintLink(PrintingSystem system)
    {
        var link = new PrintableComponentLink(system) { Component = _grid };
        link.CreateReportHeaderArea += (_, e) =>
        {
            var inset = _logo is null ? 0 : 55;
            if (_logo is not null) e.Graph.DrawImage(_logo, new RectangleF(0, 0, 48, 48), BorderSide.None, Color.Transparent);
            e.Graph.DrawString(_header, Color.Black,
                new RectangleF(inset, 0, e.Graph.ClientPageSize.Width - inset, 86), BorderSide.None);
        };
        link.CreateReportFooterArea += (_, e) => e.Graph.DrawString(
            $"Genel Toplam: {_receipt.GrossKurus / 100m:N2} TL\nMağaza işlem belgesi · Mali fatura değildir.",
            Color.Black, new RectangleF(0, 0, e.Graph.ClientPageSize.Width, 44), BorderSide.None);
        return link;
    }
}
