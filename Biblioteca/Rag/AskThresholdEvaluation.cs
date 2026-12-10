using System.Globalization;
using System.Text.Json;

public static class AskThresholdEvaluation
{
    public static async Task<int> RunAsync(DocumentIndex index, string contentRoot, string[] arguments)
    {
        var thresholds = new double[3];
        if (arguments.Length != thresholds.Length || !arguments.Select((argument, i) =>
                double.TryParse(argument, NumberStyles.Float, CultureInfo.InvariantCulture, out thresholds[i])
                && double.IsFinite(thresholds[i]) && thresholds[i] is >= 0 and <= 1).All(valid => valid)
            || thresholds.Distinct().Count() != thresholds.Length)
        {
            Console.Error.WriteLine("Utilizare: eval-thresholds <prag C1 din Î8> <prag C2> <prag C3>");
            return 2;
        }

        var path = Path.Combine(contentRoot, "Docs");
        var data = await File.ReadAllTextAsync(Path.Combine(path, "eval_regulament.json"));
        var cases = JsonSerializer.Deserialize<EvaluationCase[]>(data, JsonSerializerOptions.Web)
            ?? throw new InvalidDataException("Setul de evaluare este gol.");

        await index.BuildRegulationAsync(Path.Combine(path, "regulament.md"));
        var results = new List<(bool Expected, DocumentHit? Hit)>();
        foreach (var item in cases)
            results.Add((item.Expected != "(fără răspuns)",
                await RegulationAsk.FindAsync(index, item.Question, CancellationToken.None)));

        var rows = thresholds.Select((threshold, i) =>
        {
            int tp = 0, fp = 0, fn = 0, tn = 0;
            foreach (var (expected, hit) in results)
            {
                if (RegulationAsk.Accepts(hit, threshold))
                {
                    if (expected) tp++;
                    else fp++;
                }
                else if (expected) fn++;
                else tn++;
            }

            return new
            {
                Config = i + 1, Threshold = threshold, TP = tp, FP = fp, FN = fn, TN = tn,
                Precision = Divide(tp, tp + fp), Recall = Divide(tp, tp + fn),
                F1 = Divide(2 * tp, 2 * tp + fp + fn)
            };
        }).ToArray();

        Console.WriteLine($"Întrebări evaluate: {cases.Length}");
        foreach (var row in rows)
            Console.WriteLine(FormattableString.Invariant(
                $"C{row.Config} prag={row.Threshold:F3} TP={row.TP} FP={row.FP} FN={row.FN} TN={row.TN} precizie={row.Precision:F4} recall={row.Recall:F4} F1={row.F1:F4}"));

        var winner = rows.OrderByDescending(row => row.F1).ThenByDescending(row => row.Precision).First();
        Console.WriteLine(FormattableString.Invariant(
            $"Câștigător: C{winner.Config}. Configurează Rag:AskThreshold = {winner.Threshold}."));
        return 0;
    }

    private static double Divide(int numerator, int denominator)
        => denominator == 0 ? 0 : (double)numerator / denominator;

    private record EvaluationCase(string Question, string Expected);
}
