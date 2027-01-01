// Draws the pictures: dotnet run -- outputFolder
//   hats.png, patterns.png       the panel's picture sheets (copy to src/)
//   preview-hats.png, preview-patterns.png   everything on a stand-in crew member, for people
using System.Buffers.Binary;
using System.IO.Compression;
using System.Numerics;
using System.Text;
using MimesisColors;

const int Skin = HatMesh.Main;
string output = args[0];
Directory.CreateDirectory(output);
var crew = Crew(false);
var head = Crew(true);

Sheet("hats.png", 8, Hat.All.Length, 72, 72, (i, c) => { c.Clear(0, 0, 0, 0); Dress(c, head, Hat.All[i], null, 14.5f, 0.68f, 0.55f); });
Sheet("patterns.png", 8, Pattern.All.Length, 72, 72, (i, c) =>
{
    // White, with the pattern as transparency, so the panel can show it in any color.
    for (int y = 0; y < c.H; y++) for (int x = 0; x < c.W; x++)
        c.Set(x, y, 255, 255, 255, (byte)(255 * Pattern.All[i].At(new Vector3((x + .5f) / c.W * .42f - .21f, .82f - (y + .5f) / c.H * .42f, .1f), Vector3.UnitZ)));
});
Sheet("preview-hats.png", 10, Hat.All.Length, 190, 190, (i, c) => { c.Clear(58, 56, 54, 255); Dress(c, head, Hat.All[i], null, 38f, 0.70f, 0.55f); });
int?[] coats = { null, 0x39404F, 0x5B3A30, 0x59633A, 0x6A5A50, 0x7A2F3A };
Sheet("preview-patterns.png", 8, Pattern.All.Length, 230, 330, (i, c) => { c.Clear(58, 56, 54, 255); Dress(c, crew, null, Pattern.All[i], 36f, 0.13f, 0.45f, coats[i % coats.Length]); });
Console.WriteLine($"{Hat.All.Length} hats, {Pattern.All.Length} patterns; heaviest hat: " + Hat.All.Select(h => (h.Id, n: h.Build().Triangles.Values.Sum(t => t.Count) / 6)).MaxBy(h => h.n));
File.WriteAllText(Path.Combine(output, "names.txt"), string.Join("\n", Hat.All.Select(h => h.Name)) + "\n--\n" + string.Join("\n", Pattern.All.Select(p => p.Name)));

void Sheet(string file, int columns, int count, int w, int h, Action<int, Canvas> draw)
{
    int rows = (count + columns - 1) / columns;
    var sheet = new Canvas(columns * w, rows * h);
    Parallel.For(0, count, i =>
    {
        var big = new Canvas(w * 2, h * 2);
        draw(i, big);
        big.ShrinkInto(sheet, i % columns * w, i / columns * h);
    });
    sheet.Save(Path.Combine(output, file));
}

