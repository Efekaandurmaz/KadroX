using System.Security.Cryptography;
using KadroX.Data;
using KadroX.Models;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace KadroX.Services;

public class OturumService
{
    private const string StorageKey = "kadrox_uid";
    private const string ActiveGroupKey = "kadrox_gid";
    private readonly ProtectedLocalStorage _localStorage;
    private readonly IServiceScopeFactory _scopeFactory;

    public ApplicationUser? AktifKullanici { get; private set; }
    public int? AktifGrupId { get; private set; }
    public bool GirisYapildiMi => AktifKullanici != null;
    public bool OturumKontrolEdildi { get; private set; } = false;
    public bool IntroOynatildi { get; set; } = false;
    public event Action? OnChange;

    public OturumService(ProtectedLocalStorage localStorage, IServiceScopeFactory scopeFactory)
    {
        _localStorage = localStorage;
        _scopeFactory = scopeFactory;
    }

    public async Task OturumuYukleAsync()
    {
        try
        {
            var result = await _localStorage.GetAsync<string>(StorageKey);
            if (!result.Success || string.IsNullOrWhiteSpace(result.Value))
            {
                AktifKullanici = null;
                AktifGrupId = null;
                return;
            }

            using var scope = _scopeFactory.CreateScope();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            AktifKullanici = await userManager.FindByIdAsync(result.Value);

            try
            {
                var gResult = await _localStorage.GetAsync<int>(ActiveGroupKey);
                AktifGrupId = gResult.Success ? gResult.Value : null;
            }
            catch
            {
                AktifGrupId = null;
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or CryptographicException)
        {
            AktifKullanici = null;
        }
        catch
        {
            AktifKullanici = null;
        }
        finally
        {
            OturumKontrolEdildi = true;
            OnChange?.Invoke();
        }
    }

    public async Task<(bool Basarili, string? Hata)> GirisYapAsync(string kullaniciVeyaEmail, string sifre)
    {
        var giris = kullaniciVeyaEmail?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(giris) || string.IsNullOrWhiteSpace(sifre))
            return (false, "E-posta/kullanıcı adı ve şifre alanlarını doldurmalısın.");

        using var scope = _scopeFactory.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var user = await userManager.FindByEmailAsync(giris)
                   ?? await userManager.FindByNameAsync(giris);

        if (user == null)
            return (false, "Bu bilgilere ait bir hesap bulunamadı.");

        var sifreDogruMu = await userManager.CheckPasswordAsync(user, sifre);
        if (!sifreDogruMu)
            return (false, "Şifre hatalı. Lütfen tekrar dene.");

        AktifKullanici = user;
        OturumKontrolEdildi = true;
        await _localStorage.SetAsync(StorageKey, user.Id);
        OnChange?.Invoke();
        return (true, null);
    }

    public async Task<bool> EmailKayitliMiAsync(string email)
    {
        var temiz = (email ?? "").Trim();
        if (string.IsNullOrWhiteSpace(temiz)) return false;

        using var scope = _scopeFactory.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        return await userManager.FindByEmailAsync(temiz) != null;
    }

    public async Task<(bool Basarili, string? Hata)> KayitOlAsync(string adSoyad, string email, string sifre, bool emailDogrulandi = false)
    {
        var temizAd = adSoyad?.Trim() ?? "";
        var temizEmail = email?.Trim() ?? "";

        if (string.IsNullOrWhiteSpace(temizAd) || string.IsNullOrWhiteSpace(temizEmail) || string.IsNullOrWhiteSpace(sifre))
            return (false, "Lütfen tüm alanları doldur.");

        if (sifre.Length < 6)
            return (false, "Şifre en az 6 karakter olmalıdır.");

        using var scope = _scopeFactory.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var user = new ApplicationUser
        {
            UserName = temizEmail,
            Email = temizEmail,
            AdSoyad = temizAd,
            EmailConfirmed = emailDogrulandi
        };

        var result = await userManager.CreateAsync(user, sifre);
        if (!result.Succeeded)
        {
            var hata = HataCevir(result.Errors);
            return (false, hata);
        }

        AktifKullanici = user;
        OturumKontrolEdildi = true;
        await _localStorage.SetAsync(StorageKey, user.Id);
        OnChange?.Invoke();
        return (true, null);
    }

