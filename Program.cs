using System.Globalization;
using System.IO.Compression;
using KadroX.Components;
using KadroX.Data;
using KadroX.Models;
using KadroX.Services;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var trCulture = new CultureInfo("tr-TR");
CultureInfo.DefaultThreadCurrentCulture = trCulture;
CultureInfo.DefaultThreadCurrentUICulture = trCulture;

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
});
builder.Services.Configure<BrotliCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);
builder.Services.Configure<GzipCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);

var connectionString = Environment.GetEnvironmentVariable("DATABASE_URL")
    ?? builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Server=(localdb)\\mssqllocaldb;Database=KadroXDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True";

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

builder.Services.AddIdentityCore<ApplicationUser>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 6;
        options.Password.RequireDigit = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

builder.Services.AddScoped<OturumService>();
builder.Services.AddScoped<GrupYonetimService>();
builder.Services.AddSingleton<DogrulamaKoduService>();
builder.Services.AddScoped<EmailService>();
builder.Services.AddSingleton<WebPushService>();

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        if (db.Database.GetMigrations().Any())
        {
            db.Database.Migrate();
        }
        else
        {
            db.Database.EnsureCreated();
        }

        db.Database.ExecuteSqlRaw(@"
            IF OBJECT_ID(N'[Maclar]', N'U') IS NOT NULL AND COL_LENGTH(N'Maclar', N'Kontenjan') IS NULL
                ALTER TABLE [Maclar] ADD [Kontenjan] int NOT NULL CONSTRAINT [DF_Maclar_Kontenjan] DEFAULT 14;
            IF OBJECT_ID(N'[Maclar]', N'U') IS NOT NULL AND COL_LENGTH(N'Maclar', N'VideoUrl') IS NULL
                ALTER TABLE [Maclar] ADD [VideoUrl] nvarchar(500) NULL;
            IF OBJECT_ID(N'[MacKatilimlari]', N'U') IS NOT NULL
            BEGIN
                IF COL_LENGTH(N'MacKatilimlari', N'SahaX') IS NULL
                    ALTER TABLE [MacKatilimlari] ADD [SahaX] float NULL;
                IF COL_LENGTH(N'MacKatilimlari', N'SahaY') IS NULL
                    ALTER TABLE [MacKatilimlari] ADD [SahaY] float NULL;
                IF COL_LENGTH(N'MacKatilimlari', N'KatilimZamani') IS NULL
                    ALTER TABLE [MacKatilimlari] ADD [KatilimZamani] datetime2 NULL;
                IF COL_LENGTH(N'MacKatilimlari', N'MisafirMevki') IS NULL
                    ALTER TABLE [MacKatilimlari] ADD [MisafirMevki] nvarchar(50) NULL;
            END
            IF OBJECT_ID(N'[ZamanAnketleri]', N'U') IS NOT NULL AND COL_LENGTH(N'ZamanAnketleri', N'OlusturanUyeId') IS NULL
                ALTER TABLE [ZamanAnketleri] ADD [OlusturanUyeId] int NULL;
            IF OBJECT_ID(N'[UygulamaAyarlari]', N'U') IS NULL
                CREATE TABLE [UygulamaAyarlari] (
                    [Anahtar] nvarchar(100) NOT NULL PRIMARY KEY,
                    [Deger] nvarchar(2000) NOT NULL
                );
            IF OBJECT_ID(N'[PushAbonelikleri]', N'U') IS NULL
            BEGIN
                CREATE TABLE [PushAbonelikleri] (
                    [Id] int NOT NULL IDENTITY(1,1) PRIMARY KEY,
                    [KullaniciId] nvarchar(450) NOT NULL,
                    [Endpoint] nvarchar(1000) NOT NULL,
                    [P256dh] nvarchar(256) NOT NULL,
                    [Auth] nvarchar(128) NOT NULL,
                    [OlusturmaTarihi] datetime2 NOT NULL,
                    [SonGuncellemeTarihi] datetime2 NOT NULL
                );
                CREATE INDEX [IX_PushAbonelikleri_KullaniciId] ON [PushAbonelikleri] ([KullaniciId]);
            END");
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "Veritabanı başlangıç bağlantısı kurulamadı. Uygulama SQL Server olmadan başlatılıyor.");
    }
}

app.UseForwardedHeaders();

var locOptions = new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(trCulture),
    SupportedCultures = new[] { trCulture },
    SupportedUICultures = new[] { trCulture }
};
locOptions.RequestCultureProviders.Clear();
app.UseRequestLocalization(locOptions);

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

var contentTypeProvider = new FileExtensionContentTypeProvider();
contentTypeProvider.Mappings[".webmanifest"] = "application/manifest+json";

app.UseResponseCompression();

app.UseStaticFiles(new StaticFileOptions
{
    ContentTypeProvider = contentTypeProvider,
    OnPrepareResponse = ctx =>
    {
        if (ctx.File.Name.Equals("manifest.json", StringComparison.OrdinalIgnoreCase))
        {
            ctx.Context.Response.ContentType = "application/manifest+json; charset=utf-8";
        }
        else if (ctx.File.Name.Equals("service-worker.js", StringComparison.OrdinalIgnoreCase))
        {
            ctx.Context.Response.Headers.CacheControl = "no-cache";
        }
        else
        {
            var ext = Path.GetExtension(ctx.File.Name).ToLowerInvariant();
            if (ext is ".css" or ".js" or ".png" or ".svg" or ".webp" or ".woff2")
            {
                ctx.Context.Response.Headers.CacheControl = "public, max-age=604800";
            }
        }
    }
});

app.UseAntiforgery();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
