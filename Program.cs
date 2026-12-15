using Microsoft.AspNetCore.Authentication.Cookies;
using System.Globalization;
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
var b = WebApplication.CreateBuilder(args);
if (Environment.GetEnvironmentVariable("RENDER") == "true" && !b.Environment.IsProduction())
    throw new InvalidOperationException("Render requires the Production environment.");
b.ConfigureStorage();
if (Environment.GetEnvironmentVariable("PORT") is string port)
{
    if (!int.TryParse(port, out var number) || number is < 1 or > 65535)
        throw new InvalidOperationException("Invalid PORT.");
    b.WebHost.UseUrls($"http://0.0.0.0:{number}");
}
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
    {
        if (!await roles.RoleExistsAsync(role) && !(await roles.CreateAsync(new(role))).Succeeded)
            throw new InvalidOperationException("Role initialization failed.");
    }
    if (app.Configuration.GetValue<bool>("SeedDemoData"))
    {
        try
        {
            await Seed.Run(sp, Environment.GetEnvironmentVariable("DEMO_PASSWORD"));
            app.Logger.LogInformation("Demo data initialization completed.");
        }
        catch (DemoIdentityException error)
        {
            // The seed transaction has rolled back. Existing marketplace data is still usable.
            app.Logger.LogError("Demo initialization rolled back. {Reason}", error.Message);
        }
    }
}
app.UseExceptionHandler("/Error");
app.UseStatusCodePagesWithReExecute("/Error", "?code={0}");
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapGet("/healthz", () => Results.Ok("ready"));
app.MapControllerRoute("default", "{action=Index}/{id?}", new { controller = "Home" });
app.Run();
