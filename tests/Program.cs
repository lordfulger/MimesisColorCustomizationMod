// dotnet run [-- mod.dll,lib.dll managedDir melonLoaderDir]  The second form also checks the built mods against the game.
using System.Numerics;
using MimesisColors;
using MimesisMenuLib;
using MimesisUi;
using Mono.Cecil;
using Source = MimesisColors.MimicIdentity.Source;

int failed = 0;
Dictionary<(string, int), byte[]> One(string pattern, byte[] mask) => new() { [(pattern, -1)] = mask };
void Check(string name, bool ok) { Console.WriteLine((ok ? "pass  " : "FAIL  ") + name); if (!ok) failed++; }

Check("hex round trip", LookCodec.ParseHex(LookCodec.ToHex(0x00A1FF)) == 0x00A1FF);
Check("hex accepts # and lowercase", LookCodec.ParseHex(" #ff8800 ") == 0xFF8800);
Check("junk colors are ignored", new[] { null, "", "red", "FF88", "FF88001", "-12345", "+12345", "GG0000" }.All(s => LookCodec.ParseHex(s) == null));

var full = new Look(0xFF0000, "hazard", 0x0000FF, "tophat", 0x00FF00, 3, -4, 10);
Check("look format is stable", LookCodec.Encode(full) == "v4.FF0000.hazard.0000FF.tophat.00FF00.3.-4.10.");
Check("looks from 0.4 still work", LookCodec.Decode("v3.FF0000.hazard.0000FF.tophat.00FF00.3.-4.10") == full);
var dressed = full.WithPart((int)Piece.Hood, 0x112233).WithPart((int)Piece.Buckles, 0x445566);
Check("clothing colors survive sharing", LookCodec.Decode(LookCodec.Encode(dressed)) == dressed && dressed.PartColor(0) == 0x112233 && dressed.PartColor(1) == null && dressed.PartColor(10) == 0x445566);
Check("clearing clothing colors gives the plain look", dressed.WithPart(0, null).WithPart(10, null) == full);
Check("hostile clothing colors are limited", LookCodec.Decode("v4......0.0.0.<b>-FF0000-" + new string('-', 5000)) is { Parts.Length: < 150 } safe && safe.PartColor(0) == null && safe.PartColor(1) == 0xFF0000);
var faint = dressed with { PatternOpacity = 35 };
Check("opacity survives sharing, with and without clothing colors", LookCodec.Decode(LookCodec.Encode(faint)) == faint && LookCodec.Decode(LookCodec.Encode(full with { PatternOpacity = 0 })) == full with { PatternOpacity = 0 });
Check("full opacity is written as before, odd values are limited", !LookCodec.Encode(full).Contains("-o") && LookCodec.Decode("v4..hazard....0.0.0.-o999").PatternOpacity == 100 && LookCodec.Decode("v4..hazard....0.0.0.-o-5").PatternOpacity == 100);
Check("older versions see an opacity as no color", LookCodec.Encode(faint).Split('.')[9].Split('-').All(c => c == "" || LookCodec.ParseHex(c) != null || c == "o35"));
var pieced = faint.WithPattern((int)Piece.Coat, new PiecePattern("gears", 0x00FF00, 40)).WithPattern((int)Piece.Boots, PiecePattern.None).WithPattern((int)Piece.Beak, new PiecePattern("dots"));
Check("patterns of single pieces survive sharing", LookCodec.Decode(LookCodec.Encode(pieced)) == pieced && pieced.PatternAt(1) == new PiecePattern("gears", 0x00FF00, 40) && pieced.PatternAt(7) == PiecePattern.None && pieced.PatternAt(2) == null);
Check("in any order, and cleared again", pieced == faint.WithPattern(8, new PiecePattern("dots")).WithPattern(7, PiecePattern.None).WithPattern(1, new PiecePattern("gears", 0x00FF00, 40)) && pieced.WithPattern(1, null).WithPattern(7, null).WithPattern(8, null) == faint);
Check("without clothing colors too", LookCodec.Decode(LookCodec.Encode(Look.Original.WithPattern(19, new PiecePattern("ooze")))) == Look.Original.WithPattern(19, new PiecePattern("ooze")));
Check("hostile piece patterns are dropped", LookCodec.Decode("v4......0.0.0.-p9_dots__-p99_dots__-p1_<b>__-p2_dots-p-1_dots__-p3_dots_zz_999-p_-p4___") == Look.Original.WithPattern(3, new PiecePattern("dots")));
{
    var every = full; for (int i = 0; i < BodyParts.Count; i++) if (BodyParts.IsEditable(i)) every = every.WithPart(i, 0xFFFFFF).WithPattern(i, new PiecePattern("biohazard", 0xFFFFFF, 55));
    Console.WriteLine($"      the longest look takes {LookCodec.Encode(every).Length} letters");
    Check("the longest look fits", LookCodec.Encode(every).Length < 1000 && LookCodec.Decode(LookCodec.Encode(every)) == every);
}
Check("every hat survives sharing", Hat.All.All(h => LookCodec.Decode(LookCodec.Encode(full with { Hat = h.Id })) == full with { Hat = h.Id }));
Check("every pattern survives sharing", Pattern.All.All(p => LookCodec.Decode(LookCodec.Encode(full with { Pattern = p.Id })) == full with { Pattern = p.Id }));
Check("original look round trip", LookCodec.Decode(LookCodec.Encode(Look.Original)) == Look.Original);
Check("junk looks are ignored", new[] { null, "", "FF0000", "v3.", "v3.1.2.3", "v2.FF0000.tophat.00FF00.3.-4.10", "v3.a.b.c.d.e.f.g.h.i" }.All(s => LookCodec.Decode(s) == Look.Original));
Check("hostile values are limited", LookCodec.Decode("v3.FF0000.<i>.zz.<b>x.zzz.999999.-999999.99999999999999") == new Look(0xFF0000, "", null, "", null, 10, -10, 0));

