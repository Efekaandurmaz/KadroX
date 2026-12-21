namespace KadroX.Models;

public class ZamanAnketi
{
    public int Id { get; set; }

    public int GrupId { get; set; }
    public Grup? Grup { get; set; }

    public string SahaAdi { get; set; } = "";
    public DateTime BitisTarihi { get; set; }
    public bool Kapandi { get; set; }
    public int? OlusturanUyeId { get; set; }

    public List<AnketSecenegi> Secenekler { get; set; } = new();
}
