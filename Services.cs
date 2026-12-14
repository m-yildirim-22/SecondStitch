using SkiaSharp;
using System.Security.Cryptography;
using System.Text;
public class Market
{
    public decimal MaterialRate { get; set; }
    public decimal CreationRate { get; set; }
    public decimal AnnualSEK { get; set; }
    public string Campus { get; set; } = "";
    public decimal Fee(decimal total, bool material) => decimal.Round(total * (material ? MaterialRate : CreationRate), 2, MidpointRounding.AwayFromZero);
}
public interface IPaymentService
{
    Payment Pay(string user, decimal amount, Guid token, bool fail);
    void Refund(Payment payment, decimal amount);
}
public class DemoPayment : IPaymentService
{
    public Payment Pay(string user, decimal amount, Guid token, bool fail) => new() { Buyer = user, Amount = amount, Token = token, Status = fail ? "Failed" : "Paid" };
    public void Refund(Payment p, decimal amount)
    {
        p.Refunded += amount;
        p.Status = p.Refunded == p.Amount ? "Refunded" : "Partially refunded";
    }
}
public class Rule(string message) : Exception(message);
public record Basket(List<Selection> Rows, Market Config)
{
    public Guid Token => new(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join(",", Rows.Select(p => $"{p.Id}:{p.Quantity}:{p.Listing.Version}"))))[..16]);
    public decimal Total => Rows.Sum(p => p.Quantity * p.Listing.Price);
    public decimal Fees => Rows.Sum(p => Config.Fee(p.Quantity * p.Listing.Price, p.Listing.Material));
    public IEnumerable<string> Methods => new[] { "Shipping", "Collection" }.Where(m => Rows.All(p => p.Listing.Delivery == "Both" || p.Listing.Delivery == m));
}
public class Checkout(Store db, Market market, IPaymentService payments)
{
    public Basket Get(string uid) => new(db.Picks.Where(p => p.UserId == uid && !p.Saved).OrderBy(p => p.Id).ToList(), market);
    public bool Place(Member user, Guid token, string method, string? address, bool fail)
    {
        using var tx = db.Database.BeginTransaction();
        var bag = Get(user.Id);
        if (bag.Rows.Count == 0 || bag.Token != token || db.Set<Payment>().Any(p => p.Token == token))
            throw new Rule("Cart changed or checkout already submitted. Refresh your cart.");
        if (!bag.Methods.Contains(method) || method == "Shipping" && string.IsNullOrWhiteSpace(address))
            throw new Rule("Choose an available method and include your shipping address.");
        var payment = payments.Pay(user.Id, bag.Total, token, fail);
        foreach (var group in bag.Rows.GroupBy(p => p.Listing.OwnerId))
        {
            var order = new Order { Seller = group.Key, Payment = payment, Method = method, Address = method == "Shipping" ? address! : "" };
            foreach (var row in group)
            {
                var l = row.Listing;
                if (!user.CanBuy(l) || !l.Available || row.Quantity < l.Minimum || row.Quantity > l.Stock || l.Price <= 0)
                    throw new Rule("Item unavailable or insufficient stock. Update your cart.");
                if (fail)
                    continue;
                order.Items.Add(new()
                {
                    ListingId = l.Id,
                    Title = l.Title,
                    Unit = l.Unit,
                    Instructions = l.Pickup ?? l.Location,
                    Quantity = row.Quantity,
                    Price = l.Price,
                    Fee = market.Fee(l.Price * row.Quantity, l.Material)
                });
                l.Stock -= row.Quantity;
                l.Version = Guid.NewGuid();
                db.Remove(row);
            }
            if (!fail)
                db.Add(order);
        }
        if (fail)
        {
            payment.Token = Guid.NewGuid();
            db.Add(payment);
        }
        db.SaveChanges();
        tx.Commit();
        return !fail;
    }
    public void Move(string uid, int id, string action)
    {
        using var tx = db.Database.BeginTransaction();
        var order = db.Orders.SingleOrDefault(o => o.Id == id && (o.Seller == uid || o.Payment.Buyer == uid)) ?? throw new Rule("Order unavailable.");
        if (action == "Cancel" && order.Status == "Placed")
        {
            foreach (var item in order.Items)
            {
                var l = db.Listings.Single(x => x.Id == item.ListingId);
                l.Stock += item.Quantity;
                l.Version = Guid.NewGuid();
            }
            payments.Refund(order.Payment, order.Total);
            order.Status = "Cancelled";
        }
        else if (order.Status is "Placed" or "Ready" or "Shipped" && action == order.Next && (order.Seller == uid || action == "Completed"))
        {
            order.Status = action;
            if (action == "Completed")
                order.Completed = DateTime.UtcNow;
        }
        else
            throw new Rule("Order transition unavailable.");
        db.SaveChanges();
        tx.Commit();
    }
}
public record Report(List<Order> Sales)
{
    public static Report For(IEnumerable<Order> orders, int year) => new(orders.Where(o => o.Completed is DateTime d && Contest.Local(d).Year == year && o.Status == "Completed").ToList());
    public string Summary => $"Completed sales: {Sales.Count}\nSeller proceeds: {Sales.Sum(o => o.Total - o.Fees):F2} SEK\nPlatform fees: {Sales.Sum(o => o.Fees):F2} SEK\n" + string.Join("\n", Sales.SelectMany(o => o.Items).GroupBy(i => i.Unit).Select(g => $"{g.Sum(i => (long)i.Quantity)} {g.Key} sold"));
}
public class Competitions(Store db)
{
    public void Enter(Member user, int contest, int project, string? story, DateTime now)
    {
        using var tx = db.Database.BeginTransaction();
        var l = db.Listings.SingleOrDefault(l => l.Id == project && l.OwnerId == user.Id);
        if (!user.Eligible || l == null || !l.Visible || l.Material || string.IsNullOrWhiteSpace(story) || db.Contests.Find(contest)?.Phase(now) != "Submissions" || db.Set<Entry>().Any(e => e.ContestId == contest && e.Designer == user.Id))
            throw new Rule("Use your public project, verified student account and one entry during submissions.");
        db.Add(new Entry { ContestId = contest, Designer = user.Id, Listing = l, Story = story, Title = l.Title, Photos = l.Photos });
        db.SaveChanges();
        tx.Commit();
    }
    public IQueryable<Entry> Entries => db.Set<Entry>().Include(e => e.Listing).Include(e => e.Votes).ThenInclude(v => v.Voter);
    public void Cast(Member user, int id, DateTime now)
    {
        using var tx = db.Database.BeginTransaction();
        var e = Entries.SingleOrDefault(e => e.Id == id);
        if (user.Suspended || e == null || !e.Public || e.Designer == user.Id || db.Contests.Find(e.ContestId)?.Phase(now) != "Voting" || db.Set<Vote>().Any(v => v.ContestId == e.ContestId && v.VoterId == user.Id))
            throw new Rule("Vote unavailable. Vote once during voting and only for another designer.");
        e.Votes.Add(new()
        {
            VoterId = user.Id,
            ContestId = e.ContestId
        });
        db.SaveChanges();
        tx.Commit();
    }
    public static int Score(Entry e) => e.Votes.Count(v => !v.Voter.Suspended && v.VoterId != e.Designer);
    public static List<Entry> PublicEntries(Contest c, bool closed)
    {
        var entries = c.Entries.Where(e => e.Public);
        return (closed ? entries.OrderByDescending(Score).ThenBy(e => e.Id) : entries.OrderBy(e => e.Id)).ToList();
    }
}
public static class Photos
{
    public static string Store(List<IFormFile> files)
    {
        if (files.Count is < 1 or > 5)
            throw new Rule("Choose one to five photos.");
        var names = new List<string>();
        foreach (var file in files)
        {
            if (file.Length is 0 or > 5000000)
                throw new Rule("Use photos up to 5 MB.");
            using var stream = file.OpenReadStream();
            using var codec = SKCodec.Create(stream);
            if (codec == null || codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png) || (long)codec.Info.Width * codec.Info.Height > 16000000)
                throw new Rule("Use JPEG or PNG up to 16 megapixels.");
            using var pixels = SKBitmap.Decode(codec) ?? throw new Rule("Unreadable image.");
            using var data = pixels.Encode(SKEncodedImageFormat.Jpeg, 88);
            var path = $"/uploads/{Guid.NewGuid():N}.jpg";
            Directory.CreateDirectory("wwwroot/uploads");
            File.WriteAllBytes("wwwroot" + path, data.ToArray());
            names.Add(path);
        }
        return string.Join(",", names);
    }
}