// The crew as seen in the game: hood, goggles, beak, open coat, orange tunic. Unit = head radius, band at y = 0.
static HatMesh Crew(bool headOnly)
{
    const int cloth = 0x5F5058, tunic = 0xC8651F, dark = 0x1A1718, boots = 0x33353A;
    static Vector4 T(float x, float y, float z, float r) => new(x, y, z, r);
    var m = new HatMesh();
    m.Bend = p => new Vector3(p.X, p.Y, p.Z * 1.08f);
    m.Lathe(cloth, (0f, 0.62f), (0.42f, 0.55f), (0.78f, 0.32f), (1.0f, -0.02f), (1.13f, -0.5f), (1.15f, -1.1f), (0.95f, -1.9f));
    m.Bend = null;
    m.Ball(dark, new Vector3(0, -0.85f, 0.62f), new Vector3(0.8f, 0.95f, 0.64f));
    foreach (float s in new[] { 1f, -1f })
    {
        m.Ball(boots, new Vector3(0.4f * s, -0.42f, 1.0f), new Vector3(0.36f, 0.36f, 0.24f));
        m.Ball(0xFFC21F | HatMesh.Glow, new Vector3(0.43f * s, -0.42f, 1.13f), new Vector3(0.29f, 0.32f, 0.16f));
    }
    m.Tube(0x8C95A3, T(0, -0.75f, 0.8f, 0.52f), T(0, -0.85f, 1.4f, 0.36f), T(0, -1.15f, 1.95f, 0.17f), T(0, -1.45f, 2.2f, 0.01f));
    if (headOnly) { m.Lathe(cloth, (0.95f, -1.9f), (1.5f, -2.3f), (1.6f, -3f)); return m; }
    m.At = Matrix4x4.CreateScale(1.08f, 1.08f, 1.08f) * Matrix4x4.CreateTranslation(0, -0.45f, 0);
    m.Lathe(cloth, (0.85f, -1.3f), (1.25f, -1.6f), (1.4f, -2.4f), (1.5f, -3.5f), (1.45f, -3.55f));
    m.Lathe(tunic, (1.4f, -3.4f), (1.55f, -4.4f), (1.4f, -4.4f));
    m.Lathe(0x4A4030, (1.5f, -3.05f), (1.52f, -3.25f));
    foreach (float s in new[] { 1f, -1f })
    {
        m.Tube(cloth, T(1.05f * s, -1.75f, 0, 0.45f), T(1.55f * s, -2.4f, 0, 0.46f), T(1.7f * s, -2.8f, 0.05f, 0.46f));
        m.Tube(tunic, T(1.7f * s, -2.75f, 0.05f, 0.49f), T(1.75f * s, -2.98f, 0.06f, 0.49f));
        m.Tube(boots, T(1.75f * s, -2.95f, 0.06f, 0.34f), T(1.85f * s, -3.7f, 0.2f, 0.28f), T(1.85f * s, -4.1f, 0.3f, 0.26f));
        m.Tube(0x35402F, T(0.65f * s, -4.2f, 0, 0.5f), T(0.7f * s, -5.1f, 0, 0.45f));
        m.Tube(boots, T(0.7f * s, -5.0f, 0, 0.36f), T(0.7f * s, -6.0f, 0, 0.36f), T(0.72f * s, -6.0f, 0.55f, 0.27f));
    }
    return m;
}

static void Dress(Canvas c, HatMesh body, Hat? hat, Pattern? pattern, float zoom, float baseline, float yaw, int? coat = null)
{
    var depth = new float[c.W * c.H];
    Array.Fill(depth, float.MinValue);
    zoom *= 2; // drawn at double size
    var turn = Matrix4x4.CreateRotationY(-yaw) * Matrix4x4.CreateRotationX(0.2f);
    Draw(body, null, pattern);
    if (hat != null) Draw(hat.Build(), hat.Color, null);

    void Draw(HatMesh m, int? main, Pattern? paint)
    {
        var light = Vector3.Normalize(new Vector3(-0.5f, 0.75f, 0.6f));
        foreach (var (key, triangles) in m.Triangles)
        {
            bool glow = key >= HatMesh.Glow, cloth = main == null && !glow && (key == HatMesh.Worn(0x5F5058) || key == HatMesh.Worn(0xC8651F));
            int color = (key == Skin ? main!.Value : key) & 0xFFFFFF;
            for (int i = 0; i < triangles.Count; i += 3)
            {
                Vector3 a = m.Vertices[triangles[i]], b = m.Vertices[triangles[i + 1]], d = m.Vertices[triangles[i + 2]];
                Vector3 A = Vector3.Transform(a, turn), B = Vector3.Transform(b, turn), D = Vector3.Transform(d, turn);
                var s = new[] { A, B, D }.Select(p => new Vector2(c.W / 2f + p.X * zoom, c.H * baseline - p.Y * zoom)).ToArray();
                float area = (s[1].X - s[0].X) * (s[2].Y - s[0].Y) - (s[1].Y - s[0].Y) * (s[2].X - s[0].X);
                if (area >= -1e-5f) continue; // faces away
                Vector3 flat = Vector3.Normalize(Vector3.Cross(b - a, d - a));
                int x0 = Math.Max(0, (int)s.Min(p => p.X)), x1 = Math.Min(c.W - 1, (int)s.Max(p => p.X) + 1), y0 = Math.Max(0, (int)s.Min(p => p.Y)), y1 = Math.Min(c.H - 1, (int)s.Max(p => p.Y) + 1);
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
                {
                    float px = x + .5f, py = y + .5f;
                    float u = ((s[1].X - px) * (s[2].Y - py) - (s[1].Y - py) * (s[2].X - px)) / area, v = ((s[2].X - px) * (s[0].Y - py) - (s[2].Y - py) * (s[0].X - px)) / area, w = 1 - u - v;
                    if (u < -.001f || v < -.001f || w < -.001f) continue;
                    float z = A.Z * u + B.Z * v + D.Z * w;
                    if (z <= depth[y * c.W + x]) continue;
                    depth[y * c.W + x] = z;
                    Vector3 p = a * u + b * v + d * w, n = Vector3.TransformNormal(Vector3.Normalize(m.Normals[triangles[i]] * u + m.Normals[triangles[i + 1]] * v + m.Normals[triangles[i + 2]] * w), turn);
                    int rgb = color;
                    float mask = 0;
                    if (cloth && paint != null)
                    {
                        if (coat != null) rgb = coat.Value;
                        mask = paint.At(new Vector3(p.X, p.Y + 7.2f, p.Z) / 7.82f, flat);
                    }
                    float shade = glow ? 1.1f : (0.42f + 0.8f * Math.Max(0, Vector3.Dot(n, light))) * (0.78f + 0.44f * Pattern.Grime(p));
                    float Mix(int shift) => ((rgb >> shift & 255) * (1 - mask) + (paint == null ? 0 : paint.Color >> shift & 255) * mask) * shade;
                    c.Set(x, y, (byte)Math.Min(255, Mix(16)), (byte)Math.Min(255, Mix(8)), (byte)Math.Min(255, Mix(0)), 255);
                }
            }
        }
    }
}

