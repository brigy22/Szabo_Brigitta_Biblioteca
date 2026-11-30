using Microsoft.EntityFrameworkCore;
using Biblioteca.Models;

public class LibraryContext(DbContextOptions<LibraryContext> options) : DbContext(options)
{
    public DbSet<Book> Book { get; set; } = default!;
    public DbSet<Genre> Genre { get; set; } = default!;
}