var decoded = new Dictionary<int, Look>();
string text = LookCodec.EncodeMimics(new Dictionary<int, Look> { [42] = full, [7] = Look.Original });
Check("mimic list round trip", LookCodec.TryDecodeMimics(text, decoded) && decoded.Count == 2 && decoded[42] == full && decoded[7] == Look.Original);
Check("empty mimic list still means host has mod", LookCodec.TryDecodeMimics(LookCodec.EncodeMimics(new Dictionary<int, Look>()), decoded) && decoded.Count == 0);
Check("missing list means host lacks mod", !LookCodec.TryDecodeMimics("", decoded) && !LookCodec.TryDecodeMimics(null, decoded));
Check("garbage list does not throw", LookCodec.TryDecodeMimics("v3|,:,x:1,5,9:zz", decoded) && decoded.Count == 1 && decoded[9] == Look.Original);
string huge = LookCodec.EncodeMimics(Enumerable.Range(100000, 1000).ToDictionary(i => i, _ => full));
Check("huge mimic list fits Steam's limit", huge.Length <= 8191 && LookCodec.TryDecodeMimics(huge, decoded) && decoded.Values.All(l => l == full));

Check($"{Palette.Colors.Length} palette colors, all different, full rows", Palette.Colors.Distinct().Count() == Palette.Colors.Length && Palette.Colors.Length % Palette.Columns == 0);
Check("palette hues are right", Palette.Hsv(0, 1, 1) == 0xFF0000 && Palette.Hsv(120, 1, 1) == 0x00FF00 && Palette.Hsv(240, 1, 1) == 0x0000FF);
Check($"{Hat.All.Length} hats with different ids and names", Hat.All.Select(h => h.Id).Distinct().Count() == Hat.All.Length && Hat.All.Select(h => h.Name).Distinct().Count() == Hat.All.Length);
Check("hat meshes are sound", Hat.All.All(h =>
{
    var m = h.Build();
    return m.Vertices.Count is > 0 and < 65535 && m.Normals.Count == m.Vertices.Count
        && m.Vertices.All(v => v.Length() < 4) && m.Normals.All(n => Math.Abs(n.Length() - 1) < 0.01)
        && m.Triangles.Values.All(t => t.Count > 0 && t.Count % 3 == 0 && t.All(i => i < m.Vertices.Count));
}));
Check("every hat has a recolorable part", Hat.All.All(h => h.Build().Triangles.ContainsKey(HatMesh.Main)));

Check("glowing parts stay bright, others fade", HatMesh.Worn(0xFFC21F | HatMesh.Glow) == (0xFFC21F | HatMesh.Glow) && HatMesh.Worn(HatMesh.Main) == HatMesh.Main && HatMesh.Worn(0x1E63C8) != 0x1E63C8);

