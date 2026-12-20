using KadroX.Data;
using KadroX.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace KadroX.Services;

public class GrupYonetimService
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public GrupYonetimService(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    public async Task<(bool Basarili, string Mesaj)> KaptanlikDegistirAsync(int islemYapanUyeId, int hedefUyeId)
    {
        var islemYapan = await _db.GrupUyeleri.FirstOrDefaultAsync(u => u.Id == islemYapanUyeId);
        var hedef = await _db.GrupUyeleri.FirstOrDefaultAsync(u => u.Id == hedefUyeId);

        if (islemYapan == null || hedef == null || islemYapan.GrupId != hedef.GrupId)
            return (false, "Üye bulunamadı.");

        if (islemYapan.Rol != "Kurucu")
            return (false, "Bu işlemi yalnızca grup kurucusu yapabilir.");

        if (hedef.Rol == "Kurucu" || hedef.Id == islemYapan.Id)
            return (false, "Kurucunun rolü değiştirilemez.");

        hedef.Rol = hedef.Rol == "Kaptan" ? "Oyuncu" : "Kaptan";
        await _db.SaveChangesAsync();

        var mesaj = hedef.Rol == "Kaptan"
            ? $"{hedef.GorunenAd} artık Kaptan!"
            : $"{hedef.GorunenAd} kaptanlıktan alındı.";

        return (true, mesaj);
    }

    public async Task<(bool Basarili, string Mesaj)> UyeyiGruptanCikarAsync(int islemYapanUyeId, int hedefUyeId)
    {
        var islemYapan = await _db.GrupUyeleri.FirstOrDefaultAsync(u => u.Id == islemYapanUyeId);
        var hedef = await _db.GrupUyeleri.FirstOrDefaultAsync(u => u.Id == hedefUyeId);

        if (islemYapan == null || hedef == null || islemYapan.GrupId != hedef.GrupId)
            return (false, "Üye bulunamadı.");

        if (islemYapan.Rol != "Kurucu")
            return (false, "Bu işlemi yalnızca grup kurucusu yapabilir.");

        if (hedef.Rol == "Kurucu" || hedef.Id == islemYapan.Id)
            return (false, "Kurucu gruptan çıkarılamaz.");

        // Delete dependent rows in strict FK Restrict-safe order
        var puanlar = await _db.OyuncuPuanlari
            .Where(p => p.OyVerenUyeId == hedef.Id || p.HedefUyeId == hedef.Id)
            .ToListAsync();
        _db.OyuncuPuanlari.RemoveRange(puanlar);

        var katilimlar = await _db.MacKatilimlari
            .Where(k => k.GrupUyesiId == hedef.Id)
            .ToListAsync();
        _db.MacKatilimlari.RemoveRange(katilimlar);

        var oylar = await _db.AnketOylari
            .Where(o => o.GrupUyesiId == hedef.Id)
            .ToListAsync();
        _db.AnketOylari.RemoveRange(oylar);

        await _db.SaveChangesAsync();

        var ad = hedef.GorunenAd;
        _db.GrupUyeleri.Remove(hedef);
        await _db.SaveChangesAsync();

        return (true, $"{ad} gruptan çıkarıldı.");
    }

    public async Task<(bool Basarili, string Mesaj, string? GeciciSifre)> GeciciSifreOlusturAsync(int islemYapanUyeId, int hedefUyeId)
    {
        var islemYapan = await _db.GrupUyeleri.FirstOrDefaultAsync(u => u.Id == islemYapanUyeId);
        var hedef = await _db.GrupUyeleri.FirstOrDefaultAsync(u => u.Id == hedefUyeId);

        if (islemYapan == null || hedef == null || islemYapan.GrupId != hedef.GrupId)
            return (false, "Üye bulunamadı.", null);

        if (islemYapan.Rol != "Kurucu")
            return (false, "Bu işlemi yalnızca grup kurucusu yapabilir.", null);

        if (hedef.Rol == "Kurucu" || hedef.Id == islemYapan.Id)
            return (false, "Bu üye için geçici şifre üretilemez.", null);

        var user = await _userManager.FindByIdAsync(hedef.KullaniciId);
        if (user == null)
            return (false, "Kullanıcı hesabı bulunamadı.", null);

        var geciciSifre = "KX" + Random.Shared.Next(1000, 9999);
        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        var sonuc = await _userManager.ResetPasswordAsync(user, token, geciciSifre);
        if (!sonuc.Succeeded)
        {
            var err = sonuc.Errors.FirstOrDefault()?.Description ?? "Şifre sıfırlanamadı.";
            return (false, err, null);
        }

        return (true, $"{hedef.GorunenAd} için geçici şifre oluşturuldu.", geciciSifre);
    }
}
