using Biblioteca.Services;

namespace Biblioteca.Api;

public static class ReaderRecommendations
{
    public static async Task<IResult> GetAsync(int id, int? top, string? fallback,
        RecommendationService recommendations, CancellationToken cancellationToken)
    {
        var rule = fallback?.ToUpperInvariant() ?? "R3";
        if (rule is not ("R1" or "R2" or "R3"))
            return TypedResults.BadRequest("Regula trebuie să fie R1, R2 sau R3.");

        var count = Math.Clamp(top ?? 5, 1, 20);
        return TypedResults.Ok(await recommendations.RecommendAsync(id, count, rule, cancellationToken));
    }
}
