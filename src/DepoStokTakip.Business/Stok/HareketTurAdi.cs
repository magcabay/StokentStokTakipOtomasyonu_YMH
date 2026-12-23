using DepoStokTakip.Entities.Stok;

namespace DepoStokTakip.Business.Stok;

/// <summary>Hareket türlerinin ekranda ve raporlarda görünen adı.</summary>
public static class HareketTurAdi
{
    public static string Bul(HareketTuru tur) => tur switch
    {
        HareketTuru.Giris => "Mal kabul", HareketTuru.Cikis => "Sevk", HareketTuru.Transfer => "Göz değişimi",
        HareketTuru.SayimDuzeltme => "Sayım düzeltme", HareketTuru.Fire => "Fire", HareketTuru.Iade => "Müşteri iadesi",
        HareketTuru.TedarikciIade => "Tedarikçiye iade", HareketTuru.DepoSevk => "Depoya sevk", HareketTuru.DepoKabul => "Depodan kabul",
        _ => tur.ToString()
    };
}
