using Microsoft.EntityFrameworkCore;
public class MarketplaceTests : IDisposable
{
    readonly string path = Path.GetTempFileName();
    readonly Market market = new() { MaterialRate = .05m, CreationRate = .15m };
    readonly Member seller = new() { Role = "Material Seller" }, a = new() { Role = "Designer", Verified = true, Institution = "School" }, b = new() { Role = "Designer" };
    readonly Listing fabric = new() { Title = "Linen", Material = true, State = "Published", Price = 12.50m, Stock = 1, Unit = "kg", Category = "Offcut", Declared = true, Composition = "80% cotton, 20% linen", Evidence = "Unknown", Color = "rust", Origin = "surplus", Finish = "Unknown", Condition = "good" };
    Store Open() => new(new DbContextOptionsBuilder<Store>().UseSqlite($"Data Source={path};Pooling=False").Options);
    Checkout Service(Store db) => new(db, market, new DemoPayment());
    public MarketplaceTests()
    {
        using var db = Open();
        db.Database.Migrate();
        fabric.Owner = seller;
        db.AddRange(a, b, seller, fabric);
        foreach (var user in new[] { a, b })
            db.Add(new Selection { UserId = user.Id, Listing = fabric, Quantity = 1 });
        db.SaveChanges();
    }
    public void Dispose() => File.Delete(path);
    [Fact]
    public void Permissions()
    {
        var buyer = new Member { Role = "Buyer" };
        Assert.False(buyer.CanBuy(fabric));
        Assert.True(a.CanBuy(fabric));
        Assert.False(a.CanEdit(fabric));
        Assert.True(seller.CanEdit(fabric));
        Assert.True(new Member { Role = "Admin" }.CanEdit(fabric));
        var own = new Listing { OwnerId = a.Id };
        Assert.False(a.CanBuy(own));
        Assert.True(buyer.CanBuy(own));
        buyer.Suspended = true;
        Assert.False(buyer.CanBuy(own));
    }
    [Fact]
    public void Specifications()
    {
        Assert.Null(fabric.Error(true));
        fabric.Composition = "60% wool 50% linen";
        Assert.NotNull(fabric.Error(true));
        fabric.Composition = "Unknown";
        Assert.Null(fabric.Error(true));
        fabric.Declared = false;
        Assert.NotNull(fabric.Error(true));
    }
    [Fact]
    public void PublishedClothingRequiresDamageDetailsEvenWhenCompositionIsUnknown()
    {
        fabric.Category = Details.Clothing;
        fabric.Size = "L";
        fabric.Composition = fabric.Evidence = "Unknown";
        fabric.GarmentType = "Jacket";
        fabric.Condition = "Broken zip";
        fabric.DamageLocation = "Centre front";
        fabric.UsableParts = "Back and sleeves";
        Assert.Null(fabric.Error(true));
        foreach (var field in new[] { nameof(Details.Condition), nameof(Details.GarmentType),
            nameof(Details.Size), nameof(Details.DamageLocation), nameof(Details.UsableParts) })
        {
            var property = typeof(Details).GetProperty(field)!;
            var value = property.GetValue(fabric);
            property.SetValue(fabric, " ");
            Assert.NotNull(fabric.Error(true));
            property.SetValue(fabric, value);
        }
    }

