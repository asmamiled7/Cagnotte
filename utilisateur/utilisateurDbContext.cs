using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using utilisateur.models;
namespace utilisateur
{
    public class utilisateurDbContext: IdentityDbContext <IdentityUser>
    {

        public utilisateurDbContext(DbContextOptions<utilisateurDbContext> options): base(options)
        {
        }
        public virtual DbSet<Utilisateur> utilisateur { get; set; }

    }
}
