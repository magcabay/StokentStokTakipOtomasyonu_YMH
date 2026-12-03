namespace DepoStokTakip.Business.Lojistik;

/// <summary>İki koordinat arasındaki kuş uçuşu mesafe (haversine).</summary>
public static class Mesafe
{
    public static double Km(double enlem1, double boylam1, double enlem2, double boylam2)
    {
        static double R(double derece) => derece * Math.PI / 180;
        var a = Math.Pow(Math.Sin(R(enlem2 - enlem1) / 2), 2) + Math.Cos(R(enlem1)) * Math.Cos(R(enlem2)) * Math.Pow(Math.Sin(R(boylam2 - boylam1) / 2), 2);
        return 12742 * Math.Asin(Math.Sqrt(a));
    }
}