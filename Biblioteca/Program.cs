using System.ComponentModel.DataAnnotations;
using Biblioteca.Api;
using Biblioteca.Data;
using Biblioteca.Models;
using Biblioteca.Services;
using Microsoft.Extensions.ML;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using OllamaSharp;
using Scalar.AspNetCore;

var evaluateThresholds = args.FirstOrDefault() == "eval-thresholds";
var builder = WebApplication.CreateBuilder(evaluateThresholds ? [] : args);

var connectionString = builder.Configuration.GetConnectionString("LibraryContext")
    ?? throw new InvalidOperationException("Connection string 'LibraryContext' not found.");

builder.Services.AddDbContext<LibraryContext>(options =>
    options.UseSqlServer(connectionString));

builder.Services.AddControllersWithViews();
builder.Services.AddGrpc();
builder.Services.AddScoped<RecommendationService>();
builder.Services.AddScoped<RecommenderTrainer>();
builder.Services.AddPredictionEnginePool<BookText, GenrePrediction>()
    .FromFile(modelName: "GenreClassifier",
        filePath: Path.Combine(builder.Environment.ContentRootPath, "MLModels", "GenreClassifier.zip"));
builder.Services.AddPredictionEnginePool<BookRating, BookRatingPrediction>()
    .FromFile(modelName: "BookRecommender",
        filePath: Path.Combine(builder.Environment.ContentRootPath, "MLModels", "BookRecommender.zip"),
        watchForChanges: true);
builder.Services.AddValidation();
builder.Services.AddOpenApi();
builder.Services.AddChatClient(_ => new OllamaApiClient(
    new Uri(builder.Configuration["Ollama:Url"] ?? "http://localhost:11434"),
    builder.Configuration["Ollama:Model"] ?? "llama3.2"));

builder.Services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(_ =>
    new OllamaApiClient(new Uri(builder.Configuration["Ollama:Url"] ?? "http://localhost:11434"),
        builder.Configuration["Ollama:EmbeddingModel"] ?? "embeddinggemma"));
builder.Services.AddSingleton<DocumentIndex>();

builder.Services.AddMcpServer()
    .WithHttpTransport()
    .WithToolsFromAssembly();

var app = builder.Build();

if (evaluateThresholds)
{
    Environment.ExitCode = await AskThresholdEvaluation.RunAsync(
        app.Services.GetRequiredService<DocumentIndex>(), app.Environment.ContentRootPath, args[1..]);
    return;
}

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<LibraryContext>();
    db.Database.Migrate();
    LibrarySeed.Seed(db);
    var index = scope.ServiceProvider.GetRequiredService<DocumentIndex>();
    var path = Path.Combine(app.Environment.ContentRootPath, "Docs", "regulament.md");
    await index.BuildAsync(db, path);
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();
app.MapControllers();
app.MapMcp("/mcp");
app.MapGrpcService<RecommenderGrpcService>();
app.MapLibraryApi();
app.MapGet("/api/ask", RegulationAsk.GetAsync).WithTags("Regulament");
app.MapGet("/api/v2/readers/{id:int}/recommendations", ReaderRecommendations.GetAsync)
    .WithTags("Recomandări");

app.MapPost("/api/v2/books/{id:int}/pitch", async Task<Results<Ok<BookPitchDto>, NotFound>> (
    int id, LibraryContext db, IChatClient ai, CancellationToken cancellationToken) =>
{
    var book = await db.Book.AsNoTracking()
        .Include(book => book.Author)
        .Include(book => book.Genre)
        .FirstOrDefaultAsync(book => book.ID == id, cancellationToken);
    if (book is null)
        return TypedResults.NotFound();

    ChatMessage[] messages =
    [
        new(ChatRole.System, "Ești bibliotecar. Răspunde în română, în cel mult 2 propoziții."),
        new(ChatRole.User, $"Recomandă „{book.Title}” de {book.Author?.FullName} " +
                           $"({book.Genre?.Name}). Descriere: {book.Description}")
    ];
    var response = await ai.GetResponseAsync(messages, cancellationToken: cancellationToken);
    return TypedResults.Ok(new BookPitchDto(book.Title, response.Text));
});

app.MapGet("/api/v2/ask", async ([Required] string q, IChatClient ai, CancellationToken cancellationToken) =>
    (await ai.GetResponseAsync(q, cancellationToken: cancellationToken)).Text);

app.MapControllerRoute(
    name: "start",
    pattern: "start",
    defaults: new { controller = "Home", action = "Index" });

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();

public record BookPitchDto(string Title, string Pitch);
