using System.Collections.Generic;
using System.Reflection.Emit;
using Microsoft.EntityFrameworkCore;
using Notification.Model;

namespace Notification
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
        public DbSet<Notifications> Notifications { get; set; }
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Notifications>()
                .ToTable("Notifications")
                .HasKey(n => n.Id);

            modelBuilder.Entity<Notifications>()
                .Property(n => n.Message)
                .IsRequired();

            modelBuilder.Entity<Notifications>()
                .Property(n => n.Type)
                .IsRequired();
        }
    }
}
