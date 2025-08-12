using System.ComponentModel.DataAnnotations;

namespace AlvitecOptimizador.Models
{
    public class Proyecto
    {
        [Key]
        public int Id { get; private set; }

        public string Nombre { get; set; }

        public DateTime Fecha { get; set; }

        public List<Lamina> colLaminas { get; set; } = new();

        public Proyecto() { }
    }


}
