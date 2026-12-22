using System.Drawing.Drawing2D;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using SmartFashionInventory.IdentityUi;

namespace SmartFashionInventory.Presentation;

internal static class Studio
{
    internal static readonly Font PageTitle = new("Georgia", 22);
    internal static readonly Font Display = new("Georgia", 17);
    internal static readonly Font Micro = new("Segoe UI", 8f, FontStyle.Bold);
    internal static readonly Font Subtitle = new("Segoe UI Semibold",11f);
    internal static readonly Font Value = new("Segoe UI Semibold", 17f);
    internal static Color Accent => CrimsonTheme.IsDark ? Color.FromArgb(255,137,154) : Color.FromArgb(174,25,50);
    internal static Color Tint(Color ink, Color back, int percent = 15) =>
        Color.FromArgb((ink.R*percent + back.R*(100-percent))/100,
            (ink.G*percent + back.G*(100-percent))/100,(ink.B*percent + back.B*(100-percent))/100);

    internal static void Corners(Control c, int radius=14)
    {
        void Shape()
        {
            if (c.Width<2 || c.Height<2 || c.IsDisposed) return;
            var r = Math.Min(CrimsonTheme.Pixels(c,radius), Math.Min(c.Width,c.Height)/2);
            using var path = new GraphicsPath();
            path.AddRoundedRectangle(c.ClientRectangle,new Size(r,r));
            c.Region = new Region(path);
        }
        c.Resize += (_,_)=>Shape();
        c.DpiChangedAfterParent += (_,_)=>Shape();
        Shape();
    }

    internal static void Chip(Graphics g, Rectangle rect,string text,Color ink,Font font)
    {
        var back = Tint(ink,CrimsonTheme.Palette.Card);
        HomePaint.Box(g,rect,back,back,Math.Min(8,rect.Height/3));
        HomePaint.Text(g,text,font,ink,rect,TextFormatFlags.HorizontalCenter);
    }

    internal static Panel Badge(string icon,string caption,string? initials=null)
    {
        var badge=new Panel { Height=68, Dock=DockStyle.Top,AccessibleName=caption };
        badge.Paint+=(_,e)=>{
            int D(int n)=>CrimsonTheme.Pixels(badge,n);
            int size=Math.Min(badge.Height-2,D(58));
            if(size<8)return;
            var fill=CrimsonTheme.Palette.Selected;
            HomePaint.Box(e.Graphics,new(0,1,size,size),fill,fill,size/2);
            if(initials==null) HomePaint.Icon(e.Graphics,icon,Accent,size/4,size/4+1,size/2);
            else HomePaint.Text(e.Graphics,initials,Value,Accent,new(0,0,size,size),TextFormatFlags.HorizontalCenter);
            HomePaint.Text(e.Graphics,caption,Micro,Accent,new(size+D(12),0,badge.Width-size-D(14),size));
        };
        return badge;
    }

    internal static TableLayoutPanel Line(params float[] widths)
    {
        var grid=new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=widths.Length, Margin=Padding.Empty, RowCount=1 };
        grid.RowStyles.Add(new(SizeType.Percent,100));
        foreach (var width in widths) grid.ColumnStyles.Add(new(SizeType.Percent,width));
        return grid;
    }

    internal static void Pair(TableLayoutPanel host,Control body,int row,Control detail,float percent=34)
    {
        var pair=Line(100-percent,percent);
        var col=host.GetColumn(body);
        host.Controls.Remove(body);
        pair.Controls.Add(body,0,0);
        pair.Controls.Add(detail,1,0);
        host.Controls.Add(pair,col,row);
        pair.Resize+=(_,_)=>{
            var available=pair.Width>=CrimsonTheme.Pixels(pair,835);
            detail.Visible=available;
            pair.ColumnStyles[1].Width=available?percent:0;
        };
    }

    internal static Control Inspector(GridControl grid,GridView rows, string title,string icon, Action? detail=null)
    {
        var shell=new TableLayoutPanel {Dock=DockStyle.Fill,RowCount=3,ColumnCount=1,
            Margin=new Padding(14,0,0,0), Padding=new Padding(18)};
        CrimsonTheme.WithCard(shell);
        shell.RowStyles.Add(new(SizeType.Absolute,44));
        shell.RowStyles.Add(new(SizeType.Percent,100));
        shell.RowStyles.Add(new(SizeType.AutoSize));
        var heading=CrimsonTheme.Label(title,HomePaint.Heading);
        heading.Dock=DockStyle.Fill;
        shell.Controls.Add(heading,0,0);
        var scroll=new Panel { Dock=DockStyle.Fill,AutoScroll=true };
        var info=new StudioSummary(rows,icon){Dock=DockStyle.Top};
        scroll.Controls.Add(info);
        shell.Controls.Add(scroll,0,1);
        if (detail!=null)
        {
            var open=StaffUi.Button("Ayrıntıları aç",true);
            open.Dock=DockStyle.Fill;
            open.Click+=(_,_)=>detail();
            shell.Controls.Add(open,0,2);
        }
        rows.FocusedRowChanged+=(_,_)=>info.Invalidate();
        grid.DataSourceChanged+=(_,_)=>info.Invalidate();
        shell.VisibleChanged+=(_,_)=>info.Invalidate();
        return shell;
    }
}

