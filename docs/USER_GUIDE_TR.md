# Kullanım Kılavuzu

## İlk bağlantı ve hesap

1. **Hoş Geldiniz** ekranında mağaza adını kontrol edin. Uygulama bağlantıyı kendisi kurar. Sorun olursa otomatik denemeyi bekleyin veya **Yeniden Dene**'yi seçin. Bağlantı bir işlem sırasında kesildiyse yeniden göndermeden önce ilgili listeyi kontrol edin.
2. Çalışan, **Kaydol** yoluyla adı, kullanıcı adı, parolası, talep ettiği görev ve konumu girer. Başvuru beklerken personel hesabı açılmaz. Yönetici **Yönetim Girişi** kullanır. İlk yönetici kurulumunu mağaza sahibi bir kez tamamlar. Kurulmuş mağazada **İlk Kurulum** görünmez.
3. İşiniz bitince oturumu kapatın. Askıya alınan hesapla işlemler devam etmez. Parolanızı veya kurtarma kodunuzu paylaşmayın.

Sağ üstteki ay veya güneş simgesi temayı değiştirir ve seçiminizi kaydeder. Duraklatma düğmesi kıyafet hareketini durdurur. Windows hareket efektleri kapalıysa arka plan sabit kalır. Girişten geri dönmek için ok düğmesini veya Escape tuşunu kullanın.

**Şifremi Unuttum** güvenli kurtarma yolunu açıklar. Çalışan mağaza yöneticisine, mağaza sahibi yetkili sunucu görevlisine başvurur. Kod ve parola yalnız korumalı kurtarma ekranında girilir.

![Karşılama](screenshots/refinement/welcome.png)

## Üniversite gösterimi

**SmartFashionInventory Akademik Demo** kısayolunda **Atölye Moda · Demo** başlığını doğrulayın. Görevi seçin, görünen giriş yolunu ve **Giriş Yap** düğmesini kullanın. Örnek hesaplar hazırdır. Bu oturumdaki işlemler de demo mağazasında kalıcıdır. Gerçek mağazada işlem yapmayın.

## Görevler ve çalışma yolları

| Rol | Günlük işlemler |
|---|---|
| Mağaza Yöneticisi | **Çalışanlar** ekranında başvuruları ve yardımcı önerilerini inceleyin. Rol ve konum atayıp son kararı verin. Etkin hesabı askıya alabilir, yeniden etkinleştirebilir ve tanımlı yetkileri delege edebilirsiniz. Stok düzeltmesi, satın alma ve iade için yetkili kararı verin. |
| Yönetici Yardımcısı | **Çalışanlar** bölümünde bekleyen başvuruyu inceleyin ve öneri gönderin. Atanmış yetkilerle çalışın. Yöneticiye ayrılmış son kararlar yönetici oturumunda tamamlanır. |
| Reyon Sorumlusu | **Stok Yönetimi** ile kendi konumundaki mevcut, rezerve ve kullanılabilir miktarı inceleyin. **Stok Talepleri** ekranından reyon için kalem ve miktar ekleyip talep oluşturun. Teslim alınan miktarı girin. Kısmi teslimde kalan miktarı aynı belge üzerinden izleyin. |
| Satış Danışmanı | **Ürünler** ekranında SKU, renk, beden ve görseli inceleyin. **Satışlar** bölümünde sepeti hazırlayın, taslağı kaydedin ve kasaya gönderin. **Yapay Zekâ Asistanı → Beden Rehberi** ile uygun beden önerilerini kendi konumunuzdaki kullanılabilir stokla inceleyin. |
| Kasiyer | **Kasa** bölümünde sıradaki satış talebini açın. Kalemleri ve toplamı kontrol edip satışı onaylayın. Fişi görüntüleyin. **İade İşlemleri** üzerinden satışa bağlı iade talebi oluşturun. Onay durumunu takip edin. |
| Depo Sorumlusu | **Stok Talepleri** bölümünde yetkili talepleri karşılayın. Ayrılan miktarı kontrol edin ve sevk kaydını oluşturun. **Satın Alma** belgelerinde gelen mal için gerçek teslim miktarını girip varsa açık kalan miktarı takip edin. |
| Satın Alma Görevlisi | **Tedarikçiler** bölümünde firmaları yönetip **Satın Alma** bölümünde tedarikçi, hedef depo ve sipariş kalemlerini ekleyin. Onaya gönderin. Sipariş ve mal kabul durumunu izleyin. |

Ekranlar rol, etkin izin ve konuma göre açılır. Ürün adı ile varyantın SKU'su farklı kavramlardır. Katalog yöneticisi **Ürünler** üzerinden kategori, ürün, görsel ve varyant kaydı yapabilir. Hareket geçmişi miktarın değişme nedenini gösterir. Satış taslağı ve kasaya gönderim bakiyeyi düşürmez. Kasa onayı stok hareketi ve fiş oluşturur.

![Kasaya gelen satışlar](screenshots/phase11/cashier-queue.png)

