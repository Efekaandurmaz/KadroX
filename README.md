# KadroX

ASP.NET Core **Blazor Web App (.NET 10)** + **EF Core (SQL Server)** + **Identity** tabanlı, koyu/neon yeşil mobil odaklı halı saha maç, kadro, reyting ve sıralama uygulaması.

## Özellikler
- **Takım Kur / Davet Kodu ile Katıl:** Yeni grup oluşturma veya davet kodu ile katılım.
- **Maç Yönetimi & Saha/Saat Anketi:** Doğrudan maç planlama, çoklu saha & saat oylaması, oy hatırlatması, misafir (`+1`) ekleme, gol (`+1` / `-1`), takımlar arası transfer (`⇄`), kadrodan çıkarma (`✕`), WhatsApp kadro/hatırlatma kopyalama.
- **Reytinge Göre Dengeli Kadro:** Kalecileri ayırıp saha oyuncularını ortalama reytinge göre yılan/zigzag (`A, B, B, A...`) düzeninde dağıtan algoritma ve takım güç ortalaması gösterimi.
- **Puanlama & MOTM:** Tamamlanan maçlarda 1–10 reyting oylaması ve Maçın Oyuncusu (MOTM) seçimi.
- **Sıralamalar & Profil:** Genel sıralama (Puan, Ort. Reyting, Gol), Gol Krallığı, MOTM tablosu ve profil/mevki düzenleme.
- **PWA (Ana Ekrana Ekle):** `manifest.json`, `service-worker.js`, `offline.html` ve 192×192 / 512×512 PNG ikonlarla telefonda tam ekran uygulama deneyimi.
- **Temiz Arayüz:** `NavMenu.razor` boşaltıldı ve CSS izolasyon (`.razor.css`) kalıntısı bulunmuyor.

## Yerel Çalıştırma
```powershell
dotnet restore
dotnet run
```
Varsayılan bağlantı `appsettings.json` içindeki SQL Server LocalDB (`KadroXDb`) adresidir. Uygulama açılışta mevcut migration varsa `Migrate()`, yoksa `EnsureCreated()` ile veritabanını otomatik oluşturur.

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
- **Ortam Değişkeni:** `DATABASE_URL` (veya `ConnectionStrings__DefaultConnection`) ile üretim SQL Server bağlantı cümlesini tanımla.
- **Port:** Konteyner `8080` portundan yayın yapar (`ASPNETCORE_URLS=http://+:8080`).
