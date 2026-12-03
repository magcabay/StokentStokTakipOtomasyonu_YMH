using System.Linq.Expressions;
using DepoStokTakip.Entities.Ortak;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.DataAccess.Repositories;

/// <summary>Generic depo (Repository) arayüzü: her varlık için ortak CRUD işlemleri.</summary>
public interface IRepository<T> where T : BaseEntity
{
    IQueryable<T> Sorgu(bool sadeceAktifler = true);
    Task<T?> GetirAsync(int id, CancellationToken ct = default);
    Task<List<T>> ListeleAsync(Expression<Func<T, bool>>? filtre = null, CancellationToken ct = default);
    Task<bool> VarMiAsync(Expression<Func<T, bool>> filtre, CancellationToken ct = default);
    Task EkleAsync(T varlik, CancellationToken ct = default);
    void Guncelle(T varlik);
    void PasifeAl(T varlik);
}

public class Repository<T>(DepoDbContext db) : IRepository<T> where T : BaseEntity
{
    protected readonly DepoDbContext Db = db;
    protected DbSet<T> Set => Db.Set<T>();

    public IQueryable<T> Sorgu(bool sadeceAktifler = true) =>
        sadeceAktifler ? Set.Where(x => x.AktifMi) : Set;

    public Task<T?> GetirAsync(int id, CancellationToken ct = default) =>
        Set.FirstOrDefaultAsync(x => x.Id == id, ct);

    public Task<List<T>> ListeleAsync(Expression<Func<T, bool>>? filtre = null, CancellationToken ct = default) =>
        (filtre is null ? Sorgu() : Sorgu().Where(filtre)).ToListAsync(ct);

    public Task<bool> VarMiAsync(Expression<Func<T, bool>> filtre, CancellationToken ct = default) =>
        Set.AnyAsync(filtre, ct);

    public async Task EkleAsync(T varlik, CancellationToken ct = default) => await Set.AddAsync(varlik, ct);

    public void Guncelle(T varlik)
    {
        varlik.GuncellemeTarihi = DateTime.UtcNow;
        Set.Update(varlik);
    }

    public void PasifeAl(T varlik)
    {
        varlik.PasifeAl();
        Guncelle(varlik);
    }
}
