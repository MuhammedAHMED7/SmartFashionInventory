# Canlı gösterim senaryosu

**Hazırlık.** [Akademik demo](SETUP_GUIDE_TR.md) kurun. Test verileri kurgusaldır. Sunucu ve tüm rol oturumları aynı Windows makinesinde gösterilir. Etkin oturum için ilgili yerel hesabı kullanın. Her işlemden önce mevcut belgenin durumunu kontrol edin. Demo yeniden başlayacaksa yeni bir fixture hazırlayın.

| Sıra | Gösterilecek işlem | Sunumda söylenebilecek cümle |
|---:|---|---|
| 1 | **Sunucu Bağlantısı**, bağlantıyı kontrol et, live ve ready | “İstemci HTTPS üzerinden merkezi API'ye ulaşıyor. Ready veritabanını da doğruluyor.” |
| 2 | Yönetim ve personel girişini ayrı aç | “Mağaza yöneticisi için ayrı giriş var. Çalışanın rolü ve konumu sunucudan geliyor.” |
| 3 | **Kaydol** ile geçici çalışan başvurusu aç, yöneticiden onayla | “Görev seçimi başvurudur. Rol ancak yönetici kararından sonra uygulanır.” |
| 4 | **Ürünler** içinde kategori, kart ve SKU düzenleme | “Ürün kimliği, renk ve beden varyantlarından ayrı tutulur.” |
| 5 | **Stok Yönetimi** ekranında konum değiştir | “Mevcut, rezerve ve kullanılabilir miktar ayrı izleniyor.” |
| 6 | Reyon hesabıyla açık taslağı gönder | “Reyon ihtiyacı kalem ve miktar olarak depoya gidiyor.” |
| 7 | Depoda sevk yap, reyonda kısmi teslim al | “Rezervasyon, sevkiyat ve teslim farklı kayıtlardır. Kalan miktar izlenir.” |
| 8 | Alıcıyla tedarikçi ve sipariş aç, yöneticiden onayla | “Sipariş kararı yetkilidir ve değişiklikler denetimde görünür.” |
| 9 | Depoda satın alma kabulü ve kalan miktarı göster | “Fiziksel gelen miktar kaydedildiğinde stok hareketi oluşur.” |
| 10 | Satıcıyla **Satışlar** içinde sepeti kasaya gönder | “Kasaya gönderilen taslak henüz fiziksel stoktan düşmez.” |
| 11 | Kasiyerle **Kasa** sıradan işlemi onayla | “Son parçayı iki ayrı satışa vermeyi veritabanı işlemi önler.” |
| 12 | Fiş kaydını görüntüle | “İşlem ve fiş numarası onaylanan satışa bağlıdır.” |
| 13 | **İade İşlemleri** üzerinden kısmi iade, yönetici kararı | “İade satılan kaleme ve miktara bağlıdır. Karar izlenebilir.” |
| 14 | İlgili rolde **Bildirimler** merkezini aç | “SignalR canlı sinyal taşır; saklanan olay bağlantıdan sonra okunabilir.” |
| 15 | **Raporlar** filtre ve dışa aktarma | “Raporlar konum ve rol kapsamına uyar. Özet canlı işlemlerden gelir.” |
| 16 | **Yapay Zekâ Beden Rehberi** | “Canlı sağlayıcı doğrulanmışsa sentetik profille istek gönderiyorum.” Anahtar yoksa önceden çekilen kontrollü yerel sonucu gösterin ve simülasyon olduğunu söyleyin. |
| 17 | **Ayarlar** ile Açık/Koyu görünüm | “Renk, tipografi ve bileşenler Crimson Noir altında ortaklaştırıldı.” |
| 18 | ER, UML ve kısa OOP örneği | “Varyant ile konum, stok satırında birleşir. Rezervasyon kuralı domain nesnesinde korunur.” |
| 19 | Önceki regresyon ve V3-T28 kanıtı | “Phase 11 yerel regresyonunda 30 test geçti. Teslim fixture'ı ayrı doğrulandı.” |
| 20 | Açık doğrulama ve ticari plan | “İki fiziksel Windows cihazı, yetkili DevExpress dağıtımı ve diğer doğrulanmamış koşullar raporda ayrı kayıtlı.” |

[ER ve UML](diagrams/phase12/README.md) · [Phase 11](PHASE_11_REPORT.md) · [Phase 12](PHASE_12_REPORT.md)
