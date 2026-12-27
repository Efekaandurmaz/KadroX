using KadroX.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace KadroX.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Grup> Gruplar => Set<Grup>();
    public DbSet<GrupUyesi> GrupUyeleri => Set<GrupUyesi>();
    public DbSet<Mac> Maclar => Set<Mac>();
    public DbSet<MacKatilim> MacKatilimlari => Set<MacKatilim>();
    public DbSet<ZamanAnketi> ZamanAnketleri => Set<ZamanAnketi>();
    public DbSet<AnketSecenegi> AnketSecenekleri => Set<AnketSecenegi>();
    public DbSet<AnketOyu> AnketOylari => Set<AnketOyu>();
    public DbSet<OyuncuPuani> OyuncuPuanlari => Set<OyuncuPuani>();
    public DbSet<UygulamaAyari> UygulamaAyarlari => Set<UygulamaAyari>();
    public DbSet<PushAbonelik> PushAbonelikleri => Set<PushAbonelik>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<OyuncuPuani>()
            .HasOne(p => p.OyVerenUye)
            .WithMany()
            .HasForeignKey(p => p.OyVerenUyeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<OyuncuPuani>()
            .HasOne(p => p.HedefUye)
            .WithMany()
            .HasForeignKey(p => p.HedefUyeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<MacKatilim>()
            .HasOne(k => k.GrupUyesi)
            .WithMany()
            .HasForeignKey(k => k.GrupUyesiId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<AnketOyu>()
            .HasOne(o => o.GrupUyesi)
            .WithMany()
            .HasForeignKey(o => o.GrupUyesiId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<PushAbonelik>()
            .HasIndex(p => p.KullaniciId);
    }
}
