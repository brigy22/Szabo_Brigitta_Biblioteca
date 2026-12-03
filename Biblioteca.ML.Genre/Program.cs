using Microsoft.ML;
using Microsoft.ML.Data;

foreach (var experiment in new[] { "E1", "E2", "E3", "E4", "E5" })
{
    var ml = new MLContext(seed: 1);
    var data = ml.Data.LoadFromTextFile<BookText>(Path.Combine(AppContext.BaseDirectory, "book-descriptions.csv"),
        hasHeader: true, separatorChar: ',', allowQuoting: true);
    var split = ml.Data.TrainTestSplit(data, testFraction: experiment == "E4" ? 0.9 : 0.2);
    IEstimator<ITransformer> pipeline = ml.Transforms.Conversion.MapValueToKey("Label", nameof(BookText.Genre));
    if (experiment != "E3")
    {
        pipeline = pipeline.Append(ml.Transforms.Text.FeaturizeText("Features", nameof(BookText.Description)));
    }

    IEstimator<ITransformer> trainer = experiment == "E2"
        ? ml.MulticlassClassification.Trainers.LbfgsMaximumEntropy("Label", "Features")
        : ml.MulticlassClassification.Trainers.SdcaMaximumEntropy("Label", "Features");
    pipeline = pipeline.Append(trainer)
        .Append(ml.Transforms.Conversion.MapKeyToValue("GenrePrediction", "PredictedLabel"));

    ITransformer model;
    try
    {
        model = pipeline.Fit(split.TrainSet);
    }
    catch (ArgumentOutOfRangeException error) when (experiment == "E3" && error.Message.Contains("Features", StringComparison.Ordinal))
    {
        Console.WriteLine($"{experiment}: {error.Message}");
        continue;
    }

    var predictions = model.Transform(experiment == "E5" ? split.TrainSet : split.TestSet);
    var metrics = ml.MulticlassClassification.Evaluate(predictions);
    Console.WriteLine($"{experiment}: MicroAccuracy={metrics.MicroAccuracy:P2}, MacroAccuracy={metrics.MacroAccuracy:P2}");
    Console.WriteLine(metrics.ConfusionMatrix.GetFormattedConfusionTable());
    if (experiment == "E1")
    {
        ml.Model.Save(model, data.Schema, Path.Combine(AppContext.BaseDirectory, "GenreClassifier.zip"));
    }
}

public class BookText
{
    [LoadColumn(0)] public string Description { get; set; } = "";
    [LoadColumn(1)] public string Genre { get; set; } = "";
}

public class GenrePrediction
{
    [ColumnName("GenrePrediction")] public string Genre { get; set; } = "";
    public float[] Score { get; set; } = [];
}
