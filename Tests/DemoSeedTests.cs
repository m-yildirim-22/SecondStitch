using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

public sealed class DemoSeedTests : IDisposable
{
    readonly string path = Path.GetTempFileName();
    readonly ServiceProvider provider;
    readonly string password = Guid.NewGuid().ToString("N") + "aA1!";

    public DemoSeedTests()
    {
        var services = new ServiceCollection().AddLogging();
        services.AddDbContext<Store>(o => o.UseSqlite($"Data Source={path};Pooling=False"));
        services.AddIdentityCore<Member>(o => o.User.RequireUniqueEmail = true)
            .AddRoles<IdentityRole>().AddEntityFrameworkStores<Store>();
        provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Store>();
        db.Database.Migrate();
        foreach (var role in new[] { "Designer", "Buyer", "Material Seller", "Admin" })
            db.Roles.Add(new IdentityRole(role) { NormalizedName = role.ToUpperInvariant() });
        db.SaveChanges();
    }

    public void Dispose()
    {
        provider.Dispose();
        File.Delete(path);
    }

    async Task Run()
    {
        using var scope = provider.CreateScope();
        await Seed.Run(scope.ServiceProvider, password);
    }

    [Fact]
    public async Task IdentityRejectionReportsCodesWithoutLeakingThePassword()
    {
        var weak = Guid.NewGuid().ToString("N");
        using (var scope = provider.CreateScope())
        {
            var error = await Assert.ThrowsAsync<DemoIdentityException>(() => Seed.Run(scope.ServiceProvider, weak));
            Assert.Contains("account creation", error.Message);
            Assert.Contains("PasswordRequiresUpper", error.Message);
            Assert.Contains("PasswordRequiresNonAlphanumeric", error.Message);
            Assert.DoesNotContain(weak, error.ToString());
        }
        using var check = provider.CreateScope();
        Assert.Empty(check.ServiceProvider.GetRequiredService<Store>().Users);
        await Run();
        Assert.Equal(5, check.ServiceProvider.GetRequiredService<Store>().Users.Count());
    }

    [Fact]
    public async Task UpcyclingJeansAreMaterialAndSellOnce()
    {
        await Run();
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Store>();
        var jeans = db.Listings.Single(l => l.DemoKey == "jeans");
        var designer = db.Users.Single(u => u.DemoKey == "lea");
        Assert.True(jeans.Material && jeans.Sample && jeans.Available);
        Assert.Equal("Clothing for Upcycling", jeans.CategoryName);
        Assert.Equal("Material Seller", jeans.Owner.Role);
        Assert.False(db.Users.Single(u => u.Role == "Buyer").CanBuy(jeans));
        Assert.Contains("knees", jeans.DamageLocation);
        Assert.Contains("pockets", jeans.UsableParts);
        db.Add(new Selection { Listing = jeans, UserId = designer.Id, Quantity = 1 });
        db.SaveChanges();
        var checkout = new Checkout(db, new Market { MaterialRate = .05m, CreationRate = .15m }, new DemoPayment());
        Assert.True(checkout.Place(designer, checkout.Get(designer.Id).Token, "Collection", null, false));
        var order = db.Orders.Single();
        Assert.Equal(65m, order.Total);
        Assert.Equal(3.25m, order.Fees);
        await Run();
        db.ChangeTracker.Clear();
        Assert.Equal("Sold out", db.Listings.Single(l => l.DemoKey == "jeans").Status);
    }

    [Fact]
    public async Task ReseedingPreservesVoteOrderStockAndDeadline()
    {
        await Run();
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Store>();
        var users = db.Users.ToList();
        Assert.Equal(5, users.Count);
        Assert.Equal(2, users.Count(u => u.Eligible));
        Assert.Equal(2, users.Count(u => u.Role == "Material Seller"));
        var buyer = users.Single(u => u.Role == "Buyer");
        var listings = db.Listings.ToList();
        Assert.Equal(13, listings.Count);
        Assert.Equal(7, listings.Count(l => l.Material && l.Available));
        Assert.All(listings, l => { Assert.True(l.Sample); Assert.Null(l.Error(l.Material)); });
        foreach (var designer in users.Where(u => u.Eligible))
        {
            var pieces = listings.Where(l => l.Owner == designer).ToList();
            Assert.Equal(2, pieces.Count(l => l.Available));
            Assert.Single(pieces, l => l.State == "Portfolio");
            Assert.All(pieces, p => Assert.Contains(listings, l => l.Id == p.SourceId && l.Material));
        }
        var contest = db.Contests.Include(c => c.Entries).Single();
        var now = DateTime.UtcNow;
        Assert.Equal("Voting", contest.Phase(now));
        Assert.Empty(db.Set<Vote>());
        Assert.Equal(2, contest.Entries.Count);
        Assert.All(contest.Entries, e => { Assert.True(e.Public); Assert.Equal(e.Listing.Photos, e.Photos); });
        var entry = contest.Entries.First();
        var votes = new Competitions(db);
        Assert.Throws<Rule>(() => votes.Cast(entry.Listing.Owner, entry.Id, now));
        votes.Cast(buyer, entry.Id, now);
        Assert.Throws<Rule>(() => votes.Cast(buyer, contest.Entries.Last().Id, now));

        db.Add(new Selection { Listing = entry.Listing, UserId = buyer.Id, Quantity = 1 });
        db.SaveChanges();
        var checkout = new Checkout(db, new Market { CreationRate = .15m }, new DemoPayment());
        Assert.True(checkout.Place(buyer, checkout.Get(buyer.Id).Token, "Collection", null, false));
        await Run();
        db.ChangeTracker.Clear();
        Assert.Equal(5, db.Users.Count());
        Assert.Equal(13, db.Listings.Count());
        Assert.Equal(contest.End, db.Contests.Single().End);
        Assert.Equal(2, db.Set<Entry>().Count());
        Assert.Equal(buyer.Id, db.Set<Vote>().Single().VoterId);
        Assert.Single(db.Orders);
        Assert.Equal(1, db.Listings.Single(l => l.Id == entry.ListingId).Stock);
    }

    [Fact]
    public async Task RequiresSecretAndNeverClaimsRealAccountsOrMatchingTitles()
    {
        using var scope = provider.CreateScope();
        var sp = scope.ServiceProvider;
        await Assert.ThrowsAsync<InvalidOperationException>(() => Seed.Run(sp, null));
        var db = sp.GetRequiredService<Store>();
        Assert.Empty(db.Users);
        var real = new Member { Name = "Lea Berg", Role = "Designer", Bio = "Private project",
            Email = "lea@stitch.test", UserName = "lea@stitch.test" };
        var users = sp.GetRequiredService<UserManager<Member>>();
        Assert.True((await users.CreateAsync(real)).Succeeded);
        Assert.True((await users.AddToRoleAsync(real, real.Role)).Succeeded);
        var listing = new Listing { Owner = real, Title = "Patchwork chore jacket", Stock = 7 };
        db.Add(listing);
        db.Add(new Contest { Title = "Borås Remade" });
        db.SaveChanges();
        await Run();
        await Run();
        db.ChangeTracker.Clear();
        var original = db.Users.Single(u => u.Id == real.Id);
        Assert.Null(original.DemoKey);
        Assert.Null(original.PasswordHash);
        Assert.Equal("Private project", original.Bio);
        Assert.Equal("lea.demo@stitch.test", db.Users.Single(u => u.DemoKey == "lea").Email);
        Assert.Equal(7, db.Listings.Single(l => !l.Sample).Stock);
        Assert.Equal(2, db.Contests.Count());
    }
}
