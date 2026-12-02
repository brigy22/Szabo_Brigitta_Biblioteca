using Biblioteca.Api;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Biblioteca.Controllers;

[ApiController]
[Route("api/books")]
public class BooksApiController(LibraryContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IEnumerable<BookDto>> GetAll(string? genre, CancellationToken cancellationToken) =>
        await db.Book.AsNoTracking()
            .Where(book => genre == null || book.Genre!.Name == genre)
            .OrderBy(book => book.ID)
            .Select(BookDto.Projection)
            .ToListAsync(cancellationToken);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<BookDto>> Get(int id, CancellationToken cancellationToken)
    {
        var book = await db.Book.AsNoTracking()
            .Where(book => book.ID == id)
            .Select(BookDto.Projection)
            .FirstOrDefaultAsync(cancellationToken);

        if (book is null)
            return NotFound();

        return book;
    }
}
