using Microsoft.ML;
using Microsoft.ML.Transforms.TimeSeries;

namespace DepoStokTakip.Business.Tahmin;

/// <summary>
/// ML.NET tekil spektrum analizi (SSA): geçmiş seriden eğilim ve haftalık döngüyü öğrenir, önümüzdeki haftayı tahmin eder.
/// Uygulama içinde, internetsiz çalışan makine öğrenmesi modeli; diğer modellerle aynı arayüzü uygular (Strategy).
/// </summary>
public class MlNetSsaModeli : ITahminModeli
{
    private const int Ufuk = 7;
    private static readonly MLContext Ml = new(seed: 1);

    public string Ad => "ML.NET SSA (makine öğrenmesi)";
    public int GecmisGun => 182;

    /// <summary>Son tahminin %95 güven aralığı (alt, üst; günlük ortalama).</summary>
    public (decimal Alt, decimal Ust) SonGuvenAraligi { get; private set; }

    private sealed class Nokta { public float Deger { get; set; } }
    private sealed class Tahmin
    {
        public float[] Deger { get; set; } = [];
        public float[] Alt { get; set; } = [];
        public float[] Ust { get; set; } = [];
    }

    public decimal GunlukTuketim(IReadOnlyList<decimal> seri)
    {
        // Kısa seride model öğrenemez: ortalamaya düşülür
        if (seri.Count < 28) return seri.Count == 0 ? 0 : seri.Average();
        try { return Ogren(seri); }
        // Yerel matematik kütüphanesi yüklenemezse (ör. eksik kurulum) klasik modele düşülür
        catch (Exception e) when (e is DllNotFoundException or BadImageFormatException) { return new HoltWintersModeli().GunlukTuketim(seri); }
    }

    private decimal Ogren(IReadOnlyList<decimal> seri)
    {
        var veri = Ml.Data.LoadFromEnumerable(seri.Select(d => new Nokta { Deger = (float)d }));
        var boru = Ml.Forecasting.ForecastBySsa(
            outputColumnName: nameof(Tahmin.Deger), inputColumnName: nameof(Nokta.Deger),
            windowSize: 7, seriesLength: 28, trainSize: seri.Count, horizon: Ufuk,
            confidenceLevel: 0.95f,
            confidenceLowerBoundColumn: nameof(Tahmin.Alt), confidenceUpperBoundColumn: nameof(Tahmin.Ust));
        var model = boru.Fit(veri);
        var t = model.CreateTimeSeriesEngine<Nokta, Tahmin>(Ml).Predict();
        SonGuvenAraligi = ((decimal)Math.Max(0, t.Alt.Average()), (decimal)Math.Max(0, t.Ust.Average()));
        return (decimal)Math.Max(0, t.Deger.Average());
    }
}
