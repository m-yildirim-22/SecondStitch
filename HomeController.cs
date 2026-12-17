using Microsoft.AspNetCore.Mvc.Filters;
using System.Security.Claims;
public record ProfileEntry(int ContestId, string ContestTitle, Entry Entry);
public record PublicProfile(Member Person, List<Listing> Listings, List<ProfileEntry> Entries);
public record Studio(Member User, List<Listing> Listings, List<Listing> Saved, List<Order> Orders, List<Entry> Entries, List<Member> Accounts, Report Report);
public record Search(string? Q, string? Category, string? Size, string? Designer, decimal? Max, string? Sort);
public record Credentials([EmailAddress] string Email, string Password, string? Name, string? Role);
public class HomeController(Store db, UserManager<Member> users, SignInManager<Member> login, Checkout checkout, Competitions competitions, Market market, Photos images) : Controller
{
    string Uid => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
    Member Me => db.Users.Single(u => u.Id == Uid);
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        ViewBag.Me = Uid == "" ? null : Me;
        ViewBag.Count = db.Picks.Count(p => p.UserId == Uid && !p.Saved);
    }
    public override void OnActionExecuted(ActionExecutedContext c)
    {
        if (c.Exception is Rule or DbUpdateException)
        {
            c.ExceptionHandled = true;
            c.Result = ProblemView(c.Exception is Rule r ? r.Message : "Record changed or already exists. Refresh and retry.");
        }
    }
    IActionResult ProblemView(string message)
    {
        Response.StatusCode = 400;
        return View("Error", message);
    }
    [IgnoreAntiforgeryToken] public IActionResult Error(int code) => View("Error", code switch { 403 => "You don’t have permission.", 404 => "Page not found.", 400 => "Invalid form. Refresh and try again.", _ => "Request unsuccessful. Please try again." });
    [HttpGet] public IActionResult Login() => View("Account", false);
    [HttpGet] public IActionResult Register() => View("Account", true);
    [HttpPost]
    public async Task<IActionResult> Register(Credentials input)
    {
        if (!ModelState.IsValid || string.IsNullOrWhiteSpace(input.Name) || input.Role is not ("Buyer" or "Designer" or "Material Seller"))
            return ProblemView("Enter name, email, password and a valid role.");
        using var tx = db.Database.BeginTransaction();
        var u = new Member { UserName = input.Email, Email = input.Email, Name = input.Name, Role = input.Role };
        var result = await users.CreateAsync(u, input.Password);
        if (!result.Succeeded)
            return ProblemView(string.Join(" ", result.Errors.Select(e => e.Description)));
        if (!(await users.AddToRoleAsync(u, input.Role)).Succeeded)
            return ProblemView("Role unavailable.");
        tx.Commit();
        await login.SignInAsync(u, false);
        return Redirect("/Studio");
    }
    [HttpPost]
    public async Task<IActionResult> Login(Credentials input, string? returnUrl)
    {
        if (ModelState.IsValid && await users.FindByEmailAsync(input.Email) is { Suspended: false } u && (await login.PasswordSignInAsync(u, input.Password, false, true)).Succeeded)
            return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl! : "/Studio");
        return ProblemView("Sign in failed. Check your credentials or try again later.");
    }
    [Authorize, HttpPost]
    public async Task<IActionResult> Logout()
    {
        await login.SignOutAsync();
        return Redirect("/");
    }
    IEnumerable<Listing> Catalog() => db.Listings.OrderByDescending(l => l.Id).AsEnumerable().Where(l => l.Visible);
    public IActionResult Index() => View(Catalog().Where(l => l.Available).Take(8).ToList());
    public IActionResult Materials(Search input) => Browse(input, true);
    public IActionResult Creations(Search input) => Browse(input, false);
    IActionResult Browse(Search input, bool material)
    {
        ViewBag.Raw = material;
        if (material && input.Category == Details.Clothing)
            input = input with { Category = Details.CategoryLabel(Details.Clothing) };
        ViewBag.Filter = input;
        bool Has(string value, string? term) => value.Contains(term ?? "", StringComparison.OrdinalIgnoreCase);
        var rows = Catalog().Where(l => l.Material == material && l.State == "Published"
            && Has($"{l.Title} {l.Description} {l.Color} {l.Materials} {l.Composition} {l.CategoryName} " +
                   $"{l.GarmentType} {l.Condition} {l.DamageLocation} {l.UsableParts}", input.Q)
            && Has(l.CategoryName, input.Category) && Has(l.Size, input.Size)
            && Has(l.Owner.Name, input.Designer) && (input.Max == null || l.Price <= input.Max));
        return View("Browse", (input.Sort switch
        {
            "Low" => rows.OrderBy(l => l.Price),
            "High" => rows.OrderByDescending(l => l.Price),
            _ => rows
        }).ToList());
    }
    public IActionResult Designers() => View(db.Users.Where(u => u.Role == "Designer" && !u.Suspended).ToList());
    public IActionResult Profile(string id)
    {
        var u = db.Users.SingleOrDefault(u => u.Id == id && !u.Suspended && (u.Role == "Designer" || u.Role == "Material Seller"));
        if (u == null)
            return NotFound();
        var listings = db.Listings.Where(l => l.OwnerId == id).OrderByDescending(l => l.Id)
            .AsEnumerable().Where(l => l.Visible).ToList();
        var entries = (from entry in db.Set<Entry>().Include(e => e.Listing)
                       join contest in db.Contests on entry.ContestId equals contest.Id
                       where entry.Designer == id && entry.Approved
                       orderby contest.Open descending
                       select new ProfileEntry(contest.Id, contest.Title, entry))
            .AsEnumerable().Where(row => row.Entry.Public).ToList();
        return View(new PublicProfile(u, listings, entries));
    }
    public IActionResult Item(int id)
    {
        var l = db.Listings.SingleOrDefault(l => l.Id == id);
        if (l == null || !l.Visible && !(Uid != "" && Me.CanEdit(l)))
            return NotFound();
        ViewBag.Saved = db.Picks.Any(p => p.Saved && p.UserId == Uid && p.ListingId == id);
        ViewBag.Source = l.SourceId is int source ? db.Listings.SingleOrDefault(s => s.Id == source && s.Material) : null;
        return View(l);
    }
    [Authorize, HttpPost]
    public IActionResult UpdateProfile(string name, string? bio, string? institution)
    {
        if (string.IsNullOrWhiteSpace(name))
            return ProblemView("Name required.");
        var u = Me;
        u.Name = name;
        u.Bio = bio;
        if (u.Role == "Designer" && u.Institution != institution)
        {
            u.Institution = institution;
            u.Verified = false;
        }
        db.SaveChanges();
        return Redirect("/Studio");
    }
    Listing Editable(int id)
    {
        var u = Me;
        if (id == 0 && u.Role != "Admin")
            return new()
            {
                Owner = u,
                OwnerId = u.Id,
                Material = u.Role == "Material Seller"
            };
        var l = db.Listings.SingleOrDefault(l => l.Id == id);
        return l != null && u.CanEdit(l) ? l : throw new Rule("Listing unavailable.");
    }
    [Authorize(Roles = "Designer,Material Seller,Admin"), HttpGet]
    public IActionResult Edit(int id)
    {
        var l = Editable(id);
        ViewBag.Raw = l.Material;
        ViewBag.Version = l.Version;
        ViewBag.New = id == 0;
        ViewBag.Campus = market.Campus;
        return View(l);
    }
    [Authorize(Roles = "Designer,Material Seller,Admin"), HttpPost, RequestSizeLimit(26000000)]
    public async Task<IActionResult> Edit(int id, Details input, Guid version, List<IFormFile> photos)
    {
        var l = Editable(id);
        if (!ModelState.IsValid)
            return ProblemView("Check required fields and numeric values.");
        if (id != 0 && version != l.Version)
            throw new Rule("Listing changed. Reload before editing.");
        if (!l.Material || input.Category != Details.Clothing)
            input.GarmentType = input.DamageLocation = input.UsableParts = null;
        if (input.Error(l.Material) is string error)
            return ProblemView(error);
        if (input.SourceId != null && (l.Material || !Catalog().Any(s => s.Material && s.Id == input.SourceId)))
            return ProblemView("Choose a public material ID.");
        if (id == 0)
            db.Add(l);
        db.Entry(l).CurrentValues.SetValues(input);
        if (photos.Count > 0 || id == 0)
            l.Photos = await images.StoreAsync(photos, HttpContext.RequestAborted);
        l.Version = Guid.NewGuid();
        db.SaveChanges();
        return Redirect("/Studio");
    }
    [Authorize(Roles = "Buyer,Designer"), HttpPost]
    public IActionResult Pick(int id, int quantity, bool saved)
    {
        using var tx = db.Database.BeginTransaction();
        var p = db.Picks.SingleOrDefault(p => p.UserId == Uid && p.ListingId == id && p.Saved == saved);
        if (!ModelState.IsValid)
            return ProblemView("Invalid quantity.");
        if (p != null && (saved || quantity == 0))
            db.Remove(p);
        else
        {
            var l = db.Listings.SingleOrDefault(l => l.Id == id);
            if (l == null || !l.Available || !Me.CanBuy(l) || !saved && (quantity < l.Minimum || quantity > l.Stock))
                throw new Rule("Check permission and available quantity.");
            if (p == null)
            {
                p = new()
                {
                    Listing = l,
                    UserId = Uid,
                    Saved = saved
                };
                db.Add(p);
            }
            p.Quantity = quantity;
            p.Version = l.Version;
        }
        db.SaveChanges();
        tx.Commit();
        return Redirect(saved ? "/Studio" : "/Cart");
    }
    [Authorize(Roles = "Buyer,Designer")] public IActionResult Cart() => View(checkout.Get(Uid));
    [Authorize(Roles = "Buyer,Designer"), HttpPost]
    public IActionResult Pay(Guid token, string method, string? address, bool fail)
    {
        var paid = checkout.Place(Me, token, method, address, fail);
        TempData["Notice"] = paid ? "Demo payment approved. No real charge." : "Demo payment declined. No stock changed.";
        return Redirect(paid ? "/Studio" : "/Cart");
    }
    [Authorize, HttpPost]
    public IActionResult Move(int id, string step)
    {
        checkout.Move(Uid, id, step);
        return Redirect("/Studio");
    }
    [Authorize]
    public IActionResult Studio()
    {
        var u = Me;
        bool admin = u.Role == "Admin";
        var orders = db.Orders.Where(o => admin || o.Seller == Uid || o.Payment.Buyer == Uid).OrderByDescending(o => o.Id).ToList();
        return View(new Studio(u, db.Listings.Where(l => admin || l.OwnerId == Uid).ToList(), db.Picks.Where(p => p.UserId == Uid && p.Saved).ToList().Select(p => p.Listing).Where(l => l.Visible).ToList(), orders, competitions.Entries.Where(e => admin || e.Designer == Uid).ToList(), admin ? db.Users.ToList() : [], Report.For(orders, Contest.Local(DateTime.UtcNow).Year)));
    }
    [Authorize(Roles = "Material Seller")]
    public IActionResult Annual(int year)
    {
        var report = Report.For(db.Orders.Where(o => o.Seller == Uid), year);
        return File(System.Text.Encoding.UTF8.GetBytes($"SecondStitch · {year}\n" + report.Summary), "text/plain", $"activity-{year}.txt");
    }
    [Authorize(Roles = "Admin"), HttpPost]
    public IActionResult Moderate(string id, string kind)
    {
        if (kind is "Student" or "Account")
        {
            var u = db.Users.Single(x => x.Id == id && x.Role != "Admin");
            if (kind == "Student" && u.Institution != null)
                u.Verified = !u.Verified;
            else if (kind == "Account")
                u.Suspended = !u.Suspended;
        }
        else if (int.TryParse(id, out int key))
        {
            if (kind == "Listing")
            {
                var l = db.Listings.Single(l => l.Id == key);
                l.Hidden = !l.Hidden;
                l.Version = Guid.NewGuid();
            }
            if (kind == "Entry")
            {
                var e = db.Set<Entry>().Single(e => e.Id == key);
                e.Approved = !e.Approved;
            }
        }
        db.SaveChanges();
        return Redirect("/Studio");
    }
    public IActionResult Challenges()
    {
        ViewBag.Projects = Uid == "" ? new List<Listing>() : Catalog().Where(l => l.OwnerId == Uid).ToList();
        return View(db.Contests.Include(c => c.Entries).ThenInclude(e => e.Listing).Include(c => c.Entries).ThenInclude(e => e.Votes).ThenInclude(v => v.Voter).AsSplitQuery().OrderByDescending(c => c.Open).ToList());
    }
    [Authorize(Roles = "Designer"), HttpPost]
    public IActionResult Enter(int id, int project, string story)
    {
        competitions.Enter(Me, id, project, story, DateTime.UtcNow);
        return Redirect("/Studio");
    }
    [Authorize, HttpPost]
    public IActionResult Vote(int id)
    {
        competitions.Cast(Me, id, DateTime.UtcNow);
        TempData["Notice"] = "Vote recorded.";
        return Redirect("/Challenges");
    }
    [Authorize(Roles = "Admin"), HttpGet] public IActionResult Manage(int id) => View(id == 0 ? new Contest() : db.Contests.Single(c => c.Id == id));
    [Authorize(Roles = "Admin"), HttpPost]
    public IActionResult Manage([Bind("Id,Title,Theme,Description,Rules,Prize,Open,Close,Start,End")] Contest c)
    {
        if (!ModelState.IsValid || !(c.Open < c.Close && c.Close <= c.Start && c.Start < c.End))
            return ProblemView("Complete fields in chronological order.");
        // datetime-local sends the administrator's UTC wall clock without a time zone.
        c.Open = DateTime.SpecifyKind(c.Open, DateTimeKind.Utc);
        c.Close = DateTime.SpecifyKind(c.Close, DateTimeKind.Utc);
        c.Start = DateTime.SpecifyKind(c.Start, DateTimeKind.Utc);
        c.End = DateTime.SpecifyKind(c.End, DateTimeKind.Utc);
        if (c.Id == 0)
            db.Add(c);
        else
        {
            var old = db.Contests.Single(x => x.Id == c.Id);
            if (old.Start <= DateTime.UtcNow && (c.Start > DateTime.UtcNow || c.Close > DateTime.UtcNow))
                throw new Rule("Cannot reopen submissions after voting.");
            c.DemoKey = old.DemoKey;
            db.Entry(old).CurrentValues.SetValues(c);
        }
        db.SaveChanges();
        return Redirect("/Challenges");
    }
}
