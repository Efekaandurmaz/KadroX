using System.Globalization;
using KadroX.Models;

namespace KadroX.Services;

public static class SezonKupaService
{
    public const int SezonMacSayisi = 8;
    public const int MinimumBarajMacSayisi = 5;

    public sealed class SezonOyuncuSatiri
    {
        public int UyeId { get; set; }
        public string Ad { get; set; } = "";
        public int Oynanan { get; set; }
        public int Galibiyet { get; set; }
        public int Beraberlik { get; set; }
        public int Maglubiyet { get; set; }
        public int Puan { get; set; }
        public int Averaj { get; set; }
        public int Gol { get; set; }
        public int MotmSayisi { get; set; }
        public int ToplamReyting { get; set; }
        public int OySayisi { get; set; }
        public double OrtalamaReyting => OySayisi > 0 ? (double)ToplamReyting / OySayisi : 0;
        public double MacBasiPuan => Oynanan > 0 ? Math.Round((double)Puan / Oynanan, 2) : 0;
        public bool BarajGecti { get; set; }
    }

    public sealed class KupaKaydi
    {
        public int SezonNo { get; set; }
        public string Tur { get; set; } = ""; // Sampiyon | GolKrali | Motm
        public string Baslik { get; set; } = "";
        public string Ikon { get; set; } = "";
        public string DegerEtiketi { get; set; } = "";
        public int UyeId { get; set; }
        public string OyuncuAd { get; set; } = "";
        public DateTime? BaslangicTarihi { get; set; }
        public DateTime? BitisTarihi { get; set; }
    }

    public sealed class SezonOzeti
    {
        public int SezonNo { get; set; }
        public bool Tamamlandi { get; set; }
        public int OynananMacSayisi { get; set; }
        public int HedefMacSayisi { get; set; } = SezonMacSayisi;
        public int GecerliBaraj { get; set; } = MinimumBarajMacSayisi;
        public DateTime? BaslangicTarihi { get; set; }
        public DateTime? BitisTarihi { get; set; }
        public List<SezonOyuncuSatiri> PuanTablosu { get; set; } = new();
        public List<KupaKaydi> Kupalar { get; set; } = new();
    }

    public sealed class GrupSezonRaporu
    {
        public SezonOzeti AktifSezon { get; set; } = new() { SezonNo = 1 };
        public List<SezonOzeti> TamamlananSezonlar { get; set; } = new();
        public List<KupaKaydi> TumKupalar { get; set; } = new();
    }

