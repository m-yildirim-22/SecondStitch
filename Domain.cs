global using Microsoft.EntityFrameworkCore;
global using Microsoft.AspNetCore.Identity;
global using System.ComponentModel.DataAnnotations;
global using Microsoft.AspNetCore.Mvc;
global using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using System.Text.RegularExpressions;

public class Member : IdentityUser
{
    public string? DemoKey { get; set; }
    public string Name { get; set; } = "";
    public string Role { get; set; } = "";
    public string? Bio { get; set; }
    public string? Institution { get; set; }
    public bool Verified { get; set; }
    public bool Suspended { get; set; }
    public DateTime Joined { get; set; } = DateTime.UtcNow;
    public bool Eligible => Role == "Designer" && !Suspended && Verified && Institution != null;
    public bool CanBuy(Listing l) => !Suspended && Id != l.OwnerId && (Role == "Designer" || Role == "Buyer" && !l.Material);
    public bool CanEdit(Listing l) => !Suspended && (Id == l.OwnerId || Role == "Admin");
}
public class Details
{
    // Retain the original category key so existing garments remain searchable and editable.
    public const string Clothing = "Garment for disassembly";
    public static string CategoryLabel(string category) =>
        category == Clothing ? "Clothing for Upcycling" : category;
    public static readonly string[] Categories = ["Fabric remnant", "Roll end", "Sample yardage", "Offcut", Clothing, "Other"];
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string Category { get; set; } = "";
    public string Size { get; set; } = "";
    public string Materials { get; set; } = "";
    public string? Care { get; set; }
    public string? Process { get; set; }
    public int? SourceId { get; set; }
    public string? Composition { get; set; }
    public string? Evidence { get; set; }
    public string? Color { get; set; }
    public int? Gsm { get; set; }
    public string? GarmentType { get; set; }
    public string? DamageLocation { get; set; }
    public string? UsableParts { get; set; }
    public string? Condition { get; set; }
    public string? Origin { get; set; }
    public string? Finish { get; set; }
    public bool Declared { get; set; }
    public string Location { get; set; } = "Borås";
    public string Delivery { get; set; } = "Both";
    public string? Pickup { get; set; }
    public string Unit { get; set; } = "piece";
    public int Minimum { get; set; } = 1;
    public int Stock { get; set; } = 1;
    public decimal Price { get; set; }
    public string State { get; set; } = "Draft";
    public string? Error(bool material)
    {
        if (State is not ("Draft" or "Published" or "Archived" or "Portfolio") || Delivery is not ("Both" or "Collection" or "Shipping") || Stock is < 0 or > 100000 || Minimum < 1 || Stock > 0 && Minimum > Stock || Price < 0 || Price > 1000000 || decimal.Round(Price, 2) != Price || State == "Published" && Price == 0)
            return "Check status, delivery, stock, minimum and price (two decimal places).";
        if (!material)
            return string.IsNullOrWhiteSpace(Process) || string.IsNullOrWhiteSpace(Care) || Unit != "piece" || Minimum != 1 ? "Describe your process and care instructions." : null;
        if (State == "Portfolio" || !Categories.Contains(Category) || !Declared || Unit is not ("piece" or "lot" or "m" or "kg") || Gsm <= 0 || Evidence is not ("Label" or "Supplier declaration" or "Unknown") || new[] { Composition, Color, Condition, Origin, Finish }.Any(string.IsNullOrWhiteSpace))
            return "Complete material specifications and declaration. Use Unknown if unsure.";
        if (Category == Clothing && State == "Published" &&
            new[] { GarmentType, Size, DamageLocation, UsableParts }.Any(string.IsNullOrWhiteSpace))
            return "Describe the garment type, size, damage location and usable parts before publishing.";
        if (Composition!.Contains('%'))
        {
            var matches = Regex.Matches(Composition, @"(?<![\d.,+\-])[0-9]{1,3}(?:\.[0-9]{1,2})?(?=\s*%)");
            if (matches.Count != Composition.Count(x => x == '%') || matches.Sum(x => decimal.Parse(x.Value)) != 100)
                return "Fiber percentages must total 100%.";
        }
        return null;
    }
}
public class Listing : Details
{
    public string? DemoKey { get; set; }
    public int Id { get; set; }
    public string OwnerId { get; set; } = "";
    public Member Owner { get; set; } = null!;
    public bool Material { get; set; }
    public bool Hidden { get; set; }
    public bool Sample { get; set; }
    public string Photos { get; set; } = "";
    [ConcurrencyCheck] public Guid Version { get; set; } = Guid.NewGuid();
    public string CategoryName => Material ? CategoryLabel(Category) : Category;
    public bool Visible => !Hidden && !Owner.Suspended && State is "Published" or "Portfolio";
    public string Status => Hidden ? "Suspended" : State == "Portfolio" ? "Portfolio only" : State == "Published" ? (Stock < Minimum ? "Sold out" : "Available to buy") : State;
    public bool Available => Visible && State == "Published" && Stock >= Minimum;
}
public class Selection
{
    public int Id { get; set; }
    public string UserId { get; set; } = "";
    public int ListingId { get; set; }
    public Listing Listing { get; set; } = null!;
    public bool Saved { get; set; }
    public int Quantity { get; set; }
    public Guid Version { get; set; }
}
public class Payment
{
    public int Id { get; set; }
    public Guid Token { get; set; }
    public decimal Amount { get; set; }
    public string Buyer { get; set; } = "";
    public string Status { get; set; } = "";
    public decimal Refunded { get; set; }
}
public class Order
{
    public int Id { get; set; }
    public Payment Payment { get; set; } = null!;
    public string Seller { get; set; } = "";
    public string Method { get; set; } = "";
    public string Address { get; set; } = "";
    public string Status { get; set; } = "Placed";
    public DateTime? Completed { get; set; }
    public List<OrderItem> Items { get; set; } = [];
    public decimal Total => Items.Sum(i => i.Price * i.Quantity);
    public decimal Fees => Items.Sum(i => i.Fee);
    public string Next => Status == "Placed" ? (Method == "Shipping" ? "Shipped" : "Ready") : "Completed";
}
public class OrderItem
{
    public int Id { get; set; }
    public int ListingId { get; set; }
    public string Title { get; set; } = "";
    public string Unit { get; set; } = "";
    public string? Instructions { get; set; }
    public int Quantity { get; set; }
    public decimal Price { get; set; }
    public decimal Fee { get; set; }
}
public class Contest
{
    public string? DemoKey { get; set; }
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Theme { get; set; } = "";
    public string Description { get; set; } = "";
    public string Rules { get; set; } = "";
    public string Prize { get; set; } = "";
    public DateTime Open { get; set; }
    public DateTime Close { get; set; }
    public DateTime Start { get; set; }
    public DateTime End { get; set; }
    public List<Entry> Entries { get; set; } = [];
    public string Phase(DateTime now) => now < Open ? "Upcoming" : now < Close ? "Submissions" : now < Start ? "Review" : now < End ? "Voting" : "Results";
    public static DateTime Local(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), TimeZoneInfo.FindSystemTimeZoneById("Europe/Stockholm"));
}
public class Entry
{
    public int Id { get; set; }
    public int ContestId { get; set; }
    public int ListingId { get; set; }
    public Listing Listing { get; set; } = null!;
    public string Designer { get; set; } = "";
    public string Title { get; set; } = "";
    public string Photos { get; set; } = "";
    public string Story { get; set; } = "";
    public bool Approved { get; set; }
    public List<Vote> Votes { get; set; } = [];
    public bool Public => Approved && Listing.Owner.Eligible && !Listing.Hidden;
}
public class Vote
{
    public int Id { get; set; }
    public int ContestId { get; set; }
    public string VoterId { get; set; } = "";
    public Member Voter { get; set; } = null!;
}
public class Store : IdentityDbContext<Member>
{
    public Store(DbContextOptions<Store> options) : base(options) { }
    protected Store(DbContextOptions options) : base(options) { }
    public DbSet<Listing> Listings => Set<Listing>();
    public DbSet<Selection> Picks => Set<Selection>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<Contest> Contests => Set<Contest>();
    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.Entity<Member>().HasIndex(x => x.DemoKey).IsUnique();
        b.Entity<Listing>().HasIndex(x => x.DemoKey).IsUnique();
        b.Entity<Contest>().HasIndex(x => x.DemoKey).IsUnique();
        b.Entity<Listing>().Navigation(l => l.Owner).AutoInclude();
        b.Entity<Selection>().Navigation(p => p.Listing).AutoInclude();
        b.Entity<Order>().Navigation(o => o.Payment).AutoInclude();
        b.Entity<Order>().Navigation(o => o.Items).AutoInclude();
        b.Entity<Selection>().HasIndex(p => new { p.UserId, p.ListingId, p.Saved }).IsUnique();
        b.Entity<Payment>().HasIndex(p => p.Token).IsUnique();
        b.Entity<Entry>().HasIndex(e => new { e.ContestId, e.Designer }).IsUnique();
        b.Entity<Vote>().HasIndex(v => new { v.ContestId, v.VoterId }).IsUnique();
    }
}
