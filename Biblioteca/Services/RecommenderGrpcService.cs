using Biblioteca.Models;
using BibliotecaGrpc;
using Grpc.Core;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Biblioteca.Services;

public class RecommenderGrpcService(
    RecommendationService recommendations,
    LibraryContext db,
    ILogger<RecommenderGrpcService> logger) : Recommender.RecommenderBase
{
    public override async Task<RecommendReply> Recommend(
        RecommendRequest request, ServerCallContext context)
    {
        var books = await GetRecommendationsAsync(request, context.CancellationToken);
        var reply = new RecommendReply();
        reply.Books.AddRange(books.Select(ToMessage));
        return reply;
    }

    public override async Task StreamRecommendations(
        RecommendRequest request,
        IServerStreamWriter<BookScore> responseStream,
        ServerCallContext context)
    {
        var books = await GetRecommendationsAsync(request, context.CancellationToken);
        for (var index = 0; index < books.Count; index++)
        {
            if (index > 0)
                await Task.Delay(500, context.CancellationToken);

            await responseStream.WriteAsync(ToMessage(books[index]), context.CancellationToken);
        }
    }

    public override async Task<RateSummary> RateBooks(
        IAsyncStreamReader<RatingInput> requestStream, ServerCallContext context)
    {
        var cancellationToken = context.CancellationToken;
        var seen = new HashSet<(int ReaderId, int BookId)>();
        var summary = new RateSummary();
        double sum = 0;

        await foreach (var input in requestStream.ReadAllAsync(cancellationToken))
        {
            if (input.Stars is < 1 or > 5)
            {
                summary.Rejected++;
                continue;
            }

            if (input.ReaderId <= 0)
                throw new RpcException(new Status(StatusCode.InvalidArgument,
                    "reader_id trebuie să fie un număr pozitiv."));

            if (!await db.Book.AnyAsync(book => book.ID == input.BookId, cancellationToken))
                throw new RpcException(new Status(StatusCode.NotFound,
                    $"Cartea cu ID {input.BookId} nu există."));

            if (!seen.Add((input.ReaderId, input.BookId)) ||
                await db.Rating.AnyAsync(rating => rating.ReaderId == input.ReaderId &&
                    rating.BookID == input.BookId, cancellationToken))
            {
                summary.Rejected++;
                continue;
            }

            db.Rating.Add(new Rating
            {
                ReaderId = input.ReaderId,
                BookID = input.BookId,
                Stars = input.Stars,
                CreatedAt = DateTime.UtcNow
            });
            summary.Saved++;
            sum += input.Stars;
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            throw new RpcException(new Status(StatusCode.Aborted,
                "O evaluare a fost salvată în paralel. Reîncearcă trimiterea."));
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 547 })
        {
            throw new RpcException(new Status(StatusCode.FailedPrecondition,
                "Datele s-au schimbat înainte de salvarea evaluărilor."));
        }

        summary.Average = summary.Saved == 0 ? 0 : sum / summary.Saved;
        logger.LogInformation("RateBooks: {Saved} salvate, {Rejected} respinse",
            summary.Saved, summary.Rejected);
        return summary;
    }

    private Task<List<RecommendationDto>> GetRecommendationsAsync(
        RecommendRequest request, CancellationToken cancellationToken)
    {
        if (request.ReaderId <= 0)
            throw new RpcException(new Status(StatusCode.InvalidArgument,
                "reader_id trebuie să fie un număr pozitiv."));
        if (request.Top > 20)
            throw new RpcException(new Status(StatusCode.InvalidArgument,
                "top poate fi cel mult 20."));

        var count = request.Top <= 0 ? 5 : request.Top;
        return recommendations.RecommendAsync(request.ReaderId, count, "R3", cancellationToken);
    }

    private static BookScore ToMessage(RecommendationDto recommendation) => new()
    {
        BookId = recommendation.BookId,
        Title = recommendation.Title,
        Score = recommendation.Score,
        Fallback = recommendation.Fallback,
        Label = recommendation.Fallback ? "Populară (cititor nou)"
            : recommendation.Score >= 4.0f ? "Foarte recomandată"
            : recommendation.Score >= 3.0f ? "Recomandată" : "Neutră"
    };
}
