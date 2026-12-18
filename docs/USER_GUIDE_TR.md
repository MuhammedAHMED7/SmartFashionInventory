# Kullanım Kılavuzu

## İlk bağlantı ve hesap

1. **Sunucu Bağlantısı** ekranında **Bağlantıyı Kontrol Et** seçeneğini kullanın. Sunucu hazır olunca giriş düğmeleri açılır. Bağlantı koparsa işlemin sonucunu yeniden bağlanınca ilgili listeden kontrol edin.
2. Çalışan, **Personel Girişi → Kaydol** yoluyla adı, kullanıcı adı, parolası, talep ettiği görev ve konumu girer. Başvuru beklerken personel hesabı açılmaz. Yönetici **Yönetim Girişi** kullanır. İlk yönetici kurulumunu mağaza sahibi bir kez tamamlar. Kurulmuş mağazada **İlk Kurulum** görünmez.
3. İşiniz bitince oturumu kapatın. Askıya alınan hesapla işlemler devam etmez. Parolanızı veya kurtarma kodunuzu paylaşmayın.

![Personel girişi](screenshots/phase09/personnel-login.png)

## Görevler ve çalışma yolları

| Rol | Günlük işlemler |
|---|---|
| Mağaza Yöneticisi | **Çalışanlar** ekranında başvuruları ve yardımcı önerilerini inceleyin. Rol ve konum atayıp son kararı verin. Etkin hesabı askıya alabilir, yeniden etkinleştirebilir ve tanımlı yetkileri delege edebilirsiniz. Stok düzeltmesi, satın alma ve iade için yetkili kararı verin. |
| Yönetici Yardımcısı | **Çalışanlar** bölümünde bekleyen başvuruyu inceleyin ve öneri gönderin. Atanmış yetkilerle çalışın. Yöneticiye ayrılmış son kararlar yönetici oturumunda tamamlanır. |
| Reyon Sorumlusu | **Stok Yönetimi** ile kendi konumundaki mevcut, rezerve ve kullanılabilir miktarı inceleyin. **Stok Talepleri** ekranından reyon için kalem ve miktar ekleyip talep oluşturun. Teslim alınan miktarı girin. Kısmi teslimde kalan miktarı aynı belge üzerinden izleyin. |
| Satıcı | **Ürünler** ekranında SKU, renk, beden ve görseli inceleyin. **Satışlar** bölümünde sepeti hazırlayın, taslağı kaydedin ve kasaya gönderin. **Yapay Zekâ Asistanı → Beden Rehberi** ile uygun beden önerilerini kendi konumunuzdaki kullanılabilir stokla inceleyin. |
| Kasiyer | **Kasa** bölümünde sıradaki satış talebini açın. Kalemleri ve toplamı kontrol edip satışı onaylayın. Fişi görüntüleyin. **İade İşlemleri** üzerinden satışa bağlı iade talebi oluşturun. Onay durumunu takip edin. |
| Depo Sorumlusu | **Stok Talepleri** bölümünde yetkili talepleri karşılayın. Ayrılan miktarı kontrol edin ve sevk kaydını oluşturun. **Satın Alma** belgelerinde gelen mal için gerçek teslim miktarını girip varsa açık kalan miktarı takip edin. |
| Satın Alma Görevlisi | **Tedarikçiler** bölümünde firmaları yönetip **Satın Alma** bölümünde tedarikçi, hedef depo ve sipariş kalemlerini ekleyin. Onaya gönderin. Sipariş ve mal kabul durumunu izleyin. |

Ekranlar rol, etkin izin ve konuma göre açılır. Ürün adı ile varyantın SKU'su farklı kavramlardır. Katalog yöneticisi **Ürünler** üzerinden kategori, ürün, görsel ve varyant kaydı yapabilir. Hareket geçmişi miktarın değişme nedenini gösterir. Satıcı taslağı ve kasaya gönderim bakiyeyi düşürmez. Kasa onayı stok hareketi ve fiş oluşturur.

![Kasaya gelen satışlar](screenshots/phase11/cashier-queue.png)

## Bildirimler, raporlar ve görünüm

- **Bildirimler** merkezinde olayları açın ve okundu işaretleyin. Bağlantı geri geldiğinde merkezde saklanmış olaylar yeniden görüntülenebilir.
- **Raporlar** ve **Ana Sayfa** bölümünde erişiminize uygun konum ve tarih aralığını seçin. Sunulan Excel/PDF dışa aktarma işlemleri de aynı yetki kapsamına tabidir.
- **Ayarlar** bölümünde açık veya koyu temayı seçin. Yetkili yönetici mağaza adını ve logosunu **Mağaza Ayarları** üzerinden merkezi olarak düzenleyebilir.
- Gemini anahtarı yalnızca sunucuya tanımlanır. Servis erişilemezse ekran durum bildirir. Ürün fiyatını, stok bilgisini ve son satış kararını uygulama kayıtlarından kontrol edin.

![Yapay zekâ beden rehberi, yerel kontrollü örnek](screenshots/phase10/recommendation-light.png)

[Kurulum](SETUP_GUIDE_TR.md) · [Gemini kurulumu](GEMINI_SETUP_TR_AR.md) · [Canlı gösterim](DEMO_SCRIPT_TR.md)
