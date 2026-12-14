using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Net;
using Npgsql;

public class HostingTests
{
    private sealed class StorageStub(HttpStatusCode status) : HttpMessageHandler
    {
        public string? Path { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("example.supabase.co", request.RequestUri!.Host);
            Assert.Equal("https", request.RequestUri.Scheme);
            Assert.True(request.Headers.Contains("apikey"));
            Assert.Null(request.Headers.Authorization);
            Assert.Equal("image/jpeg", request.Content!.Headers.ContentType!.MediaType);
            var data = await request.Content.ReadAsByteArrayAsync(token);
            Assert.Equal(new byte[] { 255, 216 }, data[..2]);
            Path = request.RequestUri.AbsolutePath;
            return new HttpResponseMessage(status);
        }
    }

    [Theory]
    [InlineData(HttpStatusCode.OK)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task SupabaseUpload(HttpStatusCode status)
    {
        var stub = new StorageStub(status);
        using var http = new HttpClient(stub);
        var settings = new StorageSettings("https://example.supabase.co/", Guid.NewGuid().ToString(), "photos");
        var photos = new Photos(new SupabaseStorage(http, settings));
        using var bitmap = new SkiaSharp.SKBitmap(8, 8);
        using var png = bitmap.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
        using var stream = new MemoryStream(png.ToArray());
        var file = new FormFile(stream, 0, stream.Length, "photos", "../evil.png");
        var task = photos.StoreAsync([file], CancellationToken.None);
        if (status == HttpStatusCode.OK)
        {
            var url = await task;
            Assert.Equal("https://example.supabase.co" + stub.Path!.Replace("object/", "object/public/"), url);
        }
        else
            await Assert.ThrowsAsync<Rule>(() => task);
        Assert.Matches("^/storage/v1/object/photos/[a-f0-9]{32}\\.jpg$", stub.Path!);
    }

    private sealed class PostgresFactAttribute : FactAttribute
    {
        public PostgresFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("TEST_POSTGRES_CONNECTION")))
                Skip = "Set TEST_POSTGRES_CONNECTION to a local test cluster with CREATEDB.";
        }
    }

    [PostgresFact]
    public async Task PostgresSurvivesFreshContexts()
    {
        var connection = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("TEST_POSTGRES_CONNECTION"))
        {
            Pooling = false
        };
        var name = "stitch_test_" + Guid.NewGuid().ToString("N");
        await using var admin = new NpgsqlConnection(connection.ConnectionString);
        await admin.OpenAsync();
        await new NpgsqlCommand("CREATE DATABASE " + name, admin).ExecuteNonQueryAsync();
        try
        {
            connection.Database = name;
            var options = new DbContextOptionsBuilder<PostgresStore>();
            PostgresStore.Configure(options, connection.ConnectionString);
            var password = Guid.NewGuid().ToString();
            var hasher = new PasswordHasher<Member>();
            using (var db = new PostgresStore(options.Options))
            {
                db.Database.Migrate();
                var buyer = new Member { Role = "Buyer", UserName = "buyer" };
                buyer.PasswordHash = hasher.HashPassword(buyer, password);
                var designer = new Member { Role = "Designer", Verified = true, Institution = "School" };
                var listing = new Listing { Owner = designer, State = "Published", Price = 120, Stock = 2,
                    Photos = "https://example.supabase.co/storage/v1/object/public/photos/test.jpg" };
                var now = DateTime.UtcNow;
                var contest = new Contest { Open = now.AddDays(-2), Close = now.AddDays(-1), Start = now, End = now.AddDays(1) };
                db.AddRange(buyer, contest, new Selection { Listing = listing, UserId = buyer.Id, Quantity = 1 });
                db.SaveChanges();
                var competitions = new Competitions(db);
                competitions.Enter(designer, contest.Id, listing.Id, "story", now.AddHours(-30));
                var entry = competitions.Entries.Single();
                entry.Approved = true;
                db.SaveChanges();
                competitions.Cast(buyer, entry.Id, now);
                var checkout = new Checkout(db, new Market { CreationRate = .15m }, new DemoPayment());
                checkout.Place(buyer, checkout.Get(buyer.Id).Token, "Collection", null, false);
            }
            using var fresh = new PostgresStore(options.Options);
            fresh.Database.Migrate();
            var member = fresh.Users.Single(u => u.UserName == "buyer");
            Assert.Equal(PasswordVerificationResult.Success, hasher.VerifyHashedPassword(member, member.PasswordHash!, password));
            Assert.Equal(1, fresh.Listings.Single().Stock);
            Assert.EndsWith("/photos/test.jpg", fresh.Listings.Single().Photos);
            Assert.Equal(18m, fresh.Orders.Single().Fees);
            Assert.Equal(member.Id, fresh.Orders.Single().Payment.Buyer);
            Assert.Equal(1, Competitions.Score(new Competitions(fresh).Entries.Single()));
        }
        finally
        {
            await new NpgsqlCommand("DROP DATABASE " + name, admin).ExecuteNonQueryAsync();
        }
    }
}
