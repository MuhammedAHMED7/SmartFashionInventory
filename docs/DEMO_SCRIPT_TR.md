# Canlı gösterim senaryosu

**Hazırlık.** Docker Desktop hazırken **SmartFashionInventory Akademik Demo** kısayolunu kullanın. Başlıkta **Atölye Moda · Demo** yazmalıdır. Giriş listesinde görev seçin, sonra giriş düğmelerini kullanın. Rol değiştirmek için oturumu kapatın. Veriler kurgusaldır ve yeniden açıldığında korunur. Örnek kayıtları kullanabilirsiniz. İşlem yaparsanız demo bakiyeleri de değişir. [Kurulum](SETUP_GUIDE_TR.md)

| Sıra | Gösterilecek işlem | Sunumda söylenebilecek cümle |
|---:|---|---|
| 1 | **Hoş Geldiniz** ekranında demo mağaza adını göster | “İstemci güvenli bağlantıyı otomatik kurar. Demo mağazasının kayıtları ayrıdır.” |
| 2 | Yönetim ve personel girişini ayrı aç | “Mağaza yöneticisi için ayrı giriş var. Çalışanın rolü ve konumu sunucudan geliyor.” |
| 3 | Yönetici olarak **Onay Merkezi** ekranında bekleyen ve reddedilen başvuruları göster | “Çalışanın talep ettiği görevi yönetici onaylar. Karar ve açıklama geçmişte kalır.” |
| 4 | **Ürünler** içinde kategori, kart ve SKU düzenleme | “Ürün kimliği, renk ve beden varyantlarından ayrı tutulur.” |
| 5 | **Stok Yönetimi** ekranında konum değiştir | “Mevcut, rezerve ve kullanılabilir miktar ayrı izleniyor.” |
| 6 | Reyon hesabıyla bir stok talebi oluşturup gönder | “Reyon ihtiyacı kalem ve miktar olarak depoya gidiyor.” |
| 7 | Depoda sevk yap, reyonda kısmi teslim al | “Rezervasyon, sevkiyat ve teslim farklı kayıtlardır. Kalan miktar izlenir.” |
| 8 | Alıcıyla tedarikçi ve sipariş aç, yöneticiden onayla | “Sipariş kararı yetkilidir ve değişiklikler denetimde görünür.” |
| 9 | Depoda satın alma kabulü ve kalan miktarı göster | “Fiziksel gelen miktar kaydedildiğinde stok hareketi oluşur.” |
| 10 | Satış danışmanıyla **Satışlar** içinde sepeti kasaya gönder | “Kasaya gönderilen taslak henüz fiziksel stoktan düşmez.” |
| 11 | Kasiyerle **Kasa** sıradan işlemi onayla | “Son parçayı iki ayrı satışa vermeyi veritabanı işlemi önler.” |
| 12 | Fiş kaydını görüntüle | “İşlem ve fiş numarası onaylanan satışa bağlıdır.” |
| 13 | **İade İşlemleri** üzerinden kısmi iade, yönetici kararı | “İade satılan kaleme ve miktara bağlıdır. Karar izlenebilir.” |
| 14 | İlgili rolde **Bildirimler** merkezini aç | “SignalR canlı sinyal taşır; saklanan olay bağlantıdan sonra okunabilir.” |
| 15 | **Raporlar** filtre ve dışa aktarma | “Raporlar konum ve rol kapsamına uyar. Özet canlı işlemlerden gelir.” |
| 16 | Yönetici sohbetinde “Bu ay en çok hangi ürünler satıldı?” sorusunu yaz. **PDF Olarak Kaydet** düğmesini göster | “Rakamlar yetkili PostgreSQL kayıtlarına dayanıyor. Sağlayıcı kullanılıp kullanılmadığını yanıtın altından kontrol ediyorum.” |
| 17 | **Ayarlar** ile Açık/Koyu görünüm | “Renk, tipografi ve bileşenler Crimson Noir altında ortaklaştırıldı.” |
| 18 | ER, UML ve kısa OOP örneği | “Varyant ile konum, stok satırında birleşir. Rezervasyon kuralı domain nesnesinde korunur.” |
| 19 | Önceki regresyon ve V3-T28 kanıtı | “Phase 11 yerel regresyonunda 30 test geçti. Akademik mağaza ayrıca doğrulandı.” |
| 20 | Doğrulama sınırları | “İki fiziksel Windows cihazı, yetkili DevExpress dağıtımı ve diğer doğrulanmamış koşullar raporda ayrı kayıtlı.” |

[ER ve UML](diagrams/phase12/README.md) · [Phase 11](PHASE_11_REPORT.md) · [Phase 12](PHASE_12_REPORT.md)
