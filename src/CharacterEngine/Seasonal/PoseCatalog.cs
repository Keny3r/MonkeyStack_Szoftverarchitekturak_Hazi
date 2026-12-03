namespace CharacterEngine.Seasonal;

using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;

/// <summary>
/// A mikulássapka helye egy pózon: a fejtető a képkocka méretéhez viszonyítva (0–1), a sapka dőlése fokban (jobbra néző
/// karakternél, az óramutató járásával egyező irányban pozitív) és mérete (a sapkakép 100 px-es képkockán mért
/// méretének szorzója).
/// </summary>
public readonly record struct HatAnchor(double X, double Y, double Angle, double Scale);

/// <summary>Egy felismert póz: melyik karakteré (pl. <c>kagylo</c>, <c>mango</c>), és hová kerül rajta a sapka.</summary>
/// <param name="Character">A karakter kulcsa.</param>
/// <param name="Hat">A sapka helye, vagy <c>null</c>, ha ezen a pózon nincs sapka (pl. fejjel lefelé lóg).</param>
public sealed record PoseMatch(string Character, HatAnchor? Hat);

/// <summary>
/// A szállított pózok (képkockák) katalógusa a mikulássapkához (docs/character_engine/christmas.md). A képkockát a tartalma
/// alapján ismeri fel: egy 16×16-os átlátszósági lenyomatot vet össze az előre kiszámoltakkal
/// (<c>assets/christmas/poses.json</c>), így bármelyik animációs objektum és bármilyen méretre skálázott képkocka esetén
/// működik. Az eredményt képkockánként megjegyzi. Szálbiztos.
/// </summary>
public sealed class PoseCatalog
{
    /// <summary>Ennél nagyobb átlagos cellánkénti eltérésnél (0–255) a képkocka ismeretlen.</summary>
    public const double MaxMeanDifference = 14.0;

    private readonly (byte[] Signature, PoseMatch Match)[] _entries;
    private readonly int _signatureSize;
    private readonly ConditionalWeakTable<BitmapSource, MatchBox> _cache = new();

    /// <param name="entries">A pózok lenyomata és adatai.</param>
    /// <param name="signatureSize">A lenyomat oldalhossza (cellában).</param>
    /// <param name="hat">A sapka képe és forgáspontja; <c>null</c>: nincs sapka.</param>
    public PoseCatalog(IEnumerable<(byte[] Signature, PoseMatch Match)> entries, int signatureSize, HatImage? hat)
    {
        ArgumentNullException.ThrowIfNull(entries);
        _entries = entries.ToArray();
        _signatureSize = signatureSize > 0 ? signatureSize : 16;
        Hat = hat;
    }

    /// <summary>Üres katalógus: semmit nem ismer fel, nincs sapka.</summary>
    public static PoseCatalog Empty { get; } = new([], 16, null);

    /// <summary>A sapka képe, vagy <c>null</c>, ha nem tölthető be.</summary>
    public HatImage? Hat { get; }

    /// <summary>A pózok száma.</summary>
    public int Count => _entries.Length;

    /// <summary>
    /// Betölti a katalógust az assets mappából (<c>christmas/poses.json</c> és a sapka képe). Ha valami hiányzik vagy
    /// hibás, üres katalógust ad: a karácsonyi mód ilyenkor sapka nélkül fut.
    /// </summary>
    public static PoseCatalog Load(string assetsDirectory)
    {
        try
        {
            string path = Path.Combine(assetsDirectory, "christmas", "poses.json");
            if (!File.Exists(path))
            {
                return Empty;
            }

            using var json = JsonDocument.Parse(File.ReadAllText(path));
            var root = json.RootElement;
            int size = root.GetProperty("signatureSize").GetInt32();

            HatImage? hat = null;
            if (root.TryGetProperty("hat", out var hatJson))
            {
                string image = Path.Combine(assetsDirectory, hatJson.GetProperty("image").GetString() ?? string.Empty);
                if (File.Exists(image))
                {
                    hat = new HatImage(
                        LoadBitmap(image),
                        hatJson.GetProperty("size").GetDouble(),
                        hatJson.GetProperty("pivotX").GetDouble(),
                        hatJson.GetProperty("pivotY").GetDouble());
                }
            }

            var entries = new List<(byte[], PoseMatch)>();
            foreach (var pose in root.GetProperty("poses").EnumerateArray())
            {
                byte[] signature = Convert.FromBase64String(pose.GetProperty("sig").GetString() ?? string.Empty);
                if (signature.Length != size * size)
                {
                    continue;
                }

                HatAnchor? anchor = pose.TryGetProperty("x", out var x)
                    ? new HatAnchor(x.GetDouble(), pose.GetProperty("y").GetDouble(), pose.GetProperty("angle").GetDouble(),
                        pose.GetProperty("scale").GetDouble())
                    : null;
                entries.Add((signature, new PoseMatch(pose.GetProperty("character").GetString() ?? string.Empty, anchor)));
            }

            return new PoseCatalog(entries, size, hat);
        }
        catch (Exception ex) when (ex is IOException or JsonException or FormatException or InvalidOperationException
                                       or KeyNotFoundException or NotSupportedException or UnauthorizedAccessException)
        {
            return Empty;
        }
    }