// Read the same authorized, formatted fields as the visible grid, never hidden identifiers.
internal sealed class StudioSummary(GridView rows,string icon) : Panel
{
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (rows.GridControl==null || rows.GridControl.IsDisposed || Width<50) return;
        var g=e.Graphics;
        var p=CrimsonTheme.Palette;
        int D(int x)=>CrimsonTheme.Pixels(this,x);
        var handle=rows.FocusedRowHandle;
        var fields=rows.VisibleColumns.Cast<DevExpress.XtraGrid.Columns.GridColumn>()
            .Where(c=>c.FieldName!="HasImage" && !string.IsNullOrWhiteSpace(c.Caption))
            .Select(c=>(c.Caption,Value:handle>=0?rows.GetRowCellDisplayText(handle,c):""))
            .Where(c=>!string.IsNullOrWhiteSpace(c.Value)).ToArray();
        var needed=D(72+Math.Max(0,fields.Length-1)*56);
        if(Height!=needed) Height=needed;
        HomePaint.Box(g,new(0,0,D(48),D(48)),p.Selected,p.Selected,D(14));
        HomePaint.Icon(g,icon,Studio.Accent,D(12),D(12),D(24));
        HomePaint.Text(g,fields.Length==0?"Kayıt seçin":fields[0].Value,Studio.Display,p.Text,new(D(60),0,Width-D(63),D(48)));
        using var rule=new Pen(p.Border);
        int y=D(65);
        foreach(var field in fields.Skip(1))
        {
            g.DrawLine(rule,0,y,Width,y);
            HomePaint.Text(g,field.Caption,CrimsonTheme.Caption,p.Muted,new(1,y+D(4),Width-3,D(21)));
            HomePaint.Text(g,field.Value,CrimsonTheme.Strong,p.Text,new(1,y+D(24),Width-3,D(26)));
            y+=D(56);
        }
    }
}

internal sealed class SummaryTile : Panel
{
    private readonly string _value,_icon;
    internal SummaryTile(string label,string value,string icon)
    {
        AccessibleName=Text=label;
        AccessibleDescription=_value=value;
        _icon=icon;
        DoubleBuffered=ResizeRedraw=true;
        Dock=DockStyle.Fill;
        Margin=new Padding(5);
        CrimsonTheme.WithSurface(this,Surface.Card);
        Studio.Corners(this);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;
        var p=CrimsonTheme.Palette;
        int D(int x)=>CrimsonTheme.Pixels(this,x);
        HomePaint.Box(g,ClientRectangle,p.Card,p.Border,D(14));
        var ink=_icon switch {"warning"=>p.WarningInk,"stock"=>p.SuccessInk,"bell"=>p.InfoInk,_=>Studio.Accent};
        int left=D(14),s=D(42);
        if(Width>D(190) && Height>D(54) && TextRenderer.MeasureText(g,_value,HomePaint.Heading).Width < Width-D(76))
        {
            var tint=Studio.Tint(ink,p.Card);
            HomePaint.Box(g,new(left,(Height-s)/2,s,s),tint,tint,D(12));
            HomePaint.Icon(g,_icon,ink,left+D(10),(Height-s)/2+D(10),D(22));
            left+=s+D(12);
        }
        HomePaint.Text(g,Text,CrimsonTheme.Caption,p.Muted,new(left,Height/2-D(28),Width-left-D(6),D(24)));
        var font=TextRenderer.MeasureText(g,_value,Studio.Value).Width>Width-left-D(5)?HomePaint.Heading:Studio.Value;
        if(TextRenderer.MeasureText(g,_value,font).Width>Width-left-D(5))font=CrimsonTheme.Strong;
        HomePaint.Text(g,_value,font,p.Text,new(left,Height/2-D(6),Width-left-D(4),D(35)));
    }
}

internal sealed class StudioButton : SimpleButton
{
    private bool _hot;
    protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);_hot=true;Invalidate();}
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);_hot=false;Invalidate();}
    protected override void OnPaint(PaintEventArgs e)
    {
        if(Width<8 || Height<8) return;
        var g=e.Graphics;
        var p=CrimsonTheme.Palette;
        int D(int x)=>CrimsonTheme.Pixels(this,x);
        var primary=Appearance.BackColor==CrimsonTheme.Crimson;
        var flat=ButtonStyle==DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
        var bg=Parent?.BackColor??p.Canvas;
        if(bg.A==0) bg=p.Canvas;
        g.Clear(bg);
        var color=!Enabled?p.Muted:primary?CrimsonTheme.Ivory:flat&&!_hot&&!Appearance.ForeColor.IsEmpty?Appearance.ForeColor:p.Text;
        var fill=!Enabled?p.Raised:primary?(_hot?CrimsonTheme.Maroon:CrimsonTheme.Crimson):_hot?p.Selected:p.Card;
        if(!flat || _hot || primary)
            HomePaint.Box(g,ClientRectangle,fill,primary?fill:Focused?p.Focus:p.Border,D(10));
        var icon=CrimsonTheme.ButtonIcon(this);
        var font=Appearance.Font??CrimsonTheme.Body;
        int w=string.IsNullOrEmpty(Text)?0:TextRenderer.MeasureText(g,Text,font,Size.Empty,TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix).Width;
        int x=D(5);
        if(icon!=null && (w==0 || Width>=w+D(31)))
        {
            var s=D(18);
            x=Math.Max(D(3),(Width-s-(w==0?0:w+D(7)))/2);
            HomePaint.Icon(g,icon,color,x,(Height-s)/2,s);
            x+=s+D(6);
            if(w>0) HomePaint.Text(g,Text,font,color,new(x,0,Width-x-2,Height));
        }
        else if(w>0) HomePaint.Text(g,Text,font,color,new(2,0,Width-4,Height),TextFormatFlags.HorizontalCenter);
        if(Focused&&ShowFocusCues) ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-4,-4),color,fill);
    }
}
