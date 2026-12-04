using DevExpress.Utils.Menu;
using DevExpress.XtraGrid.Views.Grid;

namespace DepoStokTakip.UI.Ortak;

/// <summary>Satıra sağ tıklayınca çıkan hızlı eylem.</summary>
public record SatirEylemi(string Baslik, Func<Task> Is, bool Ayrac = false, bool Etkin = true);

/// <summary>
/// Tablolarda satır içi hızlı eylemler: sağ tık menüsü ve Enter tuşu. Sağ tık önce o satırı seçer,
/// böylece eylem tıklanan satıra uygulanır. Hata olursa ekrana düşer, uygulama çökmez.
/// </summary>
public static class SatirEylemleri
{
    public static void Bagla(GridView v, Func<object, IEnumerable<SatirEylemi>> eylemler, Func<object, Task>? enter = null)
    {
        v.PopupMenuShowing += (_, e) =>
        {
            if (e.MenuType != DevExpress.XtraGrid.Views.Grid.GridMenuType.Row || !e.HitInfo.InRow) return;
            v.FocusedRowHandle = e.HitInfo.RowHandle;
            if (v.GetRow(e.HitInfo.RowHandle) is not { } satir) return;
            e.Menu.Items.Clear();
            foreach (var eylem in eylemler(satir))
            {
                var oge = new DXMenuItem(eylem.Baslik, async (_, _) => await CalistirAsync(v, eylem.Is))
                    { BeginGroup = eylem.Ayrac, Enabled = eylem.Etkin };
                e.Menu.Items.Add(oge);
            }
            e.Allow = e.Menu.Items.Count > 0;
        };
        if (enter is null) return;
        v.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter || v.GetFocusedRow() is not { } satir) return;
            e.Handled = true;
            await CalistirAsync(v, () => enter(satir));
        };
    }

    private static async Task CalistirAsync(GridView v, Func<Task> is_)
    {
        try { await is_(); }
        catch (Exception ex) { Arayuz.Hata(v.GridControl, ex.GetBaseException().Message); }
    }
}
