using Microsoft.AspNetCore.Authentication.Cookies;
using System.Globalization;
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
var b = WebApplication.CreateBuilder(args);
b.Services.AddDbContext<Store>(o => o.UseSqlite(b.Configuration["Database"] ?? "Data Source=stitch.db"));
b.Services.AddIdentity<Member, IdentityRole>(o =>
{
    o.Password.RequiredLength = 8;
    o.Lockout.MaxFailedAccessAttempts = 5;
    o.User.RequireUniqueEmail = true;
}).AddEntityFrameworkStores<Store>();
b.Services.ConfigureApplicationCookie(o =>
{
    o.LoginPath = "/Login";
    o.Cookie.HttpOnly = true;
    o.Cookie.SecurePolicy = b.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    o.Cookie.SameSite = SameSiteMode.Lax;
    o.Events.OnValidatePrincipal = async c =>
    {
        await SecurityStampValidator.ValidatePrincipalAsync(c);
        if (c.Principal == null || await c.HttpContext.RequestServices.GetRequiredService<UserManager<Member>>().GetUserAsync(c.Principal) is not { Suspended: false })
            c.RejectPrincipal();
    };
    o.Events.OnRedirectToAccessDenied = c => { c.Response.StatusCode = 403; return Task.CompletedTask; };
});
b.Services.AddControllersWithViews(o => o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
var market = b.Configuration.GetRequiredSection("Market").Get<Market>()!;
if (market.MaterialRate is < 0 or > 1 || market.CreationRate is < 0 or > 1 || market.AnnualSEK < 0) throw new InvalidOperationException("Invalid market settings.");
b.Services.AddSingleton(market);
b.Services.AddScoped<IPaymentService, DemoPayment>();
b.Services.AddScoped<Checkout>();
b.Services.AddScoped<Competitions>();
var app = b.Build();
using (var scope = app.Services.CreateScope())
{
    var sp = scope.ServiceProvider;
    sp.GetRequiredService<Store>().Database.Migrate();
    var roles = sp.GetRequiredService<RoleManager<IdentityRole>>();
    foreach (var role in new[] { "Admin", "Material Seller", "Designer", "Buyer" })
    if (!await roles.RoleExistsAsync(role) && !(await roles.CreateAsync(new(role))).Succeeded)
        throw new InvalidOperationException("Role initialization failed.");
    if (app.Environment.IsDevelopment())
        await Seed.Run(sp);
}
app.UseExceptionHandler("/Error");
app.UseStatusCodePagesWithReExecute("/Error", "?code={0}");
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllerRoute("default", "{action=Index}/{id?}", new { controller = "Home" });
app.Run();
