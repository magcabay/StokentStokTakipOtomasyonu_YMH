using System.Globalization;
using DepoStokTakip.Business.Ortak;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Urunler;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Kartlar;

public sealed record IceAktarmaRaporu(int Eklenen, int Guncellenen, IReadOnlyList<string> Hatalar)
{
    public string Ozet => $"{Eklenen} yeni, {Guncellenen} güncellenen iplik" + (Hatalar.Count > 0 ? $", {Hatalar.Count} satır hatalı" : "") + ".";
}

/// <summary>
/// Excel'den "CSV (noktalı virgülle ayrılmış)" olarak kaydedilen iplik listesini içe aktarır.
/// Kod (SKU) varsa kart güncellenir, yoksa eklenir; her satır KartServisi kurallarından geçer.
/// </summary>
public class IplikIceAktarici(DepoDbContext db)
{
    public static readonly string[] Basliklar =
        ["Kod", "Elyaf grubu", "Numara sistemi", "Numara", "Harman", "Eğirme", "Renk", "Bobin kg", "Kolideki bobin", "Asgari stok", "Azami stok", "Birim fiyat"];

    public static string Sablon =>
        string.Join(";", Basliklar) + "\r\n" + "PA-3001-P;Pamuk;Ne;30/1;%100 Pamuk;Ring penye;Ham;1,89;12;1500;8000;4,25\r\n";

    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public async Task<Sonuc<IceAktarmaRaporu>> IceAktarAsync(TextReader okuyucu, CancellationToken ct = default)
    {
        var baslik = await okuyucu.ReadLineAsync(ct);
        if (string.IsNullOrWhiteSpace(baslik)) return Sonuc<IceAktarmaRaporu>.Hata("Dosya boş.");
        var ayrac = baslik.Contains(';') ? ';' : ',';
        var sutun = baslik.TrimStart('﻿').Split(ayrac).Select((b, i) => (b: b.Trim(), i))
            .ToDictionary(x => x.b, x => x.i, StringComparer.OrdinalIgnoreCase);
        var eksik = Basliklar.Take(6).Where(b => !sutun.ContainsKey(b)).ToList();
        if (eksik.Count > 0) return Sonuc<IceAktarmaRaporu>.Hata("Eksik sütun: " + string.Join(", ", eksik) + ". Şablonu kullanın.");

        var gruplar = await db.Kategoriler.AsNoTracking().ToDictionaryAsync(k => k.Ad, k => k.Id, StringComparer.OrdinalIgnoreCase, ct);
        var kartlar = new KartServisi(db);
        int eklenen = 0, guncellenen = 0, satirNo = 1;
        var hatalar = new List<string>();
        while (await okuyucu.ReadLineAsync(ct) is { } satir)
        {
            satirNo++;
            if (string.IsNullOrWhiteSpace(satir)) continue;
            var h = satir.Split(ayrac);
            string Al(string ad) => sutun.TryGetValue(ad, out var i) && i < h.Length ? h[i].Trim().Trim('"') : "";
            decimal Sayi(string ad, decimal varsayilan) =>
                decimal.TryParse(Al(ad), NumberStyles.Number, Tr, out var d) ? d : varsayilan;

            var kod = Al("Kod").ToUpperInvariant();
            if (kod.Length == 0) { hatalar.Add($"Satır {satirNo}: kod boş."); continue; }
            if (!gruplar.TryGetValue(Al("Elyaf grubu"), out var grupId)) { hatalar.Add($"Satır {satirNo}: '{Al("Elyaf grubu")}' elyaf grubu yok."); continue; }
            if (!Enum.TryParse<NumaraSistemi>(Al("Numara sistemi"), true, out var sistem)) { hatalar.Add($"Satır {satirNo}: numara sistemi Ne/Nm/Denye/Dtex olmalı."); continue; }
            var egirmeMetni = Al("Eğirme");
            var egirme = Enum.GetValues<EgirmeTipi>().Cast<EgirmeTipi?>()
                .FirstOrDefault(e => string.Equals(new IplikUrunu { EgirmeTipi = e!.Value }.EgirmeAdi, egirmeMetni, StringComparison.OrdinalIgnoreCase)
                                     || string.Equals(e.ToString(), egirmeMetni, StringComparison.OrdinalIgnoreCase));
            if (egirme is null) { hatalar.Add($"Satır {satirNo}: '{egirmeMetni}' eğirme tipi tanınmadı."); continue; }

            var mevcut = await db.Urunler.OfType<IplikUrunu>().FirstOrDefaultAsync(u => u.Sku == kod, ct);
            var u = mevcut ?? new IplikUrunu { Sku = kod };
            u.KategoriId = grupId; u.NumaraSistemi = sistem; u.Numara = Al("Numara"); u.Harman = Al("Harman"); u.EgirmeTipi = egirme.Value;
            u.Renk = Al("Renk") is { Length: > 0 } r ? r : "Ham";
            u.BobinKg = Sayi("Bobin kg", u.BobinKg); u.KolidekiBobin = (int)Sayi("Kolideki bobin", u.KolidekiBobin);
            u.MinStok = Sayi("Asgari stok", u.MinStok); u.MaxStok = Sayi("Azami stok", u.MaxStok); u.BirimFiyat = Sayi("Birim fiyat", u.BirimFiyat);

            var sonuc = await kartlar.IplikKaydetAsync(u, ct);
            if (!sonuc.Basarili)
            {
                hatalar.Add($"Satır {satirNo} ({kod}): {sonuc.Mesaj}");
                if (mevcut is null) db.ChangeTracker.Clear(); else await db.Entry(mevcut).ReloadAsync(ct);
                continue;
            }
            if (mevcut is null) eklenen++; else guncellenen++;
        }
        var rapor = new IceAktarmaRaporu(eklenen, guncellenen, hatalar);
        return Sonuc<IceAktarmaRaporu>.Tamam(rapor, rapor.Ozet);
    }
}
