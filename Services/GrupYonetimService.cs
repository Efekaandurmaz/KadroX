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

    public static string MisafirAdiTemizle(string? ad)
    {
        var temiz = (ad ?? "").Trim();
        if (temiz.EndsWith("(+1)", StringComparison.OrdinalIgnoreCase))
            temiz = temiz[..^4].Trim();
        return temiz;
    }

    public async Task<List<MisafirOzet>> MisafirOzetleriniGetirAsync(int grupId)
    {
        var kayitlar = await _db.MacKatilimlari
            .AsNoTracking()
            .Include(k => k.Mac)
            .Where(k => k.Mac != null && k.Mac.GrupId == grupId && k.GrupUyesiId == null && k.MisafirAdi != null)
            .OrderByDescending(k => k.Id)
            .ToListAsync();

        return kayitlar
            .GroupBy(k => MisafirAdiTemizle(k.MisafirAdi).ToLowerInvariant())
            .Where(g => !string.IsNullOrWhiteSpace(g.Key))
            .Select(g => new MisafirOzet
            {
                TemizAd = MisafirAdiTemizle(g.First().MisafirAdi),
                Mevki = g.Select(x => x.MisafirMevki).FirstOrDefault(m => !string.IsNullOrWhiteSpace(m)),
                MacSayisi = g.Select(x => x.MacId).Distinct().Count(),
                ToplamGol = g.Sum(x => x.Gol)
            })
            .OrderByDescending(x => x.MacSayisi)
            .ThenBy(x => x.TemizAd)
            .ToList();
    }

    public async Task<(bool Basarili, string Mesaj)> MisafiriUyeyeAktarAsync(int islemYapanUyeId, int grupId, string misafirAdi, int hedefUyeId)
    {
        var islemYapan = await _db.GrupUyeleri.FirstOrDefaultAsync(u => u.Id == islemYapanUyeId && u.GrupId == grupId);
        if (islemYapan == null || (islemYapan.Rol != "Kurucu" && islemYapan.Rol != "Kaptan"))
            return (false, "Bu işlemi yalnızca kurucu veya kaptan yapabilir.");

        var hedefUye = await _db.GrupUyeleri.FirstOrDefaultAsync(u => u.Id == hedefUyeId && u.GrupId == grupId);
        if (hedefUye == null)
            return (false, "Hedef takım üyesi bulunamadı.");

        var temizAd = MisafirAdiTemizle(misafirAdi);
        if (string.IsNullOrWhiteSpace(temizAd))
            return (false, "Geçerli bir misafir adı bulunamadı.");

        var hedefAnahtar = temizAd.ToLowerInvariant();
        var grupMisafirleri = await _db.MacKatilimlari
            .Include(k => k.Mac)
            .Where(k => k.Mac != null && k.Mac.GrupId == grupId && k.GrupUyesiId == null && k.MisafirAdi != null)
            .ToListAsync();

        var eslesenler = grupMisafirleri
            .Where(k => MisafirAdiTemizle(k.MisafirAdi).ToLowerInvariant() == hedefAnahtar)
            .OrderBy(k => k.Id)
            .ToList();

        if (!eslesenler.Any())
            return (false, "Bu misafire ait maç kaydı bulunamadı.");

        var macIdler = eslesenler.Select(k => k.MacId).Distinct().ToList();
        var hedefMevcutlar = await _db.MacKatilimlari
            .Where(k => macIdler.Contains(k.MacId) && k.GrupUyesiId == hedefUyeId)
            .ToDictionaryAsync(k => k.MacId);

        int aktarilanMac = 0;
        int aktarilanGol = 0;
        string? sonMevki = null;

        foreach (var kayit in eslesenler)
        {
            if (!string.IsNullOrWhiteSpace(kayit.MisafirMevki))
                sonMevki = kayit.MisafirMevki;

            aktarilanMac++;
            aktarilanGol += kayit.Gol;

            if (hedefMevcutlar.TryGetValue(kayit.MacId, out var mevcut))
            {
                mevcut.Gol += kayit.Gol;
                if (mevcut.Cevap != "Geliyor" && kayit.Cevap == "Geliyor")
                    mevcut.Cevap = "Geliyor";
                if (string.IsNullOrEmpty(mevcut.Takim) && !string.IsNullOrEmpty(kayit.Takim))
                    mevcut.Takim = kayit.Takim;
                _db.MacKatilimlari.Remove(kayit);
            }
            else
            {
                kayit.GrupUyesiId = hedefUyeId;
                kayit.MisafirAdi = null;
                kayit.MisafirMevki = null;
                hedefMevcutlar[kayit.MacId] = kayit;
            }
        }

        if (string.IsNullOrWhiteSpace(hedefUye.BirinciMevki) && !string.IsNullOrWhiteSpace(sonMevki))
        {
            hedefUye.BirinciMevki = sonMevki;
            if (sonMevki == "Kaleci")
                hedefUye.KalecideOynayabilir = true;
        }

        await _db.SaveChangesAsync();
        return (true, $"'{temizAd}' misafirinin {aktarilanMac} maçı ve {aktarilanGol} golü '{hedefUye.GorunenAd}' üyesine aktarıldı!");
    }

    public async Task<(bool Basarili, string Mesaj)> MisafiriYeniUyeYapAsync(int islemYapanUyeId, int grupId, string misafirAdi, string? mevki = null)
    {
        var islemYapan = await _db.GrupUyeleri.FirstOrDefaultAsync(u => u.Id == islemYapanUyeId && u.GrupId == grupId);
        if (islemYapan == null || (islemYapan.Rol != "Kurucu" && islemYapan.Rol != "Kaptan"))
            return (false, "Bu işlemi yalnızca kurucu veya kaptan yapabilir.");

        var temizAd = MisafirAdiTemizle(misafirAdi);
        if (string.IsNullOrWhiteSpace(temizAd))
            return (false, "Geçerli bir misafir adı bulunamadı.");

        string? secilenMevki = string.IsNullOrWhiteSpace(mevki) ? null : mevki.Trim();
        if (secilenMevki == null)
        {
            var anahtar = temizAd.ToLowerInvariant();
            var grupMisafirleri = await _db.MacKatilimlari
                .AsNoTracking()
                .Include(k => k.Mac)
                .Where(k => k.Mac != null && k.Mac.GrupId == grupId && k.GrupUyesiId == null && k.MisafirAdi != null)
                .OrderByDescending(k => k.Id)
                .ToListAsync();
            secilenMevki = grupMisafirleri
                .Where(k => MisafirAdiTemizle(k.MisafirAdi).ToLowerInvariant() == anahtar)
                .Select(k => k.MisafirMevki)
                .FirstOrDefault(m => !string.IsNullOrWhiteSpace(m));
        }

        var sahteEmail = $"uye_{Guid.NewGuid():N}@kadrox.local";
        var yeniKullanici = new ApplicationUser
        {
            UserName = sahteEmail,
            Email = sahteEmail,
            AdSoyad = temizAd,
            EmailConfirmed = true
        };

        var createResult = await _userManager.CreateAsync(yeniKullanici, $"Kx!{Guid.NewGuid():N}9");
        if (!createResult.Succeeded)
            return (false, "Üye hesabı oluşturulamadı.");

        var yeniUye = new GrupUyesi
        {
            GrupId = grupId,
            KullaniciId = yeniKullanici.Id,
            GorunenAd = temizAd,
            Rol = "Oyuncu",
            BirinciMevki = string.IsNullOrWhiteSpace(secilenMevki) ? "Orta Saha" : secilenMevki,
            KalecideOynayabilir = secilenMevki == "Kaleci"
        };

        _db.GrupUyeleri.Add(yeniUye);
        await _db.SaveChangesAsync();

        var aktarim = await MisafiriUyeyeAktarAsync(islemYapanUyeId, grupId, misafirAdi, yeniUye.Id);
        if (!aktarim.Basarili)
            return (true, $"'{temizAd}' takım üyesi yapıldı.");

        return (true, $"'{temizAd}' takım üyesi yapıldı! {aktarim.Mesaj}");
    }

    public async Task<(bool Basarili, string Mesaj)> MisafirKayitlariniSilAsync(int islemYapanUyeId, int grupId, string misafirAdi)
    {
        var islemYapan = await _db.GrupUyeleri.FirstOrDefaultAsync(u => u.Id == islemYapanUyeId && u.GrupId == grupId);
        if (islemYapan == null || (islemYapan.Rol != "Kurucu" && islemYapan.Rol != "Kaptan"))
            return (false, "Bu işlemi yalnızca kurucu veya kaptan yapabilir.");

        var temizAd = MisafirAdiTemizle(misafirAdi);
        if (string.IsNullOrWhiteSpace(temizAd))
            return (false, "Geçerli bir misafir adı bulunamadı.");

        var anahtar = temizAd.ToLowerInvariant();
        var grupMisafirleri = await _db.MacKatilimlari
            .Include(k => k.Mac)
            .Where(k => k.Mac != null && k.Mac.GrupId == grupId && k.GrupUyesiId == null && k.MisafirAdi != null)
            .ToListAsync();

        var eslesenler = grupMisafirleri
            .Where(k => MisafirAdiTemizle(k.MisafirAdi).ToLowerInvariant() == anahtar)
            .ToList();

        if (!eslesenler.Any())
            return (false, "Silinecek misafir kaydı bulunamadı.");

        int silinenSayi = 0;
        var planlananMacIdler = eslesenler
            .Where(k => k.Mac != null && k.Mac.Durum != "Oynandi" && k.Cevap == "Geliyor")
            .Select(k => k.MacId)
            .Distinct()
            .ToList();

        Dictionary<int, List<MacKatilim>> planlananKatilimHaritasi = new();
        if (planlananMacIdler.Any())
        {
            var tumPlanlanan = await _db.MacKatilimlari
                .Where(k => planlananMacIdler.Contains(k.MacId) && k.Cevap == "Geliyor")
                .OrderBy(k => k.KatilimZamani ?? DateTime.MinValue)
                .ThenBy(k => k.Id)
                .ToListAsync();
            planlananKatilimHaritasi = tumPlanlanan.GroupBy(k => k.MacId).ToDictionary(g => g.Key, g => g.ToList());
        }

        var eslesenIdSet = eslesenler.Select(x => x.Id).ToHashSet();

        foreach (var kayit in eslesenler)
        {
            if (kayit.Mac != null && kayit.Cevap == "Geliyor")
            {
                if (kayit.Mac.Durum == "Oynandi" && kayit.Gol > 0)
                {
                    if (kayit.Takim == "A")
                        kayit.Mac.SkorA = Math.Max(0, (kayit.Mac.SkorA ?? 0) - kayit.Gol);
                    else if (kayit.Takim == "B")
                        kayit.Mac.SkorB = Math.Max(0, (kayit.Mac.SkorB ?? 0) - kayit.Gol);
                }
                else if (kayit.Mac.Durum != "Oynandi" && planlananKatilimHaritasi.TryGetValue(kayit.MacId, out var sirali))
                {
                    var kontenjan = kayit.Mac.Kontenjan > 0 ? kayit.Mac.Kontenjan : 14;
                    var idx = sirali.FindIndex(k => k.Id == kayit.Id);
                    if (idx >= 0 && idx < kontenjan && !string.IsNullOrEmpty(kayit.Takim))
                    {
                        var yedek = sirali.Skip(kontenjan).FirstOrDefault(k => !eslesenIdSet.Contains(k.Id) && string.IsNullOrEmpty(k.Takim));
                        if (yedek != null)
                        {
                            yedek.Takim = kayit.Takim;
                            yedek.SahaX = null;
                            yedek.SahaY = null;
                        }
                    }
                }
            }

            _db.MacKatilimlari.Remove(kayit);
            silinenSayi++;
        }

        await _db.SaveChangesAsync();
        return (true, $"'{temizAd}' misafirinin {silinenSayi} maç kaydı silindi.");
    }
}

public class MisafirOzet
{
    public string TemizAd { get; set; } = "";
    public string? Mevki { get; set; }
    public int MacSayisi { get; set; }
    public int ToplamGol { get; set; }
}