Check($"{Pattern.All.Length} patterns with different ids and names", Pattern.All.Select(p => p.Id).Distinct().Count() == Pattern.All.Length && Pattern.All.Select(p => p.Name).Distinct().Count() == Pattern.All.Length);
var tube = Tube();
foreach (var p in Pattern.All)
{
    byte[] mask = PatternPainter.Mask(p, tube, 256, 256);
    double share = mask.Average(b => b / 255.0);
    if (share is < 0.03 or > 0.9) Check($"pattern {p.Id} is visible on a body but does not cover it ({share:P0})", false);
}
Check("every pattern is visible on a body", true);
{
    // The tube's texture has its seam at the back. Pixels on both sides of the seam are neighbours on the body.
    byte[] mask = PatternPainter.Mask(Pattern.Find("convict")!, tube, 256, 256);
    Check("stripes meet across texture seams", Enumerable.Range(0, 256).All(y => Math.Abs(mask[y * 256] - mask[y * 256 + 255]) < 30));
    var part = new BodyShape { Positions = tube.Positions, Triangles = tube.Triangles, Uvs = tube.Uvs.Select(u => u * 0.25f + new Vector2(3f, -2f)).ToArray() };
    byte[] small = PatternPainter.Mask(Pattern.Find("twoface")!, part, 128, 128);
    Check("only the used part of a texture is painted, repeats included", small.Take(32 * 128).Any(b => b > 200) && small.Skip(40 * 128).All(b => b == 0));
    var broken = new BodyShape { Positions = new Vector3[3], Uvs = new[] { new Vector2(float.NaN), new Vector2(1e30f), new Vector2(0) }, Triangles = new[] { 0, 1, 2, 0, 0, 0 } };
    PatternPainter.Mask(Pattern.All[0], broken, 16, 16);
    Check("broken triangles do not crash", true);
    Check("works without a shape", PatternPainter.Mask(Pattern.Find("hazard")!, null, 64, 64).Any(b => b > 200));
    var clock = System.Diagnostics.Stopwatch.StartNew();
    foreach (var p in Pattern.All) PatternPainter.Mask(p, tube, 1024, 1024);
    Console.WriteLine($"      painting takes about {clock.ElapsedMilliseconds / Pattern.All.Length} ms per 1024 texture here");
    foreach (int workers in new[] { 2, 7, 64 })
        Check($"{workers} workers paint exactly what one does", Pattern.All.All(p => PatternPainter.Mask(p, tube, 200, 130, workers).SequenceEqual(PatternPainter.Mask(p, tube, 200, 130))));
    var rgba = new byte[256 * 256 * 4]; var flat = new PaintBase(rgba, 256, 256, null);
    var drafts = Pattern.All.Select(p => { clock.Restart(); var m = PatternPainter.Mask(p, tube, 256, 256, Environment.ProcessorCount); double a = clock.Elapsed.TotalMilliseconds; clock.Restart(); PatternPainter.Colorize(flat, One(p.Id, m), Look.Original with { Body = 0xFF0000, Pattern = p.Id }); return (a, b: clock.Elapsed.TotalMilliseconds); }).ToList();
    Console.WriteLine($"      quick version: pattern {drafts.Average(d => d.a):0.0} ms (worst {drafts.Max(d => d.a):0.0}), color {drafts.Average(d => d.b):0.0} ms");
}
{
    byte[] original = Enumerable.Repeat(new byte[] { 200, 200, 200, 77 }, 4).SelectMany(p => p).ToArray();
    var paint = new PaintBase(original, 2, 2, null);
    var two = PatternPainter.Colorize(paint, One("hazard", new byte[] { 0, 255, 0, 0 }), Look.Original with { Pattern = "hazard", Body = 0xFF8040, PatternColor = 0x2060A0 });
    Check("body and pattern color land where they should", Math.Abs(two[0] - 235) < 4 && Math.Abs(two[1] - 118) < 4 && Math.Abs(two[4] - 29) < 4 && Math.Abs(two[6] - 147) < 4 && two[3] == 77);
    byte Red(int opacity) => PatternPainter.Colorize(paint, One("hazard", new byte[] { 0, 255, 0, 0 }), Look.Original with { Pattern = "hazard", Body = 0xFF8040, PatternColor = 0x2060A0, PatternOpacity = opacity })[4];
    Check("opacity blends the pattern into the clothes", Red(100) == two[4] && Red(0) == two[0] && Math.Abs(Red(50) - (two[0] + two[4]) / 2) <= 1);
    Check("original clothes show under a pattern", PatternPainter.Colorize(paint, One("hazard", new byte[] { 0, 255, 0, 0 }), Look.Original with { Pattern = "hazard", PatternColor = 0x2060A0 })[0] == 200);
    paint.Pieces[0] = (byte)Piece.Beak; paint.Pieces[1] = (byte)Piece.Coat;
    var mixed = PatternPainter.Colorize(paint, One("hazard", new byte[] { 255, 0, 0, 0 }), (Look.Original with { Pattern = "hazard", Body = 0xFF0000, PatternColor = 0x0000FF }).WithPart((int)Piece.Coat, 0x00FF00));
    Check("beak keeps its color, coat has its own, the rest takes the outfit's", mixed[0] == 200 && mixed[2] == 200 && mixed[5] > 220 && mixed[4] < 30 && mixed[8] > 220 && mixed[9] < 30);
    Check("shading is brightened per piece", PatternPainter.Grayscale(Enumerable.Repeat((byte)100, 400).ToArray(), new byte[100]).All(b => b > 220));
}

{
    // A hood 0.3 wide and 0.35 tall with the beak sticking out of its lower half, on top of a wide body.
    var hood = new List<Vector3>();
    for (int i = 0; i <= 12; i++) for (int j = 0; j < 16; j++)
    {
        double a = i * Math.PI / 12, t = j * Math.PI / 8;
        hood.Add(new Vector3((float)(0.15 * Math.Sin(a) * Math.Sin(t)), (float)(0.17 + 0.175 * Math.Cos(a)), (float)(0.16 * Math.Sin(a) * Math.Cos(t))));
    }
    hood.Add(new Vector3(0, 0.1f, 0.45f));
    for (int i = 0; i < 20; i++) hood.Add(new Vector3(0.6f * (i % 2 * 2 - 1), -0.2f - i * 0.05f, 0));
    HeadFit? fit = HeadFit.Measure(hood);
    Check($"hat fits a crew hood (band {fit?.Band:0.000}, radius {fit?.Radius:0.000}, length {fit?.Length:0.00})",
        fit is HeadFit f && f.Radius is > 0.11f and < 0.155f && f.Band is > 0.23f and < 0.29f && Math.Abs(f.Forward) < 0.02f && f.Length is >= 0.9f and < 1.2f);
    Check("no hat size from nonsense", HeadFit.Measure(new Vector3[50]) == null && HeadFit.Measure(Array.Empty<Vector3>()) == null && HeadFit.Guess(-1, 1) == null);
}

