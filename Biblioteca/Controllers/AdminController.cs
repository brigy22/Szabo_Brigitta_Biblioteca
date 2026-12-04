using Biblioteca.Models;
using Biblioteca.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Biblioteca.Controllers;

public class AdminController(LibraryContext db, RecommenderTrainer trainer) : Controller
{
    private static readonly SemaphoreSlim ImportLock = new(1, 1);

    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        ViewBag.Ratings = await db.Rating.CountAsync(cancellationToken);
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ImportRatings(IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            TempData["Msg"] = "Alegeți un fișier CSV.";
            return RedirectToAction(nameof(Index));
        }

        await ImportLock.WaitAsync(cancellationToken);
        try
        {
            var bookIds = (await db.Book.Select(b => b.ID).ToListAsync(cancellationToken)).ToHashSet();
            var existing = await db.Rating.Select(r => new { r.ReaderId, r.BookID })
                .ToListAsync(cancellationToken);
            var seen = existing.Select(r => (r.ReaderId, r.BookID)).ToHashSet();
            var ratings = new List<Rating>();
            var now = DateTime.UtcNow;
            var skipped = 0;
            using var reader = new StreamReader(file.OpenReadStream());
            await reader.ReadLineAsync(cancellationToken);
            while (await reader.ReadLineAsync(cancellationToken) is { } line)
            {
                var fields = line.Split(',');
                if (fields.Length != 3 || !int.TryParse(fields[0], out var userId) || userId <= 0 ||
                    !int.TryParse(fields[1], out var bookId) || !bookIds.Contains(bookId) ||
                    !int.TryParse(fields[2], out var stars) || stars is < 1 or > 5 ||
                    !seen.Add((userId, bookId)))
                {
                    skipped++;
                    continue;
                }

                ratings.Add(new Rating { ReaderId = userId, BookID = bookId, Stars = stars, CreatedAt = now });
            }

            db.Rating.AddRange(ratings);
            await db.SaveChangesAsync(cancellationToken);
            TempData["Msg"] = $"Au fost importate {ratings.Count} evaluări. Rânduri omise: {skipped}.";
        }
        finally
        {
            ImportLock.Release();
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Retrain(CancellationToken cancellationToken)
    {
        var result = await trainer.TrainAsync(cancellationToken);
        TempData["Msg"] = result is { } trained
            ? $"Model reantrenat pe {trained.Count} evaluări. RMSE = {trained.Rmse:0.00}."
            : "Sunt necesare mai multe evaluări pentru antrenare și măsurarea erorii.";
        return RedirectToAction(nameof(Index));
    }
}
