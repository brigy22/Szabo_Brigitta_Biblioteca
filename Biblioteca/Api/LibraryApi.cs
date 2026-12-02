using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using Biblioteca.Models;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Biblioteca.Api;

public static class LibraryApi
{
    private const string GetBookRoute = "GetLibraryBook";

    public static void MapLibraryApi(this IEndpointRouteBuilder endpoints)
    {
        var books = endpoints.MapGroup("/api/v2/books");
        books.MapGet("", GetAll);
        books.MapGet("/{id:int}", Get).WithName(GetBookRoute);
        books.MapPost("", Create);
        books.MapPatch("/{id:int}", ChangePrice);
        books.MapDelete("/{id:int}", Delete);
    }

    private static async Task<Ok<List<BookDto>>> GetAll(
        LibraryContext db,
        string? genre,
        [Range(1, int.MaxValue)] int? page,
        [Range(1, 100)] int? pageSize,
        CancellationToken cancellationToken)
    {
        var query = db.Book.AsNoTracking()
            .Where(book => genre == null || book.Genre!.Name == genre)
            .OrderBy(book => book.ID)
            .Select(BookDto.Projection);

        if (page is not null || pageSize is not null)
        {
            var size = pageSize ?? 10;
            var offset = ((long)(page ?? 1) - 1) * size;
            if (offset > int.MaxValue)
                return TypedResults.Ok(new List<BookDto>());

            query = query.Skip((int)offset).Take(size);
        }

        return TypedResults.Ok(await query.ToListAsync(cancellationToken));
    }

    private static async Task<Results<Ok<BookDto>, NotFound>> Get(
        int id, LibraryContext db, CancellationToken cancellationToken)
    {
        var book = await db.Book.AsNoTracking()
            .Where(book => book.ID == id)
            .Select(BookDto.Projection)
            .FirstOrDefaultAsync(cancellationToken);

        return book is null ? TypedResults.NotFound() : TypedResults.Ok(book);
    }

    private static async Task<Results<CreatedAtRoute<BookDto>, ValidationProblem>> Create(
        NewBookDto input, LibraryContext db, CancellationToken cancellationToken)
    {
        var author = input.AuthorID is int authorId
            ? await db.Author.FindAsync([authorId], cancellationToken)
            : null;
        var genre = input.GenreID is int genreId
            ? await db.Genre.FindAsync([genreId], cancellationToken)
            : null;

        var errors = new Dictionary<string, string[]>();
        if (input.AuthorID is not null && author is null)
            errors[nameof(input.AuthorID)] = ["Autorul nu există."];
        if (input.GenreID is not null && genre is null)
            errors[nameof(input.GenreID)] = ["Genul nu există."];
        if (errors.Count > 0)
            return TypedResults.ValidationProblem(errors);

        var book = new Book { Title = input.Title, Price = input.Price, Author = author, Genre = genre };
        db.Book.Add(book);
        await db.SaveChangesAsync(cancellationToken);

        var dto = new BookDto(book.ID, book.Title, author?.FullName, genre?.Name, book.Price);
        return TypedResults.CreatedAtRoute(dto, GetBookRoute, new { id = book.ID });
    }

    private static async Task<Results<NoContent, NotFound>> ChangePrice(
        int id, PriceDto input, LibraryContext db, CancellationToken cancellationToken)
    {
        var updated = await db.Book.Where(book => book.ID == id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(book => book.Price, input.Price), cancellationToken);

        return updated == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, NotFound>> Delete(
        int id, LibraryContext db, CancellationToken cancellationToken)
    {
        var deleted = await db.Book.Where(book => book.ID == id).ExecuteDeleteAsync(cancellationToken);
        return deleted == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
    }
}

public record BookDto(int Id, string Title, string? Author, string? Genre, decimal Price)
{
    internal static readonly Expression<Func<Book, BookDto>> Projection = book => new BookDto(
        book.ID,
        book.Title,
        book.Author == null ? null : book.Author.FirstName + " " + book.Author.LastName,
        book.Genre == null ? null : book.Genre.Name,
        book.Price);
}

public record NewBookDto(
    [Required, StringLength(200)] string Title,
    [Range(1.0, 10000.0)] decimal Price,
    int? AuthorID,
    int? GenreID);

public record PriceDto([Range(1.0, 10000.0)] decimal Price);
