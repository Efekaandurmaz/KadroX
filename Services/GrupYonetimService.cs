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

    public async Task<(bool Basarili, string Mesaj, int? GrupId)> GrupOlusturAsync(ApplicationUser user, string grupAdi)
    {
        var temizAd = (grupAdi ?? "").Trim();
        if (string.IsNullOrWhiteSpace(temizAd))
            return (false, "Lütfen bir takım adı yaz.", null);

        var oncekiProfil = await _db.GrupUyeleri
            .Where(u => u.KullaniciId == user.Id)
            .OrderByDescending(u => u.Id)
            .FirstOrDefaultAsync();

        var kod = Guid.NewGuid().ToString("N")[..8].ToUpper();
        var grup = new Grup
        {
            Ad = temizAd,
            DavetKodu = $"{kod[..4]}-{kod[4..]}"
        };
        _db.Gruplar.Add(grup);
        await _db.SaveChangesAsync();

        _db.GrupUyeleri.Add(new GrupUyesi
        {
            GrupId = grup.Id,
            KullaniciId = user.Id,
            GorunenAd = !string.IsNullOrWhiteSpace(user.AdSoyad)
                ? user.AdSoyad
                : (user.UserName ?? "Kaptan"),
            Rol = "Kurucu",
            BirinciMevki = oncekiProfil?.BirinciMevki ?? "Orta Saha",
            KalecideOynayabilir = oncekiProfil?.KalecideOynayabilir ?? false
        });
        await _db.SaveChangesAsync();

        return (true, $"'{grup.Ad}' takımı kuruldu!", grup.Id);
    }

    public async Task<(bool Basarili, string Mesaj, int? GrupId)> GrubaKatilAsync(ApplicationUser user, string davetKodu)
    {
        var kod = (davetKodu ?? "").Trim().ToUpper();
        if (string.IsNullOrWhiteSpace(kod))
            return (false, "Lütfen davet kodunu gir.", null);

        var grup = await _db.Gruplar.FirstOrDefaultAsync(g => g.DavetKodu.ToUpper() == kod);
        if (grup == null)
            return (false, "Bu davet koduna ait takım bulunamadı.", null);

        var zatenUye = await _db.GrupUyeleri
            .AnyAsync(u => u.GrupId == grup.Id && u.KullaniciId == user.Id);
        if (zatenUye)
            return (false, $"Zaten '{grup.Ad}' takımının üyesisin!", grup.Id);

        var oncekiProfil = await _db.GrupUyeleri
            .Where(u => u.KullaniciId == user.Id)
            .OrderByDescending(u => u.Id)
            .FirstOrDefaultAsync();

        _db.GrupUyeleri.Add(new GrupUyesi
        {
            GrupId = grup.Id,
            KullaniciId = user.Id,
            GorunenAd = !string.IsNullOrWhiteSpace(user.AdSoyad)
                ? user.AdSoyad
                : (user.UserName ?? "Oyuncu"),
            Rol = "Oyuncu",
            BirinciMevki = oncekiProfil?.BirinciMevki ?? "Orta Saha",
            KalecideOynayabilir = oncekiProfil?.KalecideOynayabilir ?? false
        });
        await _db.SaveChangesAsync();

        return (true, $"'{grup.Ad}' takımına katıldın!", grup.Id);
    }

    public async Task<(bool Basarili, string Mesaj)> GruptanAyrilAsync(string kullaniciId, int grupId)
    {
        var uyelik = await _db.GrupUyeleri
            .Include(u => u.Grup)
            .FirstOrDefaultAsync(u => u.KullaniciId == kullaniciId && u.GrupId == grupId);

        if (uyelik == null)
            return (false, "Bu takımda üyeliğin bulunamadı.");

        var grupAd = uyelik.Grup?.Ad ?? "Takım";
        var digerUyeler = await _db.GrupUyeleri
            .Where(u => u.GrupId == grupId && u.Id != uyelik.Id)
            .OrderBy(u => u.Rol == "Kaptan" ? 0 : 1)
            .ThenBy(u => u.Id)
            .ToListAsync();

        if (!digerUyeler.Any())
        {
            var macIdler = await _db.Maclar.Where(m => m.GrupId == grupId).Select(m => m.Id).ToListAsync();
            var anketIdler = await _db.ZamanAnketleri.Where(a => a.GrupId == grupId).Select(a => a.Id).ToListAsync();
            var secenekIdler = await _db.AnketSecenekleri.Where(s => anketIdler.Contains(s.ZamanAnketiId)).Select(s => s.Id).ToListAsync();

            var puanlar = await _db.OyuncuPuanlari
                .Where(p => macIdler.Contains(p.MacId) || p.OyVerenUyeId == uyelik.Id || p.HedefUyeId == uyelik.Id)
                .ToListAsync();
            _db.OyuncuPuanlari.RemoveRange(puanlar);

            var katilimlar = await _db.MacKatilimlari
                .Where(k => macIdler.Contains(k.MacId) || k.GrupUyesiId == uyelik.Id)
                .ToListAsync();
            _db.MacKatilimlari.RemoveRange(katilimlar);

            var oylar = await _db.AnketOylari
                .Where(o => secenekIdler.Contains(o.AnketSecenegiId) || o.GrupUyesiId == uyelik.Id)
                .ToListAsync();
            _db.AnketOylari.RemoveRange(oylar);

            var secenekler = await _db.AnketSecenekleri.Where(s => anketIdler.Contains(s.ZamanAnketiId)).ToListAsync();
            _db.AnketSecenekleri.RemoveRange(secenekler);

            var anketler = await _db.ZamanAnketleri.Where(a => a.GrupId == grupId).ToListAsync();
            _db.ZamanAnketleri.RemoveRange(anketler);

            var maclar = await _db.Maclar.Where(m => m.GrupId == grupId).ToListAsync();
            _db.Maclar.RemoveRange(maclar);

            await _db.SaveChangesAsync();

            _db.GrupUyeleri.Remove(uyelik);
            await _db.SaveChangesAsync();

            if (uyelik.Grup != null)
            {
                _db.Gruplar.Remove(uyelik.Grup);
                await _db.SaveChangesAsync();
            }

            return (true, $"'{grupAd}' takımından ayrıldın ve boş kalan takım silindi.");
        }

        string? yeniKurucuAd = null;
        if (uyelik.Rol == "Kurucu")
        {
            digerUyeler[0].Rol = "Kurucu";
            yeniKurucuAd = digerUyeler[0].GorunenAd;
        }

        var uyePuanlar = await _db.OyuncuPuanlari
            .Where(p => p.OyVerenUyeId == uyelik.Id || p.HedefUyeId == uyelik.Id)
            .ToListAsync();
        _db.OyuncuPuanlari.RemoveRange(uyePuanlar);

        var uyeKatilimlar = await _db.MacKatilimlari
            .Where(k => k.GrupUyesiId == uyelik.Id)
            .ToListAsync();
        _db.MacKatilimlari.RemoveRange(uyeKatilimlar);

        var uyeOylar = await _db.AnketOylari
            .Where(o => o.GrupUyesiId == uyelik.Id)
            .ToListAsync();
        _db.AnketOylari.RemoveRange(uyeOylar);

        await _db.SaveChangesAsync();

        _db.GrupUyeleri.Remove(uyelik);
        await _db.SaveChangesAsync();

        var mesaj = yeniKurucuAd != null
            ? $"'{grupAd}' takımından ayrıldın. Yeni kurucu: {yeniKurucuAd}."
            : $"'{grupAd}' takımından ayrıldın.";

        return (true, mesaj);
    }

    public async Task<(bool Basarili, string Mesaj)> GrubuTamamenSilAsync(int islemYapanUyeId, int grupId)
    {
        var islemYapan = await _db.GrupUyeleri.FirstOrDefaultAsync(u => u.Id == islemYapanUyeId && u.GrupId == grupId);
        if (islemYapan == null || islemYapan.Rol != "Kurucu")
            return (false, "Takımı kalıcı olarak yalnızca kurucu silebilir.");

        var grup = await _db.Gruplar.FindAsync(grupId);
        if (grup == null)
            return (false, "Takım bulunamadı.");

        var grupAd = grup.Ad;
        var uyeIdler = await _db.GrupUyeleri.Where(u => u.GrupId == grupId).Select(u => u.Id).ToListAsync();
        var macIdler = await _db.Maclar.Where(m => m.GrupId == grupId).Select(m => m.Id).ToListAsync();
        var anketIdler = await _db.ZamanAnketleri.Where(a => a.GrupId == grupId).Select(a => a.Id).ToListAsync();
        var secenekIdler = await _db.AnketSecenekleri.Where(s => anketIdler.Contains(s.ZamanAnketiId)).Select(s => s.Id).ToListAsync();

        var puanlar = await _db.OyuncuPuanlari
            .Where(p => macIdler.Contains(p.MacId) || uyeIdler.Contains(p.OyVerenUyeId) || uyeIdler.Contains(p.HedefUyeId))
            .ToListAsync();
        _db.OyuncuPuanlari.RemoveRange(puanlar);

        var katilimlar = await _db.MacKatilimlari
            .Where(k => macIdler.Contains(k.MacId) || (k.GrupUyesiId != null && uyeIdler.Contains(k.GrupUyesiId.Value)))
            .ToListAsync();
        _db.MacKatilimlari.RemoveRange(katilimlar);

        var oylar = await _db.AnketOylari
            .Where(o => secenekIdler.Contains(o.AnketSecenegiId) || uyeIdler.Contains(o.GrupUyesiId))
            .ToListAsync();
        _db.AnketOylari.RemoveRange(oylar);

        var secenekler = await _db.AnketSecenekleri.Where(s => anketIdler.Contains(s.ZamanAnketiId)).ToListAsync();
        _db.AnketSecenekleri.RemoveRange(secenekler);

        var anketler = await _db.ZamanAnketleri.Where(a => a.GrupId == grupId).ToListAsync();
        _db.ZamanAnketleri.RemoveRange(anketler);

        var maclar = await _db.Maclar.Where(m => m.GrupId == grupId).ToListAsync();
        _db.Maclar.RemoveRange(maclar);

        await _db.SaveChangesAsync();

        var uyeler = await _db.GrupUyeleri.Where(u => u.GrupId == grupId).ToListAsync();
        _db.GrupUyeleri.RemoveRange(uyeler);
        await _db.SaveChangesAsync();

        _db.Gruplar.Remove(grup);
        await _db.SaveChangesAsync();

        return (true, $"'{grupAd}' takımı ve tüm kayıtları kalıcı olarak silindi.");
    }
}
