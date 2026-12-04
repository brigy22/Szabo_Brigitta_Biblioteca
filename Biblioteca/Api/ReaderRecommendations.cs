using Biblioteca.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.ML;

namespace Biblioteca.Api;

public static class ReaderRecommendations
{
    private const int MinimumRatings = 5;

    public static async Task<IResult> GetAsync(int id, int? top, string? fallback, LibraryContext db,
        PredictionEnginePool<BookRating, BookRatingPrediction> pool, CancellationToken cancellationToken)
    {
        var rule = fallback?.ToUpperInvariant() ?? "R3";
        if (rule is not ("R1" or "R2" or "R3"))
            return TypedResults.BadRequest("Regula trebuie să fie R1, R2 sau R3.");

        var count = Math.Clamp(top ?? 5, 1, 20);
        var rated = db.Rating.Where(r => r.ReaderId == id);
        var candidates = db.Book.AsNoTracking().Where(b => !rated.Any(r => r.BookID == b.ID));
        if (await rated.AnyAsync(cancellationToken))
        {
            var books = await candidates.Select(b => new { b.ID, b.Title }).ToListAsync(cancellationToken);
            var recommendations = books
                .Select(b => new RecommendationDto(b.ID, b.Title, pool.Predict("BookRecommender",
                    new BookRating { UserId = id, BookId = b.ID }).Score, false))
                .Where(r => float.IsFinite(r.Score))
                .OrderByDescending(r => r.Score)
                .ThenBy(r => r.BookId)
                .Take(count)
                .ToList();

            if (recommendations.Count > 0)
                return TypedResults.Ok(recommendations);
        }

        var statistics = db.Rating.GroupBy(r => r.BookID)
            .Select(g => new { BookId = g.Key, Count = g.Count(), Average = g.Average(r => r.Stars) });
        var ranked = from book in candidates
                     join stats in statistics on book.ID equals stats.BookId
                     where rule != "R3" || stats.Count >= MinimumRatings
                     select new { book.ID, book.Title, stats.Count, stats.Average };

        var sorted = rule == "R1"
            ? ranked.OrderByDescending(b => b.Count).ThenByDescending(b => b.Average)
            : ranked.OrderByDescending(b => b.Average).ThenByDescending(b => b.Count);
        var results = await sorted.ThenBy(b => b.ID).Take(count).ToListAsync(cancellationToken);
        return TypedResults.Ok(results.Select(b => new RecommendationDto(
            b.ID, b.Title, rule == "R1" ? b.Count : (float)b.Average, true)).ToList());
    }
}
