using Microsoft.EntityFrameworkCore;
using Todo.Models;
using Todo.UnitOfWorkFolder;
namespace Todo.Data
{
    public class Context : DbContext , IUnitOfWork
    {

        public Context(DbContextOptions<Context> options) : base(options)
        {
        }
        public DbSet<User> Users { get; set; }
        public DbSet<TodoList> TodoLists { get; set; }
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<User>()
                .HasIndex(u => u.Email)
                .IsUnique();

            modelBuilder.Entity<TodoList>()
                .HasOne(t => t.User)
                .WithMany(u => u.TodoLists)
                .HasForeignKey(t => t.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<TodoList>()
                .Property(t => t.CreatedAt)
                .HasDefaultValueSql("SYSUTCDATETIME()");

            modelBuilder.Entity<TodoList>()
                .Property(t => t.Title)
                .HasMaxLength(100);

            modelBuilder.Entity<TodoList>()
                .Property(t => t.Description)
                .HasMaxLength(400);
        }
    }
}
