internal static class DemoCatalog
{
    internal static string Photo(string key) => $"/demo/{key}.webp";

    internal static readonly Dictionary<string, string> Sources = new()
    {
        ["jacket"] = "denim", ["carryall"] = "canvas", ["shirt"] = "poplin",
        ["sling"] = "corduroy", ["vest"] = "linen", ["basket"] = "felt"
    };

    internal static Dictionary<string, Listing> Create(Member mill, Member repair, Member lea, Member ava)
    {
        var catalog = new Dictionary<string, Listing>();

        void Fabric(string key, Member supplier, string title, string category, string type, string composition,
            string color, int gsm, string size, int stock, string unit, decimal price, string description,
            string condition, string origin)
        {
            catalog[key] = new Listing
            {
                Owner = supplier, Material = true, Title = title, Photos = Photo(key), State = "Published",
                Category = category, Materials = type, Composition = composition, Evidence = "Label",
                Color = color, Gsm = gsm, Size = size, Stock = stock, Unit = unit, Price = price,
                Description = description, Condition = condition, Origin = origin, Declared = true,
                Finish = "Unknown", Pickup = $"Demo collection at {supplier.Name}, Borås. Arrange a time first."
            };
        }

        void Piece(string key, Member designer, string title, string category, string size, decimal price,
            string materials, string description, string process, string care)
        {
            catalog[key] = new Listing
            {
                Owner = designer, Title = title, Photos = Photo(key), Category = category,
                State = price == 0 ? "Portfolio" : "Published", Stock = price == 0 ? 0 : 2,
                Size = size, Price = price, Materials = materials, Description = description, Process = process,
                Care = care, Pickup = "Demo collection by appointment at the Borås studio."
            };
        }

        Fabric("linen", mill, "Washed linen remnants", "Fabric remnant", "Linen", "100% linen",
            "Forest, moss, oat and terracotta solids", 185, "140 × 100 cm per cut", 12, "m", 110,
            "Soft lengths left from a table linen collection. Each metre is a separate cut in one of four earth tones.",
            "Prewashed. Loose threads along one selvedge, excluded from the width.", "Table linen production surplus");
        Fabric("denim", repair, "Indigo denim panels", "Offcut", "Denim", "100% cotton",
            "Assorted indigo washes", 350, "Six panels at least 28 × 40 cm each", 5, "lot", 140,
            "Six shades of worn blue in each bundle. Some panels still carry a pocket or a belt loop.",
            "Used and washed. Fading and old stitch marks. Thin knees cut away.", "Salvaged jeans from a workwear repair run");
        Fabric("canvas", repair, "Olive tent canvas", "Offcut", "Canvas", "100% cotton",
            "Solid olive", 410, "80 × 95 cm usable per panel", 7, "piece", 95,
            "Dense tent cloth with a folded edge and brass eyelets. Long enough to cut a tote and matching handles.",
            "Used. Sun fading and scuffs. Eyelets and pinholes outside the usable rectangle.", "Decommissioned tent awnings");
        Fabric("corduroy", mill, "Rust cotton corduroy", "Roll end", "Corduroy", "100% cotton",
            "Rust, fine wale", 265, "145 cm wide, 100 cm per unit", 12, "m", 85,
            "A compact rib with a soft pile. Cut all panels in the same direction to keep the deep rust colour even.",
            "Unused. Light pressure line along the outer 2 cm, excluded from usable width.", "Roll end from a trouser run");
        Fabric("poplin", mill, "Sand stripe cotton poplin", "Sample yardage", "Poplin", "100% cotton",
            "Sand pinstripe on ivory", 115, "148 cm wide, 100 cm per unit", 9, "m", 79,
            "Fine tan lines on a pale ground. The crisp weave holds a pleat and works well for summer shirts.",
            "Unused. Small sample notches along the selvedge only.", "Shirting swatch collection");
        Fabric("felt", repair, "Heather wool felt squares", "Offcut", "Felt", "85% wool, 15% polyester",
            "Heather grey", 520, "45 × 45 cm, 3 mm thick", 16, "piece", 48,
            "Dense upholstery felt that holds its shape without hemming. Try it for woven containers or tablet sleeves.",
            "Unused. One chalk line on the reverse and slight shade variation.", "Cuttings from acoustic wall panels");

        Fabric("jeans", repair, "Denim Jeans with Knee Holes", Details.Clothing, "Denim", "100% cotton",
            "Medium blue, faded", 340, "W32 / L32", 1, "piece", 65,
            "One pair of straight-leg jeans for disassembly. Cut panels for a small bag or keep the pockets for patchwork.",
            "Washed and worn, with two frayed horizontal holes.", "Secondhand workwear");
        var jeans = catalog["jeans"];
        jeans.GarmentType = "Jeans";
        jeans.DamageLocation = "Front of both knees, one hole per leg.";
        jeans.UsableParts = "Back leg panels, upper thighs, lower legs, pockets and waistband are intact.";

        Piece("vest", lea, "Fold study no. 3", "Draping study", "Sample size S", 0, "Oat linen remnants",
            "A sleeveless toile exploring how much volume a single fold can hold.",
            "I pinned two table linen ends directly onto the form and tucked the spare width into the neckline.", "Hand wash cold");
        Piece("basket", ava, "Interlace study", "Home textiles", "24 × 18 × 14 cm", 0, "Wool blend felt offcuts",
            "A desk basket woven from the narrow edges of acoustic panels.",
            "I cut equal strips, wove the base flat and folded the ends back into the rim without glue.", "Brush gently");
        Piece("shirt", lea, "Crossgrain stripe shirt", "Shirts", "M · chest 112 cm", 680, "Cotton poplin sample lengths",
            "A boxy short-sleeve shirt with a pocket that interrupts the pinstripes.",
            "I turned the short poplin samples sideways for the pocket and side panels so even the narrow cuts could be used.", "Wash at 30°C");
        Piece("sling", ava, "Rust crescent sling", "Bags", "32 × 18 cm", 460, "Cotton corduroy roll ends",
            "A compact crossbody bag with a curved zip and wide strap.",
            "I nested the two crescents along a trouser roll end and joined the leftover strips into a strap.", "Spot clean");
        Piece("jacket", lea, "Patchwork chore jacket", "Outerwear", "M · chest 118 cm", 1250, "Reclaimed cotton denim and ivory cotton remnants",
            "A relaxed work jacket with deep pockets and a checkerboard front.",
            "I cut around worn knees, matched the sound denim panels by shade and folded the old jeans hems into pocket edges.", "Gentle wash at 30°C");
        Piece("carryall", ava, "Olive canvas carryall", "Bags", "38 × 30 cm", 540, "Cotton tent canvas and recovered webbing",
            "A soft shoulder bag built around the double seam of an old tent.",
            "I kept the folded tent edge as the bag opening and stitched the original webbing into the load-bearing seams.", "Wipe clean and air dry");

        return catalog;
    }
}
