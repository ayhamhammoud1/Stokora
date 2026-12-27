# Windows kurulum kılavuzu

Bu kaynak kurucusu, kullanıcı bilgisayarında yerel bir Release derlemesi hazırlar. DevExpress değerlendirme dosyalarını başka bir cihaza taşımaz. Windows x64, .NET 10 SDK ve Windows Desktop çalışma zamanı gerekir.

## 1. Dosyaları hazırlayın

Teslim arşivini çıkarın. `Setup.exe`, `Stokora.slnx`, `global.json`, `NuGet.Config` ve `src` aynı kökte bulunmalıdır. GitHub kaynağından çalışıyorsanız [kurucuyu önce derleyin](../README.md#kurulum-dosyasını-oluşturma).

![Kurulum gereksinimleri](gorseller/kurulum-1.png)

## 2. Kurulumu başlatın

**Kurulumu başlat** düğmesine basın. İlk çalışmada paket indirmek için internet gerekebilir. Lisansınızı kendi bilgisayarınızda yapılandırın. Kurucu kaynak projenin yanına bir veritabanı yazmaz.

![Yerel derleme](gorseller/kurulum-2.png)

## 3. Uygulamayı açın

**Klasörü aç** ile dizine gidin. **Stokora’yı aç** ile çalıştırın. Girişte TR ve ardından **Demo mağazayı keşfet** seçin. Yeni kurulum dizini `%LOCALAPPDATA%\Programs\Stokora` altında NTP ile başlar.

![Tamamlanmış kurulum](gorseller/kurulum-3.png)

## Sorun giderme

- Kaynak bulunamadığında Setup.exe dosyasını arşivden tek başına çalıştırmadığınızı doğrulayın.
- Derleme hatasında çözüm dizininde `dotnet build Stokora.slnx -c Release` çalıştırın. Makinedeki .NET SDK ve NuGet erişimini kontrol edin. Hata çıktısındaki kişisel yolları ve lisans bilgilerini paylaşmayın.
- Değerlendirme uyarısı ile karşılaşırsanız DevExpress hesabınızdaki sürümü ve kullanım koşullarını kontrol edin.
- Güncellemeden önce mağaza yedeği alın. Kaldırma için yalnızca ilgili NTP uygulama klasörünü kaldırın. Ayrı mağaza veri klasörünü koruyun.
