# Ders föyü ve MVP V3 uygunluk matrisi

Kaynak: yerel **Dönem Projesi Föyü**, *Nesne Tabanlı Programlama*, s. 1–4. Föy öğrenci çalışma alanında tutulur. Föy §2.5'te yapay zekâ entegrasyonunu ister, §5 ve değerlendirmede bunu ek puan olarak sunar. Proje §2.5'i esas alır. Değerlendirme 25 işlevsellik, 20 OOP, 15 veritabanı, 10 DevExpress, 10 GitHub, 10 rapor ve 10 uygulamalı sunumdur. AI ilavesi +10 puandır. .NET 10, MVP V3'ün teknik kararıdır.

| Gereksinim | Uygulama ve kaynak | Test kanıtı | Kalan |
|---|---|---|---|
| C# | Çözümün beş projesinin dili | Phase 11 ve 12 derleme | — |
| Visual Studio 2026 | `SmartFashionInventory.slnx`, `SmartFashionInventory.slnLaunch` | Phase 11 katalog Designer ve önceki F5; ayrı Phase 12 profili NOT RUN | Son ders sunumu ortamı |
| .NET 10 | `TargetFramework` olarak net10.0 ve net10.0-windows | Phase 12 Build; Phase 11 10.0.405/10.0.16 | Gerekli SDK ve Desktop Runtime |
| Windows Forms | `IdentityUi`, `Presentation` ve çalışma alanları | Phase 12 gerçek yedi WinForms paneli | İkinci fiziksel cihaz |
| DevExpress | WinForms 26.1.7, grid, form ve çizelge | Phase 09 ve 11 ekranları; Phase 12 Build 0 hata | DX1000 ve dağıtım yetkisi |
| OOP | `Core/Domain/Inventory.cs`, `Api/Assistant/GeminiClient.cs`, `ApiHost.cs` | Domain, sözleşme ve entegrasyon kapsamı | — |
| İlişkisel veritabanı | PostgreSQL 16 ve EF Core migration | 7 migration, 45 tablo, V3-T28 restore | — |
| CRUD | Katalog, çalışan, tedarikçi ve satış taslak servisleri | Phase 11 regresyonu, Phase 12 sentetik kayıtlar | Geçmişli kayıtlarda iş kuralları silme işlemini sınırlar |
| İlişkiler | [ER ve fiziksel PK/FK](diagrams/phase12/POSTGRESQL_KEYS.md) | PostgreSQL katalogları ve kısıt karşılaştırması | — |
| Girdi doğrulama | Domain kontrolleri, API gövde ve oturum kuralları | Phase 11 doğrulama ve güvenlik senaryoları | Canlı ağda bağımsız güvenlik değerlendirmesi kapsam dışı |
| Yapay zekâ | `Api/Assistant`, beden rehberi | Phase 10 mock HTTP ve gerçek WinForms. Live Gemini NOT RUN | Yetkili anahtar ve canlı sentetik istek |
| GitHub | Ana dal, tarihçe, Türkçe README ve aşama raporları | Phase 11 yayımlanmış main, Phase 12 teslim doğrulaması | Öğretim elemanına görünürlük ders anında kontrol edilir |
| Proje raporu | Türkçe DOCX/PDF, 31 başlık, gerçek ekran görüntüleri | Teslim paketi ve görsel denetim | Kapaktaki kişisel/kurumsal alanlar |
| Sunum | Türkçe PPTX ve [konuşma akışı](DEMO_SCRIPT_TR.md) | Teslim paketi ve görsel denetim | Öğretim elemanı karşısında sunum |
| Canlı gösterim | Bağımsız PostgreSQL, yedi rol ve [çalıştırma kılavuzu](SETUP_GUIDE_TR.md) | V3-T28 yerel kabul, sentetik veri, HTTPS, restore | Ders sırasındaki canlı performans |

[Phase 11 kanıtı](PHASE_11_REPORT.md) · [Phase 12 kanıtı](PHASE_12_REPORT.md) · [Teslim](DELIVERY.md)
