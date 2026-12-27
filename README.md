# Stokora

[المرجع البرمجي بالعربية](docs/Stokora-Technical-AR.md) · [دليل الاستخدام](docs/HANDOFF-AR.md) · [أرشيف الإصدار ١٫١](https://github.com/ayhamhammoud1/Stokora/releases/tag/v1.1.0)

[تحديث الدخول وخطة التطوير ١٫٢](docs/SHOP-AR.md)

[الدخول الجديد نهاراً](docs/Market-day.png) · [الدخول الجديد ليلاً](docs/Market-night.png) · [تعليمات التقييم](docs/DevExpress-Evaluation-AR.md)

[شاشة الدخول السابقة نهاراً](docs/Stokora-day.png) · [شاشة الدخول السابقة ليلاً](docs/Stokora-night.png)

![Stokora • العربية](docs/Stokora-Onizleme.png)

**Yapay Zeka Destekli Stok ve Envanter Takip Sistemi**

Stokora 2.0.0-preview.5 (Market), Windows x64 üzerinde tek mağaza ve tek depo için çevrimdışı çalışır. Ürün miktarları tam sayıdır. İlk açılışta dil listesinden Türkçe, العربية veya English seçin. İlk kullanımda Arapça ve açık tema seçilidir.

Girişte ve yan menüde ay düğmesiyle koyu tema daire şeklinde yayılır, güneş düğmesiyle geri çekilir. Seçim kaydedilir. Windows animasyonları kapalıyken tema doğrudan değişir. Giriş animasyonu `Design/MarketScene.cs`, masaüstü geçişi `ThemeWave.cs` içindedir.

Giriş ve ana pencere C# Windows Forms ile geliştirilmiş DevExpress XtraForm sınıflarıdır. Kullanıcı adı ve parola alanları DevExpress TextEdit bileşenleridir. İki mağaza fotoğrafı gömülü kaynaktır.

Açılışı tıklayarak atlayın. Hareketleri kapatmak için `--lightweight` seçeneğini kullanın. Bu sürümün varsayılan veri dizini `%LOCALAPPDATA%\Stokora-Market-Evaluation` olarak ayrılmıştır. Eski hesaplar otomatik taşınmaz.

**Sınıf sunumu** için TR seçin ve **Demo mağazayı keşfet** düğmesine basın. Genel Bakış üzerinden Hızlı Kasa, Satın alma, Ürün ekle ve Akıllı Asistan açılabilir. Örnek işlemler sentetiktir. Demo değişiklikleri sonraki açılışta korunur. Rol değiştirme yalnızca demoda kullanılabilir.

**Kendi mağazanız** için Hesap oluştur yolunu izleyin. Bir sonraki açılışta kullanıcı adı ve parola ile giriş yapın. İlk hesap mevcut mağazayı açar. Sonraki her hesap ayrı bir mağaza dosyası alır. Hesaplar bilgisayarda yereldir. Dosya erişimi Windows hesabına bağlıdır. Uygulama içi parola, SQLite dosyalarını şifrelemez.

[Arapça kullanım ve teknik devir raporu](docs/HANDOFF-AR.md)

## Windows’ta başlatma

Bu dal yerel değerlendirme içindir. Geliştirme bilgisayarında DevExpress WinForms 26.1.7 paketlerine erişim ve uygun lisans gerekir. Değerlendirme uyarısı DX1000 görünür. Deneme bileşenlerini içeren çalıştırılabilir paket paylaşmayın.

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
| DevExpress WinForms Grid, Charts, Reporting | 26.1.7 |

## Stok işlemleri

- **Ürünler ve Kategoriler** bölümünde ürün ve kategori ekleyin, arayın, filtreleyin ve düzenleyin. Hareketi bulunan ürün arşivlenir, hareketi olmayan ürün silinebilir. Kullanılan kategori silinmeden önce ürünleri taşıyın.
- **Hızlı Kasa** ile satış yapın. Veresiye veya kısmi ödemede müşteri seçin. **Müşteriler** ekranında tahsilat, hesap özeti ve açık borç izlenir.
- **İadeler** ekranında özgün faturayı ve miktarı seçin. İade önce o faturanın borcunu azaltır. Kalan kısım müşteriye geri ödenecek tutardır. Uygulama bunu hesaplar ve hesap özetine işler. Kasadaki gerçek geri ödemeyi görevli yapar. Başka faturaların borcu bundan etkilenmez.
- **Satın Alma** ile tedarikçi siparişi ve mal kabulü yapın. **Stok Hareketleri** ekranında tarih, ürün ve tür filtrelerini kullanın. Yetkili kullanıcı gerekçeli sayım düzeltmesi yapabilir. Kasiyer, izin verilen kendi işlemlerini görür.
- **Raporlar** üzerinden yetkiniz olan raporları önizleyin. Dışa aktarma yetkisiyle PDF, CSV veya HTML oluşturabilirsiniz.

- **CSV içe aktar** öncesinde ürün şablonunu indirin. UTF-8, noktalı virgül, başlık satırı ve tam sayı miktarları kullanın. Önizleme katalog ve dosya içi SKU çakışmalarını gösterir. Hatasız dosya, kategoriler ve açılış hareketleriyle tek işlemde aktarılır.
- **Akıllı Asistan → Talep tahmini** bölümünde bir ürün seçip **Tahmini hesapla** düğmesine basın. Hesaplama, son tamamlanmış güne kadar en az 42 ardışık güvenilir gün ister. Sıfır stokla geçen veya gün içinde stok tükenen gün kullanılmaz. Uygulamada sürekli kaydedilen satışlar, veri kapsamının temel varsayımıdır.

SKU metni Unicode NFKC ile normalleştirilir, tüm boşluklar kaldırılır ve büyük harfe çevrilir. Ardından 1–32 ASCII karakter kuralı ve veritabanı benzersiz indeksi uygulanır. Stok bakiyesi hareketlerin işaretli toplamıdır. Geçmiş tarihli çıkış, sonraki bakiyelerden herhangi birini negatife düşürecekse reddedilir.

## Veriler, yedek ve güncelleme

Varsayılan klasör %LOCALAPPDATA%\Stokora-Market-Evaluation. --data-dir ile farklı bir klasör seçebilirsiniz. --demo örnek mağazayı açar. Ayarlar appearance.json, hesaplar accounts.db, demo verileri demo.db içinde tutulur. Her mağazanın veritabanı ayrıdır.

1. **Mağaza ayarları → ZIP yedek oluştur** ile açık mağazanın veritabanını, ürün görsellerini ve logosunu kaydedin. Hesaplar ve parolalar ZIP dosyasına girmez. Arşivi müşteri verileri içerdiği için özel tutun.
2. **Yedeği doğrula** ile dosya özetlerini, mağaza kimliğini, şemayı ve veritabanı tutarlılığını kontrol edin. Doğrulama mevcut veriyi değiştirmez.
3. **Yedeği geri yükle** aynı mağazaya geri yükler. Önce backups klasörüne bir güvenlik kopyası alınır. Eski ikinci şema sürümü geçici kopyada yeni indekslere yükseltilir. ZIP dosyasını veritabanı olarak yeniden adlandırmayın.

EF Core mağazayı açarken bekleyen geçişleri uygular. Daha önce geçiş uygulanmış bir veritabanı güncellenmeden önce otomatik .bak kopyası oluşturulur. Görseller için ayrıca ZIP yedeği alın.

## Mimari ve doğrulama

`Stokora.Desktop` pencere ve kullanıcı etkileşimini, `Stokora.Core` kurallar ve tahmin algoritmalarını, `Stokora.Data` ise EF Core eşlemesini, SQLite işlemlerini ve CSV alımını içerir.

```powershell
dotnet tool restore
dotnet ef migrations list --project src/Stokora.Data
dotnet test -c Release --filter "FullyQualifiedName~TwoDemoItems"
```

[Ağırlıklı ders ölçütleri ve kabul matrisi](docs/KABUL.md) • [Sunum akışı ve canlı demo](docs/SUNUM.md)

## Teslim durumu

Bu yerel değerlendirme sürümünde DevExpress 26.1.7 bileşenleri kullanılır. Ürün tabloları GridControl, grafikler ChartControl, fiş ve raporlar XtraReport ile hazırlanır. Deneme bileşenlerini dağıtmayın. [DevExpress WinForms lisans koşulları](https://www.devexpress.com/Support/EULAs/winforms-controls.xml)

[GitHub deposu](https://github.com/ayhamhammoud1/Stokora) özeldir. Öğretmen ve geliştirme araçları için ayrı erişim gerekir. Veritabanı, günlük, müşteri dosyası, kimlik bilgisi ve lisans dosyaları paylaşılmaz.

Bu uygulama için Codex ve Antigravity, kod taslağı, geliştirme, inceleme, test otomasyonu ve doküman hazırlığında kullanıldı. Uygulama içindeki tahmin, ML.NET SSA ile yerel olarak hesaplanır. Öğrenci kodu ve sonuçları kendi incelemesinden geçirmeli ve kullanımı ders raporunda açıklamalıdır.
