using System.Xml.Linq;
using DepoStokTakip.Business.Ortak;
using DepoStokTakip.Entities.Lojistik;
using DepoStokTakip.Entities.Urunler;

namespace DepoStokTakip.Business.Lojistik;

/// <summary>
/// Giden sevkiyattan UBL-TR 1.2 (GİB e-İrsaliye, TEMELIRSALIYE profili) DespatchAdvice belgesi üretir.
/// Belge yalnız üretilir; GİB'e gönderim özel entegratör üzerinden yapılır (bu projede yok).
/// </summary>
public static class EIrsaliyeUretici
{
    private static readonly XNamespace Belge = "urn:oasis:names:specification:ubl:schema:xsd:DespatchAdvice-2";
    private static readonly XNamespace Cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
    private static readonly XNamespace Cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";

    /// <summary>GİB biçimi: 3 harf ön ek + yıl + 9 haneli sıra (ör. YMK2026000000042).</summary>
    public static string BelgeNo(Sevkiyat s, DateTime tarih) => $"YMK{tarih:yyyy}{s.Id:000000000}";

    public static Sonuc<XDocument> Uret(Sevkiyat s, DateTime? zaman = null)
    {
        if (s.Yon != SevkiyatYonu.Giden) return Sonuc<XDocument>.Hata("e-İrsaliye yalnız giden sevkiyat için düzenlenir.");
        if (s.Cari is null) return Sonuc<XDocument>.Hata("Sevkiyatın alıcısı (müşteri) seçilmemiş.");
        var kalemler = s.Kalemler.Where(k => k.BeklenenMiktar > 0).ToList();
        if (kalemler.Count == 0) return Sonuc<XDocument>.Hata("Sevkiyatta kalem yok.");

        var t = (zaman ?? DateTime.Now).ToLocalTime();
        var belge = new XElement(Belge + "DespatchAdvice",
            new XAttribute(XNamespace.Xmlns + "cac", Cac), new XAttribute(XNamespace.Xmlns + "cbc", Cbc),
            new XElement(Cbc + "UBLVersionID", "2.1"),
            new XElement(Cbc + "CustomizationID", "TR1.2"),
            new XElement(Cbc + "ProfileID", "TEMELIRSALIYE"),
            new XElement(Cbc + "ID", BelgeNo(s, t)),
            new XElement(Cbc + "CopyIndicator", "false"),
            new XElement(Cbc + "UUID", DeterministikUuid(s)),
            new XElement(Cbc + "IssueDate", t.ToString("yyyy-MM-dd")),
            new XElement(Cbc + "IssueTime", t.ToString("HH:mm:ss")),
            new XElement(Cbc + "DespatchAdviceTypeCode", "SEVK"),
            new XElement(Cbc + "Note", $"Sevkiyat {s.SevkiyatNo} · {Firma.DemoNotu}"),
            new XElement(Cbc + "LineCountNumeric", kalemler.Count),
            new XElement(Cac + "DespatchSupplierParty", Taraf(Firma.VergiNo, Firma.Ad, Firma.Adres, "Bursa")),
            new XElement(Cac + "DeliveryCustomerParty", Taraf(s.Cari.VergiNo ?? "11111111111", s.Cari.Unvan,
                (s.Cari as Entities.Cariler.Musteri)?.TeslimatAdresi ?? s.Cari.Adres ?? s.VarisNoktasi, s.Cari.Sehir ?? s.VarisNoktasi)),
            new XElement(Cac + "Shipment",
                new XElement(Cbc + "ID", s.SevkiyatNo),
                new XElement(Cbc + "GrossWeightMeasure", new XAttribute("unitCode", "KGM"), kalemler.Sum(k => k.BeklenenMiktar).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)),
                new XElement(Cac + "Delivery",
                    new XElement(Cac + "Despatch", new XElement(Cbc + "ActualDespatchDate", s.PlanlananCikis.ToLocalTime().ToString("yyyy-MM-dd")),
                        new XElement(Cbc + "ActualDespatchTime", s.PlanlananCikis.ToLocalTime().ToString("HH:mm:ss")))),
                new XElement(Cac + "TransportHandlingUnit",
                    new XElement(Cac + "TransportEquipment", new XElement(Cbc + "ID", new XAttribute("schemeID", "DORSEPLAKA"), s.TasimaAraci?.Tanim ?? ""))),
                s.TasimaAraci is Tir tir
                    ? new XElement(Cac + "ShipmentStage",
                        new XElement(Cac + "TransportMeans", new XElement(Cac + "RoadTransport", new XElement(Cbc + "LicensePlateID", new XAttribute("schemeID", "PLAKA"), tir.Plaka))),
                        new XElement(Cac + "DriverPerson", new XElement(Cbc + "FirstName", tir.SoforAdi ?? "Belirtilmedi"), new XElement(Cbc + "FamilyName", "-"),
                            new XElement(Cbc + "NationalityID", "TR")))
                    : null),
            kalemler.Select((k, i) => new XElement(Cac + "DespatchLine",
                new XElement(Cbc + "ID", i + 1),
                new XElement(Cbc + "DeliveredQuantity", new XAttribute("unitCode", "KGM"), k.BeklenenMiktar.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)),
                new XElement(Cac + "OrderLineReference", new XElement(Cbc + "LineID", i + 1)),
                new XElement(Cac + "Item",
                    new XElement(Cbc + "Name", k.Urun?.Ad ?? $"Ürün {k.UrunId}"),
                    k.Urun is IplikUrunu ip ? new XElement(Cbc + "Description", ip.Ozet) : null,
                    new XElement(Cac + "SellersItemIdentification", new XElement(Cbc + "ID", k.Urun?.Sku ?? "")),
                    string.IsNullOrEmpty(k.LotNo) ? null
                        : new XElement(Cac + "ItemInstance", new XElement(Cac + "LotIdentification", new XElement(Cbc + "LotNumberID", k.LotNo)))))));
        return Sonuc<XDocument>.Tamam(new XDocument(new XDeclaration("1.0", "UTF-8", null), belge),
            $"e-İrsaliye {BelgeNo(s, t)} üretildi ({kalemler.Count} satır). GİB'e gönderim entegratör üzerinden yapılır.");
    }

    private static XElement Taraf(string vergiNo, string unvan, string adres, string sehir) =>
        new(Cac + "Party",
            new XElement(Cac + "PartyIdentification", new XElement(Cbc + "ID", new XAttribute("schemeID", vergiNo.Length == 11 ? "TCKN" : "VKN"), vergiNo)),
            new XElement(Cac + "PartyName", new XElement(Cbc + "Name", unvan)),
            new XElement(Cac + "PostalAddress",
                new XElement(Cbc + "StreetName", adres),
                new XElement(Cbc + "CitySubdivisionName", sehir),
                new XElement(Cbc + "CityName", sehir),
                new XElement(Cac + "Country", new XElement(Cbc + "Name", "Türkiye"))));

    /// <summary>Aynı sevkiyat için her üretimde aynı UUID (belge yeniden basılınca kimliği değişmesin).</summary>
    private static string DeterministikUuid(Sevkiyat s)
    {
        var b = System.Security.Cryptography.MD5.HashData(System.Text.Encoding.UTF8.GetBytes("depostoktakip-irsaliye-" + s.SevkiyatNo));
        b[6] = (byte)((b[6] & 0x0F) | 0x30); b[8] = (byte)((b[8] & 0x3F) | 0x80);
        return new Guid(b).ToString().ToUpperInvariant();
    }
}
