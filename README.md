# Stokora

[المرجع البرمجي بالعربية](docs/Stokora-Technical-AR.md) · [دليل الاستخدام](docs/HANDOFF-AR.md) · [أرشيف الإصدار ١٫١](https://github.com/ayhamhammoud1/Stokora/releases/tag/v1.1.0)

[تحديث الدخول وخطة التطوير ١٫٢](docs/SHOP-AR.md)

[الدخول الجديد نهاراً](docs/Atelier-day.png) · [الدخول الجديد ليلاً](docs/Atelier-night.png) · [تعليمات التقييم](docs/DevExpress-Evaluation-AR.md)

[شاشة الدخول السابقة نهاراً](docs/Stokora-day.png) · [شاشة الدخول السابقة ليلاً](docs/Stokora-night.png)

![Stokora • العربية](docs/Stokora-Onizleme.png)

**Yapay Zeka Destekli Stok ve Envanter Takip Sistemi**

Stokora 2.0.0-preview.4 (Atelier), Windows x64 üzerinde tek mağaza ve tek depo için çevrimdışı çalışır. Ürün miktarları tam sayıdır. İlk açılışta dil listesinden Türkçe, العربية veya English seçin. İlk kullanımda Arapça ve açık tema seçilidir.

Girişte ve yan menüde ay düğmesiyle koyu tema daire şeklinde yayılır, güneş düğmesiyle geri çekilir. Seçim kaydedilir. Windows animasyonları kapalıyken tema doğrudan değişir. Giriş animasyonu `Atelier.html`, masaüstü geçişi `ThemeWave.cs` içindedir.

Animasyonlu mağaza girişi için Microsoft Edge WebView2 Runtime gerekir. Atelier.html ve üç arka plan görseli uygulamaya gömülüdür ve ağ bağlantısı gerektirmez. Çalışma zamanı kullanılamazsa klasik Windows Forms giriş ekranı açılır.

Alt bölümdeki küçük resimlerden birini seçin. Seçiminiz cihazda saklanır. Oynat düğmesi resimleri sırayla gösterir. Hareketleri kapatmak için `--lightweight`, eski üç boyutlu giriş için `--classic-shop` seçeneğini kullanın. Bu sürümün varsayılan veri dizini `%LOCALAPPDATA%\Stokora-Atelier-Evaluation` olarak ayrılmıştır. Eski hesaplar otomatik taşınmaz.

**Sınıf sunumu** için Türkçe dilini seçip **Demoyu aç** düğmesine basın. Ürün ekle, Teslim aldım, Satış yaptım ve Alım asistanına sor işlemleri ana ekrandadır. Örnek ürünler ve işlemler sentetiktir. Demo değişiklikleri sonraki açılışta korunur.

**Kendi mağazanız** için Hesap oluştur yolunu izleyin. Bir sonraki açılışta kullanıcı adı ve parola ile giriş yapın. İlk hesap mevcut mağazayı açar. Sonraki her hesap ayrı bir mağaza dosyası alır. Hesaplar bilgisayarda yereldir. Dosya erişimi Windows hesabına bağlıdır. Uygulama içi parola, SQLite dosyalarını şifrelemez.

[Arapça kullanım ve teknik devir raporu](docs/HANDOFF-AR.md)

## Windows’ta başlatma

Taşınabilir sürümün ZIP dosyasını bir klasöre tamamen çıkartın ve oradaki `Stokora.exe` dosyasını açın. Windows x64 için .NET çalışma zamanı paketin içindedir. Uygulama dosyaları ile veritabanı farklı klasörlerdedir.

Kaynak koddan başlatmak için Visual Studio 2026’da **.NET masaüstü geliştirme** iş yükü ve .NET 10 SDK kullanın. Visual Studio’da `Stokora.slnx` çözümünü açıp başlangıç projesini `Stokora.Desktop` seçin.

```powershell
dotnet restore Stokora.slnx
dotnet build Stokora.slnx -c Release --no-restore
dotnet run --project src/Stokora.Desktop -c Release
dotnet test Stokora.slnx -c Release --no-build
```

| Bileşen | Doğrulanan sürüm |
| --- | --- |
| Visual Studio Community 2026 | 18.10.12224.181 |
| .NET SDK | 10.0.401 |
| Windows Desktop Runtime | 10.0.12 |
| EF Core SQLite ve EF CLI | 10.0.12 |
| ML.NET TimeSeries | 5.0.1 |
| Microsoft.Web.WebView2 | 1.0.4370.26 |

## Stok işlemleri

- **Ürünler ve Kategoriler** bölümünde ürün ve kategori ekleyin, arayın, filtreleyin ve düzenleyin. Hareketi bulunan ürün arşivlenir, hareketi olmayan ürün silinebilir. Kullanılan kategori silinmeden önce ürünleri taşıyın.
- **Stok Hareketleri** bölümünde mal kabul, satış, iade veya gerekçeli sayım düzeltmesi kaydedin. CSV aktarımı tabloda geçerli olan filtreleri kullanır.
- **CSV içe aktar** öncesinde ürün şablonunu indirin. UTF-8, noktalı virgül, başlık satırı ve tam sayı miktarları kullanın. Önizleme katalog ve dosya içi SKU çakışmalarını gösterir. Hatasız dosya, kategoriler ve açılış hareketleriyle tek işlemde aktarılır.
- **Talep Tahmini** bölümünde bir ürün seçip **Tahmini hesapla** düğmesine basın. Hesaplama, son tamamlanmış güne kadar en az 42 ardışık güvenilir gün ister. Sıfır stokla geçen veya gün içinde stok tükenen gün kullanılmaz. Uygulamada sürekli kaydedilen satışlar, veri kapsamının temel varsayımıdır.

SKU metni Unicode NFKC ile normalleştirilir, tüm boşluklar kaldırılır ve büyük harfe çevrilir. Ardından 1–32 ASCII karakter kuralı ve veritabanı benzersiz indeksi uygulanır. Stok bakiyesi hareketlerin işaretli toplamıdır. Geçmiş tarihli çıkış, sonraki bakiyelerden herhangi birini negatife düşürecekse reddedilir.

## Veriler, yedek ve güncelleme

`--demo` seçeneği doğrudan örnek veriyi açar. `--store` mağaza giriş ekranını gösterir. `--data-dir` ayrı bir veri klasörü seçer. Ayarlar `appearance.json`, yerel hesaplar `accounts.db`, ek mağazalar `magaza-<kimlik>.db` içinde tutulur. Uygulamadaki yedek komutu yalnızca ekranda açık olan stok veritabanını alır.

Varsayılan veri dizini `%LOCALAPPDATA%\Stokora`. `demo.db` sentetik çalışma alanını, `magaza.db` mağaza çalışma alanını saklar. EF Core migration’ları açılışta uygulanır. **Verileri yedekle** SQLite’ın çevrimiçi yedekleme API’sini kullanır ve dosyayı bütünlük kontrolünden geçirir. Mevcut bir dosya adını değiştirmeye izin vermez.

Yedekten güvenli bir deneme açılışı için boş bir klasör oluşturup yedeği oraya `magaza.db` adıyla kopyalayın. Etkin çalışma alanında hangi mod olduğunu kontrol edin. PowerShell’i uygulamanın bulunduğu dizinde açın.

```powershell
.\Stokora.exe --store --data-dir "C:\Stokora-Kurtarma"
```

Kurtarma klasöründe ilk yerel hesabı oluşturduğunuzda kopyalanan mağaza açılır. Demo yedeğini denemek için dosya adı `demo.db` ve seçenek `--demo` olmalıdır. Açılan kopyada ürünleri ve hareketleri karşılaştırın. Kopya doğrulandıktan sonra bu dizini çalışma alanı olarak kullanabilirsiniz. Yeniden kurulum veya güncellemede uygulama dosyalarını yeni bir dizine çıkarın ve aynı kullanıcı hesabıyla çalıştırın. Veritabanını güncellemeden önce uygulama içinden yedek alın. Yeni bir demo provası için yeni ve boş bir `--data-dir` seçin.

## Mimari ve doğrulama

`Stokora.Desktop` pencere ve kullanıcı etkileşimini, `Stokora.Core` kurallar ve tahmin algoritmalarını, `Stokora.Data` ise EF Core eşlemesini, SQLite işlemlerini ve CSV alımını içerir.

```powershell
dotnet tool restore
dotnet ef migrations list --project src/Stokora.Data
dotnet test -c Release --filter "FullyQualifiedName~TwoDemoItems"
dotnet publish src/Stokora.Desktop -c Release -r win-x64 --self-contained true -o artifacts/Stokora
```

[Ağırlıklı ders ölçütleri ve kabul matrisi](docs/KABUL.md) • [Sunum akışı ve canlı demo](docs/SUNUM.md)

## Teslim durumu

Bu yerel değerlendirme sürümünde DevExpress 26.1.7 bileşenleri kullanılır. Ürün tabloları GridControl, grafikler ChartControl, fiş ve raporlar XtraReport ile hazırlanır. Deneme bileşenlerini dağıtmayın. [DevExpress WinForms lisans koşulları](https://www.devexpress.com/Support/EULAs/winforms-controls.xml)

[GitHub deposu](https://github.com/ayhamhammoud1/Stokora) özeldir. Öğretmen ve geliştirme araçları için ayrı erişim gerekir. Veritabanı, günlük, müşteri dosyası, kimlik bilgisi ve lisans dosyaları paylaşılmaz.

Bu uygulama için Codex, kod taslağı, geliştirme, inceleme, test otomasyonu ve doküman hazırlığında kullanıldı. Uygulama içindeki tahmin, ML.NET SSA ile yerel olarak hesaplanır. Öğrenci kodu ve sonuçları kendi incelemesinden geçirmeli ve kullanımı ders raporunda açıklamalıdır.
