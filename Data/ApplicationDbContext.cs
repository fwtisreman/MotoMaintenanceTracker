using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using MotoMaintenanceTracker.Models;




namespace MotoMaintenanceTracker.Data
{
    public class ApplicationDbContext : IdentityDbContext<IdentityUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
        { }
        public DbSet<Motorcycle> Motorcycles { get; set; }
        public DbSet<ServiceRecord> ServiceRecords { get; set; }
        public DbSet<ServiceCategory> ServiceCategories { get; set; }

        public DbSet<MaintenanceTask> MaintenanceTasks { get; set; }


        public DbSet<Message> Messages { get; set; }
        // Works for any entity that inherits OwnedEntity.
        public IQueryable<TEntity> OwnedBy<TEntity>(string userId) where TEntity : OwnedEntity
        {
            return Set<TEntity>().Where(e => e.OwnerId == userId);
        }

        public IQueryable<Motorcycle> MotorcyclesFor(string userId)
        {
            return OwnedBy<Motorcycle>(userId);
        }

        public IQueryable<ServiceRecord> ServiceRecordsFor(string userId)
        {
            return ServiceRecords.Where(s => s.Motorcycle!.OwnerId == userId);
        }

        public IQueryable<MaintenanceTask> MaintenanceTasksFor(string userId)
        {
            return MaintenanceTasks.Where(t => t.OwnerId == userId &&
                (t.MotorcycleId == null || t.Motorcycle!.OwnerId == userId));
        }

        public IQueryable<Message> MessagesFor(string userId)
        {
            return OwnedBy<Message>(userId);
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<IdentityRole>().HasData(
                new IdentityRole
                {
                    Id = "29a294f8-5140-4dcc-ae3d-caf84fe7e85d",
                    Name = ApplicationRoles.User,
                    NormalizedName = "USER",
                    ConcurrencyStamp = "c7fcfff8-e847-4d18-80ba-82f6c2ee16f7"
                },
                new IdentityRole
                {
                    Id = "833df212-2086-4198-b2c5-7db11e66a8a4",
                    Name = ApplicationRoles.Administrator,
                    NormalizedName = "ADMINISTRATOR",
                    ConcurrencyStamp = "c3393668-1de3-48ca-831b-96e4426fdb80"
                });

            modelBuilder.Entity<Motorcycle>().HasOne<IdentityUser>().WithMany()
                .HasForeignKey(m => m.OwnerId).OnDelete(DeleteBehavior.NoAction);
            modelBuilder.Entity<MaintenanceTask>().HasOne<IdentityUser>().WithMany()
                .HasForeignKey(t => t.OwnerId).OnDelete(DeleteBehavior.NoAction);
            modelBuilder.Entity<Message>().HasOne<IdentityUser>().WithMany()
                .HasForeignKey(m => m.OwnerId).OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<Motorcycle>().Property(m => m.Mileage).IsConcurrencyToken();
            modelBuilder.Entity<Motorcycle>().Property(m => m.IsDeleted).IsConcurrencyToken();

            modelBuilder.Entity<ServiceRecord>()
                .Property(s => s.Cost)
                .HasPrecision(10, 2);

            modelBuilder.Entity<ServiceRecord>().HasOne(s => s.ServiceCategory).WithMany()
                .HasForeignKey(s => s.ServiceCategoryId).OnDelete(DeleteBehavior.ClientNoAction);

            var categories = modelBuilder.Entity<ServiceCategory>();
            categories.ToTable(table => table.HasCheckConstraint("CK_ServiceCategories_Name_NotBlank",
                "LTRIM(RTRIM([Name])) <> ''"));
            categories.Property(c => c.Name).UseCollation(Database.IsSqlServer()
                ? "Latin1_General_100_CI_AS_SC" : "NOCASE");
            categories.HasIndex(c => c.Name).IsUnique();
            categories.HasData(
                new ServiceCategory { Id = 1, Name = "Engine and fluids" },
                new ServiceCategory { Id = 2, Name = "Brakes" },
                new ServiceCategory { Id = 3, Name = "Tyres and wheels" },
                new ServiceCategory { Id = 4, Name = "Drivetrain" },
                new ServiceCategory { Id = 5, Name = "Electrical" });

            modelBuilder.Entity<MaintenanceTask>()
            .HasOne(t => t.Motorcycle)
            .WithMany()
            .HasForeignKey(t => t.MotorcycleId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Message>()
                .HasOne<MaintenanceTask>()
                .WithMany()
                .HasForeignKey(m => m.MaintenanceTaskId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.SetNull);
        }
    }
}
