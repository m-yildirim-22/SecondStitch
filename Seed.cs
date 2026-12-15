public sealed class DemoIdentityException(string alias, string operation, IdentityResult failure)
    : Exception($"Demo account {alias} failed during {operation} ({string.Join(", ", failure.Errors.Select(e => e.Code))}).");

public static class Seed
{
    const string Showcase = "boras-remade";

    public static async Task Run(IServiceProvider services, string? password)
    {
        if (string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException("Set DEMO_PASSWORD before enabling SeedDemoData.");

        var db = services.GetRequiredService<Store>();
        var users = services.GetRequiredService<UserManager<Member>>();
        await using var tx = await db.Database.BeginTransactionAsync();
        // Serialize overlapping Render deployments. SQLite takes a write lock at transaction start.
        if (db.Database.IsNpgsql())
            await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(726419038)");

        var legacy = db.Database.IsSqlite()
            ? await db.Listings.Where(l => l.Sample && l.DemoKey == null).ToListAsync()
            : new List<Listing>();

        async Task<Member> Account(string alias, string name, string role, string bio)
        {
            var known = await db.Users.SingleOrDefaultAsync(u => u.DemoKey == alias);
            if (known != null)
                return known;

            var email = alias + "@stitch.test";
            var existing = await users.FindByEmailAsync(email);
            // Old SQLite fixtures had random IDs. Never identify an account by email alone.
            if (existing != null && existing.DemoKey == null && existing.Role == role &&
                existing.UserName == email && existing.Name == name &&
                await users.IsInRoleAsync(existing, role) && !await users.IsInRoleAsync(existing, "Admin") &&
                IsLegacy(existing, alias, legacy))
            {
                existing.DemoKey = alias;
                existing.Bio = bio;
                return existing;
            }

            for (int n = 1; await users.FindByEmailAsync(email) != null || await users.FindByNameAsync(email) != null; n++)
                email = alias + (n == 1 ? ".demo" : $".demo{n}") + "@stitch.test";
            var member = new Member
            {
                DemoKey = alias, Email = email, UserName = email, Name = name, Role = role, Bio = bio,
                Verified = role == "Designer", Institution = role == "Designer" ? "West Loom School (fictional)" : null
            };
            var result = await users.CreateAsync(member, password);
            if (!result.Succeeded)
                throw new DemoIdentityException(alias, "account creation", result);
            var assignment = await users.AddToRoleAsync(member, role);
            if (!assignment.Succeeded)
                throw new DemoIdentityException(alias, "role assignment", assignment);
            return member;
        }

        var lea = await Account("lea", "Lea Berg", "Designer",
            "I study garment construction in Borås. I keep old hems, faded knees and selvedges visible in my workwear, then test each pattern in softer shirting.");
        var ava = await Account("ava", "Ava Holm", "Designer",
            "My Borås studio starts with the things I carry by bike. I turn tent panels and upholstery offcuts into small bags and study woven forms in leftover felt.");
        var mill = await Account("seller", "Väv Studio", "Material Seller",
            "We make small runs of shirts and table linen in Borås. Our cutting room measures the last few metres of each roll and lists them here by usable width.");
        var repair = await Account("repair", "Nål & Fjäll", "Material Seller",
            "Our fictional Borås workshop repairs workwear and camping gear. We separate sturdy panels from worn seams and sort upholstery remnants by colour.");
        await Account("buyer", "Sam Lind", "Buyer", "I collect practical pieces for everyday life in Borås.");

        var items = await db.Listings.Where(l => l.DemoKey != null).ToDictionaryAsync(l => l.DemoKey!);
        var added = new HashSet<string>();
        foreach (var (key, sample) in DemoCatalog.Create(mill, repair, lea, ava))
        {
            if (items.ContainsKey(key))
                continue;
            var old = legacy.SingleOrDefault(l => l.OwnerId == sample.Owner.Id && l.Title == sample.Title);
            if (old != null)
            {
                // Keep stock, price, publication state and all order references.
                // Reuse the WebP of the same photograph in old demo snapshots as well.
                if (!old.Material && old.Photos is "/1.jpg" or "/3.jpg")
                {
                    var snapshots = await db.Set<Entry>()
                        .Where(e => e.ListingId == old.Id && e.Designer == old.OwnerId && e.Photos == old.Photos)
                        .ToListAsync();
                    foreach (var snapshot in snapshots)
                        snapshot.Photos = sample.Photos;
                }
                old.DemoKey = key;
                old.Photos = sample.Photos;
                old.Description = sample.Description;
                old.Process = sample.Process;
                old.Materials = sample.Materials;
                old.Size = sample.Size;
                old.Color = sample.Color;
                old.Gsm = sample.Gsm;
                old.Care = sample.Care;
                old.Condition = sample.Condition;
                old.Origin = sample.Origin;
                old.Version = Guid.NewGuid();
            }
            else
            {
                sample.Sample = true;
                sample.DemoKey = key;
                db.Add(sample);
            }
            added.Add(key);
            items.Add(key, old ?? sample);
        }
        await db.SaveChangesAsync();
        foreach (var (piece, fabric) in DemoCatalog.Sources)
        {
            var item = items[piece];
            if (added.Contains(piece) && item.SourceId == null)
                item.SourceId = items[fabric].Id;
        }

        var contest = await db.Contests.Include(c => c.Entries).SingleOrDefaultAsync(c => c.DemoKey == Showcase);
        if (contest == null)
        {
            var now = DateTime.UtcNow;
            contest = new Contest
            {
                DemoKey = Showcase, Title = "Borås Remade", Theme = "From the workshop to the street",
                Description = "Two student designs give hard-wearing textiles a second life. Which piece would you take out tomorrow?",
                Rules = "Show how an existing seam, pocket or strap shaped your design. No purchase required.",
                Prize = "A fictional studio day and pattern-cutting kit (demo only)",
                Open = now.AddDays(-15), Close = now.AddDays(-2), Start = now.AddDays(-1), End = now.AddDays(180)
            };
            db.Add(contest);
        }
        foreach (var piece in new[] { items["jacket"], items["carryall"] })
        {
            if (!piece.Sample || !piece.Owner.Eligible || contest.Entries.Any(e => e.Designer == piece.OwnerId))
                continue;
            contest.Entries.Add(new Entry
            {
                Listing = piece, Designer = piece.OwnerId, Title = piece.Title, Photos = piece.Photos,
                Story = $"{piece.Materials}. {piece.Description} {piece.Process}", Approved = true
            });
        }
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    private static bool IsLegacy(Member user, string alias, List<Listing> samples) => alias switch
    {
        "lea" => samples.Any(l => l.OwnerId == user.Id && l.Photos == "/1.jpg"),
        "ava" => samples.Any(l => l.OwnerId == user.Id && l.Photos == "/3.jpg"),
        "seller" => samples.Any(l => l.OwnerId == user.Id && l.Photos == "/0.jpg"),
        "buyer" => user.Bio == "Small textile studio in Borås offering leftover lengths from local production."
            && samples.Any(l => l.Photos == "/0.jpg" && Math.Abs((l.Owner.Joined - user.Joined).TotalMinutes) < 1),
        _ => false
    };
}
