# SecondStitch

A local textile marketplace for Borås, Sweden. Designers source surplus textiles, share portfolio projects and sell finished pieces. Buyers can shop creations and vote in student competitions. The demo listings, photographs, businesses, schools, prizes and people are fictional. Sample photographs are AI-generated.

## Render Free and Supabase Free

See [deployment instructions](DEPLOY.md) for Docker, PostgreSQL, ASP.NET Core Identity and Supabase Storage. Production requires environment variables.

## Run locally

Use the .NET 10 SDK (tested with 10.0.405 on Linux x64), a writable working directory and access to NuGet on first restore. No separate database server, payment credentials, Node installation or cloud services are needed. From the repository root in Bash run

```bash
dotnet restore
dotnet tool restore
dotnet build
ASPNETCORE_ENVIRONMENT=Development dotnet run --no-build --urls http://127.0.0.1:5000
```

Open http://127.0.0.1:5000 on that machine. For the existing Codex workspace, first run

```bash
cd /workspace/SecondStitch
export HOME=/workspace/dev DOTNET_ROOT=/workspace/dotnet PATH="/workspace/dotnet:$PATH"
```

## Optional presentation data

The default is off. To start a separate local SQLite presentation in Bash or zsh, enter a private demo password at the hidden prompt. Use at least eight characters with uppercase, lowercase, a digit and a symbol. Never reuse a real password.

```bash
read -rs DEMO_PASSWORD
export DEMO_PASSWORD
SeedDemoData=true Database="Data Source=trial.db" ASPNETCORE_ENVIRONMENT=Development dotnet run --no-launch-profile --urls http://127.0.0.1:5000
```

Sign in with the email below and the password supplied at creation. Use only fictional contact details. Keep access private because each shared account can see its own orders and change its data. Stop with Ctrl+C and run `unset DEMO_PASSWORD`. On later runs use the same database with the seed off. SQLite defaults to `stitch.db` if you omit `Database`.

| Demo login | Profile | Access |
|---|---|---|
| lea@stitch.test | Lea Berg | Verified student designer |
| ava@stitch.test | Ava Holm | Verified student designer |
| seller@stitch.test | Väv Studio | Material Seller |
| repair@stitch.test | Nål & Fjäll | Material Seller |
| buyer@stitch.test | Sam Lind | Buyer |

Migrations and role setup run on startup. With `SeedDemoData=true`, `Seed.cs` uses Identity and a database transaction to add missing fixtures. A missing password stops startup. Unique demo keys and the per-designer entry constraint prevent duplicates. Existing demo passwords, inventory, votes and orders survive restarts. Recognized legacy SQLite fixtures keep their IDs. If a normal account occupies an email, the demo uses an address such as `lea.demo@stitch.test`. No admin account is created. Provision an administrator separately through trusted Identity tooling. Older local fixtures could share a password with an administrator. Keep those credentials private and use a separate database for shared demonstrations.

`DemoCatalog.cs` includes seven materials, four products and two portfolio studies. The thirteen AI-generated WebPs in `wwwroot/demo` total 691,726 bytes. They ship with the application and require no runtime conversion or Storage writes. Borås Remade opens for voting on initialization with two approved entries and no votes. It ends 180 days later. A restart never extends the deadline. Admins can adjust the closing date. See [Render setup](DEPLOY.md) for Production.

## Clothing for Upcycling

As a Material Seller, open Dashboard → New listing and select Clothing for Upcycling. Include an overview and close-ups (up to five JPEG/PNG files in total), size, garment type, condition and damage, damage location and usable parts. Use Unknown for uncertain composition and evidence. Set the selling unit to piece for a single garment, enter stock and price in SEK, confirm the declaration and select Published. The existing Garment for disassembly category key is preserved. Earlier listings keep their condition notes and need the extra details when saved as published.

Designers can filter Materials by Clothing for Upcycling. The opt-in demo adds Denim Jeans with Knee Holes for 65 SEK. On existing installations, run the seed again with the same configuration. It preserves stock, including sold-out items.

## Try it

1. As Lea, open Materials and add linen to the cart. Choose collection or provide a shipping address. Simulate a declined payment, then approve it. Inspect the purchase in My Studio.
2. As the seller, mark the sale ready for collection and then completed. Download this year's activity report. For a cancellation test, cancel a separate order while still placed.
3. As a designer, create a listing with a JPEG or PNG and select Portfolio or Published. For an external source, describe it in Materials used. A material listing number is optional. A portfolio project needs no price. As a buyer, save or order a published piece.
4. As Sam, open Competitions and vote once in Borås Remade. For new submissions, an administrator must create a separate competition with an open submission window and approve the submitted projects. The admin can edit dates in UTC. Public deadlines use Europe/Stockholm.
5. For a new student account, register as Designer and enter an institution under Edit profile. An admin verifies the declaration. Changing the institution clears verification.

