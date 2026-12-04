using Biblioteca.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.ML;
using Microsoft.ML.Trainers;

namespace Biblioteca.Services;

public class RecommenderTrainer(LibraryContext db, IWebHostEnvironment env)
{
    private static readonly SemaphoreSlim TrainingLock = new(1, 1);

    public async Task<(double Rmse, int Count)?> TrainAsync(CancellationToken cancellationToken)
    {
        await TrainingLock.WaitAsync(cancellationToken);
        try
        {
            var ratings = await db.Rating.AsNoTracking().OrderBy(r => r.ID)
                .Select(r => new BookRating { UserId = r.ReaderId, BookId = r.BookID, Rating = r.Stars })
                .ToListAsync(cancellationToken);
            if (ratings.Count < 10)
                return null;

            var ml = new MLContext(seed: 1);
            var data = ml.Data.LoadFromEnumerable(ratings);
            var split = ml.Data.TrainTestSplit(data, testFraction: 0.2);
            if (ml.Data.CreateEnumerable<BookRating>(split.TrainSet, false).Take(2).Count() < 2)
                return null;

            var pipeline = ml.Transforms.Conversion.MapValueToKey("UserKey", nameof(BookRating.UserId))
                .Append(ml.Transforms.Conversion.MapValueToKey("BookKey", nameof(BookRating.BookId)))
                .Append(ml.Recommendation().Trainers.MatrixFactorization(new MatrixFactorizationTrainer.Options
                {
                    MatrixColumnIndexColumnName = "UserKey",
                    MatrixRowIndexColumnName = "BookKey",
                    LabelColumnName = "Label",
                    NumberOfIterations = 20,
                    ApproximationRank = 16
                }));

            var model = pipeline.Fit(split.TrainSet);
            var predictions = ml.Data.FilterRowsByMissingValues(model.Transform(split.TestSet), "Score");
            if (!ml.Data.CreateEnumerable<BookRatingPrediction>(predictions, true).Any())
                return null;

            var rmse = ml.Regression.Evaluate(predictions).RootMeanSquaredError;
            cancellationToken.ThrowIfCancellationRequested();
            var finalModel = pipeline.Fit(data);
            var path = Path.Combine(env.ContentRootPath, "MLModels", "BookRecommender.zip");
            var temporaryPath = path + ".tmp";
            try
            {
                ml.Model.Save(finalModel, data.Schema, temporaryPath);
                System.IO.File.Move(temporaryPath, path, overwrite: true);
            }
            finally
            {
                System.IO.File.Delete(temporaryPath);
            }

            return (rmse, ratings.Count);
        }
        finally
        {
            TrainingLock.Release();
        }
    }
}
