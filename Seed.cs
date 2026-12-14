public static class Seed
{
    public static async Task Run(IServiceProvider sp)
    {
        var db = sp.GetRequiredService<Store>();
        if (db.Users.Any())
            return;
        using var tx = db.Database.BeginTransaction();
        var users = sp.GetRequiredService<UserManager<Member>>();
        var password = Environment.GetEnvironmentVariable("DEMO_PASSWORD") ?? "Local-1" + Guid.NewGuid().ToString("N") + "!";
        if (Environment.GetEnvironmentVariable("DEMO_PASSWORD") == null)
            Console.WriteLine($"Local demo password (first run only): {password}");
        async Task<Member> Add(string alias, string name, string role)
        {
            var email = alias + "@stitch.test";
            var u = new Member { UserName = email, Email = email, Name = name, Role = role, Verified = role == "Designer", Institution = role == "Designer" ? "West Loom School" : null, Bio = role == "Designer" ? "I work with reclaimed workwear and simple, generous silhouettes in Borås." : "Small textile studio in Borås offering leftover lengths from local production." };
            var result = await users.CreateAsync(u, password);
            if (!result.Succeeded || !(await users.AddToRoleAsync(u, role)).Succeeded)
                throw new Exception("Check demo password complexity.");
            return u;
        }
        await Add("admin", "Moderator", "Admin");
        await Add("buyer", "Sam Lind", "Buyer");
        var seller = await Add("seller", "Väv Studio", "Material Seller");
        var lea = await Add("lea", "Lea Berg", "Designer");
        var ava = await Add("ava", "Ava Holm", "Designer");
        Listing Make(Member u, int photo, string title, string category, string fabric, string size, int price, string story)
        {
            bool raw = u == seller;
            var l = new Listing { Title = title, Category = category, Owner = u, Material = raw, Photos = $"/{photo}.jpg", Sample = true, Description = story, Materials = fabric, Size = size, Price = price, Stock = raw ? 12 : 2, Unit = raw ? "m" : "piece", State = "Published", Process = raw ? null : story, Care = "Gentle wash at 30°C", Pickup = "Arrange collection at Studio 4, Example Lane, Borås." };
            if (raw)
            {
                l.Declared = true;
                l.Finish = "Unknown";
                l.Composition = photo == 0 ? "100% linen" : "100% cotton";
                l.Color = photo == 0 ? "Assorted earthy solids" : "Rust, ribbed";
                l.Evidence = "Label";
                l.Condition = "Unwashed, frayed edge outside usable width";
                l.Origin = "Production surplus";
            }
            db.Add(l);
            db.SaveChanges();
            return l;
        }
        var bag = Make(ava, 3, "Olive canvas carryall", "Bags", "Reclaimed cotton canvas", "38 × 30 cm", 540, "I cut surplus tent panels into a soft shoulder bag and reinforced the seams with the original webbing.");
        Make(seller, 2, "Rust cotton corduroy", "Roll end", "Corduroy", "145 cm wide", 85, "Fine wale corduroy with a soft pile for structured trousers and accessories.");
        var coat = Make(lea, 1, "Patchwork chore jacket", "Outerwear", "Secondhand denim", "M", 1250, "I pieced worn jeans into a relaxed jacket, keeping the faded areas for contrast.");
        Make(seller, 0, "Washed linen remnants", "Fabric remnant", "Linen", "140 cm wide", 110, "A mixed palette of linen from a small interiors run. Sold in consecutive one-metre cuts.");
        var now = DateTime.UtcNow;
        foreach (var (title, offset) in new[] { ("Second skin", 0), ("Everyday objects", -14), ("Local colour", -40) })
        {
            var start = now.AddDays(offset - 2);
            var c = new Contest { Title = title, Theme = "Workwear reimagined", Description = "Turn discarded textiles into something made for daily life.", Rules = "Explain the original use and include a finished photograph. Existing materials welcome.", Prize = "A studio tool kit (demo)", Open = start, Close = start.AddDays(10), Start = start.AddDays(12), End = start.AddDays(24) };
            if (offset != 0)
            foreach (var l in new[] { coat, bag })
                c.Entries.Add(new()
                {
                    Designer = l.OwnerId,
                    Listing = l,
                    Title = l.Title,
                    Photos = l.Photos,
                    Story = l.Process!,
                    Approved = true
                });
            db.Add(c);
        }
        db.SaveChanges();
        tx.Commit();
    }
}
