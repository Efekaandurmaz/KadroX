# KadroX

ASP.NET Core **Blazor Web App (.NET 10)** + **EF Core (SQL Server)** + **ASP.NET Identity** tabanlı, koyu/neon yeşil mobil odaklı halı saha maç, kadro, reyting ve sıralama yönetimi uygulaması (PWA).

## Özellikler
- **Takım Kur / Davet Kodu ile Katıl & Takım Yönetimi:** Yeni grup oluşturma veya davet koduyla katılım; Kurucu / Kaptan / Oyuncu rolleri, takım adı değiştirme, davet kodu kopyalama, kaptan atama/alma ve üye çıkarma.
- **Maç Yönetimi & Saha/Saat Anketi:** Doğrudan maç planlama, 1 saatlik halı saha dilimleriyle (`19:00 - 20:00` vb.) çoklu saha & saat oylaması, oy hatırlatması, **ilk 14 kontenjan + otomatik yedek listesi** (seçilebilir 10–18 kişi), yaklaşan maç iptali, misafir (`+1`) ekleme, gol (`+1` / `-1`), takımlar arası transfer (`⇄`), kadrodan çıkarma (`✕`) ve WhatsApp kadro paylaşımı.
- **Dengeli Kadro & Gizli 2D Taktik Saha:** Kalecileri ayırıp saha oyuncularını ortalama reytinge göre yılan/zigzag (`A, B, B, A...`) düzeninde dağıtan algoritma ve her oyuncunun kendi cihazında (`localStorage`) rakip görmeden sürükle-bırak yapabildiği 2D saha dizilişi.
- **Otomatik Skor, Puanlama & Maçın Oyuncusu:** Oyuncu gollerinden otomatik güncellenen maç skoru; tamamlanan maçlarda ayrı **1–10 reyting oylaması** ve tek dokunuşla **Maçın Oyuncusu** seçimi. Eksik oylar için ana sayfada doğrudan yönlendiren hatırlatma kartı.
- **Oyuncu Profilleri & Sıralamalar:** FIFA tarzı oyuncu kartı, beraberliksiz **Maç Karnesi** (Oynanan / Galibiyet / Mağlubiyet / Kazanma % ve son 5 maç formu), takım içi birlikte/karşı oynama istatistikleri, Genel Sıralama, Gol Krallığı ve Maçın Oyuncusu tabloları.
- **E-posta Doğrulamalı Kayıt & Şifre Sıfırlama:** Kayıtta ve "Şifremi Unuttum" akışında 6 haneli doğrulama kodu, ayrıca profil içinden şifre değiştirme ve kurucu sıfırlama desteği.
- **PWA (Ana Ekrana Ekle):** Özel KX logosu, `manifest.json`, Network-first `service-worker.js`, `offline.html` ve 192×192 / 512×512 PNG ikonlarla telefonda uygulama deneyimi.

## Yerel Çalıştırma
```powershell
dotnet restore
dotnet run
```
Varsayılan bağlantı `appsettings.json` içindeki SQL Server LocalDB (`KadroXDb`) adresidir. Uygulama açılışta veritabanını otomatik oluşturur ve eksik sütunları güvenli şekilde günceller.

## E-posta Ayarları (Gizli Tutma)
Gmail SMTP ayarları (`EmailSettings`) `appsettings.json` içinde **boş** bırakılmalıdır; gerçek uygulama şifresini asla Git'e eklemeyin. Yerelde **.NET User Secrets** veya canlı ortamda **ortam değişkeni** kullanın:
```powershell
dotnet user-secrets init
dotnet user-secrets set "EmailSettings:SenderEmail" "ornek@gmail.com"
dotnet user-secrets set "EmailSettings:AppPassword" "uygulama-sifresi"
```
E-posta ayarları boşken uygulama geliştirme amaçlı test modunda çalışır.

## Telefonda Uygulama Gibi Kullanma (PWA)
Uygulama HTTPS üzerinden yayınlandıktan sonra:
- **Android (Chrome):** Sağ üst menü → **Uygulamayı yükle / Ana ekrana ekle**.
- **iPhone (Safari):** Paylaş simgesi → **Ana Ekrana Ekle**.

## Yayınlama (Docker / Azure / Render / Railway)
Projede çok aşamalı `Dockerfile` hazırdır:
```powershell
docker build -t kadrox .
docker run -p 8080:8080 -e "DATABASE_URL=<SQL_SERVER_CONNECTION_STRING>" kadrox
```
- **Ortam Değişkeni:** `DATABASE_URL` (veya `ConnectionStrings__DefaultConnection`) ile canlı SQL Server bağlantı cümlesini tanımlayın.
- **Port:** Konteyner `8080` portundan yayın yapar (`ASPNETCORE_URLS=http://+:8080`).
