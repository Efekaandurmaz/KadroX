namespace KadroX.Models;

public class Grup
{
    public int Id { get; set; }
    public string Ad { get; set; } = "";
    public string DavetKodu { get; set; } = "";

    public List<GrupUyesi> Uyeler { get; set; } = new();
    public List<Mac> Maclar { get; set; } = new();
    public List<ZamanAnketi> ZamanAnketleri { get; set; } = new();
}
