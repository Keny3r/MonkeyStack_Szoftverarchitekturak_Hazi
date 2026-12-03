namespace CharacterEngine.Seasonal;

using System.IO;
using System.Windows.Media.Imaging;
using MonkeyStack.Core.Animation;

/// <summary>
/// Egy karakter saját képsorai a hógolyós jelenethez (Kagylónál <c>assets/characters/kagylo/v2/christmas</c>): gyúrás
/// (ismétlődik), dobás (egyszer) és nevetés (ismétlődik), valamint hogy a hógolyó hol van a képkockákon. A hógolyót nem
/// a képkockák tartalmazzák, hanem a karácsonyi mód rajzolja, hogy nőhessen, és elrepülhessen.
/// </summary>
/// <param name="Character">Melyik karakteré (a <see cref="PoseCatalog"/> kulcsa).</param>
/// <param name="Knead">Gyúrás.</param>
/// <param name="Throw">Dobás.</param>
/// <param name="Laugh">Nevetés a találat után.</param>
/// <param name="KneadBall">A hógolyó középpontja gyúrás közben (képkocka-egységben, 0–1).</param>
/// <param name="ThrowBall">A hógolyó helye a dobás képkockáin az elengedésig (0–1).</param>
/// <param name="ReleaseFrame">A dobás képkockája (0-tól), amelyen a hógolyó elrepül.</param>
public sealed record SnowballSceneAnimations(
    string Character,
    Animation Knead,
    Animation Throw,
    Animation Laugh,
    (double X, double Y) KneadBall,
    IReadOnlyList<(double X, double Y)> ThrowBall,
    int ReleaseFrame)
{
    /// <summary>
    /// Kagyló képsorai (a rajzoló szkript adataival: docs/character_engine/christmas.md). <c>null</c>, ha nem tölthetők be.
    /// </summary>
    public static SnowballSceneAnimations? LoadKagylo(string assetsDirectory)
    {
        string root = Path.Combine(assetsDirectory, "characters", "kagylo", "v2", "christmas");
        var knead = LoadFolder(Path.Combine(root, "gyur"));
        var toss = LoadFolder(Path.Combine(root, "dob"));
        var laugh = LoadFolder(Path.Combine(root, "nevet"));
        if (knead is null || toss is null || laugh is null)
        {
            return null;
        }

        return new SnowballSceneAnimations(
            "kagylo",
            knead,
            toss,
            laugh,
            (0.71, 0.71),
            [(0.40, 0.43), (0.32, 0.27), (0.30, 0.15), (0.82, 0.31)],
            ReleaseFrame: 3);
    }

    /// <summary>Egy mappa <c>frameN.png</c> képei sorrendben, 10 képkocka/s-mal; <c>null</c>, ha nincs egy sem.</summary>
    public static Animation? LoadFolder(string folder)
    {
        try
        {
            if (!Directory.Exists(folder))
            {
                return null;
            }

            var files = Directory.GetFiles(folder, "frame*.png")
                .Select(f => (Path: f, Index: int.TryParse(Path.GetFileNameWithoutExtension(f)[5..], out int i) ? i : int.MaxValue))
                .OrderBy(f => f.Index)
                .Select(f => f.Path)
                .ToList();
            if (files.Count == 0)
            {
                return null;
            }

            var frames = files.Select(LoadBitmap).ToList();
            return new Animation(frames, frames[0].PixelWidth, frames[0].PixelHeight, framesPerSecond: 10.0);
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or UnauthorizedAccessException or InvalidOperationException)
        {
            return null;
        }
    }

    private static BitmapSource LoadBitmap(string path)
    {
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.UriSource = new Uri(path, UriKind.Absolute);
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }
}
