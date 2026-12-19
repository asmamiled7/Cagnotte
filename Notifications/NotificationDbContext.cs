using Microsoft.EntityFrameworkCore;
using Notifications.Models;

namespace Notifications
{
    public class NotificationDbContext : DbContext
    {
        public NotificationDbContext()
        {
        }
        public NotificationDbContext(DbContextOptions<NotificationDbContext> options)
              : base(options)
        {
        }
        public DbSet<Notification> Notifications { get; set; }
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Notification>()
                .ToTable("Notifications")
                .HasKey(n => n.Id);

            modelBuilder.Entity<Notification>()
                .Property(n => n.Message)
                .IsRequired();

            modelBuilder.Entity<Notification>()
                .Property(n => n.Type)
                .IsRequired();
        }
    }
}
