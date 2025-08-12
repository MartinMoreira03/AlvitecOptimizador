using AlvitecOptimizador.Models;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AlvitecOptimizador.Models
{
    public class UbicacionCorte
    {
        [Key]
        public int Id { get; set; }

        public int X { get; set; }
        public int Y { get; set; }
        public int CorteId { get; set; }
        [ForeignKey(nameof(CorteId))]
        public Corte CorteOriginal { get; set; }

        public UbicacionCorte() { }
        public UbicacionCorte(int x, int y, Corte corteOriginal)
        {
            X = x;
            Y = y;
            CorteOriginal = corteOriginal;
        }
    }


}


