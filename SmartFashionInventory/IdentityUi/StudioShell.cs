using DevExpress.XtraEditors;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Services;
using SmartFashionInventory.Presentation;

namespace SmartFashionInventory.IdentityUi;

internal sealed partial class StaffDashboard
{
    private readonly Panel _titleStrip=new() {Dock=DockStyle.Fill,Margin=Padding.Empty};
    private string _scope="";
    private StaffApiClient? _metricsClient;
    private TableLayoutPanel? _ribbon;
    private int _request;
    private async Task LoadRibbonAsync(Page page)
    {
        var serial=++_request;
        _ribbon?.Dispose();
        _ribbon=null;
        string[] labels=page.Title switch
        {
            "Stok Yönetimi"=>["Toplam Ürün","Kullanılabilir Stok","Rezerve Stok","Kritik Stok"],
            "Stok Talepleri"=>["Bekleyen Stok Talepleri","Yoldaki Ürünler","Rezerve Stok","Kritik Stok"],
            "Satın Alma"=>["Bekleyen Satın Alma","Bekleyen Mal Kabul","Kritik Stok"],
            "Raporlar"=>["Net Satış","Brüt Satış","İade Tutarı","Kullanılabilir Stok","Kritik Stok","Rezerve Stok","Yoldaki Ürünler"],
            _=>[]
        };
        if(labels.Length==0 || _metricsClient==null)return;
        try
        {
            await Task.Delay(180);
            if(serial!=_request || IsDisposed)return;
            var data=await _metricsClient.GetAsync<OperationsDashboard>("/reports/dashboard");
            if(serial!=_request || IsDisposed || Disposing)return;
            var metrics=labels.Join(data.Metrics,x=>x,m=>m.Label,(_,m)=>m).Take(4).ToArray();
            if(metrics.Length<2)return;
            var row=Studio.Line(Enumerable.Repeat(1f,metrics.Length).ToArray());
            row.Dock=DockStyle.Bottom;
            row.Padding=new Padding(10,0,10,0);
            foreach(var metric in metrics)
            {
                var icon=metric.Money?"sale":metric.Label.Contains("Kritik")?"warning":metric.Label.Contains("Bekleyen")?"bell":"stock";
                var value=metric.Money?(metric.Value/100m).ToString("N2",System.Globalization.CultureInfo.GetCultureInfo("tr-TR"))+" ₺":metric.Value.ToString("N0",System.Globalization.CultureInfo.GetCultureInfo("tr-TR"));
                var card=new SummaryTile(metric.Label,value,icon);
                _tips.SetToolTip(card,"Genel bakış  ·  Yetkili tüm konumlar  ·  "+metric.Label+"  "+value);
                row.Controls.Add(card);
            }
            _ribbon=row;
            _titleStrip.Controls.Add(row);
            _titleSize?.Invoke();
        }
        catch(Exception ex) when(ex is StaffApiException or System.Net.Http.HttpRequestException or OperationCanceledException or System.Text.Json.JsonException)
        {
            // A supplementary overview must never block the filtered workspace.
        }
    }
    private void TitleStrip(TableLayoutPanel work)
    {
        work.RowCount=3;
        work.RowStyles.Insert(1,new RowStyle(SizeType.Absolute,0));
        work.SetRow(_content,2);
        work.Controls.Add(_titleStrip,0,1);
        _titleStrip.Paint+=(_,e)=>{
            if(_current==null || _titleStrip.Height<20)return;
            var p=CrimsonTheme.Palette;
            int D(int x)=>CrimsonTheme.Pixels(this,x);
            var rect=_titleStrip.ClientRectangle;
            var title=_current.Title;
            var hint=title switch
            {
                "Ürünler"=>"Katalog   /   Model, renk ve beden",
                "Stok Yönetimi"=>"Model bazında stok   ·   Mevcut / tanımlı beden ve renk",
                "Stok Talepleri"=>"Reyon ve depo arasındaki ürün akışı",
                "Satın Alma"=>"Siparişler ve teslim alınan ürünler",
                "Tedarikçiler"=>"Firma bilgileri ve sipariş geçmişi",
                "Kasa"=>"Bekleyen talepler ve ödeme",
                "Satışlar"=>"Satış hazırlığı ve kasa kuyruğu",
                "İade İşlemleri"=>"Satış fişleri ve iade talepleri",
                "Çalışanlar"=>"Hesaplar, görevler ve çalışma konumları",
                "Onay Merkezi"=>"Başvurular ve son kararlar",
                "Raporlar"=>"Yetkili konumlardaki mağaza hareketleri",
                "Yapay Zekâ Asistanı"=>"Sorunuzu kendi cümlelerinizle yazın.",
                "Mağaza Ayarları"=>"Mağaza kimliği ve iletişim bilgileri",
                "Bildirimler"=>"Son gelişmeler ve ilgili kayıtlar",
                "Ayarlar"=>"Görünüm ve bildirim tercihleri",
                "Hesap"=>"Kullanıcı bilgileri ve güvenlik",
                _=>""
            };
            if(_ribbon is {Visible:true})rect.Height-=_ribbon.Height;
            bool tall=rect.Height>D(58);
            if(_ribbon is {Visible:true})
                HomePaint.Text(e.Graphics,"Genel bakış   ·   Yetkili tüm konumlar",CrimsonTheme.Caption,p.Muted,new(rect.Width-D(315),0,D(292),rect.Height),TextFormatFlags.Right);
            HomePaint.Text(e.Graphics,title,tall?Studio.PageTitle:Studio.Display,p.Text,new(D(23),0,rect.Width-D(40),tall?D(44):rect.Height));
            if(tall)HomePaint.Text(e.Graphics,hint,CrimsonTheme.Body,p.Muted,new(D(24),D(43),rect.Width-D(40),D(24)));
        };
        void SizeTitle()
        {
            var height=_current==null || _current.View==_home || work.Height<CrimsonTheme.Pixels(this,670)
                ? 0:CrimsonTheme.Pixels(this,work.Height>CrimsonTheme.Pixels(this,810)?72:43);
            if(_ribbon!=null)
            {
                var visible=height>0 && work.Height>=CrimsonTheme.Pixels(this,705) && work.Width>=CrimsonTheme.Pixels(this,815);
                _ribbon.Visible=visible;
                _ribbon.Height=CrimsonTheme.Pixels(this,work.Height>=CrimsonTheme.Pixels(this,850)?92:75);
                if(visible)height+=_ribbon.Height;
            }
            if(work.RowStyles[1].Height!=height) work.RowStyles[1].Height=height;
            _titleStrip.Visible=height>0;
            _titleStrip.Invalidate();
        }
        work.Resize+=(_,_)=>SizeTitle();
        _titleSize=SizeTitle;
    }
    private Action? _titleSize;

