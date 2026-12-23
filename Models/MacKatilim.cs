namespace KadroX.Models;

public class MacKatilim
{
    public int Id { get; set; }

    public int MacId { get; set; }
    public Mac? Mac { get; set; }

    public int? GrupUyesiId { get; set; }
    public GrupUyesi? GrupUyesi { get; set; }

    public string? MisafirAdi { get; set; }
    public string? MisafirMevki { get; set; }
    public string Cevap { get; set; } = "Geliyor";
    public string? Takim { get; set; }
    public int Gol { get; set; }
    public double? SahaX { get; set; }
    public double? SahaY { get; set; }
    public DateTime? KatilimZamani { get; set; }
}
