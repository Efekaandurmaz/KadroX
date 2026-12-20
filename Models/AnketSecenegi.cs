namespace KadroX.Models;

public class AnketSecenegi
{
    public int Id { get; set; }

    public int ZamanAnketiId { get; set; }
    public ZamanAnketi? ZamanAnketi { get; set; }

    public DateTime OnerilenTarih { get; set; }

    public List<AnketOyu> Oylar { get; set; } = new();
}
