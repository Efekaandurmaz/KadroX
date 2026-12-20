namespace KadroX.Models;

public class AnketOyu
{
    public int Id { get; set; }

    public int AnketSecenegiId { get; set; }
    public AnketSecenegi? AnketSecenegi { get; set; }

    public int GrupUyesiId { get; set; }
    public GrupUyesi? GrupUyesi { get; set; }
}
