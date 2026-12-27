# Stokora’nın yazılım mimarisi

Stokora bir Windows masaüstü uygulamasıdır. Formlar, aynı işlem içinde çalışan C# hizmetlerini çağırır. Satış, stok ve tahmin için ayrı bir web sunucusu ya da bulut API anahtarı gerekmez.

```mermaid
flowchart TD
    UI["Stokora.Desktop<br/>WinForms ve DevExpress"] -->|"Hizmet çağrıları"| API["Stokora.Core.Contracts<br/>Arayüzler ve veri nesneleri"]
    UI -->|"StoreServices.Create"| DATA["Stokora.Data<br/>Oturuma bağlı hizmetler"]
    DATA -.->|"Sözleşmeleri uygular"| API
    DATA --> RULES["Stokora.Core<br/>Fiyat, stok ve tahmin kuralları"]
    RULES --> ML["ML.NET SSA<br/>Yerel tahmin"]
    DATA --> DB["EF Core ve SQLite<br/>Mağaza kayıtları"]
    DATA --> AUTH["LocalAccounts<br/>Yerel hesaplar"]
```

## Bir satışın kod içindeki yolu

| Adım | Sorumluluk | Kaynak |
| --- | --- | --- |
| 1. Sepet | Kasiyer ürünü ekler. Arayüz, önizleme ister ve dönen tutarı gösterir. | [PosPage.cs](../src/Stokora.Desktop/PosPage.cs) |
| 2. Sözleşme | `IPosCheckoutService` önizleme ve kayıt işlemlerini ayırır. İstek ve sonuç tipleri katmanlar arasında taşınır. | [Services.cs](../src/Stokora.Core/Contracts/Services.cs) ve [Models.cs](../src/Stokora.Core/Contracts/Models.cs) |
| 3. Hesap | Stok, fiyat, indirim ve ödeme doğrulanır. Vergi ve indirim payları satırlara dağıtılır. | [CheckoutPricing.cs](../src/Stokora.Core/CheckoutPricing.cs) |
| 4. Onay | Hizmet oturumu ve yetkiyi kontrol eder. Aynı istek kimliğiyle yinelenen satış ikinci bir fatura oluşturmaz. | [CommerceSession.cs](../src/Stokora.Data/CommerceSession.cs) |
| 5. Kayıt | Fatura, kalemler, stok hareketi ve ödeme aynı SQLite işleminde kaydedilir. Hata halinde işlemin tamamı geri alınır. | [PosCheckoutService.cs](../src/Stokora.Data/PosCheckoutService.cs) ve [InventoryStore.cs](../src/Stokora.Data/InventoryStore.cs) |
| 6. Çıktı | Kaydedilen belgenin ürün adı ve fiyatı kullanılır. Sonradan yapılan fiyat değişikliği eski faturayı değiştirmez. | [InvoiceReport.cs](../src/Stokora.Desktop/InvoiceReport.cs) |

![Kasa ekranının kullandığı sınıflar ve hizmet sözleşmesi](gorseller/sinif.png)

## Veri modeli ve iade

Bir fatura birden fazla satış kalemi içerir. İade belgesi özgün faturaya, her iade satırı da özgün satış kalemine bağlıdır. Bu sayede iade edilebilecek miktar ve satış anındaki fiyat denetlenebilir.

[ReturnsService](../src/Stokora.Data/ReturnsService.cs) iade tutarını önce aynı faturanın açık borcundan düşer. [PartyLedgerService](../src/Stokora.Data/PartyLedgerService.cs) kalan tutarı müşteriye yapılacak ödeme olarak hesaba yansıtır. Böylece ödenmiş bir satışın iadesi, sonraki vadeli satışın tahsilatını engellemez.

| Satış, ödeme ve iade | Tedarik, ürün ve stok |
| --- | --- |
| [![Satış ER diyagramı](gorseller/satis-er.png)](gorseller/satis-er.png) | [![Stok ER diyagramı](gorseller/stok-er.png)](gorseller/stok-er.png) |

İlişkiler [CommerceModel.cs](../src/Stokora.Data/CommerceModel.cs) içinde tanımlanır. [Şema geçişleri](../src/Stokora.Data/Migrations) yeni tabloları ve indeksleri mevcut mağazalara uygular.

## Tahmin ile hazır soruların farkı

[MerchantAdvisorService](../src/Stokora.Data/MerchantAdvisorService.cs) seçilen ürünün günlük satış geçmişini hazırlar. [ForecastService](../src/Stokora.Core/Forecast.cs) en az 42 güvenilir gün varsa yedi günlük tahmin üretir. Model değerlendirmesinde SSA ile son yedi günün ortalaması karşılaştırılır. Ölçüt günlük ortalama mutlak hatadır.

En çok satanlar, düşük stok ve kâr gibi hazır sorular kayıtlar üzerinden hesaplanır. Örneğin en çok satanlar sıralamasında [DashboardService](../src/Stokora.Data/DashboardService.cs) ile aynı net satış hesabı kullanılır.

## Oturum ve verilerin korunması

- [StoreServices](../src/Stokora.Desktop/Design/StoreServices.cs) hizmetleri etkin oturuma bağlar. Rol veya mağaza değişince bu bağlantılar yenilenir.
- [CommerceSession](../src/Stokora.Data/CommerceSession.cs) veri işleminde kullanıcıyı denetler. Arayüzde bir düğmenin gizlenmesi tek başına yetki kontrolü sayılmaz.
- [StoreArchive](../src/Stokora.Data/StoreArchive.cs) mağaza veritabanını ve görselleri yedekler. Yerel hesaplar bu paketin dışındadır. SQLite ve ZIP dosyalarının erişimi ayrıca korunmalıdır.

[Değerlendirme kılavuzu](KABUL.md) · [Güvenlik](../SECURITY.md) · [Ana sayfa](../README.md)
