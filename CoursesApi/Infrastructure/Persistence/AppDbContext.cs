using CoursesApi.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CoursesApi.Infrastructure.Persistence;

public class AppDbContext : DbContext
{
    // The options (incl. the SQLite connection string) are injected by DI.
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Course> Courses => Set<Course>();
    public DbSet<Enrollment> Enrollments => Set<Enrollment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Course>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Title).IsRequired().HasMaxLength(200);

            entity.HasMany(c => c.Enrollments)
                  .WithOne(e => e.Course)
                  .HasForeignKey(e => e.CourseId)
                  .OnDelete(DeleteBehavior.Cascade);   // delete course → delete its enrollments
        });

        base.OnModelCreating(modelBuilder);
    }
}