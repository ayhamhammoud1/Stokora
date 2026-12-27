# Bir dakikada Stokora

**Bir müşteri kısmen ödediği alışverişi iade ederse kasiyer ne kadar para vermeli?** Stokora, bu soruyu satış fişi ve müşteri hesabı üzerinden yanıtlar. Aynı işlem stok miktarını ve kâr raporunu da günceller.

### Mağazadan bir örnek

Aşağıdaki ekran, Türkçe deneme mağazasında alınan bir iade önizlemesidir.

| İşlem | Tutar |
| --- | ---: |
| İki bardak kapağı ve bir el değirmeni | 1.500 TL |
| Faturanın henüz ödenmemiş kısmı | 750 TL |
| Müşteriye geri verilecek tutar | **750 TL** |

Kasiyer iadeyi onayladığında üç ürün birimi stoğa döner. Bu faturanın borcu kapanır. Kasiyer müşteriye 750 TL verir. Uygulama geri ödemeyi hesaplar, banka transferi yapmaz.

![İade ekranında 750 TL borç indirimi ve 750 TL geri ödeme](gorseller/iade.png)

### Mağaza sahibi ertesi gün ne sipariş etmeli?

Stokora, yeterli satış geçmişi bulunan ürünlerde ML.NET ile gelecek yedi günün talebini tahmin eder. Örnek kahve ürünü için beklenen talep 55,9 adet, güvenlik stoku 12 ve eldeki miktar 18 adettir. Sonuç yukarı yuvarlandığında **50 adet** alım önerilir. Mağaza sahibi kararı [tahmin grafiğinde](gorseller/tahmin.png) inceleyebilir.

### Uygulamayı inceleme

- **Çalıştırma** — Windows üzerinde [kurulum adımlarını](KURULUM.md) izleyin. Giriş ekranında **TR → Demo mağazayı keşfet** yolunu seçin.
- **Kaynak kod** — C# Windows Forms ve DevExpress arayüzü, iş kuralları ve SQLite erişimi ayrı projelerdedir. [Mimari ve işlem akışı](MIMARI.md)
- **Doğrulama** — [Ders ölçütleri ve kod bağlantıları](KABUL.md) ile [teknik raporu](Stokora-Proje-Raporu.pdf) birlikte inceleyebilirsiniz.

[Proje ana sayfası](../README.md) · [Canlı sunum](SUNUM.md)
