using DevExpress.XtraTab;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Presentation;

namespace SmartFashionInventory.InventoryUi;

internal sealed partial class CatalogWorkspace
{
    private View? _breakdown;
    private string? _styleFilter;

    private void AddModels(string title,bool low)
    {
        var model = AddView<StockModel>(title,"/inventory/models",low,(panel,view)=>
        {
            var open=AddButton(panel,"Beden ve konumları aç",()=>OpenModelAsync(view));
            CrimsonTheme.WithButton(open,true,"shirt");
        },
        ("HasImage","Fotoğraf",null),("Product","Ürün adı","name"),("Sizes","Beden",null),
        ("Colors","Renk",null),("Available","Kullanılabilir","available"),("State","Durum","low"),
        ("MinPrice","Satış fiyatı","price"),("Locations","Konum",null),("StyleCode","Model kodu","style"),
        ("OnHand","Mevcut","onHand"),("Reserved","Rezerve",null));
        ConnectDetails(model,true);
        var rows=model.Rows;
        rows.RowHeight=D(70);
        foreach (DevExpress.XtraGrid.Columns.GridColumn column in rows.Columns)
            column.Width=D(column.FieldName switch
            {
                "Product"=>208,"StyleCode"=>170,"MinPrice"=>164,"Available"=>118,"State"=>114,
                "Sizes" or "Colors" or "HasImage" or "Locations"=>80,_=>92
            });
        rows.Columns["Available"].AppearanceCell.Font=CrimsonTheme.Strong;
        rows.Columns["Product"].AppearanceCell.Font=CrimsonTheme.Strong;
        rows.CustomColumnDisplayText+=(_,e)=>
        {
            if (e.Column.FieldName=="MinPrice" && e.ListSourceRowIndex>=0 &&
                model.Grid.DataSource is StockModel[] data && e.ListSourceRowIndex<data.Length)
            {
                var row=data[e.ListSourceRowIndex];
                e.DisplayText=Price(row.MinPrice)+(row.MinPrice==row.MaxPrice?"":" – "+Price(row.MaxPrice));
            }
        };
        rows.RowCellStyle+=(_,e)=>
        {
            if (e.RowHandle==rows.FocusedRowHandle || rows.GetRow(e.RowHandle) is not StockModel row) return;
            var p=CrimsonTheme.Palette;
            if (e.Column.FieldName=="State")
                e.Appearance.ForeColor=row.Available<=0?p.DangerInk:row.Critical>0?p.WarningInk:p.SuccessInk;
            if (e.Column.FieldName=="Sizes" && row.SizeCount>row.SizesInStock ||
                e.Column.FieldName=="Colors" && row.ColorCount>row.ColorsInStock)
                e.Appearance.ForeColor=p.WarningInk;
        };
        rows.RowClick+=async (_,e)=>
        {
            if(e.RowHandle>=0 && e.Clicks==2 && e.Button==MouseButtons.Left) await RunAsync(()=>OpenModelAsync(model));
        };
        model.Grid.KeyDown+=async (_,e)=>
        {
            if(e.KeyCode!=Keys.Enter)return;
            e.SuppressKeyPress=true;
            await RunAsync(()=>OpenModelAsync(model));
        };
    }

    private async Task OpenModelAsync(View view)
    {
        if (_breakdown?.Grid.Parent is not XtraTabPage page || Selected<StockModel>(view) is not { } model) return;
        var site = _site.SelectedIndex;
        ResetFilters();
        _site.SelectedIndex=site;
        _styleFilter=model.StyleCode;
        tabs.SelectedTabPage=page;
        await SwitchPageAsync();
    }
}
