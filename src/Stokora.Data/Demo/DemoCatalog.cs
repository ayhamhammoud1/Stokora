namespace Stokora.Data;

// Each row matches the corresponding cell of the two 5 x 5 product sheets.
// The first 14 SKUs already exist in the original stock-only demo.
internal sealed record DemoItem(string Sku, int Supplier, decimal Cost, decimal Price, string? Name = null)
{
    internal string Category => Sku.Split('-')[0] switch
    {
        "KHV" or "CAY" => "Kahve & Çay", "EKP" => "Bar Ekipmanı",
        "SRF" => "Sarf Malzeme", "SRP" => "Şurup & Sos", "SUT" => "Süt Çeşitleri",
        "GDA" => "Gıda", "FIN" => "Fincanlar", _ => throw new InvalidOperationException()
    };

    internal static readonly DemoItem[] Items =
    [
        new("KHV-001", 1, 590, 850),
        new("KHV-002", 1, 186, 279),
        new("SRF-104", 3, 92, 145),
        new("SRF-218", 4, 56, 89),
        new("SRP-204", 5, 195, 299),
        new("EKP-117", 6, 345, 525),
        new("SRF-108", 3, 65, 99),
        new("SRF-112", 3, 80, 125),
        new("EKP-042", 6, 640, 990),
        new("EKP-061", 6, 295, 445),
        new("SRP-211", 5, 135, 209),
        new("KHV-017", 2, 265, 399),
        new("KHV-023", 2, 110, 179),
        new("SRF-032", 3, 24, 39),
        new("KHV-003", 1, 480, 719, "Espresso 1 kg"),
        new("KHV-004", 1, 172, 265, "Kolombiya 250 g"),
        new("KHV-005", 1, 144, 215, "Brezilya 250 g"),
        new("KHV-006", 1, 75, 115, "Türk Kahvesi 100 g"),
        new("KHV-007", 1, 189, 289, "Kafeinsiz 250 g"),
        new("KHV-008", 1, 152, 235, "Çözünebilir Kahve 200 g"),
        new("CAY-001", 2, 98, 159, "Yeşil Çay 100 g"),
        new("CAY-002", 2, 82, 135, "Hibiskus 100 g"),
        new("CAY-003", 2, 61, 95, "Papatya Çayı 20'li"),
        new("CAY-004", 2, 73, 119, "Orman Meyveli Çay 20'li"),
        new("SUT-001", 4, 63, 99, "Hindistan Cevizi Sütü 1 L"),
        new("SUT-002", 4, 59, 95, "Badem Sütü 1 L"),
        new("SUT-003", 4, 34, 55, "Çikolatalı Süt 1 L"),
        new("SUT-004", 4, 29, 45, "Tam Yağlı Süt 1 L"),
        new("SRP-205", 5, 189, 295, "Fındık Şurubu 700 ml"),
        new("SRP-206", 5, 175, 269, "Karamel Şurubu 700 ml"),
        new("SRP-212", 5, 141, 219, "Çikolata Sosu 500 g"),
        new("SRP-207", 5, 170, 265, "Çilek Şurubu 700 ml"),
        new("SRP-213", 5, 224, 345, "Antep Fıstığı Sosu 500 g"),
        new("GDA-001", 7, 136, 219, "Kakao 250 g"),
        new("GDA-002", 7, 178, 285, "Çiçek Balı 450 g"),
        new("EKP-070", 6, 290, 475, "French Press 600 ml"),
        new("EKP-071", 6, 735, 1150, "Cam Demleyici 600 ml"),
        new("EKP-072", 6, 290, 449, "Seramik V60"),
        new("EKP-073", 6, 240, 395, "Cam Sürahi 600 ml"),
        new("EKP-074", 6, 810, 1280, "Kuğu Boyunlu Kettle"),
        new("EKP-075", 6, 530, 829, "Moka Pot 3 Fincan"),
        new("EKP-076", 6, 270, 430, "Bakır Cezve"),
        new("FIN-001", 8, 105, 169, "Pembe Kupa 300 ml"),
        new("FIN-002", 8, 82, 135, "Espresso Fincanı"),
        new("FIN-003", 8, 149, 240, "Çift Camlı Bardak"),
        new("SRF-113", 3, 32, 55, "Bardak Kapağı 50'li"),
        new("SRF-114", 3, 45, 75, "Kâğıt Pipet 100'lü"),
        new("SRF-115", 3, 23, 39, "Peçete 100'lü"),
        new("GDA-003", 7, 37, 59, "Küp Şeker 500 g"),
        new("EKP-077", 6, 890, 1390, "El Değirmeni"),
    ];

    // A store-internal EAN-13, including the modulo-10 check digit.
    internal static string Barcode(int index)
    {
        string digits = FormattableString.Invariant($"2090541{index + 1:D5}");
        int sum = digits.Select((c, i) => (c - '0') * (i % 2 == 0 ? 1 : 3)).Sum();
        return digits + (char)('0' + (10 - sum % 10) % 10);
    }
}