## Ürün arama, onaylar ve sohbet

- **Fashion** mağazasındaki akademik ürünleri **AKD-** ve **AKD2-** kodlarıyla ayırt edebilirsiniz. Bunların satışları, iadeleri ve stokları rapor toplamlarına dahildir. Ayrı demo mağazası da korundu.
- Ürünler bölümünde reyonunuzu seçin. Kartlarda farklı türler önce gösterilir. Belirli bir tür için alt kategoriden seçim yapıp **Ara / Filtrele** düğmesine basın. **Temizle** ile eski filtreleri kaldırabilirsiniz.
- Beden danışmanlığında boy ve kilonuzu verdikten sonra giysi türünü, örneğin **Bol pantolon** yazın. Devamında **Bel çevrem 74 cm** gibi bir bilgi ekleyebilirsiniz. Başka müşteriye geçerken **Yeni Sohbet** seçin.
- Yönetici hesabında kartın fotoğrafına veya metnine tıklayarak seçim yapın. Seçili kartta kırmızı çerçeve ve onay işareti vardır. Tabloda ok tuşlarıyla seçimi taşıyabilirsiniz.
- **Ürün Ekle** ile yeni SKU kaydedin. **Varyant Ekle** aynı modelden başlar. **Ürün Türü** alt kategoridir. Fiyatlar TL olarak girilir. PNG görseller en fazla 1 MB olabilir. Detaylar daha büyük fotoğraf gösterir.
- **Ürün Sil** ve **Varyant Sil** yalnızca seçili SKU'yu hedefler. Kullanılmamış bir SKU'ya bağlı görsel varsa önce **Görsel Kaldır** ile ayrıca doğrulayın. Geçmişi olan üründe **Arşivle / Etkinleştir** kullanın.
- “Boyum 185 cm, kilom 80 kg. Hangi beden uygun gelir?” sorusuna ürün türüyle devam edebilirsiniz. **Yeni Sohbet** ölçüleri temizler. Marka ve kalıba göre beden değişebilir. Yanıt altındaki kaynak bilgisini kontrol edin.

- **Ürünler** içinde bir kategori kartı seçin. Kart sayısı model sayısını, filtre sonucu varyantları gösterir. Örneğin **Kadın** ve **Elbise** ile fiyat alt sınırını belirleyip **Ara / Filtrele** düğmesine basın.
- Yönetici **Onay Merkezi** içinde bekleyen, onaylanan, reddedilen veya tüm işlemleri açabilir. Tarih talep tarihidir. Türü ve arama metnini girip **Filtrele**'yi seçin. Bir satırı seçerek **Detayları Görüntüle** ile kararı inceleyin. Kararı değiştirmek için geçmiş ekranı kullanılmaz.
- **Yapay Zekâ Asistanı** içinde sorunuzu yazın. Enter gönderir, Shift+Enter alt satıra geçer. Öneriyi kullanmak için **Soruyu Ekle** seçeneğine basın. **İptal Et**, **Yanıtı Kopyala** ve **Yeni Sohbet** konuşmayı yönetir. Tablo içeren uygun yanıtlarda **PDF Olarak Kaydet** açılır. Sohbet pencereye özeldir. Yetkili konum ve tarih aralığını kontrol edin.

## Bildirimler, raporlar ve görünüm

- **Bildirimler** merkezinde olayları açın ve okundu işaretleyin. Bağlantı geri geldiğinde merkezde saklanmış olaylar yeniden görüntülenebilir.
- **Raporlar** ve **Ana Sayfa** bölümünde erişiminize uygun konum ve tarih aralığını seçin. Sunulan Excel/PDF dışa aktarma işlemleri de aynı yetki kapsamına tabidir.
- **Ayarlar** içinde açık veya koyu temayı, dar menüyü, tablo ve menü yazı boyutunu, açılır bildirimleri seçip **Ayarları Kaydet** düğmesine basın. Bu tercihler aynı Windows kullanıcısı için saklanır. **Okunmuş** ve **Okunmamış** bildirimleri ayrı görüntüleyin. **Hesap ve Güvenlik** bölümünden şifre değiştirebilir veya oturumu kapatabilirsiniz. Yetkili yönetici mağaza adını ve logosunu **Mağaza Ayarları** üzerinden merkezi olarak düzenleyebilir.
- Gemini anahtarı yalnızca sunucuya tanımlanır. Servis erişilemezse ekran durum bildirir. Ürün fiyatını, stok bilgisini ve son satış kararını uygulama kayıtlarından kontrol edin.

![Yapay zekâ beden rehberi, yerel kontrollü örnek](screenshots/phase10/recommendation-light.png)

[Kurulum](SETUP_GUIDE_TR.md) · [Gemini kurulumu](GEMINI_SETUP_TR_AR.md) · [Canlı gösterim](DEMO_SCRIPT_TR.md)

## Satış danışmanı paneli

