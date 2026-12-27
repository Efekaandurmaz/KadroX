using System.ComponentModel.DataAnnotations;

namespace KadroX.Models;

public class Mac
{
    public int Id { get; set; }

    public int GrupId { get; set; }
    public Grup? Grup { get; set; }

    public string SahaAdi { get; set; } = "";
    public DateTime Tarih { get; set; }
    public string Durum { get; set; } = "Planlandi";
    public int Kontenjan { get; set; } = 14;
    public int? SkorA { get; set; }
    public int? SkorB { get; set; }

    [MaxLength(500)]
    public string? VideoUrl { get; set; }

    public List<MacKatilim> Katilimlar { get; set; } = new();
}
