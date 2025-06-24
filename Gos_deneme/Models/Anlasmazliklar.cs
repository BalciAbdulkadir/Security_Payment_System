using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Gos_deneme.Models
{
    public class Anlasmazliklar
    {
        [Key]
        public int AnlasmazlikID { get; set; }
        public int SiparisID { get; set; }
        public DateTime AnlasmazlikTarih { get; set; }
        public string? AnlasmazlikNedeni { get; set; }
        public string? AnlasmazlikDurumu { get; set; }
        
        [ForeignKey("SiparisID")]
        public Siparisler? Siparisler { get; set; }
    }
}
