using System.ComponentModel.DataAnnotations;

public static class RegulationAsk
{
    internal static async Task<DocumentHit?> FindAsync(DocumentIndex index, string question, CancellationToken ct)
        => (await index.SearchAsync(question, 1, "regulament", ct)).FirstOrDefault();

    internal static bool Accepts(DocumentHit? hit, double threshold)
        => hit is not null && hit.Score >= threshold;

    public static async Task<IResult> GetAsync(
        [Required] string q, DocumentIndex index, IConfiguration configuration, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(q))
            return TypedResults.BadRequest(new { message = "Introdu o întrebare." });

        var threshold = configuration.GetValue<double?>("Rag:AskThreshold");
        if (threshold is null || !double.IsFinite(threshold.Value) || threshold is < 0 or > 1)
            return TypedResults.Problem("Configurează pragul ales din experiment în Rag:AskThreshold.",
                statusCode: StatusCodes.Status503ServiceUnavailable);

        var hit = await FindAsync(index, q.Trim(), ct);
        if (!Accepts(hit, threshold.Value))
            return TypedResults.Ok(new RegulationAnswer(false,
                "Nu am găsit un răspuns în regulament.", hit?.Score, null));

        return TypedResults.Ok(new RegulationAnswer(true, hit!.Text, hit.Score, hit.Title));
    }

    private record RegulationAnswer(bool Answered, string Answer, double? Score, string? Section);
}
