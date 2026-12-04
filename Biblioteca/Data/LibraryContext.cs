using Microsoft.EntityFrameworkCore;
using Biblioteca.Models;

public class LibraryContext(DbContextOptions<LibraryContext> options) : DbContext(options)
{
    public DbSet<Rating> Rating { get; set; } = default!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Rating>().HasIndex(r => new { r.ReaderId, r.BookID }).IsUnique();
        modelBuilder.Entity<Rating>().ToTable(t => t.HasCheckConstraint("CK_Rating_Stars", "Stars BETWEEN 1 AND 5"));
    }

    public DbSet<Book> Book { get; set; } = default!;
    public DbSet<Author> Author { get; set; } = default!;
    public DbSet<Genre> Genre { get; set; } = default!;
    public DbSet<Publisher> Publisher { get; set; } = default!;
    public DbSet<Customer> Customer { get; set; } = default!;
    public DbSet<Order> Order { get; set; } = default!;
}