using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace AlvitecOptimizador.Models
{
    public class Lamina
    {
        [Key]
        public int Id { get; set; }
        public int Ancho { get; set; }
        public int Alto { get; set; }

        public int ProyectoId { get; set; }
        [ForeignKey(nameof(ProyectoId))]
        [JsonIgnore]
        public Proyecto Proyecto { get; set; }

        [JsonIgnore]
        public List<Corte> colCortes { get; set; } = new List<Corte>();

        [NotMapped]
        public Guid TempId { get; set; } = Guid.NewGuid();

        public Lamina() { }

        public Lamina(int ancho, int alto)
        {
            Ancho = ancho;
            Alto = alto;
        }
    
    }


}
