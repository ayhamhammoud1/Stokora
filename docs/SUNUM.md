# Stokora | Canlı sunum akışı

**AYHAM NAWAF HAMMOUD · 240541613**  
Yapay Zeka Destekli Stok ve Envanter Takip Sistemi

### 1. Açılış ve ihtiyaç · 45 sn

Stokora’yı açın. Üst listeden Türkçe seçin ve **Demoyu aç** düğmesine basın. Tek mağazada ürün kayıtları, günlük giriş-çıkış ve alım kararları. Genel Bakış ekranında toplam stok, kritik ürünler ve günün hareketlerini gösterin. İlk açılıştaki etiket, verilerin sentetik olduğunu belirtir.

### 2. Stok kontrolü · 2 dk

**Ürünler ve Kategoriler → Yeni ürün.** `Demo Kabul Ürünü`, SKU `KABUL-001`, alt sınır 5, güvenlik stoku 6 ve açılış 0. Aynı SKU’yu farklı harf ve boşlukla ikinci kez deneyin. Ardından 10 adet mal kabul ve 7 adet satış kaydedin. Ürün tablosunda bakiye 3 ve “Düşük stok” görülür. Satış olarak 4 adet daha deneyin. Uyarıyı ve hareket listesinde iki satır kaldığını gösterin.

### 3. Tahmin ve alım önerisi · 1,5 dk

**Alım asistanına sor** düğmesi tahmin sayfasını açıp seçili ürün için hesaplar. Manuel yol **Talep Tahmini → House Blend 1 kg → Tahmini hesapla.** Grafikte tamamlanmış günlük satışları, önümüzdeki yedi günü ve mevcut stoktan alım miktarına giden hesabı gösterin. `KHV-001` için sabit test tarihindeki sonuç beklenen 55,8 adet, elde 18, güvenlik 12 ve öneri 50 adettir. Bu ölçüm 11.12.2026 testine aittir. Canlı sonuç başlangıç gününe ve kayıtlara göre değişebilir. **Modeli değerlendir** dört geçmiş haftadaki MAE’yi açar. Ardından `EKP-117` için tahmin isteyin ve “Tahmin için yeterli veri yok” mesajını gösterin.

### 4. Kod ve veri modeli · 1,5 dk

`Categories (1) ── (N) Products (1) ── (N) StockMovements`.  
`MainForm → InventoryStore → InventoryDb`. Bir satış sırasında SQLite yazma kilidi önce alınır, kalan stok yeniden okunur ve hareket tek işlemle kaydedilir. `Product.Update` doğrulama ve kapsüllemeyi, `IDemandForecaster` ise SSA ile son yedi gün ortalamasının aynı sözleşmeyle çağrılmasını gösterir.

### 5. Kapanış · 30 sn

Program yerel veritabanı, CSV ve yedekleme ile tek mağaza akışını çalıştırır. SSA sonuçları sentetik veriyle ölçüldü. Lisanslı DevExpress entegrasyonu ve GitHub teslim adımları bekliyor. Geliştirmede Codex desteği kullanıldı.

### Prova

Ayrı bir veri klasörüyle başlatın. İkinci provada yeni bir boş klasör seçin. Süre yaklaşık 6 dakikadır ve ders süresi öğretmen tarafından onaylanmalıdır.

```powershell
dotnet run --project src/Stokora.Desktop -- --demo --data-dir "$env:TEMP\Stokora-Sunum-01"
```
