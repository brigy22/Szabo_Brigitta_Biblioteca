using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Biblioteca.Models;

public class AuthorsController : Controller
{
    private readonly LibraryContext _context;

    public AuthorsController(LibraryContext context)
    {
        _context = context;
    }

    // GET: Authors
    public async Task<IActionResult> Index()
    {
        return View(await _context.Author
            .AsNoTracking()
            .OrderBy(a => a.LastName)
            .ToListAsync());
    }

    // GET: Authors/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var author = await _context.Author
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.ID == id);

        if (author == null)
        {
            return NotFound();
        }

        var books = _context.Book
            .AsNoTracking()
            .Where(b => b.AuthorID == id);

        ViewData["Books"] = await books
            .OrderBy(b => b.Title)
            .Select(b => new BookListItem(
                b.ID,
                b.Title,
                author.FirstName + " " + author.LastName,
                b.Genre != null ? b.Genre.Name : "",
                b.Price,
                b.Orders.Count()
            ))
            .ToListAsync();

        ViewData["TotalOrders"] = await books
            .SumAsync(b => b.Orders.Count());

        // V4 - Indicatori calculati in SQL
        ViewData["MinYear"] = await books
            .MinAsync(b => (int?)b.Year);

        ViewData["MaxYear"] = await books
            .MaxAsync(b => (int?)b.Year);

        return View(author);
    }

    // GET: Authors/Create
    public IActionResult Create()
    {
        return View();
    }

    // POST: Authors/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind("FirstName,LastName")] Author author)
    {
        if (ModelState.IsValid)
        {
            _context.Add(author);
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        return View(author);
    }

    // GET: Authors/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var author = await _context.Author.FindAsync(id);

        if (author == null)
        {
            return NotFound();
        }

        return View(author);
    }

    // POST: Authors/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id,
        [Bind("ID,FirstName,LastName")] Author author)
    {
        if (id != author.ID)
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            return View(author);
        }

        var existingAuthor = await _context.Author.FindAsync(id);

        if (existingAuthor == null)
        {
            return NotFound();
        }

        existingAuthor.FirstName = author.FirstName;
        existingAuthor.LastName = author.LastName;

        await _context.SaveChangesAsync();

        return RedirectToAction(nameof(Index));
    }

    // GET: Authors/Delete/5
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var author = await _context.Author
            .FirstOrDefaultAsync(a => a.ID == id);

        if (author == null)
        {
            return NotFound();
        }

        return View(author);
    }

    // POST: Authors/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int? id)
    {
        var author = await _context.Author.FindAsync(id);

        if (author != null)
        {
            _context.Author.Remove(author);
            await _context.SaveChangesAsync();
        }

        return RedirectToAction(nameof(Index));
    }

    private bool AuthorExists(int? id)
    {
        return _context.Author.Any(a => a.ID == id);
    }
}