ulong[] players = { 100, 200, 300 };
MimicIdentity New() => new();
var id = New();
Check("no evidence: a real player's look at once", id.Update(0, 0, 0, 5, players) && players.Contains(id.SteamId) && id.Evidence == Source.Fallback);
id.Update(200, 0, 0, 5, players);
Check("persona replaces the fallback", id.SteamId == 200 && id.Evidence == Source.Persona);
Check("persona beats inventory and voice", !id.Update(200, 100, 300, 5, players) && id.SteamId == 200);
Check("identity survives losing the persona", !id.Update(0, 100, 300, 5, players) && id.SteamId == 200);
Check("follows the game to a new persona", id.Update(300, 0, 0, 5, players) && id.SteamId == 300);
id = New(); id.Update(0, 0, 100, 5, players);
Check("first voice sticks", !id.Update(0, 0, 200, 5, players) && id.SteamId == 100);
Check("inventory replaces voice", id.Update(0, 300, 200, 5, players) && id.SteamId == 300);
id = New();
Check("no players: no crash", !id.Update(0, 0, 0, 5, Array.Empty<ulong>()));
Check("fallback covers every player", Enumerable.Range(-50, 200).Select(i => MimicIdentity.FallbackPlayer(i, players)).Distinct().Count() == 3);

{
    var plain = full; var other = Look.Original with { Body = 0x123456 };
    var fancy = full.WithPart((int)Piece.Hood, 0x112233);
    Check("a mimic wears exactly what the host says a player wears", MimicIdentity.PlayersLook(fancy, new[] { plain, fancy }, other) == fancy);
    Check("clothing colors an old host leaves out come from the player", MimicIdentity.PlayersLook(plain, new[] { other, fancy }, other) == fancy);
    var see = fancy with { PatternOpacity = 40 };
    Check("so does an opacity an old host leaves out", MimicIdentity.PlayersLook(fancy, new[] { other, see }, other) == see && MimicIdentity.PlayersLook(fancy.WithPart(0, 0x999999), new[] { see }, other) != see);
    var own = see.WithPattern(1, new PiecePattern("dots"));
    Check("so do patterns of single pieces", MimicIdentity.PlayersLook(see, new[] { other, own }, other) == own && MimicIdentity.PlayersLook(own.WithPattern(2, PiecePattern.None), new[] { own }, other) != own);
    Check("no original look unless a player wears it", MimicIdentity.PlayersLook(Look.Original, new[] { other, fancy }, other) == other && MimicIdentity.PlayersLook(Look.Original, new[] { other, Look.Original }, other) == Look.Original);
}
{
    var sets = new SavedSets();
    sets.Save("  Tram | driver: 1.0 ", pieced); sets.Save("", full); sets.Save("", Look.Original);
    var back = new SavedSets(); back.Load(sets.Encode());
    Check("sets survive a restart, odd names included", back.All.SequenceEqual(sets.All) && back.All[0].Name == "Tram | driver: 1.0" && back.All[1].Name == "Set 1" && back.All[2].Name == "Set 2");
    back.Save("set 1", dressed); Check("the same name replaces", back.All.Count == 3 && back.All[1].Look == dressed);
    for (int i = 0; i < 99; i++) back.Save("", full);
    Check("there is a limit", back.All.Count == SavedSets.Limit && !back.Save("one more", full) && back.Save("Set 1", full));
    back.Load("|:|a|x:junk|%zz:v4"); back.Load(null); Check("broken saved sets do not crash", back.All.Count == 0);
}

if (args.Length == 3)
{
    var resolver = new DefaultAssemblyResolver();
    foreach (string d in resolver.GetSearchDirectories()) resolver.RemoveSearchDirectory(d);
    resolver.AddSearchDirectory(args[1]);
    resolver.AddSearchDirectory(args[2]);
    foreach (string dll in args[0].Split(','))
    {
    var module = ModuleDefinition.ReadModule(dll, new ReaderParameters { AssemblyResolver = resolver });
    var missing = new List<string>();
    int count = 0;
    foreach (var t in module.GetTypeReferences())
    {
        count++;
        try { if (t.Resolve() == null) missing.Add(t.FullName); } catch (Exception e) { missing.Add($"{t.FullName}: {e.Message}"); }
    }
    foreach (var m in module.GetMemberReferences())
    {
        count++;
        try { if (m.Resolve() == null) missing.Add(m.FullName); } catch (Exception e) { missing.Add($"{m.FullName}: {e.Message}"); }
    }
    missing.ForEach(m => Console.WriteLine("      missing " + m));
    Check($"{module.Name}: all {count} references exist in the real game files", missing.Count == 0);
    var asm = module.Assembly;
    if (module.Name == "MimesisMenuLib.dll")
    {
        // MimesisCustomisation, and maybe other mods, call this by name.
        var menu = module.GetType("MimesisMenuLib.ModMenu");
        Check("other mods can reach SetMenu", menu.IsPublic && menu.Methods.Count(m => m.Name == "SetMenu") == 1 && menu.Methods.Single(m => m.Name == "SetMenu") is { IsPublic: true, IsStatic: true } set
            && set.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(new[] { "MelonLoader.MelonBase", "System.Action", "System.Boolean" }));
        Check("the library shows only its interface", module.Types.Where(t => t.IsPublic).Select(t => t.Name).OrderBy(n => n).SequenceEqual(new[] { "LibMain", "ModMenu" }));
    }
    else Check("pictures are included", new[] { "hats.png", "patterns.png" }.All(n => module.Resources.Any(r => r.Name == n)));
    Check("may use non-public game members", asm.CustomAttributes.Any(a => a.AttributeType.Name == "IgnoresAccessChecksToAttribute"));
    Console.WriteLine("      depends on: " + string.Join(", ", module.AssemblyReferences.Select(a => a.Name)));
    }
}

