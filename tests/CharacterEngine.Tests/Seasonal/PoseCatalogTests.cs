namespace CharacterEngine.Tests.Seasonal;

using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CharacterEngine.Seasonal;

/// <summary>
/// A szállított pózkatalógus (<c>assets/christmas/poses.json</c>, docs/character_engine/christmas.md): a képkockákat a
/// tartalmuk alapján ismeri fel, átméretezve is.
/// </summary>
public class PoseCatalogTests
{
    private static readonly string Assets = FindAssets();

    private static string FindAssets()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, "assets");
            if (File.Exists(Path.Combine(candidate, "christmas", "poses.json")))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException("Nincs assets/christmas/poses.json a teszt mappája fölött.");
    }

    private static BitmapSource Load(string relative, double scale = 1.0)
    {
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.UriSource = new Uri(Path.Combine(Assets, relative), UriKind.Absolute);
        bitmap.EndInit();
        bitmap.Freeze();
        if (Math.Abs(scale - 1.0) < 1e-9)
        {
            return bitmap;
        }

        var scaled = new TransformedBitmap(bitmap, new ScaleTransform(scale, scale));
        scaled.Freeze();
        return scaled;
    }

    [Fact]
    public void Load_ReadsEveryPose_AndTheHat()
    {
        var catalog = PoseCatalog.Load(Assets);

        Assert.True(catalog.Count > 400);
        Assert.NotNull(catalog.Hat);
        Assert.Equal(40, catalog.Hat.Size);
    }

    [Theory]
    [InlineData("characters/kagylo/v2/idle/frame1.png", 1.0)]
    [InlineData("characters/kagylo/v2/walking/frame3.png", 1.0)]
    [InlineData("characters/kagylo/v2/idle/frame5.png", 1.3)]
    [InlineData("characters/kagylo/v2/christmas/gyur/frame2.png", 0.8)]
    public void Kagylo_IsRecognised_WithAHat(string frame, double scale)
    {
        var match = PoseCatalog.Load(Assets).Match(Load(frame, scale));

        Assert.NotNull(match);
        Assert.Equal("kagylo", match.Character);
        Assert.NotNull(match.Hat);
        Assert.InRange(match.Hat.Value.Y, 0.0, 0.7);
    }

    [Fact]
    public void Mango_IsRecognised()
    {
        var match = PoseCatalog.Load(Assets).Match(Load("movement/idle/frame1.png"));

        Assert.NotNull(match);
        Assert.Equal("mango", match.Character);
        Assert.NotNull(match.Hat);
    }

    [Fact]
    public void HangingPose_HasNoHat()
    {
        var match = PoseCatalog.Load(Assets).Match(Load("characters/kagylo/v2/dragging/frame1.png"));

        Assert.NotNull(match);
        Assert.Null(match.Hat);
    }

    [Fact]
    public void NonCharacterImage_IsNotRecognised()
    {
        Assert.Null(PoseCatalog.Load(Assets).Match(Load("characters/kagylo/v2/actions/palma_bal/frame1.png")));
    }

    [Fact]
    public void MissingFiles_GiveAnEmptyCatalog()
    {
        var catalog = PoseCatalog.Load(Path.Combine(Path.GetTempPath(), "nincs-ilyen-" + Guid.NewGuid()));

        Assert.Equal(0, catalog.Count);
        Assert.Null(catalog.Hat);
        Assert.Null(catalog.Match(Load("characters/kagylo/v2/idle/frame1.png")));
    }
}