    public async Task<(bool Basarili, string Mesaj)> SifreDegistirAsync(string mevcutSifre, string yeniSifre)
    {
        if (AktifKullanici == null)
            return (false, "Önce giriş yapmalısın.");

        if (string.IsNullOrWhiteSpace(mevcutSifre) || string.IsNullOrWhiteSpace(yeniSifre))
            return (false, "Lütfen mevcut ve yeni şifreni gir.");

        if (yeniSifre.Length < 6)
            return (false, "Yeni şifre en az 6 karakter olmalıdır.");

        using var scope = _scopeFactory.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByIdAsync(AktifKullanici.Id);
        if (user == null)
            return (false, "Hesap bulunamadı.");

        var sonuc = await userManager.ChangePasswordAsync(user, mevcutSifre, yeniSifre);
        if (!sonuc.Succeeded)
        {
            var ilk = sonuc.Errors.FirstOrDefault();
            var hata = ilk?.Code switch
            {
                "PasswordMismatch" => "Mevcut şifren hatalı.",
                "PasswordTooShort" => "Yeni şifre en az 6 karakter olmalıdır.",
                _ => ilk?.Description ?? "Şifre güncellenemedi."
            };
            return (false, hata);
        }

        return (true, "Şifren başarıyla güncellendi!");
    }

    public async Task<(bool Basarili, string Mesaj)> SifreSifirlaKodlaAsync(string email, string yeniSifre)
    {
        var temizEmail = (email ?? "").Trim();
        if (string.IsNullOrWhiteSpace(temizEmail) || string.IsNullOrWhiteSpace(yeniSifre))
            return (false, "E-posta ve yeni şifre alanları zorunludur.");

        if (yeniSifre.Length < 6)
            return (false, "Yeni şifre en az 6 karakter olmalıdır.");

        using var scope = _scopeFactory.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByEmailAsync(temizEmail);
        if (user == null)
            return (false, "Bu e-posta adresine ait hesap bulunamadı.");

        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        var sonuc = await userManager.ResetPasswordAsync(user, token, yeniSifre);
        if (!sonuc.Succeeded)
        {
            var err = sonuc.Errors.FirstOrDefault()?.Description ?? "Şifre sıfırlanamadı.";
            return (false, err);
        }

        return (true, "Şifren başarıyla yenilendi! Yeni şifrenle giriş yapabilirsin.");
    }

    public async Task AktifGrupSecAsync(int? grupId)
    {
        AktifGrupId = grupId;
        try
        {
            if (grupId.HasValue)
                await _localStorage.SetAsync(ActiveGroupKey, grupId.Value);
            else
                await _localStorage.DeleteAsync(ActiveGroupKey);
        }
        catch (InvalidOperationException)
        {
        }
        OnChange?.Invoke();
    }

    public void BildirimleriYenile() => OnChange?.Invoke();

    public async Task<GrupUyesi?> AktifUyeligiGetirAsync(ApplicationDbContext db)
    {
        if (AktifKullanici == null) return null;

        var uyelikler = await db.GrupUyeleri
            .Include(u => u.Grup)
            .Where(u => u.KullaniciId == AktifKullanici.Id)
            .OrderBy(u => u.Id)
            .ToListAsync();

        if (!uyelikler.Any())
        {
            AktifGrupId = null;
            return null;
        }

        var secili = AktifGrupId.HasValue
            ? uyelikler.FirstOrDefault(u => u.GrupId == AktifGrupId.Value) ?? uyelikler[0]
            : uyelikler[0];

        AktifGrupId = secili.GrupId;
        return secili;
    }

    public async Task CikisYapAsync()
    {
        AktifKullanici = null;
        AktifGrupId = null;
        OturumKontrolEdildi = true;
        try
        {
            await _localStorage.DeleteAsync(StorageKey);
            await _localStorage.DeleteAsync(ActiveGroupKey);
        }
        catch (InvalidOperationException)
        {
            // Ignore JS interop unavailable during teardown.
        }
        OnChange?.Invoke();
    }

    private static string HataCevir(IEnumerable<IdentityError> hatalar)
    {
        var ilk = hatalar.FirstOrDefault();
        if (ilk == null)
            return "Kayıt sırasında bir hata oluştu.";

        return ilk.Code switch
        {
            "DuplicateEmail" => "Bu e-posta adresi zaten kayıtlı.",
            "DuplicateUserName" => "Bu kullanıcı adı zaten kullanılıyor.",
            "InvalidEmail" => "Geçerli bir e-posta adresi gir.",
            "PasswordTooShort" => "Şifre en az 6 karakter olmalıdır.",
            _ => ilk.Description
        };
    }
}
