using CagnotteBackEnd.Models;
using Microsoft.EntityFrameworkCore;

namespace CagnotteBackEnd
{
    public class CagnotteDbContext : DbContext
    {
        public CagnotteDbContext() { 
        }
        public CagnotteDbContext(DbContextOptions<CagnotteDbContext> options) : base(options)
        {
        }
        public  DbSet<Cagnotte> Cagnotte { get; set; }
        public DbSet<Participant> Participant { get; set; }
        public DbSet<utilisateur> Utilisateur { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Participant>()
                .HasOne(p => p.Cagnotte)
                .WithMany(c => c.Participant)
                .HasForeignKey(p => p.CagnotteId);

            modelBuilder.Entity<Participant>()
                .HasOne(p => p.Utilisateur)
                .WithMany()
                .HasForeignKey(p => p.UtilisateurId);

            base.OnModelCreating(modelBuilder);
        }
    }
}
