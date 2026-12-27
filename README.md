# Stokora

**Yapay zekâ destekli stok ve envanter takip sistemi**

Stokora, küçük bir mağazanın satış, satın alma, stok ve müşteri hesaplarını aynı Windows uygulamasında tutar. Kasada bir ürün satıldığında fatura, ödeme ve stok hareketi birlikte kaydedilir. İade, ilgili faturanın açık borcunu azaltır ve kalan tutarı kasiyere geri ödeme olarak gösterir.

[Bir dakikada Stokora](docs/OZET.md) · [Ders ölçütleri ve kod bağlantıları](docs/KABUL.md) · [Yazılım mimarisi](docs/MIMARI.md) · [Teknik rapor](docs/Stokora-Proje-Raporu.pdf)

**İncelenecek sürüm** — Bu sayfadaki `main` dalı güncel Stokora Market kaynak kodunu içerir. Releases bölümündeki `v1.2.0` ve `v1.1.0` önceki sürümlerdir. Güncel uygulama için [kurulum kılavuzunu](docs/KURULUM.md) izleyin.

![Türkçe mağaza özeti, satış ve kâr grafiği, kritik stoklar ve son faturalar](docs/gorseller/genel-bakis.png)

Görseller yalnızca örnek mağaza verisi içerir. Uygulama tek mağaza ve tek depo üzerinden çalışır. Arayüz Türkçe, Arapça ve İngilizceyi, açık ve koyu görünümü destekler.

## Kurulum

Windows x64, .NET 10 SDK, Windows Desktop çalışma zamanı ve DevExpress WinForms 26.1.7 paketlerine erişim gerekir. Visual Studio 2026 ile çalışırken **.NET masaüstü geliştirme** iş yükünü seçin.

1. Depoyu klonlayın. Visual Studio ile `Stokora.slnx` dosyasını açın.
2. NuGet paketlerini geri yükleyin. DevExpress lisansınızı kendi bilgisayarınızda yapılandırın.
3. Başlangıç projesi olarak `Stokora.Desktop` seçin ve çalıştırın.
4. Giriş ekranında **TR** seçip **Demo mağazayı keşfet** düğmesine basın. İlk çalışmada örnek mağaza hazırlanır.

PowerShell ile çözüm dizininden de çalıştırabilirsiniz.

```powershell
dotnet restore Stokora.slnx
dotnet build Stokora.slnx -c Release --no-restore
dotnet test Stokora.slnx -c Release --no-build
dotnet run --project src/Stokora.Desktop -c Release --no-build
```

### Kurulum dosyasını oluşturma

```powershell
dotnet publish tools/Stokora.Setup/Stokora.Setup.csproj -c Release -o artifacts/setup
Copy-Item -LiteralPath artifacts/setup/Setup.exe -Destination ./Setup.exe
.\Setup.exe
```

Kurucu, yanındaki kaynak ağacından uygulamayı yerel olarak derler. Her çalıştırma ayrı bir kullanıcı klasörüne kurulum yapar. **Klasörü aç** ile konuma gidin. Sonraki açılışlarda o klasördeki `Stokora.exe` dosyasını kullanın. Ayrıntılar için [resimli kurulum kılavuzuna](docs/KURULUM.md) bakın.

Deneme lisansı kullanıldığında DX1000 uyarısı ve çıktı bildirimi görülebilir. Depo DevExpress ikili dosyalarını, lisans anahtarını veya hazır ticari dağıtım paketini içermez.

## Ekranlar

| Mağaza girişi | Ürün kataloğu |
| --- | --- |
| ![Mağaza girişi](docs/gorseller/giris.png) | ![Fotoğraflı stok kartları](docs/gorseller/urunler.png) |
| **Hızlı Kasa** | **İade önizlemesi** |
| ![Satış sepeti](docs/gorseller/kasa.png) | ![İade tutarı ve borç indirimi](docs/gorseller/iade.png) |
| **Talep tahmini** | **Kâr ve giderler** |
| ![Yedi günlük tahmin](docs/gorseller/tahmin.png) | ![Kâr ve giderler](docs/gorseller/kar.png) |

