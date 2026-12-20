namespace KadroX.Models;

public class OyuncuPuani
{
    public int Id { get; set; }

    public int MacId { get; set; }
    public Mac? Mac { get; set; }

    public int OyVerenUyeId { get; set; }
    public GrupUyesi? OyVerenUye { get; set; }

    public int HedefUyeId { get; set; }
    public GrupUyesi? HedefUye { get; set; }

    public int Puan { get; set; }
    public bool MacinOyuncusuMu { get; set; }
}