    private void GroupRail()
    {
        string? group=null;
        foreach(var page in _pages)
        {
            var section=page.Title switch {
                "Ana Sayfa" or "Ürünler" or "Stok Yönetimi"=>"GENEL",
                "Çalışanlar" or "Onay Merkezi" or "Raporlar" or "Yapay Zekâ Asistanı"=>"YÖNETİM",
                "Mağaza Ayarları" or "Bildirimler" or "Ayarlar"=>"SİSTEM",
                _=>"OPERASYON"
            };
            if (section==group) continue;
            group=section;
            var label=CrimsonTheme.Label(section,Studio.Micro,true);
            label.AutoSizeMode=LabelAutoSizeMode.Default;
            label.Margin=new Padding(14,8,0,4);
            _rail.Controls.Add(label);
            _rail.Controls.SetChildIndex(label,_rail.Controls.GetChildIndex(page.Button));
        }
    }

    private void RequestLogout()
    {
        using var popup=new CrimsonForm {Text="Oturumu kapat",StartPosition=FormStartPosition.CenterParent,
            ClientSize=new Size(482,292),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false};
        var panel=new TableLayoutPanel { Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Padding=new Padding(27) };
        panel.RowStyles.Add(new(SizeType.Absolute,51));
        panel.RowStyles.Add(new(SizeType.Absolute,59));
        panel.RowStyles.Add(new(SizeType.Percent,100));
        panel.RowStyles.Add(new(SizeType.Absolute,50));
        var seal=new Panel{ Dock=DockStyle.Fill };
        seal.Paint+=(_,e)=>{
            int side=Math.Min(seal.Height-1,CrimsonTheme.Pixels(this,46));
            if(side<8)return;
            int x=(seal.Width-side)/2;
            var color=CrimsonTheme.Palette.Selected;
            HomePaint.Box(e.Graphics,new(x,0,side,side),color,color,side/2);
            HomePaint.Icon(e.Graphics,"logout",Studio.Accent,x+side/4,side/4,side/2);
        };
        panel.Controls.Add(seal);
        void Center(string text,Font font,bool muted=false)
        {
            var label=CrimsonTheme.Label(text,font,muted);
            label.Dock=DockStyle.Top;
            label.Appearance.TextOptions.HAlignment=DevExpress.Utils.HorzAlignment.Center;
            label.Appearance.Options.UseTextOptions=true;
            panel.Controls.Add(label);
        }
        Center("Çıkış yapılsın mı?",Studio.PageTitle);
        Center("Bu cihazdaki oturumunuz kapatılacak. Kaydedilmemiş işlemlerinizi önce tamamlayın.",CrimsonTheme.Body,true);
        var buttons=Studio.Line(50,50);
        var cancel=StaffUi.Button("Vazgeç");
        var exit=StaffUi.Button("Çıkış yap",true);
        CrimsonTheme.WithButton(exit,true,"logout");
        exit.DialogResult=DialogResult.OK;
        cancel.DialogResult=DialogResult.Cancel;
        buttons.Controls.Add(cancel);buttons.Controls.Add(exit);
        exit.Dock=cancel.Dock=DockStyle.Fill;
        popup.Controls.Add(panel);
        panel.Controls.Add(buttons);
        popup.CancelButton=popup.AcceptButton=cancel;
        if(popup.ShowDialog(this)==DialogResult.OK) Close();
    }

