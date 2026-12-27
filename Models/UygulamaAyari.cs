using System.ComponentModel.DataAnnotations;

namespace KadroX.Models;

public class UygulamaAyari
{
    [Key]
    [MaxLength(100)]
    public string Anahtar { get; set; } = "";

    [MaxLength(2000)]
    public string Deger { get; set; } = "";
}
