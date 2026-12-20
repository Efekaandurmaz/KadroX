using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace KadroX.Services;

public class DogrulamaKoduService
{
    private sealed class KodKaydi
    {
        public string Kod { get; set; } = "";
        public DateTime SonGecerlilikUtc { get; set; }
        public DateTime OlusturmaUtc { get; set; }
        public int HataliDeneme { get; set; }
    }

    private readonly ConcurrentDictionary<string, KodKaydi> _kodlar = new();

    private static string Anahtar(string amac, string email) =>
        $"{amac.Trim().ToLowerInvariant()}:{email.Trim().ToLowerInvariant()}";

    public (bool Basarili, string? Kod, string? Hata) KodOlustur(string amac, string email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return (false, null, "Geçerli bir e-posta adresi gir.");

        var key = Anahtar(amac, email);
        var simdi = DateTime.UtcNow;

        if (_kodlar.TryGetValue(key, out var mevcut) && (simdi - mevcut.OlusturmaUtc).TotalSeconds < 30)
        {
            var kalan = 30 - (int)(simdi - mevcut.OlusturmaUtc).TotalSeconds;
            return (false, null, $"Yeni kod istemeden önce lütfen {kalan} saniye bekle.");
        }

        var kod = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
        _kodlar[key] = new KodKaydi
        {
            Kod = kod,
            OlusturmaUtc = simdi,
            SonGecerlilikUtc = simdi.AddMinutes(10),
            HataliDeneme = 0
        };

        return (true, kod, null);
    }

    public (bool Basarili, string? Hata) KoduDogrula(string amac, string email, string girilenKod)
    {
        var key = Anahtar(amac, email);
        var temizKod = (girilenKod ?? "").Trim();

        if (string.IsNullOrWhiteSpace(temizKod) || temizKod.Length != 6)
            return (false, "Lütfen 6 haneli doğrulama kodunu eksiksiz gir.");

        if (!_kodlar.TryGetValue(key, out var kayit))
            return (false, "Doğrulama kodu bulunamadı. Lütfen yeni kod iste.");

        if (DateTime.UtcNow > kayit.SonGecerlilikUtc)
        {
            _kodlar.TryRemove(key, out _);
            return (false, "Kodun süresi doldu (10 dakika). Lütfen yeni kod iste.");
        }

        if (kayit.HataliDeneme >= 5)
        {
            _kodlar.TryRemove(key, out _);
            return (false, "Çok fazla hatalı deneme yapıldı. Lütfen yeni kod iste.");
        }

        if (!string.Equals(kayit.Kod, temizKod, StringComparison.Ordinal))
        {
            kayit.HataliDeneme++;
            var kalanHak = 5 - kayit.HataliDeneme;
            if (kalanHak <= 0)
            {
                _kodlar.TryRemove(key, out _);
                return (false, "Çok fazla hatalı deneme yapıldı. Lütfen yeni kod iste.");
            }
            return (false, $"Doğrulama kodu hatalı. Kalan deneme hakkı: {kalanHak}");
        }

        _kodlar.TryRemove(key, out _);
        return (true, null);
    }
}
