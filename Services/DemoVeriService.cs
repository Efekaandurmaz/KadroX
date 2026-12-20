using KadroX.Data;
using KadroX.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace KadroX.Services;

public class DemoVeriService
{
    public const string DemoEmailDomain = "@demo.kadrox.local";
    public const string TestMacPrefix = "[TEST] ";

    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    private record DemoOyuncuTanimi(string Ad, string Mevki, bool KalecideOynar, double Guc);

    public DemoVeriService(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    public async Task<bool> DemoVeriVarMiAsync(int grupId)
    {
        var demoUyeVar = await _db.GrupUyeleri
            .AnyAsync(u => u.GrupId == grupId && u.Kullanici != null && u.Kullanici.Email != null && u.Kullanici.Email.EndsWith(DemoEmailDomain));

        if (demoUyeVar)
            return true;

        return await _db.Maclar
            .AnyAsync(m => m.GrupId == grupId && m.SahaAdi.StartsWith(TestMacPrefix));
    }

    public async Task<string> DemoVeriOlusturAsync(int grupId, int aktifUyeId)
    {
        if (await DemoVeriVarMiAsync(grupId))
            return "Test verileri zaten yüklü.";

        var aktifUye = await _db.GrupUyeleri.FirstOrDefaultAsync(u => u.Id == aktifUyeId && u.GrupId == grupId);
        if (aktifUye == null)
            return "Aktif grup üyeliği bulunamadı.";

        var birinciMevki = aktifUye.BirinciMevki == "Kaleci" ? "Orta Saha" : "Kaleci";

        // 13 demo player + aktifUye = 14 total players (2 KL, 4 DF, 5 OS, 3 FV)
        var tanimlar = new List<DemoOyuncuTanimi>
        {
            new("Emre Yılmaz", birinciMevki, true, 7.6),
            new("Burak Demir", "Kaleci", true, 7.8),
            new("Mert Kaya", "Defans", false, 8.2),
            new("Can Arslan", "Defans", false, 6.9),
            new("Kerem Aydın", "Defans", false, 7.4),
            new("Yusuf Çelik", "Defans", false, 6.4),
            new("Arda Şahin", "Orta Saha", false, 9.1),
            new("Oğuz Koç", "Orta Saha", false, 8.6),
            new("Kaan Öztürk", "Orta Saha", false, 7.2),
            new("Berkay Yıldız", "Orta Saha", false, 6.1),
            new("Ali Aksoy", "Forvet", false, 8.9),
            new("Furkan Polat", "Forvet", false, 7.7),
            new("Selim Kurt", "Forvet", false, 5.8)
        };

        var demoUyeler = new List<(GrupUyesi Uye, double Guc)>();

        for (int i = 0; i < tanimlar.Count; i++)
        {
            var t = tanimlar[i];
            var email = $"demo{i + 1}_{grupId}{DemoEmailDomain}";

            var user = await _userManager.FindByEmailAsync(email);
            if (user == null)
            {
                user = new ApplicationUser
                {
                    UserName = email,
                    Email = email,
                    AdSoyad = t.Ad,
                    EmailConfirmed = true
                };
                var createResult = await _userManager.CreateAsync(user, "Demo123!");
                if (!createResult.Succeeded)
                {
                    var hata = string.Join(", ", createResult.Errors.Select(e => e.Description));
                    return $"Demo kullanıcı oluşturulamadı ({t.Ad}): {hata}";
                }
            }

            var uye = new GrupUyesi
            {
                GrupId = grupId,
                KullaniciId = user.Id,
                GorunenAd = t.Ad,
                Rol = "Oyuncu",
                BirinciMevki = t.Mevki,
                KalecideOynayabilir = t.KalecideOynar
            };
            _db.GrupUyeleri.Add(uye);
            demoUyeler.Add((uye, t.Guc));
        }

        await _db.SaveChangesAsync();

        var tumUyeler = new List<(GrupUyesi Uye, double Guc)>
        {
            (aktifUye, 8.4)
        };
        tumUyeler.AddRange(demoUyeler);

        // Split 14 players into 7 Siyah ("A") and 7 Mavi ("B"), 1 GK per team
        var kaleciler = tumUyeler.Where(x => x.Uye.BirinciMevki == "Kaleci").ToList();
        var sahaOyunculari = tumUyeler.Except(kaleciler).ToList();

        var takimA = new List<GrupUyesi>();
        var takimB = new List<GrupUyesi>();

        for (int i = 0; i < kaleciler.Count; i++)
        {
            if (i % 2 == 0) takimA.Add(kaleciler[i].Uye);
            else takimB.Add(kaleciler[i].Uye);
        }

        for (int i = 0; i < sahaOyunculari.Count; i++)
        {
            if (takimA.Count <= takimB.Count) takimA.Add(sahaOyunculari[i].Uye);
            else takimB.Add(sahaOyunculari[i].Uye);
        }

        // Completed match: [TEST] Arena Halı Saha (6 - 5)
        var gecmisMac = new Mac
        {
            GrupId = grupId,
            SahaAdi = $"{TestMacPrefix}Arena Halı Saha",
            Tarih = DateTime.SpecifyKind(DateTime.Now.AddDays(-3).Date.AddHours(21), DateTimeKind.Utc),
            Durum = "Oynandi",
            SkorA = 6,
            SkorB = 5
        };
        _db.Maclar.Add(gecmisMac);
        await _db.SaveChangesAsync();

        var golDagitimA = GolleriDagit(takimA, aktifUye.Id, 6);
        var golDagitimB = GolleriDagit(takimB, aktifUye.Id, 5);

        foreach (var u in takimA)
        {
            _db.MacKatilimlari.Add(new MacKatilim
            {
                MacId = gecmisMac.Id,
                GrupUyesiId = u.Id,
                Cevap = "Geliyor",
                Takim = "A",
                Gol = golDagitimA.TryGetValue(u.Id, out var g) ? g : 0
            });
        }

        foreach (var u in takimB)
        {
            _db.MacKatilimlari.Add(new MacKatilim
            {
                MacId = gecmisMac.Id,
                GrupUyesiId = u.Id,
                Cevap = "Geliyor",
                Takim = "B",
                Gol = golDagitimB.TryGetValue(u.Id, out var g) ? g : 0
            });
        }

        // Each of the 13 demo players rates the other 13 players (including aktifUye).
        // aktifUye's own votes are intentionally left empty so the user can test rating all 13 teammates.
        var rng = new Random(42);
        var gucMap = tumUyeler.ToDictionary(x => x.Uye.Id, x => x.Guc);

        foreach (var (oyVeren, _) in demoUyeler)
        {
            var verilenPuanlar = new List<(int HedefId, int Puan)>();

            foreach (var (hedef, _) in tumUyeler)
            {
                if (hedef.Id == oyVeren.Id)
                    continue;

                var bazGuc = gucMap[hedef.Id];
                var sapma = (rng.NextDouble() * 1.8) - 0.9; // -0.9 to +0.9
                var puan = Math.Clamp((int)Math.Round(bazGuc + sapma), 1, 10);
                verilenPuanlar.Add((hedef.Id, puan));
            }

            var enYuksekPuan = verilenPuanlar.Max(x => x.Puan);
            var motmAdaylari = verilenPuanlar.Where(x => x.Puan == enYuksekPuan).Select(x => x.HedefId).ToList();
            var motmSecimi = motmAdaylari[rng.Next(motmAdaylari.Count)];

            foreach (var (hedefId, puan) in verilenPuanlar)
            {
                _db.OyuncuPuanlari.Add(new OyuncuPuani
                {
                    MacId = gecmisMac.Id,
                    OyVerenUyeId = oyVeren.Id,
                    HedefUyeId = hedefId,
                    Puan = puan,
                    MacinOyuncusuMu = (hedefId == motmSecimi)
                });
            }
        }

        // Upcoming match: [TEST] Yıldız Halı Saha (14 players ready for balanced team generation)
        var yeniMac = new Mac
        {
            GrupId = grupId,
            SahaAdi = $"{TestMacPrefix}Yıldız Halı Saha",
            Tarih = DateTime.SpecifyKind(DateTime.Now.AddDays(1).Date.AddHours(21), DateTimeKind.Utc),
            Durum = "Planlandi"
        };
        _db.Maclar.Add(yeniMac);
        await _db.SaveChangesAsync();

        foreach (var (uye, _) in tumUyeler)
        {
            _db.MacKatilimlari.Add(new MacKatilim
            {
                MacId = yeniMac.Id,
                GrupUyesiId = uye.Id,
                Cevap = "Geliyor",
                Takim = null,
                Gol = 0
            });
        }

        await _db.SaveChangesAsync();

        return "14 oyunculuk test verisi oluşturuldu! Biten maçta 13 arkadaşını puanlayabilir, yaklaşan maçta '⚡ Dengeli Kur' + '🏟️ 2D Saha' görünümünü deneyebilirsin.";
    }

    public async Task<string> DemoVeriTemizleAsync(int grupId)
    {
        var demoUyeler = await _db.GrupUyeleri
            .Include(u => u.Kullanici)
            .Where(u => u.GrupId == grupId && u.Kullanici != null && u.Kullanici.Email != null && u.Kullanici.Email.EndsWith(DemoEmailDomain))
            .ToListAsync();

        var demoUyeIdler = demoUyeler.Select(u => u.Id).ToList();
        var demoKullaniciIdler = demoUyeler.Select(u => u.KullaniciId).Distinct().ToList();

        var testMaclar = await _db.Maclar
            .Where(m => m.GrupId == grupId && m.SahaAdi.StartsWith(TestMacPrefix))
            .ToListAsync();
        var testMacIdler = testMaclar.Select(m => m.Id).ToList();

        // Delete in strict FK Restrict-safe order
        var silinecekPuanlar = await _db.OyuncuPuanlari
            .Where(p => testMacIdler.Contains(p.MacId)
                || demoUyeIdler.Contains(p.OyVerenUyeId)
                || demoUyeIdler.Contains(p.HedefUyeId))
            .ToListAsync();
        _db.OyuncuPuanlari.RemoveRange(silinecekPuanlar);

        var silinecekKatilimlar = await _db.MacKatilimlari
            .Where(k => testMacIdler.Contains(k.MacId)
                || (k.GrupUyesiId.HasValue && demoUyeIdler.Contains(k.GrupUyesiId.Value)))
            .ToListAsync();
        _db.MacKatilimlari.RemoveRange(silinecekKatilimlar);

        var silinecekAnketOylari = await _db.AnketOylari
            .Where(o => demoUyeIdler.Contains(o.GrupUyesiId))
            .ToListAsync();
        _db.AnketOylari.RemoveRange(silinecekAnketOylari);

        await _db.SaveChangesAsync();

        _db.Maclar.RemoveRange(testMaclar);
        _db.GrupUyeleri.RemoveRange(demoUyeler);
        await _db.SaveChangesAsync();

        foreach (var kullaniciId in demoKullaniciIdler)
        {
            var baskaUyelikVar = await _db.GrupUyeleri.AnyAsync(u => u.KullaniciId == kullaniciId);
            if (!baskaUyelikVar)
            {
                var user = await _userManager.FindByIdAsync(kullaniciId);
                if (user != null)
                {
                    await _userManager.DeleteAsync(user);
                }
            }
        }

        return "Tüm test verileri temizlendi.";
    }

    private static Dictionary<int, int> GolleriDagit(List<GrupUyesi> takim, int aktifUyeId, int toplamGol)
    {
        var sonuc = new Dictionary<int, int>();
        if (!takim.Any() || toplamGol <= 0)
            return sonuc;

        var saha = takim.Where(u => u.BirinciMevki != "Kaleci").ToList();
        if (!saha.Any()) saha = takim;

        var kalan = toplamGol;
        var aktifTakimda = takim.FirstOrDefault(u => u.Id == aktifUyeId);
        if (aktifTakimda != null)
        {
            var aktifGol = Math.Min(kalan, toplamGol >= 6 ? 2 : 1);
            sonuc[aktifTakimda.Id] = aktifGol;
            kalan -= aktifGol;
        }

        var sirali = saha
            .OrderByDescending(u => u.BirinciMevki switch
            {
                "Forvet" => 3,
                "Orta Saha" => 2,
                "Defans" => 1,
                _ => 0
            })
            .ToList();

        int idx = 0;
        while (kalan > 0)
        {
            var oyuncu = sirali[idx % sirali.Count];
            sonuc[oyuncu.Id] = sonuc.TryGetValue(oyuncu.Id, out var mevcut) ? mevcut + 1 : 1;
            kalan--;
            idx++;
        }

        return sonuc;
    }
}
