using Microsoft.EntityFrameworkCore;
using parrainage.models;

namespace parrainage
{
    public class ParrainageDbContext : DbContext
    {
        public ParrainageDbContext(DbContextOptions<ParrainageDbContext> options) : base(options)
        {
        }

        public DbSet<Invitation> Invitations { get; set; }
        public DbSet<Parrainage> parrainage { get; set; }
    }
}
