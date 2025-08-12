using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;


namespace AlvitecOptimizador.Models
{

    public class Corte
    {
        [Key]
        public int Id { get; set; }
        public int Ancho { get; set; }
        public int Alto { get; set; }

        public int LaminaId { get; set; }
        [ForeignKey(nameof(LaminaId))]
        [JsonIgnore]
        public Lamina Lamina { get; set; }

        [JsonIgnore]
        public List<UbicacionCorte> colUbicaciones { get; set; } = new List<UbicacionCorte>();

        [NotMapped]
        public Guid TempId { get; set; } = Guid.NewGuid();

        public Corte() { }

        public Corte(int ancho, int alto)
        {
            Ancho = ancho;
            Alto = alto;
        }
    }




}