    private Control Account(StaffProfile profile,Action password,Action transfer,Action preferences)
    {
        var root=new Panel {Dock=DockStyle.Fill,AutoScroll=true,Padding=new Padding(15)};
        var columns=Studio.Line(29,71);
        columns.Dock=DockStyle.Top;
        columns.Height=CrimsonTheme.Pixels(this,498);
        columns.MinimumSize=new Size(705,0);
        root.Controls.Add(columns);
        var person=new TableLayoutPanel {ColumnCount=1,Padding=new Padding(22),Margin=new Padding(8),Dock=DockStyle.Fill};
        CrimsonTheme.WithCard(person);
        var initials=string.Concat(profile.DisplayName.Split(' ',StringSplitOptions.RemoveEmptyEntries).Take(2).Select(word=>word[0])).ToUpper(System.Globalization.CultureInfo.GetCultureInfo("tr-TR"));
        person.Controls.Add(Studio.Badge("staff","PROFİL",initials));
        person.Controls.Add(CrimsonTheme.Label(profile.DisplayName,Studio.Display));
        person.Controls.Add(CrimsonTheme.Label(profile.Role.Name,CrimsonTheme.Body,true));
        person.Controls.Add(CrimsonTheme.Label(_scope,CrimsonTheme.Body,true));
        void ActionButton(Control parent,string text,string icon,Action click,bool primary=false)
        {
            var action=StaffUi.Button(text,primary);
            CrimsonTheme.WithButton(action,primary,icon);
            action.Click+=(_,_)=>click();
            action.Dock=DockStyle.Top;
            action.Margin=new Padding(3,14,3,4);
            action.MinimumSize=new Size(0,CrimsonTheme.Pixels(this,45));
            parent.Controls.Add(action);
        }
        ActionButton(person,"Görünüm ve tercihler","settings",preferences);
        var right=new TableLayoutPanel {ColumnCount=1,Padding=new Padding(24),Margin=new Padding(8),Dock=DockStyle.Fill};
        CrimsonTheme.WithCard(right);
        right.Controls.Add(CrimsonTheme.Label("Hesap bilgileri",Studio.Display));
        var details=Studio.Line(50,50);
        details.Dock=DockStyle.Top;
        details.Height=CrimsonTheme.Pixels(this,85);
        details.Controls.Add(new SummaryTile("Görev",profile.Role.Name,"staff"));
        details.Controls.Add(new SummaryTile("Yetkili konum",profile.Locations.Length.ToString(),"stock"));
        right.Controls.Add(details);
        right.Controls.Add(DesktopLayout.Rule());
        right.Controls.Add(CrimsonTheme.Label("Güvenlik",Studio.Display));
        right.Controls.Add(CrimsonTheme.Label("Görev ve konum erişiminiz mağaza yetkilerine göre belirlenir.",CrimsonTheme.Body,true));
        ActionButton(right,"Şifreyi Değiştir","staff",password,true);
        ActionButton(right,profile.Role.Code=="manager"?"Çalışanlar ve yönetim devri":"Yönetim Devrini Kabul Et","transfer",transfer);
        ActionButton(right,"Oturumu Kapat","logout",RequestLogout);
        columns.Controls.Add(person);columns.Controls.Add(right);
        return root;
    }
}
