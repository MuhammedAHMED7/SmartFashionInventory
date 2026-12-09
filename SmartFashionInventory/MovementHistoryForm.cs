using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Grid;
using SmartFashionInventory.Services;

namespace SmartFashionInventory;

public sealed class MovementHistoryForm : XtraForm
{
    private readonly IInventoryService _inventoryService;
    private readonly ComboBoxEdit _movementTypeCombo = new();
    private readonly TextEdit _searchEdit = new();
    private readonly SimpleButton _filterButton = new();
    private readonly GridControl _gridControl = new();
    private readonly GridView _gridView = new();

    public MovementHistoryForm(IInventoryService inventoryService)
    {
        _inventoryService = inventoryService;
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        Text = "Stok Hareket Geçmişi";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimumSize = new Size(400, 500);
        ClientSize = new Size(1000, 620);
        AutoScaleMode = AutoScaleMode.Font;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(12),
            ColumnCount = 1,
            RowCount = 2,
            AutoScroll = true
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var filterFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = true,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0, 0, 0, 8)
        };
        _movementTypeCombo.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;
        _movementTypeCombo.Properties.Items.AddRange(["Tümü", "Giriş", "Çıkış"]);
        _movementTypeCombo.SelectedIndex = 0;
        _searchEdit.Properties.NullValuePrompt = "Ürün, kategori veya açıklama";
        filterFlow.Controls.Add(CreateField("Hareket tipi", _movementTypeCombo, 150));
        filterFlow.Controls.Add(CreateField("Arama", _searchEdit, 260));

        _filterButton.Text = "Filtrele";
        _filterButton.Width = 105;
        _filterButton.Height = 34;
        _filterButton.Margin = new Padding(8, 22, 0, 4);
        _filterButton.Click += async (_, _) => await LoadMovementsAsync();
        filterFlow.Controls.Add(_filterButton);

        ConfigureGrid();
        root.Controls.Add(filterFlow, 0, 0);
        root.Controls.Add(_gridControl, 0, 1);
        Controls.Add(root);
        Load += async (_, _) => await LoadMovementsAsync();
    }

    private void ConfigureGrid()
    {
        _gridView.OptionsBehavior.Editable = false;
        _gridView.OptionsView.ShowGroupPanel = false;
        _gridView.OptionsView.ShowIndicator = false;
        _gridView.RowStyle += GridView_RowStyle;

        AddColumn(nameof(StockMovementGridRow.UrunAdi), "Ürün Adı", HorzAlignment.Near, 190);
        AddColumn(nameof(StockMovementGridRow.Kategori), "Kategori", HorzAlignment.Near, 120);
        AddColumn(nameof(StockMovementGridRow.HareketTipi), "Hareket Tipi", HorzAlignment.Center, 110);
        AddColumn(nameof(StockMovementGridRow.Miktar), "Miktar", HorzAlignment.Far, 80);
        var dateColumn = AddColumn(nameof(StockMovementGridRow.IslemTarihi), "İşlem Tarihi", HorzAlignment.Center, 150);
        dateColumn.DisplayFormat.FormatType = FormatType.DateTime;
        dateColumn.DisplayFormat.FormatString = "dd.MM.yyyy HH:mm";
        AddColumn(nameof(StockMovementGridRow.Aciklama), "Açıklama", HorzAlignment.Near, 260);

        _gridControl.MainView = _gridView;
        _gridControl.ViewCollection.Add(_gridView);
        _gridControl.Dock = DockStyle.Fill;
    }

    private GridColumn AddColumn(string fieldName, string caption, HorzAlignment alignment, int width)
    {
        var column = _gridView.Columns.AddVisible(fieldName, caption);
        column.Width = width;
        column.AppearanceHeader.TextOptions.HAlignment = HorzAlignment.Center;
        column.AppearanceCell.TextOptions.HAlignment = alignment;
        return column;
    }

    private async Task LoadMovementsAsync()
    {
        try
        {
            SetBusy(true);
            var rows = await _inventoryService.GetStockMovementsAsync(
                _movementTypeCombo.EditValue?.ToString(),
                _searchEdit.Text);
            _gridControl.DataSource = rows.ToList();
            if (!_gridControl.IsDisposed && _gridControl.IsHandleCreated)
            {
                _gridView.BestFitColumns();
            }
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(this, $"Hareket geçmişi yüklenirken hata oluştu:\n{ex.Message}", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void GridView_RowStyle(object? sender, RowStyleEventArgs e)
    {
        if (e.RowHandle < 0 || _gridView.GetRow(e.RowHandle) is not StockMovementGridRow row)
        {
            return;
        }

        if (row.HareketTipi == "Giriş")
        {
            e.Appearance.BackColor = Color.Honeydew;
            e.Appearance.ForeColor = Color.DarkGreen;
        }
        else if (row.HareketTipi == "Çıkış")
        {
            e.Appearance.BackColor = Color.MistyRose;
            e.Appearance.ForeColor = Color.DarkRed;
        }
    }

    private void SetBusy(bool busy)
    {
        _movementTypeCombo.Enabled = !busy;
        _searchEdit.Enabled = !busy;
        _filterButton.Enabled = !busy;
        Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
    }

    private static PanelControl CreateField(string labelText, Control editor, int width)
    {
        var field = new PanelControl
        {
            Width = width,
            Height = 62,
            Margin = new Padding(0, 0, 8, 4),
            Padding = new Padding(4),
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder
        };
        field.Controls.Add(editor);
        field.Controls.Add(new LabelControl { Text = labelText, Dock = DockStyle.Top, Height = 22 });
        editor.Dock = DockStyle.Fill;
        return field;
    }
}
