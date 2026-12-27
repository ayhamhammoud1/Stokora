# Veri güvenliği

Stokora yerel bir masaüstü uygulamasıdır. Mağaza kayıtları ve hesaplar kullanıcı profilinde tutulur. Uygulamadaki rol denetimi işletim sistemi dosya izinlerinin yerine geçmez.

## Depoya katkı yaparken

- Yalnızca örnek veri ile çekilmiş ekran görüntülerini kullanın. Hesap adı, gerçek müşteri bilgileri, masaüstü bildirimleri ve kullanıcı dizinleri görünmemelidir.
- Veritabanı, arşiv, lisans, özel NuGet kaynağı, anahtar veya kişisel raporu eklemeyin. Gerekli kimlik bilgilerini makinenin kullanıcı ayarlarında saklayın.
- Göndermeden önce `git status --short` ve `git diff --cached` ile değişiklikleri inceleyin. Yeni PDF ve görsellerin üst verilerini de kontrol edin.
- Kurulum programı kendi klasöründeki proje dosyalarını derler. Kaynağı doğrulanmamış paketleri çalıştırmayın.

## Yedekleme

ZIP arşivleri müşteri kayıtları, satışlar ve ürün görselleri içerebilir. Bunları erişimi kısıtlı bir konumda tutun. Arşivdeki bütünlük kontrolü şifreleme değildir. Denemelerde ayrı bir veri klasörü kullanın.

## Sorun bildirme

Hassas bir sorun görürseniz depo sahibiyle özel olarak iletişime geçin. Tekrar adımlarını sentetik örneklerle paylaşın. Gerçek mağaza dosyası, parola, lisans veya eksiksiz günlük göndermeyin.
