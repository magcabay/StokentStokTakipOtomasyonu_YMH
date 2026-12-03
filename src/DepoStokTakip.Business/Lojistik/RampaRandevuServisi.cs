using DepoStokTakip.Business.Ortak;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Lojistik;
using DepoStokTakip.Entities.Lokasyon;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Lojistik;

/// <summary>Rampa randevusu kuralları: çakışma yok, yön uyumu, frigo/reefer araç sadece soğuk rampaya.</summary>
public class RampaRandevuServisi(DepoDbContext db)
{
    public async Task<Sonuc<RampaRandevusu>> OlusturAsync(int rampaId, int sevkiyatId, DateTime baslangic, DateTime bitis,
        CancellationToken ct = default)
    {
        if (bitis <= baslangic) return Sonuc<RampaRandevusu>.Hata("Bitiş saati başlangıçtan sonra olmalı.");

        var rampa = await db.Rampalar.FirstOrDefaultAsync(r => r.Id == rampaId && r.AktifMi, ct);
        if (rampa is null) return Sonuc<RampaRandevusu>.Hata("Rampa bulunamadı.");

        var sevkiyat = await db.Sevkiyatlar.Include(s => s.TasimaAraci).FirstOrDefaultAsync(s => s.Id == sevkiyatId, ct);
        if (sevkiyat is null) return Sonuc<RampaRandevusu>.Hata("Sevkiyat bulunamadı.");

        var yonUyumlu = rampa.Yon == RampaYonu.HerIkisi
                        || (rampa.Yon == RampaYonu.Gelen && sevkiyat.Yon == SevkiyatYonu.Gelen)
                        || (rampa.Yon == RampaYonu.Giden && sevkiyat.Yon == SevkiyatYonu.Giden);
        if (!yonUyumlu) return Sonuc<RampaRandevusu>.Hata($"{rampa.Kod} sadece {rampa.Yon.ToString().ToLower()} araçlar için.");

        if (SogukAracMi(sevkiyat.TasimaAraci) && !rampa.SogukRampa)
            return Sonuc<RampaRandevusu>.Hata("Soğuk zincir aracı sadece soğuk rampaya yanaşabilir.");

        var bas = baslangic.ToUniversalTime();
        var bit = bitis.ToUniversalTime();
        var cakisan = await db.RampaRandevulari
            .Where(r => r.RampaId == rampaId && r.AktifMi && r.Baslangic < bit && bas < r.Bitis)
            .Include(r => r.Sevkiyat)
            .FirstOrDefaultAsync(ct);
        if (cakisan is not null)
            return Sonuc<RampaRandevusu>.Hata($"{rampa.Kod} bu saatte dolu ({cakisan.Sevkiyat?.SevkiyatNo}).");

        var randevu = new RampaRandevusu { RampaId = rampaId, SevkiyatId = sevkiyatId, Baslangic = bas, Bitis = bit };
        db.RampaRandevulari.Add(randevu);
        await db.SaveChangesAsync(ct);
        return Sonuc<RampaRandevusu>.Tamam(randevu, $"{rampa.Kod} için randevu oluşturuldu.");
    }

    private static bool SogukAracMi(TasimaAraci? arac) => arac switch
    {
        Tir t => t.DorseTipi == DorseTipi.Frigo,
        Gemi g => g.KonteynerTipi == KonteynerTipi.Reefer,
        _ => false
    };
}
