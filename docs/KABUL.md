# YMH219 değerlendirme kılavuzu

[Bir dakikada Stokora](OZET.md) · [Mimari](MIMARI.md) · [Teknik rapor](Stokora-Proje-Raporu.pdf) · [Canlı sunum](SUNUM.md)

Ders föyündeki puanlar ölçütlerin ağırlığını gösterir. Kazanılan puanı öğretim elemanı belirler. Aşağıdaki kod bağlantıları, incelenen [Market kaynak sürümüne](https://github.com/ayhamhammoud1/Stokora/tree/edd4cc52a6de024ee13c96f752e32f1900130e8e) sabitlenmiştir. Böylece daha sonraki düzenlemeler satır numaralarını kaydırmaz.

## 1. Ders ölçütleri

| Ölçüt | Puan | İncelenecek kanıt |
| --- | ---: | --- |
| İşlevsellik ve tamlık | 25 | Kategori ekleme, listeleme, değiştirme ve silme [CategoryService, 8–31](https://github.com/ayhamhammoud1/Stokora/blob/edd4cc52a6de024ee13c96f752e32f1900130e8e/src/Stokora.Data/InventoryServices.cs#L8-L31). Fatura, stok ve ödeme kaydı [PosCheckoutService, 43–78](https://github.com/ayhamhammoud1/Stokora/blob/edd4cc52a6de024ee13c96f752e32f1900130e8e/src/Stokora.Data/PosCheckoutService.cs#L43-L78). |
| Nesne tabanlı tasarım ve kod kalitesi | 20 | [Ürün kuralları, 26–57](https://github.com/ayhamhammoud1/Stokora/blob/edd4cc52a6de024ee13c96f752e32f1900130e8e/src/Stokora.Core/Inventory.cs#L26-L57), [hizmet sözleşmesi, 40–46](https://github.com/ayhamhammoud1/Stokora/blob/edd4cc52a6de024ee13c96f752e32f1900130e8e/src/Stokora.Core/Contracts/Services.cs#L40-L46) ve [sınıf diyagramı](gorseller/sinif.png). |
| Veritabanı tasarımı ve entegrasyonu | 15 | [SQLite, 45–49](https://github.com/ayhamhammoud1/Stokora/blob/edd4cc52a6de024ee13c96f752e32f1900130e8e/src/Stokora.Data/InventoryDb.cs#L45-L49), [fatura ve ürün ilişkileri, 65–82](https://github.com/ayhamhammoud1/Stokora/blob/edd4cc52a6de024ee13c96f752e32f1900130e8e/src/Stokora.Data/CommerceModel.cs#L65-L82), [tek işlemde yazma, 344–353](https://github.com/ayhamhammoud1/Stokora/blob/edd4cc52a6de024ee13c96f752e32f1900130e8e/src/Stokora.Data/InventoryStore.cs#L344-L353). [Satış ER](gorseller/satis-er.png) ve [stok ER](gorseller/stok-er.png). |
| DevExpress arayüzü | 10 | [XtraForm ve TextEdit, 9–17](https://github.com/ayhamhammoud1/Stokora/blob/edd4cc52a6de024ee13c96f752e32f1900130e8e/src/Stokora.Desktop/WelcomeForm.cs#L9-L17), [GridControl, 10–17](https://github.com/ayhamhammoud1/Stokora/blob/edd4cc52a6de024ee13c96f752e32f1900130e8e/src/Stokora.Desktop/Adapters/StoreGrid.cs#L10-L17), [ChartControl, 9–18](https://github.com/ayhamhammoud1/Stokora/blob/edd4cc52a6de024ee13c96f752e32f1900130e8e/src/Stokora.Desktop/Charts.cs#L9-L18) ve [XtraReport, 15–24](https://github.com/ayhamhammoud1/Stokora/blob/edd4cc52a6de024ee13c96f752e32f1900130e8e/src/Stokora.Desktop/InvoiceReport.cs#L15-L24). |
| GitHub kullanımı | 10 | [Aşamalı geliştirme geçmişi](https://github.com/ayhamhammoud1/Stokora/commits/main/), [README](../README.md) ve [kurulum](KURULUM.md). Özel depoya erişim ayrıca verilmelidir. |
| Yazılı rapor | 10 | [Teknik rapor, 34 sayfa](Stokora-Proje-Raporu.pdf). Kişisel kapak bilgileri yalnızca öğrenci teslim nüshasındadır. |
| Sunum ve canlı demo | 10 | [Sunum planı](SUNUM.md) ve [örnek işlem](OZET.md). Canlı gösterim öğrenci tarafından yapılır. |
| **Temel toplam** | **100** | |
| Yapay zekâ entegrasyonu | +10 | [ML.NET SSA eğitimi, 11–32](https://github.com/ayhamhammoud1/Stokora/blob/edd4cc52a6de024ee13c96f752e32f1900130e8e/src/Stokora.Core/Forecast.cs#L11-L32), [geçmiş yeterliliği ve değerlendirme, 57–96](https://github.com/ayhamhammoud1/Stokora/blob/edd4cc52a6de024ee13c96f752e32f1900130e8e/src/Stokora.Core/Forecast.cs#L57-L96), [tahmin testi, 29–47](https://github.com/ayhamhammoud1/Stokora/blob/edd4cc52a6de024ee13c96f752e32f1900130e8e/tests/Stokora.Tests/AdvisorTests.cs#L29-L47). |

Föyün 2.5 bölümünde yapay zekâ zorunlu tutuluyor. Bölüm 5 bunu bonus olarak anıyor. Yukarıdaki tablo bölüm 7’deki puanlamayı aktarıyor. Uygulama, yerel tahmin işlevini içeriyor.

## 2. Teknik koşullar ve kod örnekleri

| Föy | Uygulama kararı | Doğrulama |
| --- | --- | --- |
| 2.1 ve 2.2 | Visual Studio 2026 ile açılan C# Windows Forms çözümü, .NET 10 ve DevExpress 26.1.7 | [Çözüm](../Stokora.slnx) ve [masaüstü projesi, 1–17](https://github.com/ayhamhammoud1/Stokora/blob/edd4cc52a6de024ee13c96f752e32f1900130e8e/src/Stokora.Desktop/Stokora.Desktop.csproj#L1-L17) |
| 2.3 | EF Core ve SQLite ile ilişkisel veri modeli | [Benzersiz SKU ve indeksler, 16–29](https://github.com/ayhamhammoud1/Stokora/blob/edd4cc52a6de024ee13c96f752e32f1900130e8e/src/Stokora.Data/InventoryDb.cs#L16-L29) ve [şema geçişleri](../src/Stokora.Data/Migrations) |
| 2.4 ve 6.1 | Kaynak, kurulum ve test komutları | [Ana sayfa](../README.md), [veri gizliliği](../SECURITY.md) |
| 2.5 | Mağaza kayıtlarından yedi günlük talep tahmini | [Veri hazırlama, 18–45](https://github.com/ayhamhammoud1/Stokora/blob/edd4cc52a6de024ee13c96f752e32f1900130e8e/src/Stokora.Data/MerchantAdvisorService.cs#L18-L45) ve [tahmin ekranı](gorseller/tahmin.png) |
| 3 | Kapsülleme, kalıtım, arayüz ve çok biçimlilik | [Product.Update, 26–57](https://github.com/ayhamhammoud1/Stokora/blob/edd4cc52a6de024ee13c96f752e32f1900130e8e/src/Stokora.Core/Inventory.cs#L26-L57), [MainForm, 10–19](https://github.com/ayhamhammoud1/Stokora/blob/edd4cc52a6de024ee13c96f752e32f1900130e8e/src/Stokora.Desktop/MainForm.cs#L10-L19), [iki tahmin yöntemi, 6–46](https://github.com/ayhamhammoud1/Stokora/blob/edd4cc52a6de024ee13c96f752e32f1900130e8e/src/Stokora.Core/Forecast.cs#L6-L46) |
| 3 | Koleksiyonlar, genel türler ve istisna yönetimi | [Satır sözlüğü, 10–17](https://github.com/ayhamhammoud1/Stokora/blob/edd4cc52a6de024ee13c96f752e32f1900130e8e/src/Stokora.Desktop/Adapters/StoreGrid.cs#L10-L17), [Read ve Write, 21–39](https://github.com/ayhamhammoud1/Stokora/blob/edd4cc52a6de024ee13c96f752e32f1900130e8e/src/Stokora.Data/CommerceSession.cs#L21-L39), [kasa hata iletileri, 316–321](https://github.com/ayhamhammoud1/Stokora/blob/edd4cc52a6de024ee13c96f752e32f1900130e8e/src/Stokora.Desktop/PosPage.cs#L316-L321) |
| 4 ve 8 | Bireysel çalışma ve araç kullanımının açıklanması | Destek beyanı raporun 2. sayfasındadır. Aynı konuyu seçen öğrenci sayısı sınıf listesi üzerinden doğrulanır. |
| 5 | Girdi denetimi, anlaşılır uyarı ve raporlama | [Miktar ve ödeme denetimi, 55–82](https://github.com/ayhamhammoud1/Stokora/blob/edd4cc52a6de024ee13c96f752e32f1900130e8e/src/Stokora.Core/CheckoutPricing.cs#L55-L82), [PDF üretimi, 73–129](https://github.com/ayhamhammoud1/Stokora/blob/edd4cc52a6de024ee13c96f752e32f1900130e8e/src/Stokora.Data/ReportFiles.cs#L73-L129), [örnek PDF](Stokora-Ornek-Rapor.pdf) |
| 6.2 ve 6.3 | Rapor, kurulum ve uygulamalı anlatım | [Kurucunun kaynak kodu](../tools/Stokora.Setup/Program.cs), [resimli adımlar](KURULUM.md) ve [sunum](SUNUM.md) |

## 3. Bir dakikalık kod incelemesi

1. **Sepet** — [Önizleme çağrısı](https://github.com/ayhamhammoud1/Stokora/blob/edd4cc52a6de024ee13c96f752e32f1900130e8e/src/Stokora.Desktop/PosPage.cs#L409-L417) kullanıcıya tutarı gösterir. [Onay çağrısı](https://github.com/ayhamhammoud1/Stokora/blob/edd4cc52a6de024ee13c96f752e32f1900130e8e/src/Stokora.Desktop/PosPage.cs#L285-L295) satışı kaydeder.
2. **Güvenilir kayıt** — [Oturum ve istek denetimi](https://github.com/ayhamhammoud1/Stokora/blob/edd4cc52a6de024ee13c96f752e32f1900130e8e/src/Stokora.Data/CommerceSession.cs#L41-L68) çalışan yetkisini kontrol eder ve aynı isteğin iki defa satış oluşturmasını önler.
3. **İade** — [İade tutarının bölünmesi](https://github.com/ayhamhammoud1/Stokora/blob/edd4cc52a6de024ee13c96f752e32f1900130e8e/src/Stokora.Data/ReturnsService.cs#L116-L139) önce özgün faturanın borcunu kapatır. [Sonraki satışın tahsilat testi](https://github.com/ayhamhammoud1/Stokora/blob/edd4cc52a6de024ee13c96f752e32f1900130e8e/tests/Stokora.Tests/CheckoutTests.cs#L101-L137) iki faturanın birbirini etkilemediğini sınar.

## 4. Tekrarlanabilir doğrulama

28 Aralık 2026 tarihinde teslim arşivinden çıkarılan kaynak Windows üzerinde Release yapılandırmasıyla derlendi. **75 test geçti, başarısız veya atlanan test olmadı.** Derlemede DevExpress değerlendirme uyarısı DX1000 görüldü. Paketler ve lisans geliştirme bilgisayarında yapılandırılmalıdır.

```powershell
dotnet restore Stokora.slnx
dotnet build Stokora.slnx -c Release --no-restore
dotnet test Stokora.slnx -c Release --no-build
```

| Yeniden denenecek durum | Beklenen sonuç | Test |
| --- | --- | --- |
| Ödeme kaydı sırasında hata | Fatura ve satırlar geri alınır. Yeniden deneme mümkündür. | [CheckoutTests, 162–176](https://github.com/ayhamhammoud1/Stokora/blob/edd4cc52a6de024ee13c96f752e32f1900130e8e/tests/Stokora.Tests/CheckoutTests.cs#L162-L176) |
| İki oturum aynı son ürünü satıyor | Tek satış kabul edilir. | [CheckoutTests, 178–194](https://github.com/ayhamhammoud1/Stokora/blob/edd4cc52a6de024ee13c96f752e32f1900130e8e/tests/Stokora.Tests/CheckoutTests.cs#L178-L194) |
| Kasiyer hareket listesini açıyor | Başkasının satışı ve maliyet görünmez. | [InventoryServiceTests, 29–45](https://github.com/ayhamhammoud1/Stokora/blob/edd4cc52a6de024ee13c96f752e32f1900130e8e/tests/Stokora.Tests/InventoryServiceTests.cs#L29-L45) |
| Ürünlerin tamamı iade ediliyor | İade edilen miktar çok satanlar hesabından çıkar. | [AdvisorTests, 11–26](https://github.com/ayhamhammoud1/Stokora/blob/edd4cc52a6de024ee13c96f752e32f1900130e8e/tests/Stokora.Tests/AdvisorTests.cs#L11-L26) |
| Eski şemalı ZIP yükleniyor | İndeks geçişi uygulanır ve mağaza ayarları korunur. | [CommerceRegressionTests, 14–34](https://github.com/ayhamhammoud1/Stokora/blob/edd4cc52a6de024ee13c96f752e32f1900130e8e/tests/Stokora.Tests/CommerceRegressionTests.cs#L14-L34) |

Ayrı Windows denemesinde 11 ana sayfa, dört rol, üç dil, iki görünüm ve yeniden giriş kontrol edildi. Bu denemeler otomatik test sayısına dahil değildir. Sınıftaki bilgisayar ve fiziksel yazıcı ayrıca denenmelidir.

## 5. Raporun sayfa haritası

| Sayfalar | İçerik |
| --- | --- |
| 1–4 | Kapak, teşekkür, yapay zekâ desteği, içindekiler, özet ve amaç |
| 5–11 | Kullanıcılar, Gantt, ihtiyaçlar ve beş UML diyagramı |
| 12–26 | Modüller, giriş ekranı ve formların Türkçe görüntüleri |
| 27–29 | İki ER diyagramı, ilişkiler ve uygulamadan alınan PDF |
| 30–32 | Sınırlar, geliştirme önerileri, teslim ve kurulum |
| 33–34 | Sorunlar, çözümler, sonuç ve kaynaklar |