## Stack and responsibilities

ASP.NET Core MVC and Razor on .NET 10 use Identity EntityFrameworkCore, EF Core SQLite, EF Design and the local dotnet-ef tool at 10.0.16. SkiaSharp and its Linux native assets are 3.119.1. Tests use xUnit 2.9.3 and Microsoft.NET.Test.Sdk 17.14.1. Exact references are in the project files and tool manifest.

- `Program.cs` configures Identity, five-failure login lockout, request verification, cookies, services and automatic migrations.
- `Domain.cs` defines the Identity member, listing specifications, inventory, order snapshots, entry and vote models. Store maps them to SQLite locally. PostgresStore adds a private schema and persistent Data Protection keys for hosting. Public profiles live on members. Listings share a schema with different material and creation validation. A portfolio project is a creation in Portfolio state. Sold out is derived from stock and minimum quantity. Selection rows separate shopping carts and favorites.
- `HomeController.cs` handles MVC routes, credentials, role checks and ownership. Only Buyer, Designer and Material Seller can register. The role field is assigned alongside Identity membership and cannot be changed through profile forms. Guests have read-only public access. Buyers purchase creations, designers can also purchase materials, and neither can purchase their own items. Material Sellers publish only materials. Owners and admins can edit or archive. Admins moderate and review orders without seeing private shipping or pickup details.
- `Services.cs` provides Checkout, the demo IPaymentService, Market fee calculations, Competitions, Report and Photos. Uploads are decoded and re-encoded as random JPEG filenames under wwwroot/uploads locally or in a public Supabase Storage bucket in production. Upload only public images. Up to five files, each up to 5 MB and 16 megapixels. Replacement photos overwrite the listing's selection while old files stay available for entry snapshots.
- `Views` uses a shared layout and reusable listing grid. CSS and JavaScript live in wwwroot. The database holds all marketplace state.

## Money, inventory and reporting

All prices are SEK. Set the Market section of appsettings.json or environment overrides.

| Key | Default | Meaning |
|---|---:|---|
| Market__MaterialRate | 0.05 | Material fee |
| Market__CreationRate | 0.15 | Finished creation commission |
| Market__AnnualSEK | 900 | **Development assumption** for annual seller membership, informational only |
| Market__Campus | empty | Optional pickup suggestion for a seller's private instructions, no institutional affiliation |

Quantities are whole selling units, including fixed lots. Shipping is included. Each line's fee is rounded to two decimals, midpoint away from zero. The customer pays the listed total once. The seller receives that total less the platform share.

Checkout uses one delivery method and splits orders by seller under one demo payment. When methods conflict, check out separately. The cart fingerprint includes row IDs, quantities and listing versions. SQLite transactions serialize writers, listing versions detect stale edits and a unique payment token protects successful checkout from replay. Declines persist a failed payment attempt and leave the cart intact. No card details or money are exchanged.

Either participant may cancel a placed order once, restoring inventory and refunding its share. The seller marks it Ready or Shipped, then either participant can confirm completion. A completed sale belongs to its Stockholm completion year. Reports separate metres, pieces, lots and kilograms. Only kilograms sold by weight count as measured weight. No conversion from fabric dimensions, avoided waste or emissions is assumed.

## Competitions

The database enforces one entry per designer and one vote per account per competition. Entries snapshot photos, title and story on submission and are immutable from then on. Moderation is separate. Start times are inclusive, end times exclusive. Any active signed-in account may vote for another designer's approved eligible entry. Results are derived live after voting closes, excluding suspended voters and ineligible or hidden entries. Equal scores, including zero, go to the lowest entry ID. Moderation and eligibility changes can therefore affect displayed results.

## Verification

```bash
dotnet build -c Release
dotnet test Tests/Tests.csproj
dotnet ef migrations has-pending-model-changes --context Store
dotnet ef migrations has-pending-model-changes --context PostgresStore
```

Tests use isolated, migrated SQLite files and include concurrent checkout, partial refunds, permissions, stock, validation, fee rounding, reports, deadlines, eligibility, ties and voting. To add a schema change use `dotnet ef migrations add DescriptiveName --context Store` and `dotnet ef migrations add DescriptiveName --context PostgresStore --output-dir Migrations/Postgres`, inspect the migration and run the tests. Back up the database and uploaded files before upgrading.

## Before commercial launch

Replace demo payments with a provider including verified callbacks, reconciliation, payouts and refunds. Confirm membership terms and implement billing. Address taxes, returns, delivery pricing, legal review of material declarations, student verification and competition appeals. Add identity recovery, email verification, admin MFA, audit logs, abuse controls, durable protected keys, upload lifecycle management, privacy and retention policies, backups and monitoring. Move catalog filtering and pagination into indexed queries and load-test the database before scaling. Live deployment, real campus arrangements and environmental impact estimates are outside this version.
