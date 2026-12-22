using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using DevExpress.XtraEditors;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.Services;

namespace SmartFashionInventory.Presentation;

// The shared page only requests products through the signed-in session's catalog scope.
// The second page is the existing role-specific workspace, never a privileged role switch.
internal sealed class HomeHub : Panel
{
    private readonly Panel _role;
    private readonly StaffApiClient _api;
    private readonly bool _catalog;
    private readonly Action<int?> _collection;
    private readonly Func<int,Task> _detail;
    private readonly TableLayoutPanel _store = Grid(100);
    private readonly TableLayoutPanel _banners=Grid(33,34,33);
    private readonly TableLayoutPanel _cards=Grid(25,25,25,25);
    private readonly LabelControl _status=CrimsonTheme.Label("",CrimsonTheme.Caption,true);
    private readonly Bitmap _art;
    private bool _shared,_busy,_opening;

    internal HomeHub(Panel role,StaffApiClient api,StaffProfile profile,Action<int?> collection,
        Func<int,Task> detail,Action assistant,Action inbox)
    {
        _api=api;
        _role=role;
        _catalog=profile.Permissions.Contains(InventoryPermissions.CatalogRead);
        _collection=collection;
        _detail=detail;
        using var stream=typeof(HomeHub).Assembly.GetManifestResourceStream("StoreCollections.png")!;
        using var source=Image.FromStream(stream);
        _art=new Bitmap(source);
        var bar=new FlowLayoutPanel { Dock=DockStyle.Top, Height=D(45),Padding=new Padding(D(13),D(4),0,0),WrapContents=false };
        var personal=StaffUi.Button(profile.Role.Code=="manager"?"Yönetim":"Görevim");
        var store=StaffUi.Button("Mağaza");
        bar.Controls.AddRange([personal,store]);
        _role.Dock=DockStyle.Fill;
        _store.Visible=false;
        _store.Padding=new Padding(D(12),D(6),D(12),D(6));
        _store.RowStyles.Add(new(SizeType.Absolute,D(54)));
        _store.RowStyles.Add(new(SizeType.Percent,39));
        _store.RowStyles.Add(new(SizeType.Absolute,D(47)));
        _store.RowStyles.Add(new(SizeType.Percent,61));
        _store.RowStyles.Add(new(SizeType.Absolute,D(24)));
        var header=Grid(100,0);
        header.ColumnStyles[1].SizeType=SizeType.AutoSize;
        var title=CrimsonTheme.Label("Mağaza vitrini",HomePaint.Greeting);
        title.Anchor=AnchorStyles.Left;
        title.AutoSizeMode=LabelAutoSizeMode.Default;
        header.Controls.Add(title,0,0);
        var tools=new FlowLayoutPanel { AutoSize=true, Anchor=AnchorStyles.Right,WrapContents=false };
        void Link(string name,string icon,Action open,int width,bool primary=false)
        {
            var action=new HomeAction(name,icon,primary){ Size=new Size(D(width),D(39)),Margin=new Padding(D(9),0,0,0) };
            action.Click+=(_,_)=>open();
            tools.Controls.Add(action);
        }
        if (_catalog) Link("Tüm ürünler","shirt",()=>_collection(null),151);
        Link("Bildirimlerim","bell",inbox,154);
        Link("Asistana sor","sparkle",assistant,161,true);
        header.Controls.Add(tools,1,0);
        _store.Controls.Add(header,0,0);
        _store.Controls.Add(_banners,0,1);
        var section=CrimsonTheme.Label(_catalog?"Koleksiyondan seçmeler":"Son bildirimlerim",HomePaint.Heading);
        section.Anchor=AnchorStyles.Left;
        section.AutoSizeMode=LabelAutoSizeMode.Default;
        _store.Controls.Add(section,0,2);
        _store.Controls.Add(_cards,0,3);
        var prompt=new HomeAction("Mağaza asistanını aç",paint:(g,r,hot)=>{
            var bg=hot?CrimsonTheme.Maroon:Color.FromArgb(91,22,39);
            HomePaint.Box(g,r,bg,bg,D(12));
            HomePaint.Icon(g,"sparkle",CrimsonTheme.Ivory,D(18),r.Height/2-D(10),D(20));
            HomePaint.Text(g,"Mağaza asistanı    ·    Stok, satış veya beden hakkında soru sorun",CrimsonTheme.Strong,
                CrimsonTheme.Ivory,new(D(50),0,r.Width-D(100),r.Height));
            HomePaint.Text(g,"→",Studio.Display,CrimsonTheme.Ivory,new(r.Width-D(40),0,D(36),r.Height));
        }){Dock=DockStyle.Fill};
        prompt.Click+=(_,_)=>assistant();
        var foot=Grid(77,23);
        foot.Controls.Add(prompt,0,0);
        foot.Controls.Add(_status,1,0);
        _store.Controls.Add(foot,0,4);
        _store.RowStyles[4].Height=D(53);
        Controls.Add(_store);
        Controls.Add(_role);
        Controls.Add(bar);
        void SelectPage(bool common)
        {
            _shared=common;
            CrimsonTheme.WithButton(personal,!common,profile.Role.Code=="manager"?"reports":"home");
            CrimsonTheme.WithButton(store,common,"shirt");
            _role.Visible=!common;
            _store.Visible=common;
        }
        SelectPage(false);
        personal.Click+=async (_,_)=>{ SelectPage(false);await RefreshPageAsync(); };
        store.Click+=async (_,_)=>{ SelectPage(true);await RefreshPageAsync(); };
    }

