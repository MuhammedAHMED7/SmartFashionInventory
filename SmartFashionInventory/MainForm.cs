using System.IO;
using DevExpress.Utils;
using DevExpress.XtraBars.Ribbon;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Grid;
using SmartFashionInventory.Data;
using SmartFashionInventory.Entities;
using SmartFashionInventory.Services;

namespace SmartFashionInventory;

public sealed class MainForm : RibbonForm
{
    private readonly Seller _seller;
    private readonly AppDbContext _dbContext;
    private readonly IInventoryService _inventoryService;
    private readonly ComboBoxEdit _categoryCombo = new();
    private readonly TextEdit _searchEdit = new();
    private readonly CheckEdit _criticalCheck = new();
    private readonly SimpleButton _filterButton = new();
    private readonly SimpleButton _addStockButton = new();
    private readonly SimpleButton _removeStockButton = new();
    private readonly SimpleButton _guideButton = new();
    private readonly SimpleButton _movementHistoryButton = new();
    private readonly SimpleButton _exportButton = new();
    private readonly GridControl? _gridControl;
    private readonly GridView? _gridView;
    private readonly LabelControl _sellerLabel = new();
    private readonly LabelControl _totalProductsLabel = new();
    private readonly LabelControl _totalStockLabel = new();
    private readonly LabelControl _criticalProductsLabel = new();

    public MainForm(Seller seller)
    {
        _seller = seller;
        _dbContext = AppDbContext.CreateFromSettings();
        _inventoryService = new InventoryService(_dbContext);
        _gridControl = new GridControl();
        _gridView = new GridView();
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        if (_gridControl is null || _gridView is null)
        {
            return;
        }

        Text = "SmartFashionInventory - Ana Stok Ekranı";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1280, 800);
        MinimumSize = new Size(400, 600);
        AutoScaleMode = AutoScaleMode.Font;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(10),
            AutoScroll = true
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        root.Controls.Add(CreateHeaderPanel(), 0, 0);
        root.Controls.Add(CreateFilterPanel(), 0, 1);

        ConfigureGrid();
        _gridControl.Dock = DockStyle.Fill;
        root.Controls.Add(_gridControl, 0, 2);