**Ctrl+K** ile üst arama alanına geçin. Ürün adı, SKU veya barkod yazıp **Enter** tuşuna basın. **F5** ana sayfa verilerini yeniler. **Yeni Satış** ve **Beden Rehberi** doğrudan ilgili işlemi açar.

- **Kritik stok** veya **Çok satanlar** içindeki ürünü seçerek ayrıntılarını inceleyin. Pencereyi kapatınca ana sayfada kalırsınız.
- **Tümünü gör** ile yetkili konumlardaki kritik stokları listeleyin.
- **Kasada bekleyen** ile kendi bekleyen satış taleplerinizi açın. Bunlar onaylanmadan satış toplamına eklenmez.

Bugünkü satışlar tamamlanmış kendi fişlerinizdeki adet ve brüt tutardır. Dönem İstanbul saatine göredir. Henüz satış yoksa sıfır görürsünüz. Son 30 günün çok satanlarında güncel satış fiyatı görünür. Asistan önerisi yerel stok verilerini kullanır.

Ana sayfadaki **Yapay Zekâ Asistanı** mevcut yetkilerinizle mağaza sohbetini açar. **Asistan önerisi** kartında stok kayıtlarından hesaplanan kısa bilgi gösterilir.

### Ürün kartları

**Ürünler** ilk açılışta kartları gösterir. Konum, kategori, beden, renk ve sıralama üsttedir. Fiyat aralığı ve diğer seçenekler için **Fiyat ve filtreler** bölümünü açın, ardından **Ara / Filtrele** ile uygulayın. **Tablo Görünümü** ayrıntılı listeyi, **Kart Görünümü** fotoğrafları açar.

- Kartı seçerek sağ paneli açın. Fotoğrafın üzerine gelerek yakınlaştırın. Klavyede Tab ile karta gelin, Boşluk ile seçin, Enter ile ayrıntıları açın.
- Modelde kayıtlı renk ve bedenleri kullanın. Seçili renkte olmayan veya tükenen bedenlerin üzeri çizilidir. Konum satırı seçilen reyondaki stok miktarını gösterir.
- Yetkili satış konumunda **−** ve **+** ile adedi ayarlayıp **Sepete Ekle** seçin. Sepet fiyat ve stok bilgisini tekrar kontrol eder. Nihai stok hareketi kasada satış onaylandığında gerçekleşir.
- Katalog yönetimi yetkisi olan personel **Ürün Ekle** ve **Ürün Düzenle** işlemlerine kartlardan, diğer işlemlere tablodan ulaşabilir.

**Ürünler** tablosunda bir satıra tıklayın. Kırmızı seçim ve sağda ürün bilgileri görünür. Ayrıntı penceresi için çift tıklayın veya Enter tuşuna basın. **Sepete Ekle** için yetkili konumda satılabilir stok gerekir. Sepeti açmak stoktan düşmez. Fiyat sütunu yatay kaydırmada sabittir.

### Mağaza ve yönetim

**Ana Sayfa → Mağaza** ortak vitrindir. Fotoğraflı koleksiyona tıklayarak yetkiniz olan ürünleri, ürün kartına tıklayarak ayrıntıları açın. **Asistana sor** sohbeti açar. **Yönetim** yalnızca mağaza yöneticisine açıktır. Sağdaki **Sohbet** ve **Tüm göstergeler** ile çalışma alanını genişletebilirsiniz. Diğer çalışanlar **Görevim** ile kendi ekranına döner.

**Stok Yönetimi → Stok Durumu** ve **Kritik Stok** ekranlarında her model kodu tek satırdır. Beden 3 / 4, seçili konumlarda tanımlı dört bedenden üçünün aktif ve kullanılabilir stoğu olduğu anlamına gelir. Renk de aynı şekilde okunur. Payda bir satın alma hedefi değildir. Beden ve renk filtreleri modeli bulur, toplamlar o modelin seçilen konumlardaki tüm çeşitlerini kapsar. Satıra çift tıklayın veya **Beden ve konumları aç** seçin. Düzeltme ve kritik limit için önce doğru beden, renk ve konumu seçin. **Temizle** modeli kaldırır.

**Yapay Zekâ Asistanı** içinde hazır soru seçmeniz gerekmez. “Erkek reyonunda kaç pantolon kaldı?”, “Bu ay en çok hangi ürünler satıldı?” ve ardından “Peki geçen ay?” yazabilirsiniz. Satış danışmanı yalnız kendi satışlarını görür. Gemini açıkken serbest sorunuz ve varsa önceki sohbet sorunuz Google'a gönderilebilir. Kişisel bilgileri, parolaları ve ticari sırları yazmayın. Yerel kullanım için **Gemini kullan** seçimini kaldırın. **Yeni Sohbet** ile bağlamı temizleyin.

[Kısa personel kılavuzu](STAFF_GUIDE_TR.md) · [Panel değişiklikleri ve testler](PREMIUM_DASHBOARD_REPORT.md)
