using System.Net;
using System.Net.Mail;

namespace KadroX.Services;

public class EmailService
{
    private readonly IConfiguration _config;
    private readonly ILogger<EmailService> _logger;

    public EmailService(IConfiguration config, ILogger<EmailService> logger)
    {
        _config = config;
        _logger = logger;
    }

    public async Task<(bool Basarili, bool TestModu, string Mesaj)> DogrulamaKoduGonderAsync(
        string aliciEmail,
        string kod,
        string baslik,
        string aciklama)
    {
        var senderEmail = (Environment.GetEnvironmentVariable("SMTP_EMAIL")
            ?? _config["EmailSettings:SenderEmail"]
            ?? "").Trim();

        var rawAppPassword = Environment.GetEnvironmentVariable("SMTP_APP_PASSWORD")
            ?? _config["EmailSettings:AppPassword"]
            ?? "";
        var appPassword = new string(rawAppPassword.Where(c => !char.IsWhiteSpace(c)).ToArray());

        if (string.IsNullOrWhiteSpace(senderEmail) || string.IsNullOrWhiteSpace(appPassword))
        {
            _logger.LogInformation("KadroX E-posta Test Modu [{Email}] -> Kod: {Kod}", aliciEmail, kod);
            return (true, true, "Gmail SMTP ayarı henüz girilmediği için Test Modu aktif.");
        }

        var smtpHost = _config["EmailSettings:SmtpHost"] ?? "smtp.gmail.com";
        var smtpPort = int.TryParse(_config["EmailSettings:SmtpPort"], out var p) ? p : 587;
        var senderName = _config["EmailSettings:SenderName"] ?? "KadroX";

        var htmlBody = $@"
<div style=""font-family:Segoe UI,Arial,sans-serif; background:#020a05; padding:28px; color:#f8fafc;"">
  <div style=""max-width:440px; margin:0 auto; background:#061a0e; border:1px solid #10e856; border-radius:16px; padding:24px; text-align:center;"">
    <h1 style=""margin:0 0 8px; color:#ffffff; font-size:24px;"">Kadro<span style=""color:#10e856;"">X</span></h1>
    <h2 style=""margin:0 0 12px; color:#4ade80; font-size:17px;"">{WebUtility.HtmlEncode(baslik)}</h2>
    <p style=""margin:0 0 18px; color:#cbd5e1; font-size:14px;"">{WebUtility.HtmlEncode(aciklama)}</p>
    <div style=""display:inline-block; background:#020a05; border:2px dashed #10e856; border-radius:12px; padding:12px 24px; font-size:30px; font-weight:900; letter-spacing:8px; color:#10e856;"">
      {WebUtility.HtmlEncode(kod)}
    </div>
    <p style=""margin:18px 0 0; color:#94a3b8; font-size:12px;"">Bu kod 10 dakika boyunca geçerlidir. Bu işlemi sen yapmadıysan e-postayı dikkate alma.</p>
  </div>
</div>";

        try
        {
            using var message = new MailMessage
            {
                From = new MailAddress(senderEmail, senderName),
                Subject = $"{kod} - {baslik}",
                Body = htmlBody,
                IsBodyHtml = true
            };
            message.To.Add(aliciEmail.Trim());

            using var client = new SmtpClient(smtpHost, smtpPort)
            {
                EnableSsl = true,
                UseDefaultCredentials = false,
                Credentials = new NetworkCredential(senderEmail, appPassword),
                Timeout = 15000
            };

            await client.SendMailAsync(message);
            return (true, false, $"Doğrulama kodu '{aliciEmail.Trim()}' adresine gönderildi!");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Gmail SMTP gönderim hatası ({Email})", aliciEmail);
            return (false, false, "E-posta gönderilemedi. Gmail adresini ve Uygulama Şifresini kontrol et.");
        }
    }
}
