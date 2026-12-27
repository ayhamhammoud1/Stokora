# Stokora | Canlı sunum akışı

**Stokora Market**

Yapay Zeka Destekli Stok ve Envanter Takip Sistemi

## 1. Mağazayı tanıtma · 45 saniye

Girişte TR seçin ve **Demo mağazayı keşfet** düğmesine basın. Bir esnafın günlük satışını, kârını ve hangi ürünü yenilemesi gerektiğini tek ekranda nasıl gördüğünü anlatın. Kayıtların örnek olduğunu belirtin. **Genel Bakış** sayfasında dönemi değiştirip grafiği gösterin.

## 2. Ürün, satış ve iade · 2 dakika

**Ürünler** sayfasında stokta en az iki adet bulunan fiyatlı bir ürünün kodunu ve miktarını not edin. **Hızlı Kasa** sayfasında aynı kodu aratın. İki adet satıp tam ödeme alın. Fatura numarasını kaydedin ve önizlemeyi gösterin.

**İadeler** sayfasında bu faturayı bulun. Bir adet iade edin. Ödenmiş faturada tutarın müşteriye geri ödeneceğini açıklayın. Veresiye satışta önce o faturanın açık borcu azalır. **Stok Hareketleri** ile iki adet çıkış ve bir adet girişin net etkisini gösterin. Başlangıç miktarı 10 ise sonuç 9 olmalı.

## 3. Yapay zekâ · 1 dakika 15 saniye

**Akıllı Asistan → Talep tahmini** bölümünde KHV-001 ürününü seçip **Tahmini hesapla** düğmesine basın. ML.NET SSA geçmiş satış verisinden yedi günlük talep tahmini üretir. Öneri için tahmini talep ve güvenlik stoku toplanır, mevcut miktar düşülür. Negatif öneri verilmez. Sonuç canlı kayıtlara bağlıdır.

Yeni bir ürünle en az 42 güvenilir gün şartını gösterin. Yeterli geçmiş varsa model değerlendirmesini açın. Ortalama mutlak hata günlük sapmayı adet cinsinden gösterir. Sabit soruların stok ve kâr yanıtları doğrudan mağaza kayıtlarından hesaplanır.

## 4. Yetkiler ve kod · 1 dakika 30 saniye

**Rol seç → Kasiyer** ile kâr ekranının gizlendiğini gösterin. İşlem izni veri hizmetinde de denetlenir. **Sahip** rolüne dönün.

- Masaüstü arayüzü C# ve Windows Forms ile geliştirildi. DevExpress XtraForm, GridControl, ChartControl ve XtraReport örneklerini gösterin.
- Bir satışın yolunu takip edin. PosPage, IPosCheckoutService üzerinden satış isteğini gönderir. CheckoutPricing satır paylarını hesaplar. PosCheckoutService, EF Core ve SQLite ile faturayı, kalemleri, stok hareketlerini ve ödemeleri aynı işlemde kaydeder.
- Bir faturanın birden çok kalemi olabilir. Kalemler özgün fiyatı korur. İade satırı özgün satış kalemine bağlıdır. IDemandForecaster arayüzü tahmin yöntemini ekrandan ayırır.

## 5. Kapanış · 30 saniye

**Raporlar** sayfasından bir raporun önizlemesini açın. **Mağaza ayarları** sayfasında ZIP yedeğine ürün görselleri ve logonun dahil olduğunu açıklayın. Geliştirme ve incelemede Codex ve Antigravity desteği kullanıldığını, tahminin ise bilgisayarda çalıştığını belirtin. DevExpress değerlendirme uyarısı görülebilir.

## Ayrı verilerle prova

Aşağıdaki komutu çözümün bulunduğu klasörde çalıştırın. Her çalıştırmada yeni bir deneme klasörü açılır. Kendi mağazanızın kayıtları değişmez.

```powershell
$prova = Join-Path $env:TEMP ("Stokora-Sunum-" + [guid]::NewGuid().ToString("N"))
dotnet run --project src/Stokora.Desktop -c Release -- --data-dir $prova
```
