using Biblioteca.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.ML;

namespace Biblioteca.Services;

public class RecommendationService(
    LibraryContext db,
    PredictionEnginePool<BookRating, BookRatingPrediction> pool)
{
    public const int MinRatings = 5;

    public async Task<List<RecommendationDto>> RecommendAsync(
        int readerId, int count, string rule, CancellationToken cancellationToken)
    {
        var rated = db.Rating.Where(r => r.ReaderId == readerId);
        var candidates = db.Book.AsNoTracking().Where(b => !rated.Any(r => r.BookID == b.ID));
        if (await rated.AnyAsync(cancellationToken))
        {
            var books = await candidates.Select(b => new { b.ID, b.Title }).ToListAsync(cancellationToken);
            var recommendations = books
                .Select(b => new RecommendationDto(b.ID, b.Title, pool.Predict("BookRecommender",
                    new BookRating { UserId = readerId, BookId = b.ID }).Score, false))
                .Where(r => float.IsFinite(r.Score))
                .OrderByDescending(r => r.Score)
                .ThenBy(r => r.BookId)
                .Take(count)
                .ToList();

            if (recommendations.Count > 0)
                return recommendations;
        }

        var statistics = db.Rating.GroupBy(r => r.BookID)
            .Select(g => new { BookId = g.Key, Count = g.Count(), Average = g.Average(r => r.Stars) });
        var ranked = from book in candidates
                     join stats in statistics on book.ID equals stats.BookId
                     where rule != "R3" || stats.Count >= MinRatings
                     select new { book.ID, book.Title, stats.Count, stats.Average };

        var sorted = rule == "R1"
            ? ranked.OrderByDescending(b => b.Count).ThenByDescending(b => b.Average)
            : ranked.OrderByDescending(b => b.Average).ThenByDescending(b => b.Count);
        var results = await sorted.ThenBy(b => b.ID).Take(count).ToListAsync(cancellationToken);
        return results.Select(b => new RecommendationDto(
            b.ID, b.Title, rule == "R1" ? b.Count : (float)b.Average, true)).ToList();
    }
}
