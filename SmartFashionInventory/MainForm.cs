using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraBars.Ribbon;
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
    private readonly GridControl? _gridControl;
    private readonly GridView? _gridView;
    private readonly LabelControl _sellerLabel = new();

    public MainForm(Seller seller)
    {
        _seller = seller;
        _dbContext = AppDbContext.CreateFromDevelopmentSettings();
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
        WindowState = FormWindowState.Maximized;
        MinimumSize = new Size(1000, 600);

        var filterPanel = new PanelControl
        {
            Dock = DockStyle.Top,
            Height = 112,
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder
        };

        var categoryLabel = new LabelControl { Text = "Kategori", Location = new Point(18, 16) };
        _categoryCombo.Location = new Point(18, 38);
        _categoryCombo.Size = new Size(160, 28);
        _categoryCombo.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;

        var searchLabel = new LabelControl { Text = "Ürün / marka / beden ara", Location = new Point(198, 16) };
        _searchEdit.Location = new Point(198, 38);
        _searchEdit.Size = new Size(250, 28);
        _searchEdit.Properties.NullValuePrompt = "Arama metni";

        _criticalCheck.Text = "Sadece Kritik Stoklar";
        _criticalCheck.Location = new Point(470, 40);
        _criticalCheck.Width = 165;

        _filterButton.Text = "Filtrele";
        _filterButton.Location = new Point(655, 36);
        _filterButton.Size = new Size(105, 34);
        _filterButton.Appearance.Font = new Font("Segoe UI", 9, FontStyle.Bold);
        _filterButton.Click += async (_, _) => await FiltreleAsync();

        _addStockButton.Text = "Ürün / Stok Ekle";
        _addStockButton.Location = new Point(775, 36);
        _addStockButton.Size = new Size(145, 34);
        _addStockButton.Click += async (_, _) => await StokEkleAsync();

        _removeStockButton.Text = "Stok Düş / Satış";
        _removeStockButton.Location = new Point(935, 36);
        _removeStockButton.Size = new Size(145, 34);
        _removeStockButton.Click += async (_, _) => await StokDusAsync();

        _guideButton.Text = "Yapay Zeka Rehberi";
        _guideButton.Location = new Point(655, 74);
        _guideButton.Size = new Size(180, 30);
        _guideButton.Appearance.Font = new Font("Segoe UI", 9, FontStyle.Bold);
        _guideButton.Click += (_, _) => RehberAc();

        _sellerLabel.Text = $"Oturum: {_seller.AdSoyad}";
        _sellerLabel.Location = new Point(18, 78);
        _sellerLabel.Appearance.ForeColor = Color.DimGray;

        filterPanel.Controls.AddRange([
            categoryLabel,
            _categoryCombo,
            searchLabel,
            _searchEdit,
            _criticalCheck,
            _filterButton,
            _addStockButton,
            _removeStockButton,
            _guideButton,
            _sellerLabel
        ]);

        _gridView.OptionsBehavior.Editable = false;
        _gridView.OptionsSelection.EnableAppearanceFocusedCell = false;
        _gridView.OptionsView.ShowGroupPanel = false;
        _gridView.OptionsView.ShowIndicator = false;
        _gridView.RowStyle += GridView_RowStyle;
        _gridView.Columns.AddVisible(nameof(ProductGridRow.Kategori), "Kategori");
        _gridView.Columns.AddVisible(nameof(ProductGridRow.UrunAdi), "Ürün Adı");
        _gridView.Columns.AddVisible(nameof(ProductGridRow.Marka), "Marka");
        _gridView.Columns.AddVisible(nameof(ProductGridRow.Beden), "Beden");
        _gridView.Columns.AddVisible(nameof(ProductGridRow.Renk), "Renk");
        var priceColumn = _gridView.Columns.AddVisible(nameof(ProductGridRow.SatisFiyati), "Satış Fiyatı");
        priceColumn.DisplayFormat.FormatType = FormatType.Numeric;
        priceColumn.DisplayFormat.FormatString = "c2";
        _gridView.Columns.AddVisible(nameof(ProductGridRow.MevcutStok), "Mevcut Stok");
        _gridView.Columns.AddVisible(nameof(ProductGridRow.KritikStokEsigi), "Kritik Stok Eşiği");
        _gridControl.MainView = _gridView;
        _gridControl.ViewCollection.Add(_gridView);
        _gridControl.Dock = DockStyle.Fill;

        Controls.Add(_gridControl);
        Controls.Add(filterPanel);
        BestFitGridColumns();
        Load += async (_, _) => await FormYuklendiAsync();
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
        catch (Exception ex)
        {
            XtraMessageBox.Show(this, $"Ürünler yüklenirken hata oluştu:\n{ex.Message}", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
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

            if (gridControl.IsDisposed || IsDisposed)
            {
                return;
            }

            gridControl.DataSource = rows.ToList();
            BestFitGridColumns();
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(this, $"Ürünler filtrelenirken hata oluştu:\n{ex.Message}", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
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
        catch (Exception ex)
        {
            XtraMessageBox.Show(this, $"Stok girişi sırasında hata oluştu:\n{ex.Message}", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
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
        catch (Exception ex)
        {
            XtraMessageBox.Show(this, $"Stok çıkışı sırasında hata oluştu:\n{ex.Message}", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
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
        catch (Exception ex)
        {
            XtraMessageBox.Show(this, $"Yapay zeka rehberi açılırken hata oluştu:\n{ex.Message}", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void GridView_RowStyle(object? sender, RowStyleEventArgs e)
    {
        var gridView = _gridView;
        if (gridView is null || e.RowHandle < 0)
        {
            return;
        }

        if (gridView.GetRow(e.RowHandle) is not ProductGridRow row)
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
        if (_filterButton is null || _addStockButton is null || _removeStockButton is null || _guideButton is null || IsDisposed)
        {
            return;
        }

        _filterButton.Enabled = !busy;
        _addStockButton.Enabled = !busy;
        _removeStockButton.Enabled = !busy;
        _guideButton.Enabled = !busy;
        Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
    }

    private void BestFitGridColumns()
    {
        var gridControl = _gridControl;
        var gridView = _gridView;
        if (gridControl is null || gridView is null ||
            gridControl.IsDisposed ||
            !gridControl.IsHandleCreated || gridControl.MainView != gridView)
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