        Controls.Add(root);
        BestFitGridColumns();
        Load += async (_, _) => await FormYuklendiAsync();
    }

    private PanelControl CreateHeaderPanel()
    {
        var panel = new PanelControl
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            MinimumSize = new Size(0, 96),
            Padding = new Padding(12),
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 1,
            RowCount = 2
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var titleRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 1
        };
        titleRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
        titleRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));

        var title = new LabelControl
        {
            Text = "SmartFashionInventory",
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None,
            Height = 34,
            Appearance = { Font = new Font("Segoe UI", 18, FontStyle.Bold) }
        };
        _sellerLabel.Text = $"Aktif satıcı: {_seller.AdSoyad}";
        _sellerLabel.Dock = DockStyle.Fill;
        _sellerLabel.AutoSizeMode = LabelAutoSizeMode.None;
        _sellerLabel.Appearance.TextOptions.HAlignment = HorzAlignment.Far;
        _sellerLabel.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        titleRow.Controls.Add(title, 0, 0);
        titleRow.Controls.Add(_sellerLabel, 1, 0);

        var summaryFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = true,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0, 8, 0, 0)
        };
        summaryFlow.Controls.Add(CreateSummaryCard("Toplam Ürün", _totalProductsLabel, Color.FromArgb(232, 240, 254)));
        summaryFlow.Controls.Add(CreateSummaryCard("Toplam Stok", _totalStockLabel, Color.FromArgb(232, 245, 233)));
        summaryFlow.Controls.Add(CreateSummaryCard("Kritik Stok", _criticalProductsLabel, Color.FromArgb(255, 235, 238)));

        layout.Controls.Add(titleRow, 0, 0);
        layout.Controls.Add(summaryFlow, 0, 1);
        panel.Controls.Add(layout);
        return panel;
    }

    private static PanelControl CreateSummaryCard(string title, LabelControl valueLabel, Color backColor)
    {
        var card = new PanelControl
        {
            Width = 165,
            Height = 56,
            Margin = new Padding(0, 0, 10, 0),
            Padding = new Padding(10),
            BackColor = backColor,
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.Simple
        };
        var titleLabel = new LabelControl { Text = title, Dock = DockStyle.Top, Height = 20 };
        valueLabel.Text = "0";
        valueLabel.Dock = DockStyle.Fill;
        valueLabel.AutoSizeMode = LabelAutoSizeMode.None;
        valueLabel.Appearance.Font = new Font("Segoe UI", 13, FontStyle.Bold);
        valueLabel.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        card.Controls.Add(valueLabel);
        card.Controls.Add(titleLabel);
        return card;
    }

    private PanelControl CreateFilterPanel()
    {
        var panel = new PanelControl
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            Padding = new Padding(8),
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder
        };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 1,
            RowCount = 2
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var filterFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = true,
            FlowDirection = FlowDirection.LeftToRight,
            AutoScroll = true,
            Padding = new Padding(0, 0, 0, 4)
        };
        filterFlow.Controls.Add(CreateFilterField("Kategori", _categoryCombo, 150));
        filterFlow.Controls.Add(CreateFilterField("Ürün / marka / beden", _searchEdit, 225));
        _criticalCheck.Text = "Sadece Kritik Stoklar";
        _criticalCheck.AutoSize = true;
        _criticalCheck.Margin = new Padding(8, 28, 8, 4);
        filterFlow.Controls.Add(_criticalCheck);

        var actionFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = true,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0, 4, 0, 0)
        };
        ConfigureActionButton(_filterButton, "Filtrele", 105);
        ConfigureActionButton(_addStockButton, "Ürün / Stok Ekle", 150);
        ConfigureActionButton(_removeStockButton, "Stok Düş / Satış", 150);
        ConfigureActionButton(_guideButton, "Yapay Zeka Rehberi", 170);
        ConfigureActionButton(_movementHistoryButton, "Hareket Geçmişi", 145);
        ConfigureActionButton(_exportButton, "Dışa Aktar", 115);
        _filterButton.Click += async (_, _) => await FiltreleAsync();
        _addStockButton.Click += async (_, _) => await StokEkleAsync();
        _removeStockButton.Click += async (_, _) => await StokDusAsync();
        _guideButton.Click += (_, _) => RehberAc();
        _movementHistoryButton.Click += (_, _) => HareketGecmisiAc();
        _exportButton.Click += (_, _) => DisaAktar();
        actionFlow.Controls.AddRange([_filterButton, _addStockButton, _removeStockButton, _guideButton, _movementHistoryButton, _exportButton]);

        layout.Controls.Add(filterFlow, 0, 0);
        layout.Controls.Add(actionFlow, 0, 1);
        panel.Controls.Add(layout);
        return panel;
    }

    private static PanelControl CreateFilterField(string labelText, Control editor, int width)
    {
        var field = new PanelControl
        {
            Width = width,
            Height = 62,
            Margin = new Padding(0, 0, 8, 4),
            Padding = new Padding(4),
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder
        };
        var label = new LabelControl { Text = labelText, Dock = DockStyle.Top, Height = 22 };
        editor.Dock = DockStyle.Fill;
        field.Controls.Add(editor);
        field.Controls.Add(label);
        return field;
    }

    private static void ConfigureActionButton(SimpleButton button, string text, int width)
    {
        button.Text = text;
        button.Width = width;
        button.Height = 34;
        button.Margin = new Padding(0, 0, 8, 4);
        button.Appearance.Font = new Font("Segoe UI", 9, FontStyle.Bold);
    }

    private void ConfigureGrid()
    {
        if (_gridView is null)
        {
            return;
        }

        _gridView.OptionsBehavior.Editable = false;
        _gridView.OptionsSelection.EnableAppearanceFocusedCell = false;
        _gridView.OptionsView.ShowGroupPanel = false;
        _gridView.OptionsView.ShowIndicator = false;
        _gridView.RowStyle += GridView_RowStyle;

        ConfigureColumn(_gridView.Columns.AddVisible(nameof(ProductGridRow.Kategori), "Kategori"), HorzAlignment.Near, 120);
        ConfigureColumn(_gridView.Columns.AddVisible(nameof(ProductGridRow.UrunAdi), "Ürün Adı"), HorzAlignment.Near, 190);
        ConfigureColumn(_gridView.Columns.AddVisible(nameof(ProductGridRow.Marka), "Marka"), HorzAlignment.Near, 120);
        ConfigureColumn(_gridView.Columns.AddVisible(nameof(ProductGridRow.Beden), "Beden"), HorzAlignment.Center, 75);
        ConfigureColumn(_gridView.Columns.AddVisible(nameof(ProductGridRow.Renk), "Renk"), HorzAlignment.Near, 95);
        var priceColumn = _gridView.Columns.AddVisible(nameof(ProductGridRow.SatisFiyati), "Satış Fiyatı");
        ConfigureColumn(priceColumn, HorzAlignment.Far, 110);
        priceColumn.DisplayFormat.FormatType = FormatType.Numeric;
        priceColumn.DisplayFormat.FormatString = "c2";
        ConfigureColumn(_gridView.Columns.AddVisible(nameof(ProductGridRow.MevcutStok), "Mevcut Stok"), HorzAlignment.Far, 100);
        ConfigureColumn(_gridView.Columns.AddVisible(nameof(ProductGridRow.KritikStokEsigi), "Kritik Stok Eşiği"), HorzAlignment.Far, 120);
    }

    private static void ConfigureColumn(GridColumn column, HorzAlignment alignment, int width)
    {
        column.Width = width;
        column.AppearanceHeader.TextOptions.HAlignment = HorzAlignment.Center;
        column.AppearanceCell.TextOptions.HAlignment = alignment;
    }

    private async Task FormYuklendiAsync()
    {
        if (_gridControl is null || _gridView is null || IsDisposed)
        {
            return;
        }

        try
        {
            var categories = await _inventoryService.GetCategoriesAsync();
            _categoryCombo.Properties.Items.Clear();
            _categoryCombo.Properties.Items.Add("Tümü");
            _categoryCombo.Properties.Items.AddRange(categories.Select(category => category.Ad).ToArray());
            _categoryCombo.SelectedIndex = 0;
            await FiltreleAsync();
        }
        catch
        {
            XtraMessageBox.Show(this, "Ürünler yüklenemedi. Veritabanı bağlantısını kontrol edin.", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task FiltreleAsync()
    {
        var gridControl = _gridControl;
        var gridView = _gridView;
        if (gridControl is null || gridView is null || gridControl.IsDisposed || IsDisposed)
        {
            return;
        }

        try
        {
            SetBusy(true);
            var rows = await _inventoryService.GetProductsAsync(
                _categoryCombo.EditValue?.ToString(),
                _searchEdit.Text,
                _criticalCheck.Checked);
            var summary = await _inventoryService.GetInventorySummaryAsync();

            if (gridControl.IsDisposed || IsDisposed)
            {
                return;
            }

            gridControl.DataSource = rows.ToList();
            _totalProductsLabel.Text = summary.TotalProducts.ToString("N0");
            _totalStockLabel.Text = summary.TotalStock.ToString("N0");
            _criticalProductsLabel.Text = summary.CriticalProducts.ToString("N0");
            BestFitGridColumns();
        }
        catch
        {
            XtraMessageBox.Show(this, "Ürünler filtrelenemedi. Tekrar deneyin.", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async Task StokEkleAsync()
    {
        var gridView = _gridView;
        if (gridView is null || IsDisposed)
        {
            return;
        }

        try
        {
            var categories = await _inventoryService.GetCategoriesAsync();
            var selectedRow = gridView.GetFocusedRow() as ProductGridRow;
            using var dialog = new ProductEntryForm(categories, selectedRow);
            if (dialog.ShowDialog(this) == DialogResult.OK && dialog.Request is AddStockRequest request)
            {
                await _inventoryService.AddStockAsync(request);
                XtraMessageBox.Show(this, "Stok girişi başarıyla kaydedildi.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                await FiltreleAsync();
            }
        }
        catch (InventoryOperationException ex)
        {
            XtraMessageBox.Show(this, ex.Message, "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch
        {
            XtraMessageBox.Show(this, "Stok girişi kaydedilemedi. Ürün bilgilerini ve veritabanı bağlantısını kontrol edin.", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task StokDusAsync()
    {
        var gridView = _gridView;
        if (gridView is null || IsDisposed)
        {
            return;
        }

        if (gridView.GetFocusedRow() is not ProductGridRow selectedRow)
        {
            XtraMessageBox.Show(this, "Önce stok düşülecek ürünü seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        try
        {
            using var dialog = new StockOutForm(selectedRow.UrunAdi, selectedRow.MevcutStok);
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                await _inventoryService.RemoveStockAsync(selectedRow.Id, dialog.Miktar, dialog.Aciklama);
                XtraMessageBox.Show(this, "Stok çıkışı başarıyla kaydedildi.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                await FiltreleAsync();
            }
        }
        catch (InventoryOperationException ex)
        {
            XtraMessageBox.Show(this, ex.Message, "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch
        {
            XtraMessageBox.Show(this, "Stok çıkışı kaydedilemedi. Ürünü ve veritabanı bağlantısını kontrol edin.", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void RehberAc()
    {
        if (IsDisposed)
        {
            return;
        }

        try
        {
            using var guideForm = new GuideForm(new GeminiGuideService(_dbContext));
            guideForm.ShowDialog(this);
        }
        catch
        {
            XtraMessageBox.Show(this, "Yapay zeka rehberi açılamadı. Tekrar deneyin.", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void HareketGecmisiAc()
    {
        if (IsDisposed)
        {
            return;
        }

        try
        {
            using var historyForm = new MovementHistoryForm(_inventoryService);
            historyForm.ShowDialog(this);
        }
        catch
        {
            XtraMessageBox.Show(this, "Hareket geçmişi açılamadı. Tekrar deneyin.", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void DisaAktar()
    {
        var gridControl = _gridControl;
        if (gridControl is null || gridControl.IsDisposed || _gridView is null || _gridView.RowCount == 0)
        {
            XtraMessageBox.Show(this, "Dışa aktarılacak ürün kaydı bulunmuyor.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        try
        {
            using var dialog = new SaveFileDialog
            {
                Title = "Ürün listesini dışa aktar",
                Filter = "Excel dosyası (*.xlsx)|*.xlsx|CSV dosyası (*.csv)|*.csv|PDF dosyası (*.pdf)|*.pdf",
                DefaultExt = "xlsx",
                AddExtension = true,
                FileName = $"SmartFashionInventory-{DateTime.Now:yyyyMMdd-HHmm}"
            };

            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            switch (Path.GetExtension(dialog.FileName).ToLowerInvariant())
            {
                case ".xlsx":
                    gridControl.ExportToXlsx(dialog.FileName);
                    break;
                case ".csv":
                    gridControl.ExportToCsv(dialog.FileName);
                    break;
                case ".pdf":
                    gridControl.ExportToPdf(dialog.FileName);
                    break;
                default:
                    throw new InvalidOperationException("Desteklenmeyen dosya uzantısı seçildi.");
            }

            XtraMessageBox.Show(this, "Ürün listesi başarıyla dışa aktarıldı.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch
        {
            XtraMessageBox.Show(this, "Dışa aktarma tamamlanamadı. Dosyanın açık olmadığını ve klasöre yazabildiğinizi kontrol edin.", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void GridView_RowStyle(object? sender, RowStyleEventArgs e)
    {
        var gridView = _gridView;
        if (gridView is null || e.RowHandle < 0 || gridView.GetRow(e.RowHandle) is not ProductGridRow row)
        {
            return;
        }

        if (row.MevcutStok <= row.KritikStokEsigi)
        {
            e.Appearance.BackColor = Color.MistyRose;
            e.Appearance.ForeColor = Color.DarkRed;
        }
    }

    private void SetBusy(bool busy)
    {
        if (IsDisposed)
        {
            return;
        }

        _filterButton.Enabled = !busy;
        _addStockButton.Enabled = !busy;
        _removeStockButton.Enabled = !busy;
        _guideButton.Enabled = !busy;
        _movementHistoryButton.Enabled = !busy;
        _exportButton.Enabled = !busy;
        Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
    }

    private void BestFitGridColumns()
    {
        var gridControl = _gridControl;
        var gridView = _gridView;
        if (gridControl is null || gridView is null ||
            gridControl.IsDisposed || !gridControl.IsHandleCreated || gridControl.MainView != gridView)
        {
            return;
        }

        gridView.BestFitColumns();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _dbContext.Dispose();
        }

        base.Dispose(disposing);
    }
}
