// Client consola pentru serviciul gRPC al Bibliotecii
using BibliotecaGrpc;
using Grpc.Core;
using Grpc.Net.Client;

// Adresa HTTPS a aplicatiei Biblioteca (Properties/launchSettings.json, profilul https).
// gRPC are nevoie de HTTP/2: folositi adresa https, nu pe cea http.
const string Address = "https://localhost:7293";
const int TestReaderId = 900;

if (args.Length > 3 || args.Any(argument => !int.TryParse(argument, out _)))
{
    Console.Error.WriteLine("Utilizare: Biblioteca.Client [readerId] [top] [bookIdTest]");
    return;
}

var readerId = args.Length > 0 ? int.Parse(args[0]) : 5;
var top = args.Length > 1 ? int.Parse(args[1]) : 3;
var testBookId = args.Length > 2 ? int.Parse(args[2]) : 3;

using var channel = GrpcChannel.ForAddress(Address);
var client = new Recommender.RecommenderClient(channel);

while (true)
{
    Console.WriteLine();
    Console.WriteLine("1 Unary · 2 Server streaming · 3 Client streaming · 0 Ieșire");
    Console.Write("> ");
    var choice = Console.ReadLine();
    if (choice is null) return;

    try
    {
        switch (choice)
        {
            case "1": await Unary(); break;
            case "2": await ServerStreaming(); break;
            case "3": await ClientStreaming(); break;
            case "0": return;
        }
    }
    catch (RpcException ex)
    {
        Console.WriteLine($"RpcException: {ex.StatusCode} · {ex.Status.Detail}");
    }
}

async Task Unary()
{
    var reply = await client.RecommendAsync(new RecommendRequest { ReaderId = readerId, Top = top });
    foreach (var b in reply.Books)
        Console.WriteLine($"{b.BookId,3}  {b.Title,-40} {b.Score,5:0.00} {b.Label} (fallback: {b.Fallback})");
}

async Task ServerStreaming()
{
    using var call = client.StreamRecommendations(new RecommendRequest { ReaderId = readerId, Top = args.Length > 1 ? top : 0 });
    await foreach (var b in call.ResponseStream.ReadAllAsync())
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] {b.Title,-40} {b.Score,5:0.00}");
}

async Task ClientStreaming()
{
    var ratings = new[] { (testBookId, 5), (12, 4), (25, 2), (7, 9) };

    using var call = client.RateBooks();
    foreach (var (book, stars) in ratings)
        await call.RequestStream.WriteAsync(
            new RatingInput { ReaderId = TestReaderId, BookId = book, Stars = stars });
    await call.RequestStream.CompleteAsync();

    RateSummary s = await call.ResponseAsync;
    Console.WriteLine($"Salvate: {s.Saved} · Respinse: {s.Rejected} · Media: {s.Average:0.00}");
}