// Click through the panel the way a player does.
{
    var panel = new ColorPanel();
    var canvas = new FakeCanvas();
    var look = Look.Original;
    void Frame(float x, float y, bool pressed = false, bool held = false, float scroll = 0, string? typed = null, bool back = false, bool enter = false)
    {
        canvas.Clear();
        look = panel.Draw(canvas, new PanelInput { X = x, Y = y, Pressed = pressed, Held = held, Scroll = scroll, Typed = typed, Backspace = back, Enter = enter, ScreenWidth = 1920, ScreenHeight = 1080 }, look, "F8", false);
    }
    void Click(string text) { Frame(0, 0); var b = canvas.Find(text); Frame(b.X + b.W / 2, b.Y + b.H / 2, true, true); Frame(b.X + b.W / 2, b.Y + b.H / 2); }
    void Dump(string name) { if (Environment.GetEnvironmentVariable("PANEL_SVG") is string dir) File.WriteAllText(Path.Combine(dir, name + ".svg"), canvas.Svg()); }

    Frame(0, 0); Dump("color");
    var red = canvas.Fills.First(f => f.rgb == Palette.Colors[24]).box;
    Frame(red.X + 5, red.Y + 5, true, true);
    Check("clicking a color picks it", look.Body == Palette.Colors[24]);
    Frame(red.X + 5, red.Y + 5);
    var row = canvas.Find("Green");
    Frame(row.X + 70, row.Y + 8, true, true); Frame(row.X + 2000, 900, false, true); Frame(0, 0);
    Check("a slider follows the mouse outside its track and stops when let go", look.Body is int c1 && ((c1 >> 8) & 255) == 255);
    int? before = look.Body; Frame(row.X + 70, row.Y + 8); Check("moving the mouse alone changes nothing", look.Body == before);
    var code = canvas.Find("Code #");
    Frame(code.X + 80, code.Y + 10, true, true);
    for (int i = 0; i < 7; i++) Frame(0, 0, back: true);
    Frame(0, 0, typed: "3366cc");
    Check("a typed color code works", look.Body == 0x3366CC);
    Click("Original colors"); Check("original colors button", look.Body == null);
    Click("Gloves"); Frame(0, 0);
    var teal = canvas.Fills.First(f => f.rgb == Palette.Colors[30]).box; Frame(teal.X + 5, teal.Y + 5, true, true); Frame(0, 0);
    Check("one piece of clothing gets its own color", look.PartColor((int)Piece.Gloves) == Palette.Colors[30] && look.Body == null); Dump("piece");
    Click("Same as outfit"); Check("and loses it again", look.Parts == ""); Click("Sleeves"); Frame(0, 0); Check("eyes cannot be picked, small pieces can", !canvas.Has("Eyes") && !canvas.Has("Goggles") && canvas.Has("Same as coat"));
    Click("Pattern"); Click(Pattern.All[0].Name); Check("clicking a pattern picks it", look.Pattern == Pattern.All[0].Id); { var o = canvas.Find("Opacity"); Check("opacity slider fits", o.Y + o.H <= canvas.Find("Surprise me").Y); Frame(o.X + 70, o.Y + 8, true, true); Frame(0, o.Y + 8, false, true); Frame(0, 0); Check("opacity can be turned down", look.PatternOpacity == 0); Frame(o.X + 230, o.Y + 8, true, true); Frame(0, 0); } Dump("pattern");
    {
        string outfit = look.Pattern; Pattern gears = Pattern.All[3];
        Click("Coat"); Frame(0, 0); Check("a piece starts with the outfit's pattern", canvas.Has("Pattern: " + Pattern.All[0].Name) && canvas.Has("Same as outfit"));
        Click(gears.Name); Check("a piece gets its own pattern, the outfit keeps its", look.PatternAt((int)Piece.Coat)?.Id == gears.Id && look.Pattern == outfit);
        Click("Boots"); Click("None"); Check("a piece can stay plain", look.PatternAt((int)Piece.Boots) == PiecePattern.None && look.Pattern == outfit); Frame(0, 0);
        Click("Hood"); Frame(0, 0); var o = canvas.Find("Opacity"); Frame(o.X + 150, o.Y + 8, true, true); Frame(0, 0); Check("changing only the opacity keeps the pattern", look.PatternAt(0) is PiecePattern h && h.Id == outfit && h.Opacity is > 0 and < 100);
        Click("Beak"); Frame(0, 0); Check("the beak has no pattern to follow", !canvas.Has("Same as outfit") && canvas.Has("Pattern: none")); Click(gears.Name); Check("but can get one", look.PatternAt((int)Piece.Beak)?.Id == gears.Id); Click("None"); Check("and lose it", look.PatternAt((int)Piece.Beak) == null);
        Click("Coat"); Frame(0, 0); Dump("pattern-piece"); Click("Same as outfit"); Check("and follow the outfit again", look.PatternAt((int)Piece.Coat) == null);
        Click("Hood"); Click("Same as outfit"); Click("Boots"); Click("Same as outfit"); Check("nothing is left over", look.Patterns == ""); Click("Outfit");
    }
    Click("Hat"); { var size = canvas.Find("Size"); Check("sliders end above the buttons", size.Y + size.H <= canvas.Find("Surprise me").Y); } Click(Hat.All[3].Name); Check("clicking a hat picks it", look.Hat == Hat.All[3].Id); Dump("hat");
    var hat = canvas.Find(Hat.All[3].Name);
    for (int i = 0; i < 40; i++) Frame(hat.X, hat.Y, scroll: -1);
    Click(Hat.All[^1].Name); Check("the wheel reaches the last hat", look.Hat == Hat.All[^1].Id); Dump("hat-end");
    Click("Height"); Check("labels are not buttons", look.HatUp == 0);
    look = look.WithPart((int)Piece.Hood, 0xAA2020).WithPart((int)Piece.Boots, 0x20AA20); var first = look;
    Click("Sets"); Check("no sets at first", canvas.Has("No sets saved yet."));
    var save = canvas.Find("Save set"); Frame(save.X - 100, save.Y + 5, true, true); Frame(0, 0, typed: "Night shift"); Frame(0, 0, enter: true); Frame(0, 0);
    Check("Enter saves a named set, once reported", panel.Sets.All.Count == 1 && panel.Sets.All[0] == ("Night shift", first) && panel.TakeSetsChanged() && !panel.TakeSetsChanged());
    look = Look.Original with { Body = 0x3366CC, Pattern = "hazard" }; Click("Save set"); Check("a set without a name", panel.Sets.All[1].Name == "Set 1"); Dump("sets");
    Click("Night shift"); Check("clicking a set wears all of it", look == first);
    Click("Delete"); Check("deleting asks first", panel.Sets.All.Count == 2 && look == first); Click("Sure?"); Check("then deletes", panel.Sets.All.Count == 1 && panel.Sets.All[0].Name == "Set 1" && look == first);
    float turn = panel.Turn; Frame(200, 400, true, true); Frame(300, 400, false, true); Frame(300, 400);
    Check("dragging the character turns it", panel.Turn != turn);
    Frame(200, 400, scroll: 1); Check("scrolling on the character zooms", panel.Zoom > 0);
    float left = canvas.Find("Your look  (F8 to close)").X;
    Frame(300, 70, true, true); Frame(500, 90, false, true); Frame(500, 90);
    Check("the panel can be moved", canvas.Find("Your look  (F8 to close)").X == left + 200);
    Click("Surprise me"); Check("surprise me", look.Body != null && look.Hat != "");
    Click("Reset everything"); Check("reset", look == Look.Original);
    Frame(0, 0); var x = canvas.Find("X"); Frame(x.X + 5, x.Y + 5, true, true); Check("X closes, once", panel.TakeCloseRequest() && !panel.TakeCloseRequest());

    var mods = new ModsPanel();
    bool toggle = false; string choice = "B", number = "5", words = "hello"; int opened = 0, own = 0, cleared = 0;
    var settings = new List<ModSetting>
    {
        new() { Kind = SettingKind.Heading, Name = "General" },
        new() { Kind = SettingKind.Switch, Name = "Enabled", Description = "Turns the mod on. " + new string('x', 200), Get = () => toggle ? "true" : "false", Set = v => { toggle = v == "true"; return true; }, Reset = () => toggle = false },
        new() { Kind = SettingKind.Choice, Name = "Mode", Choices = new[] { "A", "B", "C" }, Get = () => choice, Set = v => { choice = v; return true; } },
        new() { Kind = SettingKind.Number, Name = "Amount", Min = 0, Max = 10, Whole = true, Get = () => number, Set = v => { if (!int.TryParse(v, out _)) return false; number = v; return true; } },
        new() { Kind = SettingKind.Text, Name = "Words", Get = () => words, Set = v => { words = v; return true; } },
        new() { Kind = SettingKind.Button, Name = "Cache", Get = () => "Clear it", Set = v => { cleared++; return true; } },
    };
    var list = Enumerable.Range(1, 14).Select(i => new ModItem { Name = "Mod " + i, Version = "1." + i, Author = "Someone" }).ToList();
    list[1].Settings = () => settings; list[1].OpenMenu = () => opened++; list[1].MenuLabel = "Open its menu (F9)";
    list[2].OpenMenu = () => own++; list[2].MenuOnly = true;
    bool ModsFrame(float mx = 0, float my = 0, bool pressed = false, float scroll = 0, bool held = false, string? typed = null, bool enter = false)
    { canvas.Clear(); return mods.Draw(canvas, new PanelInput { X = mx, Y = my, Pressed = pressed, Held = pressed || held, Scroll = scroll, Typed = typed, Enter = enter, ScreenWidth = 1920, ScreenHeight = 1080 }, list); }
    bool ModsClick(string label) { ModsFrame(); var b = canvas.Find(label); bool stay = ModsFrame(b.X + b.W / 2, b.Y + b.H / 2, true); return stay && ModsFrame(); }
    mods.Open();
    Check("mods list opens", ModsFrame() && canvas.Has("Mod 1") && canvas.Has("Mods (14)")); Dump("mods");
    for (int i = 0; i < 20; i++) ModsFrame(900, 500, scroll: -1);
    Check("the wheel reaches the last mod", canvas.Has("Mod 14"));
    for (int i = 0; i < 20; i++) ModsFrame(900, 500, scroll: 1);
    ModsClick("Mod 3"); Check("a mod with only a menu opens it at once", own == 1 && canvas.Has("Mods (14)"));
    ModsClick("Mod 1"); Check("a mod without settings says so", canvas.Has("This mod has no settings that can be changed here.")); ModsClick("All mods");
    ModsClick("Mod 2"); Check("clicking a mod shows its settings", canvas.Has("Enabled") && canvas.Has("Words")); Dump("settings");
    ModsClick("Off"); Check("a switch can be flipped", toggle && canvas.Has("On"));
    ModsClick("Default"); Check("and put back", !toggle);
    ModsClick("Clear it"); Check("a mod's own button works", cleared == 1);
    var modeRow = canvas.Find("Mode"); ModsClick(">"); Check("a choice moves on", choice == "C"); ModsClick(">"); Check("and around", choice == "A");
    var amount = canvas.Find("Amount"); ModsFrame(amount.X + 392 + 70, amount.Y + 24, true); ModsFrame(3000, 10, held: true); ModsFrame();
    Check("a number slides to its end", number == "10");
    var field = canvas.Find("Words"); ModsFrame(field.X + 420, field.Y + 24, true); ModsFrame(typed: "!"); Check("half-typed text does not count yet", words == "hello"); Dump("typing");
    ModsFrame(enter: true); Check("Enter takes it", words == "hello!");
    field = canvas.Find("Amount"); ModsFrame(field.X + 392 + 200, field.Y + 24, true); ModsFrame(typed: "abc"); ModsFrame(5, 5, true); ModsFrame();
    Check("nonsense in a number is refused", number == "10" && canvas.Has("10"));
    ModsClick("Open its menu (F9)"); Check("its own menu can be opened", opened == 1);
    ModsClick("All mods"); Check("back to the list", canvas.Has("Mods (14)")); Check("back closes the mods list", !ModsClick("Back"));
    Check("key names are understood", HotKeys.VirtualKey("F9") == 0x78 && HotKeys.VirtualKey("Insert") == 0x2D && HotKeys.VirtualKey("Alpha1") == '1' && HotKeys.VirtualKey("Digit1") == '1' && HotKeys.VirtualKey("k") == 'K' && HotKeys.VirtualKey("None") == 0 && HotKeys.VirtualKey("Mouse0") == 0 && HotKeys.VirtualKey("true") == 0);
    Check("menu keys are told from others", HotKeys.OpensMenu("ToggleKey") && HotKeys.OpensMenu("PanelKey") && HotKeys.OpensMenu("ToggleMenu") && HotKeys.OpensMenu("_panelKey") && !HotKeys.OpensMenu("BackpackKey"));
}
{
    // The real texture belongs to the game, so this one only has its average colors.
    byte[] known = BodyParts.KnownColors(); const int size = 512;
    var rgba = new byte[size * size * 4];
    for (int i = 0; i < size * size; i++) for (int c = 0; c < 4; c++) rgba[i * 4 + c] = c == 3 ? (byte)255 : Math.Max((byte)40, known[(i / size / 32 * 16 + i % size / 32) * 3 + c]);
    byte[]? map = BodyParts.Map(rgba, size, size);
    Check("the crew texture is recognized, in any size", map != null && BodyParts.Map(new byte[size * size * 4], size, size) == null);
    Check("every piece is on the map", Enumerable.Range(0, BodyParts.Count).All(p => map!.Contains((byte)p)) && !map!.Contains((byte)Piece.None));
    var paint = new PaintBase(rgba, size, size, map);
    // One pixel in the middle of each piece must change alone.
    bool alone = true;
    for (int p = 0; p < BodyParts.Count; p++)
    {
        if (!BodyParts.IsEditable(p)) continue;
        byte[] painted = PatternPainter.Colorize(paint, null, Look.Original.WithPart(p, 0x00FF00));
        for (int i = 0; i < map!.Length; i++)
        {
            bool changed = painted[i * 4] != rgba[i * 4] || painted[i * 4 + 1] != rgba[i * 4 + 1] || painted[i * 4 + 2] != rgba[i * 4 + 2];
            if (changed != (map[i] == p || (int)BodyParts.Parent(map[i]) == p)) alone = false;
        }
    }
    Check("a color stays on its piece and what belongs to it", alone);
    byte[] solid = Enumerable.Repeat((byte)255, size * size).ToArray();
    byte[] all = PatternPainter.Colorize(paint, One("hazard", solid), (Look.Original with { Body = 0xFF0000, Pattern = "hazard", PatternColor = 0x0000FF }).WithPart((int)Piece.Eyes, 0x00FF00));
    Check("nothing ever changes the eyes", Enumerable.Range(0, map!.Length).Where(i => map[i] == (int)Piece.Eyes).All(i => all[i * 4] == rgba[i * 4] && all[i * 4 + 1] == rgba[i * 4 + 1] && all[i * 4 + 2] == rgba[i * 4 + 2]));
    Check("eye colors from older versions are dropped", LookCodec.Decode("v4......0.0.0.112233---------445566-") == Look.Original.WithPart(0, 0x112233));
    var piecedOnly = Look.Original.WithPattern((int)Piece.Coat, new PiecePattern("hazard", 0x0000FF));
    byte[] coated = PatternPainter.Colorize(paint, One("hazard", solid), piecedOnly);
    Check("a pattern stays on its piece and what belongs to it", Enumerable.Range(0, map!.Length).All(i => (coated[i * 4 + 2] != rgba[i * 4 + 2] || coated[i * 4] != rgba[i * 4]) == (map[i] == (int)Piece.Coat || BodyParts.Parent(map[i]) == Piece.Coat)));
    Check("masks are shared where they can be", PatternPainter.MasksOf((Look.Original with { Pattern = "dots" }).WithPattern(0, new PiecePattern("dots", 1)).WithPattern(1, new PiecePattern("dipped")).WithPattern(7, new PiecePattern("dipped"))).OrderBy(m => m.Piece).SequenceEqual(new[] { ("dots", -1), ("dipped", 1), ("dipped", 7) }));
    var coat = Look.Original.WithPart((int)Piece.Coat, 0x111111);
    Check("sleeves follow the coat until they have their own color", BodyParts.ColorOf(coat, (int)Piece.Sleeves) == 0x111111 && BodyParts.ColorOf(coat.WithPart((int)Piece.Sleeves, 0x222222), (int)Piece.Sleeves) == 0x222222 && BodyParts.ColorOf(coat, (int)Piece.Skirt) == null);
}
Console.WriteLine(failed == 0 ? "ALL PASSED" : $"{failed} FAILED");
return failed;