sealed class Canvas(int w, int h)
{
    public readonly int W = w, H = h;
    private readonly byte[] _data = new byte[w * h * 4];

    public void Set(int x, int y, byte r, byte g, byte b, byte a) { int i = (y * W + x) * 4; _data[i] = r; _data[i + 1] = g; _data[i + 2] = b; _data[i + 3] = a; }
    public void Clear(byte r, byte g, byte b, byte a) { for (int i = 0; i < W * H; i++) Set(i % W, i / W, r, g, b, a); }

    public void ShrinkInto(Canvas to, int left, int top)
    {
        for (int y = 0; y < H / 2; y++) for (int x = 0; x < W / 2; x++)
        {
            int r = 0, g = 0, b = 0, a = 0;
            foreach (int i in new[] { (y * 2 * W + x * 2) * 4, (y * 2 * W + x * 2 + 1) * 4, ((y * 2 + 1) * W + x * 2) * 4, ((y * 2 + 1) * W + x * 2 + 1) * 4 })
            { int o = _data[i + 3]; r += _data[i] * o; g += _data[i + 1] * o; b += _data[i + 2] * o; a += o; }
            if (a > 0) to.Set(left + x, top + y, (byte)(r / a), (byte)(g / a), (byte)(b / a), (byte)(a / 4));
        }
    }

    public void Save(string path)
    {
        using var file = File.Create(path);
        file.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, W); BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), H); header[8] = 8; header[9] = 6;
        Chunk("IHDR", header);
        using var packed = new MemoryStream();
        using (var zip = new ZLibStream(packed, CompressionLevel.SmallestSize, true)) for (int y = 0; y < H; y++) { zip.WriteByte(0); zip.Write(_data, y * W * 4, W * 4); }
        Chunk("IDAT", packed.ToArray());
        Chunk("IEND", Array.Empty<byte>());

        void Chunk(string type, byte[] data)
        {
            byte[] body = Encoding.ASCII.GetBytes(type).Concat(data).ToArray(), number = new byte[4];
            BinaryPrimitives.WriteInt32BigEndian(number, data.Length); file.Write(number); file.Write(body);
            uint crc = 0xFFFFFFFF;
            foreach (byte v in body) { crc ^= v; for (int k = 0; k < 8; k++) crc = (crc >> 1) ^ (0xEDB88320 & (uint)-(int)(crc & 1)); }
            BinaryPrimitives.WriteUInt32BigEndian(number, ~crc); file.Write(number);
        }
    }
}
