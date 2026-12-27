using System.ComponentModel.DataAnnotations;

namespace KadroX.Models;

public class PushAbonelik
{
    public int Id { get; set; }

    [Required]
    [MaxLength(450)]
    public string KullaniciId { get; set; } = "";

    [Required]
    [MaxLength(1000)]
    public string Endpoint { get; set; } = "";

    [Required]
    [MaxLength(256)]
    public string P256dh { get; set; } = "";

    [Required]
    [MaxLength(128)]
    public string Auth { get; set; } = "";

    public DateTime OlusturmaTarihi { get; set; } = DateTime.UtcNow;
    public DateTime SonGuncellemeTarihi { get; set; } = DateTime.UtcNow;
}