### Beş dakikalık deneme

[Canlı sunum akışı](docs/SUNUM.md) · [Test senaryoları](docs/KABUL.md#4-tekrarlanabilir-doğrulama)

1. **Ürünler** sayfasında `KHV-001` kodunu aratın. Mevcut miktarı not edin.
2. **Hızlı Kasa** ekranında **F2** ile barkod alanına geçin. Kodu yazıp Enter tuşuna basın, iki adet seçin ve tam ödeme alın.
3. **İadeler** ekranında son faturayı açın. Bir adet iade edin. **Stok Hareketleri** ekranında başlangıca göre bir adet azalma görmelisiniz.
4. **Akıllı Asistan → Talep tahmini** bölümünde ürünü seçin. Mevcut stok ve güvenlik stokunun alım önerisini nasıl değiştirdiğini inceleyin.
5. **Raporlar** bölümünde bir tarih aralığı seçin. [Örnek kâr ve zarar PDF’sini](docs/Stokora-Ornek-Rapor.pdf) inceleyin.

Rol seçimi yalnızca deneme alanında görünür. Gerçek mağazada çalışanların izinleri **Mağaza ayarları** üzerinden belirlenir.

## Mimari

| Katman | Sorumluluk |
| --- | --- |
| [Stokora.Desktop](src/Stokora.Desktop) | C# Windows Forms, DevExpress XtraForm, GridControl, ChartControl, TextEdit ve XtraReport. |
| [Stokora.Core](src/Stokora.Core) | İş kuralları, veri sözleşmeleri, hesaplama ve ML.NET SSA tahmini. |
| [Stokora.Data](src/Stokora.Data) | EF Core ve SQLite, oturum, yetki, belge kayıtları ve yedekleme. |
| [Stokora.Tests](tests/Stokora.Tests) | xUnit ile hesap, stok, satış, iade, tahmin ve geri yükleme senaryoları. |
| [Stokora.Setup](tools/Stokora.Setup) | Yerel kaynak ağacından kullanıcıya özel kurulum. |

[Satış sınıfları](docs/gorseller/sinif.png) · [Satış ve iade ilişkileri](docs/gorseller/satis-er.png) · [Satın alma ve stok ilişkileri](docs/gorseller/stok-er.png)

**Yerel tahmin.** Yeterli geçmiş bulunduğunda ML.NET TimeSeries yedi günlük talebi tahmin eder. Önerilen miktar, tahmin ile güvenlik stokunun toplamından eldeki miktarın çıkarılıp yukarı yuvarlanmasıyla bulunur. Negatif öneri verilmez. Hazır soruların cevapları yetkili mağaza kayıtlarından hesaplanır.

## Veriler ve gizlilik

- Varsayılan konum `%LOCALAPPDATA%\Stokora-Market-Evaluation`. Uygulama içi parolalar SQLite dosyalarını şifrelemez. Windows hesabınızı ve yedeklerinizi koruyun.
- **Mağaza ayarları → ZIP yedek oluştur** açık mağazayı, görselleri ve logoyu kapsar. Hesap veritabanı ZIP dışında kalır. Geri yüklemeden önce **Yedeği doğrula** adımını kullanın.
- Deneme verileri değiştirildiğinde saklanır. Yeni bir prova için ayrı veri klasörü seçin.

```powershell
$prova = Join-Path $env:TEMP ("Stokora-" + [guid]::NewGuid().ToString("N"))
dotnet run --project src/Stokora.Desktop -c Release -- --demo --data-dir $prova
```

Giriş ekranını görmek için `--demo` parametresini kaldırın. Animasyonları kapatmak için `--lightweight` kullanın.

[Veri güvenliği ve bildirim](SECURITY.md) · [DevExpress lisans koşulları](https://www.devexpress.com/Support/EULAs/winforms-controls.xml)

### Geliştirme desteği

Kod, tasarım, hata inceleme, örnek veri, test ve dokümantasyon çalışmalarında Codex ve Antigravity kullanıldı. Uygulama içindeki talep tahmini yerel çalışır.
