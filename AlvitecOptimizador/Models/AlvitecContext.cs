
using Microsoft.EntityFrameworkCore;
using System.Security.Policy;

namespace AlvitecOptimizador.Models
{
    public class AlvitecContext : DbContext
    {
        public AlvitecContext(DbContextOptions<AlvitecContext> options) : base(options) { }
        public DbSet<Proyecto> Proyecto { get; set; }
        public DbSet<Lamina> Lamina { get; set; }
        public DbSet<Corte> Corte { get; set; }
        public DbSet<UbicacionCorte> UbicacionCorte { get; set; }
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<Proyecto>()
                .HasMany(p => p.colLaminas)
                .WithOne(l => l.Proyecto)
                .HasForeignKey(l => l.ProyectoId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Lamina>()
                .HasMany(l => l.colCortes)
                .WithOne(c => c.Lamina)
                .HasForeignKey(c => c.LaminaId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Corte>()
                .HasMany(c => c.colUbicaciones)
                .WithOne(u => u.CorteOriginal)
                .HasForeignKey(u => u.CorteId)
                .OnDelete(DeleteBehavior.Cascade);
        }

    }




}

