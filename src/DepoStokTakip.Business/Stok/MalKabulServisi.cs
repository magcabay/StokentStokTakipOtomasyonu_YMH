using DepoStokTakip.Business.Ortak;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Stok;
using DepoStokTakip.Entities.Urunler;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Stok;

public record YerlestirilenParti(string GozKodu, decimal Miktar, string HareketNo);

/// <summary>
/// Mal kabul: gelen miktarı yerleştirme stratejisinin önerdiği gözlere, sığdığı kadar bölerek yerleştirir.
/// Her parça ayrı bir giriş hareketi olur.
/// </summary>
public class MalKabulServisi(DepoDbContext db, StokHareketServisi stok, IYerlestirmeStratejisi strateji)
{
    public async Task<Sonuc<List<YerlestirilenParti>>> KabulEtAsync(Urun urun, decimal miktar, int? kullaniciId,
        string lotNo = "", DateOnly? skt = null, int? tedarikciId = null, int? sevkiyatId = null, string? aciklama = null,
        CancellationToken ct = default)
    {
        if (miktar <= 0) return Sonuc<List<YerlestirilenParti>>.Hata("Miktar sıfırdan büyük olmalı.");

        var partiler = new List<YerlestirilenParti>();
        var kalan = miktar;
        while (kalan > 0)
        {
            // Önce tamamını sığdıracak göz aranır; yoksa boş bir gözün alabileceği kadar parça denenir.
            var goz = await strateji.OnerAsync(urun, kalan, ct);
            var parca = kalan;
            if (goz is null && urun.HacimDm3 > 0)
            {
                var bosGozKapasitesi = await db.Gozler.MaxAsync(g => (decimal?)g.KapasiteDm3, ct) ?? 0;
                parca = Math.Floor(bosGozKapasitesi / urun.HacimDm3);
                if (parca <= 0) break;
                parca = Math.Min(parca, kalan);
                goz = await strateji.OnerAsync(urun, parca, ct);
            }
            if (goz is null) break;

            var sonuc = await stok.UygulaAsync(new GirisHareketi
            {
                UrunId = urun.Id, Miktar = parca, HedefGozId = goz.Id, KullaniciId = kullaniciId,
                LotNo = lotNo, Skt = skt, TedarikciId = tedarikciId, SevkiyatId = sevkiyatId, Aciklama = aciklama
            }, ct);
            if (!sonuc.Basarili) return Sonuc<List<YerlestirilenParti>>.Hata(sonuc.Mesaj);

            partiler.Add(new YerlestirilenParti(goz.Kod, parca, sonuc.Veri!.HareketNo));
            kalan -= parca;
        }

        if (kalan > 0)
            return partiler.Count == 0
                ? Sonuc<List<YerlestirilenParti>>.Hata("Uygun boş göz bulunamadı.")
                : Sonuc<List<YerlestirilenParti>>.Tamam(partiler,
                    $"{miktar - kalan} yerleştirildi, {kalan} için yer bulunamadı (mal kabul alanında bekletin).");

        return Sonuc<List<YerlestirilenParti>>.Tamam(partiler, $"{miktar} {urun.Birim} {partiler.Count} göze yerleştirildi.");
    }
}
