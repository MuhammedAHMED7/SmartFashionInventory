# SmartFashionInventory ER ve UML

ER diyagramları `sfi_v3` şemasındaki 45 tablo ve 190 kısıttan seçilen ana ilişkileri gösterir. `Products` satırları satışa konu SKU varyantlarıdır. `StyleCode` aynı modeli gruplar. `StockTransfers` sevk, teslim, fark ve diğer hareket partilerini ayırır. `SaleSlips` işletme fişidir.

Birincil anahtarlar `PK`, yabancı anahtarlar `FK` ile işaretlenir. Mermaid kaynakları ilişki çokluklarını içerir. `StoreAuthority`, `ProductImages` ve `SaleSlips` benzersiz FK ilişkisinin örnekleridir. Rol–izin ve kullanıcı–konum ilişkileri bağlantı tablolarıyla çözülür. Tek ana yönetici kuralı kısmi benzersiz indeks ve yetki kaydıyla korunur.

| Diyagram | Görsel | Kaynak |
|---|---|---|
| Genel ER | [SVG](er-genel.svg) | [Mermaid](er-genel.mmd) |
| Kimlik ve rol | [SVG](er-kimlik.svg) | [Mermaid](er-kimlik.mmd) |
| Katalog ve stok | [SVG](er-katalog.svg) | [Mermaid](er-katalog.mmd) |
| Tedarik ve mal kabul | [SVG](er-transfer.svg) | [Mermaid](er-transfer.mmd) |
| Satış, iade ve bildirim | [SVG](er-satis.svg) | [Mermaid](er-satis.mmd) |
| Kullanım | [SVG](uml-kullanim.svg) | [Mermaid](uml-kullanim.mmd) |
| Sınıf | [SVG](uml-sinif.svg) | [Mermaid](uml-sinif.mmd) |
| Etkinlik | [SVG](uml-etkinlik.svg) | [Mermaid](uml-etkinlik.mmd) |
| Bileşen | [SVG](uml-bilesen.svg) | [Mermaid](uml-bilesen.mmd) |
| Dağıtım | [SVG](uml-dagitim.svg) | [Mermaid](uml-dagitim.mmd) |
| Sıralama · Oturum açma | [SVG](uml-sira-01-giris.svg) | [Mermaid](uml-sira-01-giris.mmd) |
| Sıralama · Çalışan kaydı ve onay | [SVG](uml-sira-02-kayit-onayi.svg) | [Mermaid](uml-sira-02-kayit-onayi.mmd) |
| Sıralama · Stok talebi ve rezervasyon | [SVG](uml-sira-03-stok-talebi.svg) | [Mermaid](uml-sira-03-stok-talebi.mmd) |
| Sıralama · Sevk ve teslim alma | [SVG](uml-sira-04-sevk-teslim.svg) | [Mermaid](uml-sira-04-sevk-teslim.mmd) |
| Sıralama · Satın alma onayı ve kabul | [SVG](uml-sira-05-satin-alma.svg) | [Mermaid](uml-sira-05-satin-alma.mmd) |
| Sıralama · Satış ve kasa onayı | [SVG](uml-sira-06-satis.svg) | [Mermaid](uml-sira-06-satis.mmd) |
| Sıralama · Satış iadesi | [SVG](uml-sira-07-iade.svg) | [Mermaid](uml-sira-07-iade.mmd) |
| Sıralama · İşlem sonrası bildirim | [SVG](uml-sira-08-bildirim.svg) | [Mermaid](uml-sira-08-bildirim.mmd) |
| Sıralama · Gemini beden rehberi | [SVG](uml-sira-09-gemini.svg) | [Mermaid](uml-sira-09-gemini.mmd) |

[Anahtar ve ilişki envanteri](POSTGRESQL_KEYS.md)