    public static GrupSezonRaporu Hesapla(List<Mac> maclar, List<OyuncuPuani> puanKayitlari)
    {
        var rapor = new GrupSezonRaporu();
        var bitenMaclar = maclar
            .Where(m => m.Durum == "Oynandi")
            .OrderBy(m => m.Tarih)
            .ThenBy(m => m.Id)
            .ToList();

        var puanByMac = puanKayitlari
            .GroupBy(p => p.MacId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var tumSezonlar = new List<SezonOzeti>();
        for (int i = 0; i < bitenMaclar.Count; i += SezonMacSayisi)
        {
            var parca = bitenMaclar.Skip(i).Take(SezonMacSayisi).ToList();
            var sezonNo = (i / SezonMacSayisi) + 1;
            tumSezonlar.Add(SezonHesapla(sezonNo, parca, puanByMac));
        }

        rapor.TamamlananSezonlar = tumSezonlar
            .Where(s => s.Tamamlandi)
            .OrderByDescending(s => s.SezonNo)
            .ToList();

        rapor.TumKupalar = rapor.TamamlananSezonlar
            .SelectMany(s => s.Kupalar)
            .ToList();

        var aktif = tumSezonlar.FirstOrDefault(s => !s.Tamamlandi);
        rapor.AktifSezon = aktif ?? new SezonOzeti
        {
            SezonNo = rapor.TamamlananSezonlar.Count + 1,
            Tamamlandi = false,
            OynananMacSayisi = 0,
            HedefMacSayisi = SezonMacSayisi
        };

        return rapor;
    }

    private static SezonOzeti SezonHesapla(
        int sezonNo,
        List<Mac> sezonMaclari,
        Dictionary<int, List<OyuncuPuani>> puanByMac)
    {
        var map = new Dictionary<int, SezonOyuncuSatiri>();

        foreach (var mac in sezonMaclari)
        {
            var kontenjan = mac.Kontenjan > 0 ? mac.Kontenjan : 14;
            var oynayanlar = mac.Katilimlar
                .Where(k => k.Cevap == "Geliyor")
                .OrderBy(k => k.KatilimZamani ?? DateTime.MinValue)
                .ThenBy(k => k.Id)
                .Take(kontenjan)
                .Where(k => k.GrupUyesiId.HasValue)
                .ToList();

            foreach (var k in oynayanlar)
            {
                var id = k.GrupUyesiId!.Value;
                if (!map.TryGetValue(id, out var satir))
                {
                    satir = new SezonOyuncuSatiri
                    {
                        UyeId = id,
                        Ad = k.GrupUyesi?.GorunenAd ?? "Oyuncu"
                    };
                    map[id] = satir;
                }

                satir.Oynanan += 1;
                satir.Gol += k.Gol;

                if (mac.SkorA.HasValue && mac.SkorB.HasValue && !string.IsNullOrEmpty(k.Takim))
                {
                    var takimSkor = k.Takim == "A" ? mac.SkorA.Value : mac.SkorB.Value;
                    var rakipSkor = k.Takim == "A" ? mac.SkorB.Value : mac.SkorA.Value;
                    satir.Averaj += (takimSkor - rakipSkor);

                    if (takimSkor > rakipSkor)
                    {
                        satir.Galibiyet += 1;
                        satir.Puan += 3;
                    }
                    else if (takimSkor == rakipSkor)
                    {
                        satir.Beraberlik += 1;
                        satir.Puan += 1;
                    }
                    else
                    {
                        satir.Maglubiyet += 1;
                    }
                }
            }

            if (puanByMac.TryGetValue(mac.Id, out var mPuanlar))
            {
                foreach (var p in mPuanlar.Where(x => x.Puan > 0))
                {
                    if (!map.TryGetValue(p.HedefUyeId, out var satir))
                    {
                        satir = new SezonOyuncuSatiri
                        {
                            UyeId = p.HedefUyeId,
                            Ad = p.HedefUye?.GorunenAd ?? "Oyuncu"
                        };
                        map[p.HedefUyeId] = satir;
                    }
                    satir.ToplamReyting += p.Puan;
                    satir.OySayisi += 1;
                }

                var motmAdaylari = mPuanlar
                    .Where(x => x.MacinOyuncusuMu)
                    .GroupBy(x => x.HedefUyeId)
                    .Select(g => new
                    {
                        UyeId = g.Key,
                        Oy = g.Count(),
                        Ad = g.First().HedefUye?.GorunenAd ?? "Oyuncu"
                    })
                    .ToList();

                if (motmAdaylari.Any())
                {
                    var maxOy = motmAdaylari.Max(x => x.Oy);
                    foreach (var kazanan in motmAdaylari.Where(x => x.Oy == maxOy))
                    {
                        if (!map.TryGetValue(kazanan.UyeId, out var satir))
                        {
                            satir = new SezonOyuncuSatiri { UyeId = kazanan.UyeId, Ad = kazanan.Ad };
                            map[kazanan.UyeId] = satir;
                        }
                        satir.MotmSayisi += 1;
                    }
                }
            }
        }

        var baslangic = sezonMaclari.FirstOrDefault()?.Tarih;
        var bitis = sezonMaclari.LastOrDefault()?.Tarih;
        var tamamlandi = sezonMaclari.Count == SezonMacSayisi;
        var gecerliBaraj = tamamlandi
            ? MinimumBarajMacSayisi
            : Math.Min(MinimumBarajMacSayisi, Math.Max(1, (int)Math.Ceiling(sezonMaclari.Count * 0.625)));

        foreach (var satir in map.Values)
            satir.BarajGecti = satir.Oynanan >= gecerliBaraj;

        var tablo = map.Values
            .OrderByDescending(x => x.BarajGecti)
            .ThenByDescending(x => x.Oynanan > 0 ? (double)x.Puan / x.Oynanan : 0.0)
            .ThenByDescending(x => x.Puan)
            .ThenByDescending(x => x.Averaj)
            .ThenByDescending(x => x.OrtalamaReyting)
            .ThenByDescending(x => x.Gol)
            .ThenBy(x => x.Ad)
            .ToList();

        var ozet = new SezonOzeti
        {
            SezonNo = sezonNo,
            Tamamlandi = tamamlandi,
            OynananMacSayisi = sezonMaclari.Count,
            HedefMacSayisi = SezonMacSayisi,
            GecerliBaraj = gecerliBaraj,
            BaslangicTarihi = baslangic,
            BitisTarihi = bitis,
            PuanTablosu = tablo
        };

        if (tamamlandi && tablo.Any())
        {
            var lider = tablo.FirstOrDefault(x => x.BarajGecti) ?? tablo[0];
            if (lider.Puan > 0)
            {
                ozet.Kupalar.Add(new KupaKaydi
                {
                    SezonNo = sezonNo,
                    Tur = "Sampiyon",
                    Baslik = "Sezon Şampiyonu",
                    Ikon = "🏆",
                    DegerEtiketi = $"{lider.MacBasiPuan.ToString("0.00", CultureInfo.InvariantCulture)} Ort. ({lider.Puan}p / {lider.Oynanan}m)",
                    UyeId = lider.UyeId,
                    OyuncuAd = lider.Ad,
                    BaslangicTarihi = baslangic,
                    BitisTarihi = bitis
                });
            }

            var maxGol = tablo.Max(x => x.Gol);
            if (maxGol > 0)
            {
                foreach (var g in tablo.Where(x => x.Gol == maxGol))
                {
                    ozet.Kupalar.Add(new KupaKaydi
                    {
                        SezonNo = sezonNo,
                        Tur = "GolKrali",
                        Baslik = "Gol Kralı",
                        Ikon = "⚽",
                        DegerEtiketi = $"{g.Gol} Gol",
                        UyeId = g.UyeId,
                        OyuncuAd = g.Ad,
                        BaslangicTarihi = baslangic,
                        BitisTarihi = bitis
                    });
                }
            }

            var maxMotm = tablo.Max(x => x.MotmSayisi);
            if (maxMotm > 0)
            {
                foreach (var m in tablo.Where(x => x.MotmSayisi == maxMotm))
                {
                    ozet.Kupalar.Add(new KupaKaydi
                    {
                        SezonNo = sezonNo,
                        Tur = "Motm",
                        Baslik = "MOTM Kralı",
                        Ikon = "👑",
                        DegerEtiketi = $"{m.MotmSayisi}x MOTM",
                        UyeId = m.UyeId,
                        OyuncuAd = m.Ad,
                        BaslangicTarihi = baslangic,
                        BitisTarihi = bitis
                    });
                }
            }
        }

        return ozet;
    }
}