    [Fact]
    public void Rounding()
    {
        Assert.Equal(.63m, market.Fee(12.50m, true));
        Assert.Equal(1.88m, market.Fee(12.50m, false));
    }
    [Fact]
    public void DeclineThenRetryAndCancelOnlyOnce()
    {
        using var db = Open();
        var service = Service(db);
        var token = service.Get(a.Id).Token;
        Assert.False(service.Place(a, token, "Collection", null, true));
        Assert.Equal("Failed", db.Set<Payment>().Single().Status);
        Assert.Equal(1, db.Listings.Single().Stock);
        Assert.True(service.Place(a, token, "Collection", null, false));
        Assert.Throws<Rule>(() => service.Place(a, token, "Collection", null, false));
        var id = db.Orders.Single().Id;
        Assert.Throws<Rule>(() => service.Move(b.Id, id, "Cancel"));
        service.Move(a.Id, id, "Cancel");
        Assert.Throws<Rule>(() => service.Move(seller.Id, id, "Cancel"));
        Assert.Equal(1, db.Listings.Single().Stock);
        Assert.Equal("Refunded", db.Orders.Single().Payment.Status);
    }
    [Fact]
    public async Task LastUnit()
    {
        using var read = Open();
        using var barrier = new Barrier(2);
        Task<bool> Buy(Member u)
        {
            var token = Service(read).Get(u.Id).Token;
            return Task.Run(() =>
            {
                using var db = Open();
                barrier.SignalAndWait(TimeSpan.FromSeconds(10));
                try
                {
                    return Service(db).Place(u, token, "Collection", null, false);
                }
                catch (Rule) { return false; }
            });
        }
        var results = await Task.WhenAll(Buy(a), Buy(b));
        Assert.Single(results, x => x);
        using var check = Open();
        Assert.Single(check.Orders);
        Assert.Equal(0, check.Listings.Single().Stock);
    }
    [Fact]
    public void TooMany()
    {
        using var db = Open();
        var s = Service(db);
        db.Picks.First(p => p.UserId == a.Id).Quantity = 2;
        db.SaveChanges();
        Assert.Throws<Rule>(() => s.Place(a, s.Get(a.Id).Token, "Collection", null, false));
        Assert.Empty(db.Orders);
    }
    [Fact]
    public void Annual()
    {
        using var db = Open();
        var s = Service(db);
        s.Place(a, s.Get(a.Id).Token, "Collection", null, false);
        var order = db.Orders.Single();
        s.Move(seller.Id, order.Id, "Ready");
        s.Move(a.Id, order.Id, "Completed");
        var year = Contest.Local(order.Completed!.Value).Year;
        Assert.Empty(Report.For(db.Orders, year - 1).Sales);
        var report = Report.For(db.Orders, year);
        Assert.Contains("11.87 SEK", report.Summary);
        Assert.Contains("1 kg sold", report.Summary);
        Assert.Contains("0.63 SEK", report.Summary);
    }
    [Fact]
    public void StudentWindowApprovalAndVotes()
    {
        using var db = Open();
        var s = new Competitions(db);
        var now = DateTime.UtcNow;
        var c = new Contest { Open = now, Close = now.AddDays(1), Start = now.AddDays(2), End = now.AddDays(3) };
        var project = new Listing { OwnerId = a.Id, State = "Portfolio" };
        db.AddRange(c, project);
        db.SaveChanges();
        a.Verified = false;
        Assert.Throws<Rule>(() => s.Enter(a, c.Id, project.Id, "story", now));
        a.Verified = true;
        Assert.Throws<Rule>(() => s.Enter(a, c.Id, project.Id, "story", c.Close));
        s.Enter(a, c.Id, project.Id, "story", now);
        Assert.Throws<Rule>(() => s.Enter(a, c.Id, project.Id, "story", now));
        var e = s.Entries.Single();
        Assert.Throws<Rule>(() => s.Cast(b, e.Id, c.Start));
        e.Approved = true;
        db.SaveChanges();
        Assert.Throws<Rule>(() => s.Cast(a, e.Id, c.Start));
        Assert.Throws<Rule>(() => s.Cast(b, e.Id, c.End));
        s.Cast(b, e.Id, c.Start);
        Assert.Throws<Rule>(() => s.Cast(b, e.Id, c.Start));
        Assert.Equal(1, Competitions.Score(s.Entries.Single()));
    }

    [Fact]
    public void MixedCartSplitsOrdersAndRefundsOnlyCancelledShare()
    {
        using var db = Open();
        var jacket = new Listing { OwnerId = b.Id, State = "Published", Price = 100, Stock = 2 };
        db.Add(new Selection { UserId = a.Id, Listing = jacket, Quantity = 1 });
        db.SaveChanges();
        var checkout = Service(db);
        var bag = checkout.Get(a.Id);
        Assert.Equal(15.63m, bag.Fees);
        checkout.Place(a, bag.Token, "Shipping", "Demo address", false);
        var orders = db.Orders.ToList();
        Assert.Equal(2, orders.Count);
        var payment = db.Set<Payment>().Single();
        Assert.Equal(112.50m, payment.Amount);
        checkout.Move(b.Id, orders.Single(o => o.Seller == b.Id).Id, "Cancel");
        Assert.Equal(100, payment.Refunded);
        Assert.Equal("Partially refunded", payment.Status);
        Assert.Equal(2, jacket.Stock);
        Assert.Equal(0, db.Listings.Single(l => l.Material).Stock);
    }

    [Fact]
    public void StalePriceNeedsFreshConfirmation()
    {
        using var db = Open();
        var checkout = Service(db);
        var token = checkout.Get(a.Id).Token;
        var item = db.Listings.Single();
        item.Price++;
        item.Version = Guid.NewGuid();
        db.SaveChanges();
        Assert.Throws<Rule>(() => checkout.Place(a, token, "Collection", null, false));
        Assert.Empty(db.Orders);
    }

    [Fact]
    public void TiesUseSubmissionOrderAndSuspendedVotesAreExcluded()
    {
        var first = new Entry { Id = 1, Approved = true, Listing = new Listing { Owner = a } };
        var second = new Entry { Id = 2, Approved = true, Listing = new Listing { Owner = a } };
        var contest = new Contest { Entries = [second, first] };
        second.Votes.Add(new Vote { Voter = b, VoterId = b.Id });
        Assert.Equal(second, Competitions.PublicEntries(contest, true).First());
        b.Suspended = true;
        Assert.Equal(first, Competitions.PublicEntries(contest, true).First());
    }
}