    private int D(int value)=>CrimsonTheme.Pixels(this,value);
    private static TableLayoutPanel Grid(params float[] widths)
    {
        var layout=new TableLayoutPanel { ColumnCount=widths.Length,Dock=DockStyle.Fill,Margin=Padding.Empty };
        foreach(var width in widths) layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,width));
        return layout;
    }

    internal async Task RefreshPageAsync()
    {
        if (!_shared)
        {
            if (_role is SalesHome sales) await sales.LoadAsync();
            else if (_role is WorkspaceHome workspace) await workspace.LoadAsync();
            return;
        }
        if (_busy || IsDisposed) return;
        _busy=true;
        try
        {
            DesktopLayout.Status(_status,"Vitrin hazırlanıyor…",Tone.Info);
            foreach(var grid in new[]{_cards,_banners})
                foreach(var child in grid.Controls.Cast<Control>().ToArray()) child.Dispose();
            var names=new[]{"Erkek","Kadın","Çocuk"};
            var options=_catalog ? await _api.GetAsync<CatalogOptions>("/catalog/options") : null;
            var categories=_catalog ? await _api.GetAsync<CategorySummary[]>("/catalog/categories") : [];
            if(IsDisposed)return;
            for (var i=0;i<names.Length;i++)
            {
                var category=options?.Categories.FirstOrDefault(c=>c.Name==names[i]);
                var count=categories.FirstOrDefault(c=>c.CategoryId==category?.Id)?.Models ?? 0;
                var index=i;
                var label=names[i]+" Koleksiyonu";
                int frame=0;
                var tile=new HomeAction(label,paint:(g,r,hot)=>Banner(g,r,index,names[index],count,hot,frame))
                    { Dock=DockStyle.Fill,Margin=new Padding(D(5)),Enabled=count>0 };
                if (count>0)
                {
                    tile.Click+=(_,_)=>_collection(category!.Id);
                    if (SystemInformation.IsMenuAnimationEnabled && !SystemInformation.HighContrast)
                    {
                        var motion=new System.Windows.Forms.Timer { Interval=24 };
                        var direction=1;
                        tile.MouseEnter+=(_,_)=>{ direction=1; motion.Start(); };
                        tile.MouseLeave+=(_,_)=>{ direction=-1; motion.Start(); };
                        motion.Tick+=(_,_)=>{
                            frame=Math.Clamp(frame+direction,0,8);
                            if (frame==0 || frame==8 || !tile.Visible) motion.Stop();
                            tile.Invalidate();
                        };
                        tile.Disposed+=(_,_)=>motion.Dispose();
                    }
                }
                _banners.Controls.Add(tile,i,0);
            }
            if (_catalog)
            {
                var sections=categories.Where(c=>c.Models>0).Take(3).ToArray();
                var samples=await Task.WhenAll(sections.Select(c=>_api.GetAsync<PageResult<CatalogProduct>>(
                    $"/catalog/variants?active=true&byStyle=true&sort=collection&pageSize=4&categoryId={c.CategoryId}")));
                if(IsDisposed)return;
                var chosen=new List<CatalogProduct>(4);
                for (var round=0;round<4 && chosen.Count<4;round++)
                {
                    foreach (var sample in samples)
                    {
                        var next=sample.Items.Where(x=>chosen.All(p=>p.StyleCode!=x.StyleCode))
                            .OrderByDescending(x=>x.HasImage)
                            .ThenBy(x=>chosen.Any(p=>p.ProductType==x.ProductType)).FirstOrDefault();
                        if (next!=null) chosen.Add(next);
                        if (chosen.Count==4) break;
                    }
                }
                await Task.WhenAll(chosen.Select((item,index)=>AddProductAsync(item,index)));
                if (!IsDisposed && chosen.Count==0) _cards.Controls.Add(CrimsonTheme.Label("Yetkili konumda ürün yok."));
            }
            else
            {
                var notes=await _api.GetAsync<PageResult<NoticeRow>>("/notifications?page=1");
                if (IsDisposed) return;
                foreach(var note in notes.Items.Take(4)) _cards.Controls.Add(CrimsonTheme.Label(note.Title,CrimsonTheme.Strong));
                if(notes.Total==0) _cards.Controls.Add(CrimsonTheme.Label("Henüz bildirim yok."));
            }
            if(!IsDisposed) DesktopLayout.Status(_status,"Vitrin güncel.",Tone.Success);
        }
        catch(Exception ex){if(!IsDisposed) DesktopLayout.Status(_status,StaffUi.ErrorMessage(ex),Tone.Warning);}
        finally { _busy=false; }
    }

    private void Banner(Graphics g,Rectangle r,int index,string name,int count,bool hot,int frame)
    {
        if(r.Width<12 || r.Height<12)return;
        var strip=_art.Height/3;
        var scale=Math.Max((float)r.Width/_art.Width,(float)r.Height/(strip-8))*(1+frame*.005f);
        var h=(int)(r.Height/scale);
        var w=(int)(r.Width/scale);
        var x=(int)((_art.Width-w)*.86);
        var state=g.Save();
        using var path=new GraphicsPath();
        path.AddRoundedRectangle(r,new Size(D(11),D(11)));
        g.SetClip(path,CombineMode.Intersect);
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.DrawImage(_art,r,new Rectangle(x,index*strip+(strip-h)/2,w,h),GraphicsUnit.Pixel);
        using var shade=new LinearGradientBrush(r,Color.FromArgb(hot?218:196,15,11,10),Color.FromArgb(5,15,11,10),0f);
        g.FillRectangle(shade,r);
        var mid=r.Height/2;
        HomePaint.Text(g,name,HomePaint.Greeting,CrimsonTheme.Ivory,new(D(17),mid-D(47),r.Width-D(28),D(38)));
        HomePaint.Text(g,"Koleksiyonu",CrimsonTheme.Section,CrimsonTheme.Ivory,new(D(18),mid-D(11),r.Width-D(24),D(34)));
        if(count>0)HomePaint.Text(g,$"{count} model   →",CrimsonTheme.Strong,Color.Wheat,new(D(19),mid+D(24),r.Width-D(25),D(28)));
        g.Restore(state);
    }

    private async Task AddProductAsync(CatalogProduct item,int column)
    {
        Bitmap? photo=null;
        var price=(item.SalePriceKurus/100m).ToString("N2",CultureInfo.GetCultureInfo("tr-TR"))+" ₺";
        var card=new HomeAction(item.Name,paint:(g,r,hot)=>
        {
            if(r.Width<D(60)||r.Height<D(92)) return;
            var p=CrimsonTheme.Palette;
            HomePaint.Box(g,r,p.Card,hot?CrimsonTheme.Crimson:p.Border,D(10));
            HomePaint.Photo(g,photo,new(D(6),D(6),r.Width-D(12),r.Height-D(84)),D(8));
            HomePaint.Text(g,item.Name,CrimsonTheme.Strong,p.Text,new(D(12),r.Bottom-D(77),r.Width-D(24),D(25)));
            HomePaint.Text(g,item.Size+" · "+item.Color,CrimsonTheme.Caption,p.Muted,new(D(12),r.Bottom-D(53),r.Width-D(22),D(20)));
            HomePaint.Text(g,price,HomePaint.Heading,HomePaint.Gold,new(D(12),r.Bottom-D(34),r.Width-D(55),D(30)));
            HomePaint.Icon(g,"next",p.Text,r.Width-D(32),r.Height-D(28),D(19));
        }) { Margin=new Padding(D(5)),Dock=DockStyle.Fill };
        card.Disposed+=(_,_)=>photo?.Dispose();
        card.Click+=async (_,_)=>{
            if (_opening)return;
            _opening=true;
            try{ await _detail(item.Id); }
            catch(Exception ex){ if(!IsDisposed) DesktopLayout.Status(_status,StaffUi.ErrorMessage(ex),Tone.Warning); }
            finally{ _opening=false; }
        };
        _cards.Controls.Add(card,column,0);
        if(!item.HasImage)return;
        try
        {
            var image=await _api.GetAsync<ProductImagePayload>($"/catalog/variants/{item.Id}/image");
            if(card.IsDisposed || IsDisposed)return;
            using var stream=new MemoryStream(image.Png);
            using var source=Image.FromStream(stream);
            photo=new Bitmap(source);
            card.Invalidate();
        }
        catch(Exception ex) when(ex is StaffApiException or ArgumentException) { }
    }

    protected override void Dispose(bool disposing)
    {
        if(disposing) _art.Dispose();
        base.Dispose(disposing);
    }
}