// A body-sized tube whose texture wraps around it once.
static BodyShape Tube()
{
    const int around = 24, up = 10;
    var positions = new List<Vector3>(); var uvs = new List<Vector2>(); var triangles = new List<int>();
    for (int y = 0; y <= up; y++) for (int i = 0; i <= around; i++)
    {
        double a = i * Math.PI * 2 / around + Math.PI;
        positions.Add(new Vector3(0.18f * (float)Math.Sin(a), y / (float)up, 0.18f * (float)Math.Cos(a)));
        uvs.Add(new Vector2(i / (float)around, y / (float)up));
    }
    for (int y = 0; y < up; y++) for (int i = 0; i < around; i++)
    {
        int a = y * (around + 1) + i;
        triangles.AddRange(new[] { a, a + 1, a + around + 1, a + 1, a + around + 2, a + around + 1 });
    }
    return new BodyShape { Positions = positions.ToArray(), Uvs = uvs.ToArray(), Triangles = triangles.ToArray() };
}

class FakeCanvas : ICanvas
{
    public readonly List<(Box box, int rgb)> Fills = new();
    private readonly List<(Box box, string text)> _texts = new();
    private readonly System.Text.StringBuilder _svg = new();
    private int _clips;
    public void Clear() { Fills.Clear(); _texts.Clear(); _svg.Clear(); }
    public bool Has(string text) => _texts.Any(t => t.text == text);
    public Box Find(string text) => _texts.First(t => t.text == text).box;
    public string Svg() => FormattableString.Invariant($"<svg xmlns='http://www.w3.org/2000/svg' width='1300' height='950' style='background:#667'>{_svg}</svg>");
    private void Add(FormattableString s) => _svg.AppendLine(FormattableString.Invariant(s));
    public void Fill(Box b, int rgb, float alpha) { Fills.Add((b, rgb)); Add($"<rect x='{b.X}' y='{b.Y}' width='{b.W}' height='{b.H}' fill='#{rgb:X6}' opacity='{alpha}'/>"); }
    public void Text(Box b, string text, int size, int rgb, bool center)
    {
        _texts.Add((b, text));
        Add($"<foreignObject x='{b.X}' y='{b.Y}' width='{b.W}' height='{b.H}'><div xmlns='http://www.w3.org/1999/xhtml' style='font:{size}px Arial;line-height:1.1;color:#{rgb:X6};height:100%;display:flex;align-items:center;justify-content:{(center ? "center" : "flex-start")};text-align:{(center ? "center" : "left")};overflow:hidden;white-space:{(size < 10 ? "normal" : "pre")}'>{System.Net.WebUtility.HtmlEncode(text)}</div></foreignObject>");
    }
    public void Picture(Box b, string sheet, int index, int count, int tint)
    {
        int rows = (count + 7) / 8;
        Add($"<svg x='{b.X}' y='{b.Y}' width='{b.W}' height='{b.H}' viewBox='{index % 8} {index / 8} 1 1'><image href='{sheet}' width='8' height='{rows}' preserveAspectRatio='none'/></svg>");
    }
    public void Preview(Box b, bool drawable) { }
    public void BeginClip(Box b) => Add($"<clipPath id='c{++_clips}'><rect x='{b.X}' y='{b.Y}' width='{b.W}' height='{b.H}'/></clipPath><g clip-path='url(#c{_clips})'>");
    public void EndClip() => _svg.AppendLine("</g>");
}
