# Kabul matrisi

Föy, dersin resmî koşullarını belirler. Ayham için hazırlanan plan, SQLite, EF Core, ML.NET, tek depo ve Türkçe arayüz gibi uygulama kararlarını açıklar.

| Föy / kapsam | Kabul ölçütü | Doğrulama ve sonuç |
| --- | --- | --- |
| §2.1, §7 / Windows | Visual Studio 2026 ile açılan .NET 10 C# WinForms çözümü | Release derlemesi ve Windows 11 çalıştırması geçti. |
| §2.2, §5, §7 / DevExpress (10) | DevExpress WinForms 26.1.7 | XtraForm, TextEdit, GridControl, ChartControl, XtraMessageBox ve XtraReport kullanılıyor. DX1000 değerlendirme uyarısı var. Deneme bileşenleri dağıtılmaz. |
| §2.3, §5, §7 / veri (15) | SQLite, ilişkili stok, satış, iade ve ödeme tabloları, migration, FK ve benzersiz SKU | EF Core migration ve gerçek SQLite entegrasyon testleri geçti. |
| §3, §7 / OOP (20) | Varlık kuralları, katmanlar, arayüz, koleksiyonlar ve istisnalar | `Product`, `StockMovement`, `IDemandForecaster`, `InventoryStore`, `MainForm`. |
| §5, §7 / işlevsellik (25) | Ürün ve kategori CRUD, filtre, hareket, yeterlilik kontrolü, anında uyarı | Windows denemesinde kategori ve ürün ekleme, mükerrer SKU, 10 giriş, 7 satış, bakiye 3, reddedilen 4 satış ve filtreler geçti. CRUD, arşiv, geri alma ve eşzamanlılık SQLite testlerinde geçti. |
| §5 / dışa aktarma | Filtrelenmiş hareket CSV’si, Türkçe metin | UTF-8 BOM ve güvenli hücre alıntılama uygulandı. |
| Ürün pilotu | CSV önizleme, yinelenen SKU engeli, tek işlemde alım | Otomatik testte UTF-8 ve alıntılı alanlar, mevcut SKU, dosya içi çakışma ve açılış hareketi geçti. |
| Ürün pilotu | Tutarlı yedek, eskisini ezmeme ve veriyi tekrar açma | Gerçek SQLite ile yedeği yeni veritabanı olarak açma ve stok karşılaştırması geçti. |
| §2.5, §5, §7 / AI (+10 gösterimi) | Yerel SSA, 7 günlük tahmin, yetersiz geçmiş, zaman sıralı MAE | 120 günlük iki demo SKU, dört değerlendirme ve seyrek tarihli üçüncü SKU geçti. Puanlandırma, §5 ile §2.5’in farklı ifadeleri nedeniyle öğretmen onayı bekliyor. |
| §2.4, §6.1, §7 / GitHub (10) | Kaynak, artımlı gerçek commit’ler, README, öğretmen erişimi | [Özel GitHub deposu](https://github.com/ayhamhammoud1/Stokora), Git geçmişi ve README hazır. Öğretmen erişimi bekliyor. |
| §6.2, §7 / rapor (10) | Sekiz zorunlu içerik, gerçek görseller, kaynaklar ve repo bağlantısı | Önceki PDF taslaktır. Market ekranları, DevExpress, satış ve iade akışı, güncel veri modeli ve yapay zekâ kullanım beyanı ile yenilenmeli. |
| §6.3, §7 / sunum (10) | Canlı senaryo, mimari, OOP ve AI gösterimi | Canlı demo akışı ve tekrarlanabilir sentetik veri hazır. Öğretmen ortamı ve süre teyidi bekliyor. |
| §4, §8 | Konu kaydı, bireysel çalışma, AI açıklaması | Konu kaydı doğrulanmadı. Codex ve Antigravity kullanımı README’de açıklandı. Öğrenci raporunda da belirtilmeli. |
| Teknik sınır | Kompakt pencere ile %125 DPI, öngörü sırasında UI yanıtı | Bu Windows cihazında 1000×680 istemci alanı ve 120 DPI denendi. Ayrı cihaz ve diğer ölçekler bekliyor. |

## Market değerlendirmesi

Release derlemesinde hata yok. 75 otomatik test geçti. Yerel Windows denemesinde üç dil, iki görünüm, yeni hesap, yanlış ve doğru parola, demo, 11 sayfa, dört rol ve oturum kapatma denendi. Test verileri ayrı bir klasörde oluşturuldu.

- Ödenmiş, kısmen ödenmiş ve açık satışların iadesi ayrı ayrı denendi. İade sonrası başka bir veresiye satışın tahsilatı, fazla ödeme engeli ve hesap özeti doğrulandı.
- Kasiyerin başkasının stok hareketlerine ve yetkisiz tahminlere erişemediği kontrol edildi. Çok satanlar hesabında iadeler düşülüyor.
- Önceki ZIP yedeğinden dönüş, görsel kurtarma, mağaza ayarlarının yenilenmesi ve dokuz indeks için SQLite sorgu planları kontrol edildi.
- Bu kontroller her donanımda çalışmayı veya fiziksel yazıcı çıktısını garanti etmez. GitHub erişimi, son rapor ve sınıfta canlı gösterim ayrıca doğrulanmalıdır.

## Sürüm 1.1 doğrulaması

17 otomatik test geçti. Önceden oluşturulan mağazanın ilk hesaba bağlanması, sonraki hesabın ayrılması, yinelenen kullanıcı adı ve farklı dillerdeki CSV şablonları da denendi. İzole bir veri dizininde Windows giriş noktası çalıştırıldı. Parola uyuşmazlığı, kayıt, çıkış, hatalı ve doğru giriş, demo, üç dilde açık ve koyu tema, iki hızlı hareket türü ve alım asistanının yedi satır üretmesi denetlendi. Oturumsuz mağaza geçişi giriş ekranına döndü.

## Tekrarlanabilir kontroller

- `dotnet restore Stokora.slnx`
- `dotnet build Stokora.slnx -c Release --no-restore`
- `dotnet test Stokora.slnx -c Release --no-build`
- `dotnet test -c Release --filter "FullyQualifiedName~TwoDemoItems" --logger "console;verbosity=detailed"`
- Veritabanı projesinde `dotnet ef migrations list --project src/Stokora.Data`.
- Demo ve mağaza dosyalarını ayrı klasörler/isimlerle açın. Ürün formunu, stok akışını, tarih filtresini ve satın alma önerisini canlı deneyin.

Belirtilmesi beklenen ders bilgileri teslim tarihi, rapor biçimi ve dili, sunum süresi, konunun sınıf listesine kaydı, repo bağlantısı ve DevExpress lisansı. Ticari saha kurulumu için ayrı bir Windows cihazında başlatma, güncelleme ve yedekten çalışma kabulü gerekir.

