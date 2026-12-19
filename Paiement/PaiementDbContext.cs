using Paiement.models;
using Microsoft.EntityFrameworkCore;


namespace Paiement
{
    public class PaiementDbContext : DbContext
    {
        public PaiementDbContext()
        {
        }
        public PaiementDbContext(DbContextOptions<PaiementDbContext> options) : base(options)
        {
        }
        public DbSet<Virement> Virement { get; set; }
        public virtual DbSet<Cagnotte> Cagnotte { get; set; }
        public DbSet<Utilisateur> Utilisateur { get; set; }

        public DbSet<Distribution> Distribution { get; set; }
        public DbSet<DistributionHistorique> DistributionHistorique { get; set; }

    }
}
