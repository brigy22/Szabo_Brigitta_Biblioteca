using Microsoft.ML;
using Microsoft.ML.Data;
using Microsoft.ML.Trainers;

var ml = new MLContext(seed: 1);
var data = ml.Data.LoadFromTextFile<BookRating>(Path.Combine(AppContext.BaseDirectory, "book-ratings.csv"),
    hasHeader: true, separatorChar: ',');
var split = ml.Data.TrainTestSplit(data, testFraction: 0.2);

foreach (var (iterations, rank) in new[] { (20, 16), (5, 4), (20, 4), (50, 16), (50, 64) })
{
    var options = new MatrixFactorizationTrainer.Options
    {
        MatrixColumnIndexColumnName = "UserKey",
        MatrixRowIndexColumnName = "BookKey",
        LabelColumnName = "Label",
        NumberOfIterations = iterations,
        ApproximationRank = rank
    };
    var pipeline = ml.Transforms.Conversion.MapValueToKey("UserKey", nameof(BookRating.UserId))
        .Append(ml.Transforms.Conversion.MapValueToKey("BookKey", nameof(BookRating.BookId)))
        .Append(ml.Recommendation().Trainers.MatrixFactorization(options));

    var model = pipeline.Fit(split.TrainSet);
    var predictions = ml.Data.FilterRowsByMissingValues(model.Transform(split.TestSet), "Score");
    var metrics = ml.Regression.Evaluate(predictions);
    var evaluated = ml.Data.CreateEnumerable<BookRatingPrediction>(predictions, reuseRowObject: true).Count();
    var total = ml.Data.CreateEnumerable<BookRating>(split.TestSet, reuseRowObject: true).Count();
    Console.WriteLine($"Iterations={iterations}, Rank={rank}, RMSE={metrics.RootMeanSquaredError:F4}, R²={metrics.RSquared:F4}, Test={evaluated}/{total}");

    if ((iterations, rank) == (20, 16))
    {
        ml.Model.Save(model, data.Schema, Path.Combine(AppContext.BaseDirectory, "BookRecommender.zip"));
    }
}

public class BookRating
{
    [LoadColumn(0)] public float UserId { get; set; }
    [LoadColumn(1)] public float BookId { get; set; }
    [LoadColumn(2), ColumnName("Label")] public float Rating { get; set; }
}

public class BookRatingPrediction
{
    public float Score { get; set; }
}
