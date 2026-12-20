using System.ComponentModel.DataAnnotations.Schema;

namespace KadroX.Models;

public class GrupUyesi
{
    public int Id { get; set; }

    public int GrupId { get; set; }
    public Grup? Grup { get; set; }

    public string KullaniciId { get; set; } = "";

    [ForeignKey(nameof(KullaniciId))]
    public ApplicationUser? Kullanici { get; set; }

    public string GorunenAd { get; set; } = "";
    public string Rol { get; set; } = "Oyuncu";
    public string? BirinciMevki { get; set; }
    public bool KalecideOynayabilir { get; set; }
}
