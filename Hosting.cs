using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Npgsql;

public sealed class PostgresStore(DbContextOptions<PostgresStore> options)
    : Store(options), IDataProtectionKeyContext
{
    public const string Schema = "secondstitch";
    public DbSet<DataProtectionKey> DataProtectionKeys { get; set; } = null!;

    public static void Configure(DbContextOptionsBuilder options, string connection) =>
        options.UseNpgsql(connection, pg => pg.MigrationsHistoryTable("__EFMigrationsHistory", Schema));

    protected override void OnModelCreating(ModelBuilder model)
    {
        base.OnModelCreating(model);
        model.HasDefaultSchema(Schema);
        // Reject competing fulfillment transitions and partial refunds on separate orders.
        model.Entity<Order>().Property(o => o.Status).IsConcurrencyToken();
        model.Entity<Payment>().Property(p => p.Refunded).IsConcurrencyToken();
    }
}

// Scaffolding needs only provider metadata. Never start the host or seed a database here.
public sealed class PostgresDesign : IDesignTimeDbContextFactory<PostgresStore>
{
    public PostgresStore CreateDbContext(string[] args)
    {
        var builder = new DbContextOptionsBuilder<PostgresStore>();
        PostgresStore.Configure(builder, Environment.GetEnvironmentVariable("POSTGRES_CONNECTION") ?? "Host=localhost");
        return new PostgresStore(builder.Options);
    }
}

public sealed class SqliteDesign : IDesignTimeDbContextFactory<Store>
{
    public Store CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<Store>()
        .UseSqlite(Environment.GetEnvironmentVariable("Database") ?? "Data Source=stitch.db").Options);
}

public static class Hosting
{
    static string Required(string name) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } value && !string.IsNullOrWhiteSpace(value)
            ? value : throw new InvalidOperationException($"Missing environment variable {name}.");

    public static void ConfigureStorage(this WebApplicationBuilder builder)
    {
        var services = builder.Services;
        services.AddScoped<Photos>();
        if (builder.Environment.IsDevelopment() && Environment.GetEnvironmentVariable("POSTGRES_CONNECTION") == null)
        {
            services.AddDbContext<Store>(o => o.UseSqlite(Environment.GetEnvironmentVariable("Database") ?? "Data Source=stitch.db"));
            services.AddSingleton<IPhotoStorage, LocalStorage>();
            return;
        }

        var connection = new NpgsqlConnectionStringBuilder(Required("POSTGRES_CONNECTION"))
        {
            MaxPoolSize = 5,
            IncludeErrorDetail = false,
            LogParameters = false
        };
        if (!builder.Environment.IsDevelopment())
            connection.SslMode = SslMode.VerifyFull;
        services.AddDbContext<PostgresStore>(o => PostgresStore.Configure(o, connection.ConnectionString));
        services.AddScoped<Store>(sp => sp.GetRequiredService<PostgresStore>());
        services.AddDataProtection().SetApplicationName("SecondStitch").PersistKeysToDbContext<PostgresStore>();

        var storage = new StorageSettings(Required("SUPABASE_URL"), Required("SUPABASE_SECRET_KEY"), Required("SUPABASE_BUCKET"));
        services.AddSingleton(storage);
        services.AddHttpClient<IPhotoStorage, SupabaseStorage>()
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
    }
}
