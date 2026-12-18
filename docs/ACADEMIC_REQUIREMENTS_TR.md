# Ders föyü ve MVP V4 uygunluk matrisi

Yerel Nesne Tabanlı Programlama dönem projesi föyünün dört sayfası incelendi. Ders föyü özel çalışma dosyası olarak korunur. Değerlendirmede işlevsellik (25), OOP (20), veritabanı (15), DevExpress (10), GitHub (10), rapor (10), uygulamalı sunum (10) ve AI ek puanı (10) bulunur. Föyün AI maddesi ve değerlendirme bölümündeki farklı ifadeler nedeniyle proje gerçek AI entegrasyonunu hedefler.

| Gereksinim | Karşılık ve kanıt | Durum |
|---|---|---|
| C# / VS 2026 / WinForms | Beş C# projesi, `SmartFashionInventory.slnx`, gerçek Windows panelleri ve Designer geçmişi | Yerel karşılanıyor |
| OOP | `Core/Domain/Inventory.cs` varlıkları ve kapsüllenmiş durum kuralları, Entity kalıtımı, `IGeminiClient` arayüzü ve `GeminiClient` uygulaması, sözleşmeler, generics ve koleksiyonlar, `StaffFailure` ve API hata eşleme | Yerel karşılanıyor |
| Katmanlı yapı | WinForms, API, Core, Contracts ve Tests; EF Core/Npgsql API'de | Yerel karşılanıyor |
| İlişkisel veritabanı | PostgreSQL 16, 8 migration, 47 tablo, PK/FK, benzersizlik ve miktar kısıtları | Yerel karşılanıyor |
| CRUD ve ilişkiler | Ürün, kategori, tedarikçi, çalışan ve taslak satırları. Geçmişe bağlı ürün arşivleme ile korunur. Satış ve satın alma taslak satırları fiziksel silinebilir | Yerel karşılanıyor |
| DevExpress | WinForms 26.1.7, gerçek formlar, gridler ve grafikler; 4.17.1 Build 0 hata, DX1000 değerlendirme uyarısı | Yerel karşılanıyor; lisans koşulları geçerli |
| Doğrulama, sorgular, raporlama | Rol ve konum doğrulaması, stok ve satış işlemleri, rapor/Excel/PDF, işlem ve denetim kaydı | Yerel karşılanıyor |
| AI | Gerçek Gemini istemcisi, beden rehberi, rol bazlı öneriler; Phase 16 kontrollü testleri | Uygun ücretsiz proje ile 4 canlı PASS: sağlayıcı beden seçimi, yetkili HTTPS/PostgreSQL, DevExpress Beden Rehberi ve perakende öneri seçimi |
| GitHub | main tarihçesi, Türkçe README ve teknik belgeler; sırlar Git dışında | Öğretim elemanı erişimi teyit edilmeli |
| Rapor | Kapak, amaç, teknoloji, ER ve UML, ekranlar, sorunlar/çözümler, sonuç ve bağlantılar | Öğretim elemanının örnek raporu geldiğinde hazırlanacak |
| Sunum ve canlı gösterim | Ayrı sentetik PostgreSQL demo, yedi rol, gerçek WinForms, HTTPS | Öğrencinin ders sunumu gerekli |
| Akademik dürüstlük ve konu | Kaynak kodu açıklayabilme, AI yardımı kullanımını raporda belirtme, konu tahsisi | Öğrencinin beyanı ve konu teyidi gerekli |

Phase 17'nin 43 başarılı vakası öğrenci tarafından onaylanmıştır. Akademik son hazırlığın yeni hedefli kanıtları ayrı [teknik rapordadır](ACADEMIC_FINALIZATION_REPORT.md). Fiziksel ikinci cihaz testi yapılmadı. [ER/UML kaynakları](diagrams/phase12/README.md) · [PostgreSQL PK/FK](diagrams/phase12/POSTGRESQL_KEYS.md) · [Kurulum](SETUP_GUIDE_TR.md) · [Teslim](DELIVERY.md).
