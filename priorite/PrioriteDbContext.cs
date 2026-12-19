using Microsoft.EntityFrameworkCore;
using priorite.Models;
using System.Collections.Generic;

namespace priorite
{
    public class PrioriteDbContext : DbContext
    { 
        public PrioriteDbContext() { }
        public PrioriteDbContext(DbContextOptions<PrioriteDbContext> options) : base(options)
        {
        }


        public DbSet<DemandePrioritaire> DemandePrioritaire {  get; set; }

        public DbSet<Vote> Vote { get; set; }
        public DbSet<FichierJoint> Fichiers { get; set; }
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // Relation entre DemandePrioritaire et FichierJoint
            modelBuilder.Entity<DemandePrioritaire>()
                .HasMany(d => d.FichierJoint)
                .WithOne(f => f.Demande)
                .HasForeignKey(f => f.DemandeId);

            
            // Relation entre DemandePrioritaire et Vote
            modelBuilder.Entity<DemandePrioritaire>()
                .HasMany(d => d.Votes)
                .WithOne(v => v.Demande) // Ajusté pour utiliser Demande au lieu de DemandePrioritaire
                .HasForeignKey(v => v.DemandeId);

            // Mapping des tables
            modelBuilder.Entity<DemandePrioritaire>().ToTable("DemandePrioritaire");
            modelBuilder.Entity<FichierJoint>().ToTable("FichierJoint");
            modelBuilder.Entity<Vote>().ToTable("Vote");
            modelBuilder.Entity<FichierJoint>();

            modelBuilder.Entity<DemandePrioritaire>()
                .Property(d => d.DateSoumission)
                .HasColumnType("datetime");

            modelBuilder.Entity<Vote>()
                .Property(v => v.DateVote)
                .HasColumnType("datetime");

            modelBuilder.Entity<FichierJoint>()
                .Property(f => f.DateAjout)
                .HasColumnType("datetime");
           
        }
    }
    

}