    /// <summary>A képkockához legjobban illő póz, vagy <c>null</c>, ha egyik sem elég közeli (vagy nincs képkocka).</summary>
    public PoseMatch? Match(BitmapSource? frame)
    {
        if (frame is null || _entries.Length == 0)
        {
            return null;
        }

        return _cache.GetValue(frame, f => new MatchBox(FindBest(f))).Match;
    }

    private PoseMatch? FindBest(BitmapSource frame)
    {
        byte[]? signature = TrySignature(frame, _signatureSize);
        if (signature is null)
        {
            return null;
        }

        PoseMatch? best = null;
        long bestDistance = long.MaxValue;
        foreach (var (reference, match) in _entries)
        {
            long distance = 0;
            for (int i = 0; i < signature.Length && distance < bestDistance; i++)
            {
                distance += Math.Abs(signature[i] - reference[i]);
            }

            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = match;
            }
        }

        return bestDistance <= MaxMeanDifference * signature.Length ? best : null;
    }

    /// <summary>
    /// A képkocka átlátszósági lenyomata: <paramref name="size"/>×<paramref name="size"/> cella, mindegyikben az
    /// átlátszóság (alfa) egész átlaga. Ugyanígy számolja az előállító szkript is, hogy a kettő összevethető legyen.
    /// </summary>
    public static byte[]? TrySignature(BitmapSource frame, int size)
    {
        ArgumentNullException.ThrowIfNull(frame);
        int w = frame.PixelWidth;
        int h = frame.PixelHeight;
        if (w <= 0 || h <= 0 || size <= 0)
        {
            return null;
        }

        try
        {
            BitmapSource source = frame.Format == PixelFormats.Bgra32 || frame.Format == PixelFormats.Pbgra32
                ? frame
                : new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
            int stride = w * 4;
            byte[] pixels = new byte[stride * h];
            source.CopyPixels(pixels, stride, 0);

            byte[] signature = new byte[size * size];
            for (int j = 0; j < size; j++)
            {
                int y0 = j * h / size, y1 = (j + 1) * h / size;
                for (int i = 0; i < size; i++)
                {
                    int x0 = i * w / size, x1 = (i + 1) * w / size;
                    long total = 0;
                    for (int y = y0; y < y1; y++)
                    {
                        int row = y * stride;
                        for (int x = x0; x < x1; x++)
                        {
                            total += pixels[row + (x * 4) + 3];
                        }
                    }

                    signature[(j * size) + i] = (byte)(total / Math.Max(1, (x1 - x0) * (y1 - y0)));
                }
            }

            return signature;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or NotSupportedException)
        {
            // pl. nem fagyasztott képkocka egy másik szálról: ilyenkor nincs sapka
            return null;
        }
    }

    private static BitmapImage LoadBitmap(string path)
    {
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.UriSource = new Uri(path, UriKind.Absolute);
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }

    private sealed class MatchBox(PoseMatch? match)
    {
        public PoseMatch? Match { get; } = match;
    }
}

/// <summary>A sapka képe és a forgáspontja (a prém közepe) a kép saját egységében (<see cref="Size"/>×<see cref="Size"/>).</summary>
public sealed record HatImage(BitmapSource Image, double Size, double PivotX, double PivotY);
