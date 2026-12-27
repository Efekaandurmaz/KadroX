using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KadroX.Data;
using KadroX.Models;
using Microsoft.EntityFrameworkCore;

namespace KadroX.Services;

public class WebPushService
{
    private const string PublicKeySetting = "VAPID_PUBLIC_KEY";
    private const string PrivateKeySetting = "VAPID_PRIVATE_KEY";
    private const string VapidSubject = "mailto:bildirim@kadrox.app";

    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(15)
    };

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<WebPushService> _logger;
    private readonly SemaphoreSlim _keyLock = new(1, 1);

    private string? _cachedPublicKey;
    private string? _cachedPrivateKey;

    public WebPushService(IServiceScopeFactory scopeFactory, ILogger<WebPushService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task<string> PublicKeyGetirAsync()
    {
        var (pub, _) = await VapidAnahtarlariniGetirAsync();
        return pub;
    }

    public async Task<(string PublicKey, string PrivateKey)> VapidAnahtarlariniGetirAsync()
    {
        if (!string.IsNullOrEmpty(_cachedPublicKey) && !string.IsNullOrEmpty(_cachedPrivateKey))
            return (_cachedPublicKey, _cachedPrivateKey);

        await _keyLock.WaitAsync();
        try
        {
            if (!string.IsNullOrEmpty(_cachedPublicKey) && !string.IsNullOrEmpty(_cachedPrivateKey))
                return (_cachedPublicKey, _cachedPrivateKey);

            var envPub = Environment.GetEnvironmentVariable(PublicKeySetting);
            var envPriv = Environment.GetEnvironmentVariable(PrivateKeySetting);
            if (!string.IsNullOrWhiteSpace(envPub) && !string.IsNullOrWhiteSpace(envPriv))
            {
                _cachedPublicKey = envPub.Trim();
                _cachedPrivateKey = envPriv.Trim();
                return (_cachedPublicKey, _cachedPrivateKey);
            }

            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var mevcutlar = await db.UygulamaAyarlari
                .Where(a => a.Anahtar == PublicKeySetting || a.Anahtar == PrivateKeySetting)
                .ToListAsync();

            var dbPub = mevcutlar.FirstOrDefault(a => a.Anahtar == PublicKeySetting)?.Deger;
            var dbPriv = mevcutlar.FirstOrDefault(a => a.Anahtar == PrivateKeySetting)?.Deger;

            if (!string.IsNullOrWhiteSpace(dbPub) && !string.IsNullOrWhiteSpace(dbPriv))
            {
                _cachedPublicKey = dbPub.Trim();
                _cachedPrivateKey = dbPriv.Trim();
                return (_cachedPublicKey, _cachedPrivateKey);
            }

            // Generate persistent NIST P-256 VAPID key pair once and store in SQL Server
            using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var p = ecdsa.ExportParameters(includePrivateParameters: true);
            var x = NormalizeTo32Bytes(p.Q.X!);
            var y = NormalizeTo32Bytes(p.Q.Y!);
            var d = NormalizeTo32Bytes(p.D!);

            var uncompressed = new byte[65];
            uncompressed[0] = 0x04;
            Buffer.BlockCopy(x, 0, uncompressed, 1, 32);
            Buffer.BlockCopy(y, 0, uncompressed, 33, 32);

            var newPub = Base64UrlEncode(uncompressed);
            var newPriv = Base64UrlEncode(d);

            var pubRow = mevcutlar.FirstOrDefault(a => a.Anahtar == PublicKeySetting);
            if (pubRow == null)
                db.UygulamaAyarlari.Add(new UygulamaAyari { Anahtar = PublicKeySetting, Deger = newPub });
            else
                pubRow.Deger = newPub;

            var privRow = mevcutlar.FirstOrDefault(a => a.Anahtar == PrivateKeySetting);
            if (privRow == null)
                db.UygulamaAyarlari.Add(new UygulamaAyari { Anahtar = PrivateKeySetting, Deger = newPriv });
            else
                privRow.Deger = newPriv;

            await db.SaveChangesAsync();

            _cachedPublicKey = newPub;
            _cachedPrivateKey = newPriv;
            return (newPub, newPriv);
        }
        finally
        {
            _keyLock.Release();
        }
    }

    public async Task AboneOlAsync(string kullaniciId, string endpoint, string p256dh, string auth)
    {
        if (string.IsNullOrWhiteSpace(kullaniciId)
            || string.IsNullOrWhiteSpace(endpoint)
            || string.IsNullOrWhiteSpace(p256dh)
            || string.IsNullOrWhiteSpace(auth))
            return;

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var temizEndpoint = endpoint.Trim();
        var mevcut = await db.PushAbonelikleri.FirstOrDefaultAsync(a => a.Endpoint == temizEndpoint);
        if (mevcut != null)
        {
            mevcut.KullaniciId = kullaniciId;
            mevcut.P256dh = p256dh.Trim();
            mevcut.Auth = auth.Trim();
            mevcut.SonGuncellemeTarihi = DateTime.UtcNow;
        }
        else
        {
            db.PushAbonelikleri.Add(new PushAbonelik
            {
                KullaniciId = kullaniciId,
                Endpoint = temizEndpoint,
                P256dh = p256dh.Trim(),
                Auth = auth.Trim(),
                OlusturmaTarihi = DateTime.UtcNow,
                SonGuncellemeTarihi = DateTime.UtcNow
            });
        }

        await db.SaveChangesAsync();
    }

    public async Task AbonelikIptalAsync(string endpoint)
    {
        if (string.IsNullOrWhiteSpace(endpoint)) return;

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var temiz = endpoint.Trim();
        var mevcutlar = await db.PushAbonelikleri.Where(a => a.Endpoint == temiz).ToListAsync();
        if (mevcutlar.Any())
        {
            db.PushAbonelikleri.RemoveRange(mevcutlar);
            await db.SaveChangesAsync();
        }
    }

    public async Task<(bool Basarili, string Mesaj)> KullaniciyaTestGonderAsync(string kullaniciId)
    {
        if (string.IsNullOrWhiteSpace(kullaniciId))
            return (false, "Önce giriş yapmalısın.");

        var (gonderilen, hedef) = await KullanicilaraGonderAsync(
            new[] { kullaniciId },
            "🔔 KadroX Bildirimleri Aktif!",
            "Yeni maç, anket ve oylama açıldığında telefonuna böyle anlık bildirim düşecek ⚽",
            "/",
            "kadrox-test");

        if (hedef == 0)
            return (false, "Bu hesap için kayıtlı cihaz bulunamadı. Önce bildirimleri aç.");

        if (gonderilen > 0)
            return (true, $"Test bildirimi gönderildi! ({gonderilen}/{hedef} cihaz)");

        return (false, "Bildirim gönderilemedi. Aboneliği kapatıp tekrar açmayı dene.");
    }

    public async Task<(int Gonderilen, int HedefCihaz)> GrubaGonderAsync(
        int grupId,
        string baslik,
        string mesaj,
        string url,
        string? haricKullaniciId = null,
        IEnumerable<string>? sadeceKullaniciIdler = null,
        string? tag = null)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var query = db.GrupUyeleri
                .AsNoTracking()
                .Where(u => u.GrupId == grupId && !string.IsNullOrEmpty(u.KullaniciId));

            var hedefKullanicilar = await query
                .Select(u => u.KullaniciId)
                .Distinct()
                .ToListAsync();

            if (sadeceKullaniciIdler != null)
            {
                var izinli = sadeceKullaniciIdler.Where(id => !string.IsNullOrWhiteSpace(id)).ToHashSet();
                hedefKullanicilar = hedefKullanicilar.Where(id => izinli.Contains(id)).ToList();
            }

            if (!string.IsNullOrWhiteSpace(haricKullaniciId))
                hedefKullanicilar = hedefKullanicilar.Where(id => id != haricKullaniciId).ToList();

            if (!hedefKullanicilar.Any())
                return (0, 0);

            return await KullanicilaraGonderAsync(hedefKullanicilar, baslik, mesaj, url, tag);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Gruba push bildirim gönderilirken hata oluştu (GrupId={GrupId}).", grupId);
            return (0, 0);
        }
    }

    public async Task<(int Gonderilen, int HedefCihaz)> KullanicilaraGonderAsync(
        IEnumerable<string> kullaniciIdler,
        string baslik,
        string mesaj,
        string url,
        string? tag = null)
    {
        var idSet = kullaniciIdler.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct().ToList();
        if (!idSet.Any()) return (0, 0);

        List<PushAbonelik> abonelikler;
        using (var scope = _scopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            abonelikler = await db.PushAbonelikleri
                .AsNoTracking()
                .Where(a => idSet.Contains(a.KullaniciId))
                .ToListAsync();
        }

        if (!abonelikler.Any()) return (0, 0);

        var (pubKey, privKey) = await VapidAnahtarlariniGetirAsync();
        var payloadJson = JsonSerializer.Serialize(new
        {
            title = baslik,
            body = mesaj,
            url = string.IsNullOrWhiteSpace(url) ? "/" : url,
            tag = string.IsNullOrWhiteSpace(tag) ? "kadrox-notify" : tag
        });
        var payloadBytes = Encoding.UTF8.GetBytes(payloadJson);

        var tasks = abonelikler.Select(sub => TekCihazaGonderAsync(sub, payloadBytes, pubKey, privKey)).ToList();
        var sonuclar = await Task.WhenAll(tasks);

        var silinecekIdler = new List<int>();
        var basariliSayisi = 0;

        for (int i = 0; i < abonelikler.Count; i++)
        {
            var (ok, expired) = sonuclar[i];
            if (ok) basariliSayisi++;
            else if (expired) silinecekIdler.Add(abonelikler[i].Id);
        }

        if (silinecekIdler.Any())
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var eskimisler = await db.PushAbonelikleri.Where(a => silinecekIdler.Contains(a.Id)).ToListAsync();
                if (eskimisler.Any())
                {
                    db.PushAbonelikleri.RemoveRange(eskimisler);
                    await db.SaveChangesAsync();
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Süresi dolan push abonelikleri temizlenemedi.");
            }
        }

        return (basariliSayisi, abonelikler.Count);
    }

    private async Task<(bool Ok, bool Expired)> TekCihazaGonderAsync(
        PushAbonelik sub,
        byte[] payloadBytes,
        string vapidPublicKey,
        string vapidPrivateKey)
    {
        try
        {
            var uaPublicBytes = Base64UrlDecode(sub.P256dh);
            var authSecretBytes = Base64UrlDecode(sub.Auth);

            var encryptedBody = EncryptAes128Gcm(payloadBytes, uaPublicBytes, authSecretBytes);
            var uri = new Uri(sub.Endpoint);
            var audience = $"{uri.Scheme}://{uri.Authority}";
            var jwt = CreateVapidJwt(audience, vapidPublicKey, vapidPrivateKey);

            using var req = new HttpRequestMessage(HttpMethod.Post, uri);
            req.Content = new ByteArrayContent(encryptedBody);
            req.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            req.Content.Headers.ContentEncoding.Add("aes128gcm");
            req.Headers.TryAddWithoutValidation("Authorization", $"vapid t={jwt}, k={vapidPublicKey}");
            req.Headers.TryAddWithoutValidation("TTL", "86400");
            req.Headers.TryAddWithoutValidation("Urgency", "high");

            using var resp = await Http.SendAsync(req);
            if (resp.IsSuccessStatusCode)
                return (true, false);

            if (resp.StatusCode is HttpStatusCode.Gone or HttpStatusCode.NotFound)
                return (false, true);

            _logger.LogWarning("Web Push yanıtı başarısız: {Status} ({Host})", (int)resp.StatusCode, uri.Host);
            return (false, false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Web Push gönderim hatası (AbonelikId={Id}).", sub.Id);
            return (false, false);
        }
    }

    // RFC 8291 (aes128gcm) content encryption
    private static byte[] EncryptAes128Gcm(byte[] plaintext, byte[] uaPublicBytes, byte[] authSecretBytes)
    {
        if (uaPublicBytes.Length != 65 || uaPublicBytes[0] != 0x04)
            throw new CryptographicException("Geçersiz abonelik p256dh anahtarı.");

        var uaX = new byte[32];
        var uaY = new byte[32];
        Buffer.BlockCopy(uaPublicBytes, 1, uaX, 0, 32);
        Buffer.BlockCopy(uaPublicBytes, 33, uaY, 0, 32);

        using var uaEcdh = ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = uaX, Y = uaY }
        });

        using var asEcdh = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var asParams = asEcdh.ExportParameters(includePrivateParameters: false);
        var asPublicBytes = new byte[65];
        asPublicBytes[0] = 0x04;
        Buffer.BlockCopy(NormalizeTo32Bytes(asParams.Q.X!), 0, asPublicBytes, 1, 32);
        Buffer.BlockCopy(NormalizeTo32Bytes(asParams.Q.Y!), 0, asPublicBytes, 33, 32);

        var ecdhSecret = asEcdh.DeriveRawSecretAgreement(uaEcdh.PublicKey);

        // PRK_key = HMAC-SHA256(auth_secret, ecdh_secret)
        var prkKey = HKDF.Extract(HashAlgorithmName.SHA256, ecdhSecret, authSecretBytes);

        // key_info = "WebPush: info\0" || ua_public(65) || as_public(65)
        var webPushPrefix = Encoding.ASCII.GetBytes("WebPush: info\0");
        var keyInfo = new byte[webPushPrefix.Length + 65 + 65];
        Buffer.BlockCopy(webPushPrefix, 0, keyInfo, 0, webPushPrefix.Length);
        Buffer.BlockCopy(uaPublicBytes, 0, keyInfo, webPushPrefix.Length, 65);
        Buffer.BlockCopy(asPublicBytes, 0, keyInfo, webPushPrefix.Length + 65, 65);

        // IKM = HKDF-Expand(PRK_key, key_info, 32)
        var ikm = HKDF.Expand(HashAlgorithmName.SHA256, prkKey, 32, keyInfo);

        var salt = RandomNumberGenerator.GetBytes(16);
        var prk = HKDF.Extract(HashAlgorithmName.SHA256, ikm, salt);

        var cekInfo = Encoding.ASCII.GetBytes("Content-Encoding: aes128gcm\0");
        var nonceInfo = Encoding.ASCII.GetBytes("Content-Encoding: nonce\0");
        var cek = HKDF.Expand(HashAlgorithmName.SHA256, prk, 16, cekInfo);
        var nonce = HKDF.Expand(HashAlgorithmName.SHA256, prk, 12, nonceInfo);

        // Plaintext || delimiter(0x02) for final single record
        var padded = new byte[plaintext.Length + 1];
        Buffer.BlockCopy(plaintext, 0, padded, 0, plaintext.Length);
        padded[plaintext.Length] = 0x02;

        var ciphertext = new byte[padded.Length];
        var tag = new byte[16];
        using (var aesGcm = new AesGcm(cek, 16))
        {
            aesGcm.Encrypt(nonce, padded, ciphertext, tag);
        }

        // Header: salt(16) || rs(4, BE=4096) || idlen(1=65) || keyid(65=as_public)
        var result = new byte[16 + 4 + 1 + 65 + ciphertext.Length + 16];
        var offset = 0;
        Buffer.BlockCopy(salt, 0, result, offset, 16); offset += 16;
        BinaryPrimitives.WriteUInt32BigEndian(result.AsSpan(offset, 4), 4096); offset += 4;
        result[offset++] = 65;
        Buffer.BlockCopy(asPublicBytes, 0, result, offset, 65); offset += 65;
        Buffer.BlockCopy(ciphertext, 0, result, offset, ciphertext.Length); offset += ciphertext.Length;
        Buffer.BlockCopy(tag, 0, result, offset, 16);

        return result;
    }

    // RFC 8292 VAPID ES256 JWT
    private static string CreateVapidJwt(string audience, string publicKeyBase64Url, string privateKeyBase64Url)
    {
        var pubBytes = Base64UrlDecode(publicKeyBase64Url);
        var dBytes = NormalizeTo32Bytes(Base64UrlDecode(privateKeyBase64Url));
        var xBytes = new byte[32];
        var yBytes = new byte[32];
        Buffer.BlockCopy(pubBytes, 1, xBytes, 0, 32);
        Buffer.BlockCopy(pubBytes, 33, yBytes, 0, 32);

        var header = Base64UrlEncode(Encoding.UTF8.GetBytes("{\"typ\":\"JWT\",\"alg\":\"ES256\"}"));
        var exp = DateTimeOffset.UtcNow.AddHours(12).ToUnixTimeSeconds();
        var payloadJson = JsonSerializer.Serialize(new
        {
            aud = audience,
            exp,
            sub = VapidSubject
        });
        var payload = Base64UrlEncode(Encoding.UTF8.GetBytes(payloadJson));
        var unsignedToken = $"{header}.{payload}";

        using var ecdsa = ECDsa.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = xBytes, Y = yBytes },
            D = dBytes
        });

        var signature = ecdsa.SignData(
            Encoding.ASCII.GetBytes(unsignedToken),
            HashAlgorithmName.SHA256,
            DSASignatureFormat.IeeeP1363FixedFieldConcatenation);

        return $"{unsignedToken}.{Base64UrlEncode(signature)}";
    }

    private static byte[] NormalizeTo32Bytes(byte[] input)
    {
        if (input.Length == 32) return input;
        var output = new byte[32];
        if (input.Length > 32)
            Buffer.BlockCopy(input, input.Length - 32, output, 0, 32);
        else
            Buffer.BlockCopy(input, 0, output, 32 - input.Length, input.Length);
        return output;
    }

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] Base64UrlDecode(string value)
    {
        var padded = value.Replace('-', '+').Replace('_', '/');
        switch (padded.Length % 4)
        {
            case 2: padded += "=="; break;
            case 3: padded += "="; break;
        }
        return Convert.FromBase64String(padded);
    }
}
