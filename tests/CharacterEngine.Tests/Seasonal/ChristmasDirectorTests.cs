namespace CharacterEngine.Tests.Seasonal;

using System.Windows.Media;
using System.Windows.Media.Imaging;
using CharacterEngine;
using CharacterEngine.Physics;
using CharacterEngine.Seasonal;
using CharacterEngine.StateMachine;
using CharacterEngine.Tests.Fakes;
using MonkeyStack.Core.Animation;
using MonkeyStack.Core.Character;

/// <summary>
/// A karácsonyi mód (docs/character_engine/christmas.md) a valódi állapotgéppel és fizikával. Minden lépés 0,1 s. A
/// karakter 100×100-as, a talppontja (300, 500)-on van, a képernyő 1000×600-as (munkaterület 1000×560, közepe (500, 280)).
/// </summary>
public class ChristmasDirectorTests
{
    private static readonly PhysicsSettings TestSettings = PhysicsSettings.Default with
    {
        GravityPxPerSec2 = 1000.0,
        MaxFallSpeedPxPerSec = 500.0,
        MaxDeltaTime = TimeSpan.FromMilliseconds(100),
        WalkSpeedPxPerSec = 120.0,
    };

    private static readonly TimeSpan Tick = TimeSpan.FromMilliseconds(100);
    private static readonly PlatformSegment Floor = new(Y: 500, LeftX: 0, RightX: 1000);
    private static readonly ScreenArea Screen = new(new ScreenRect(0, 0, 1000, 600), new ScreenRect(0, 0, 1000, 560), false);

    private readonly CharacterPhysicsModel _model;
    private readonly FakeAnimation _shown = new(100, 100);
    private DateTime _today = new(2026, 12, 3);
    private double _random = 0.99;
    private bool _actionRunning;

    public ChristmasDirectorTests()
    {
        var physics = new PhysicsEngine(TestSettings);
        _model = new CharacterPhysicsModel(new MovementStateMachine(physics, () => false, () => TimeSpan.FromHours(1)));
        _shown.CurrentFrame = Upright;
    }

    /// <summary>Felső fele átlátszatlan, alsó fele átlátszó: a katalógus "álló" póza.</summary>
    private static BitmapSource Upright { get; } = Bitmap(8, 8, (_, y) => y < 4 ? (byte)255 : (byte)0);

    /// <summary>Csak a bal oszlopai átlátszatlanok: ismeretlen póz.</summary>
    private static BitmapSource Unknown { get; } = Bitmap(8, 8, (x, _) => x < 2 ? (byte)255 : (byte)0);

    private static BitmapSource Bitmap(int w, int h, Func<int, int, byte> alpha)
    {
        byte[] pixels = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                pixels[(((y * w) + x) * 4) + 3] = alpha(x, y);
            }
        }

        var bitmap = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, pixels, w * 4);
        bitmap.Freeze();
        return bitmap;
    }

    private static PoseCatalog Catalog(string character = "mango", HatAnchor? anchor = null) => new(
        [(PoseCatalog.TrySignature(Upright, 16)!, new PoseMatch(character, anchor ?? new HatAnchor(0.5, 0.1, 6, 1.0)))],
        16,
        new HatImage(Bitmap(4, 4, (_, _) => 255), 40, 20, 30));

    private ChristmasDirector Director(PoseCatalog? catalog = null, IReadOnlyList<SnowballSceneAnimations>? scenes = null) =>
        new(catalog ?? Catalog(), scenes, () => _today, () => _random);

    private ChristmasStep Step(ChristmasDirector director, bool mouseDown = false, double cursorX = -1000, double cursorY = -1000)
    {
        _model.Update(Tick, [Floor], cursorX, cursorY, mouseDown, 100, 100);
        return director.Step(Tick, _model, _model, [Floor], [Screen], _shown, _actionRunning);
    }

    private ChristmasStep StepUntil(ChristmasDirector director, Func<ChristmasStep, bool> done, int max = 300)
    {
        var step = Step(director);
        for (int i = 1; i < max && !done(step); i++)
        {
            step = Step(director);
        }

        Assert.True(done(step), "A várt állapot nem állt be.");
        return step;
    }

    private void Land(ChristmasDirector director, double x = 300)
    {
        _model.SetPosition(x, Floor.Y - 20);
        for (int i = 0; i < 20 && _model.State != MovementState.Idle; i++)
        {
            Step(director);
        }

        Assert.Equal(MovementState.Idle, _model.State);
    }

    [Theory]
    [InlineData(12, true)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(11, false)]
    public void Season_IsDecemberAndJanuary(int month, bool expected) =>
        Assert.Equal(expected, ChristmasDirector.IsSeason(new DateTime(2026, month, 15)));

    [Fact]
    public void Hat_SitsOnTheHeadAnchor_InSeason()
    {
        var director = Director();
        Land(director);

        var hat = Step(director).Frame.Hat;

        Assert.NotNull(hat);
        Assert.Equal(300, hat.X, 3);   // bal szél 250 + 0,5 · 100
        Assert.Equal(410, hat.Y, 3);   // teteje 400 + 0,1 · 100
        Assert.Equal(40, hat.Size, 3); // 40 · 1,0 · 100 / 100
        Assert.Equal(0.5, hat.PivotX, 3);
        Assert.Equal(0.75, hat.PivotY, 3);
        Assert.Equal(6, hat.Angle, 3);
        Assert.False(hat.Flip);
    }

    [Fact]
    public void Hat_IsMirrored_WhenFacingLeft()
    {
        var director = Director(Catalog(anchor: new HatAnchor(0.3, 0.1, 6, 1.0)));
        var body = new Body { X = 300, Y = 500, IsFacingLeft = true };

        var hat = director.Step(Tick, body, body, [Floor], [Screen], _shown, false).Frame.Hat;

        Assert.NotNull(hat);
        Assert.Equal(320, hat.X, 3); // 250 + (1 − 0,3) · 100
        Assert.Equal(-6, hat.Angle, 3);
        Assert.True(hat.Flip);
    }

    [Fact]
    public void Hat_Hidden_OutOfSeason_OrOnUnknownPose()
    {
        var director = Director();
        Land(director);
        Assert.NotNull(Step(director).Frame.Hat);

        _shown.CurrentFrame = Unknown;
        Assert.Null(Step(director).Frame.Hat);

        _shown.CurrentFrame = Upright;
        _today = new DateTime(2026, 3, 1);
        Assert.Null(Step(director).Frame.Hat);
    }

    [Fact]
    public void LightSnow_StartsOnItsOwn_InSeason_AndFalls()
    {
        _random = 0.5;
        var director = Director();
        Land(director);

        // Az első havazás 20–60 s után kezdődik (itt 40 s), és 5 s alatt erősödik.
        var step = StepUntil(director, s => s.Frame.Snowflakes.Count > 0, max: 500);
        double y = step.Frame.Snowflakes[0].Y;
        step = Step(director);

        Assert.True(step.Frame.Snowflakes[0].Y > y);
    }

    [Fact]
    public void NoSnow_OutOfSeason_UntilRequested()
    {
        _today = new DateTime(2026, 6, 1);
        _random = 0.5;
        var director = Director();
        Land(director);

        for (int i = 0; i < 700; i++)
        {
            Assert.Empty(Step(director).Frame.Snowflakes);
        }

        director.RequestSnowfall();
        StepUntil(director, s => s.Frame.Snowflakes.Count > 0, max: 100);
    }

    [Fact]
    public void RequestedScene_Blizzard_Knead_Throw_Splat_ThenFree()
    {
        var director = Director();
        Land(director);
        director.RequestSnowballScene();

        var step = Step(director);
        Assert.True(director.IsSceneRunning);
        Assert.Equal(MovementDirectiveKind.Hold, _model.Directive.Kind);
        step = StepUntil(director, s => s.Frame.GroundSnow is not null, max: 5);
        Assert.Equal(Floor.Y, step.Frame.GroundSnow!.Y);

        // Hóvihar: sok pehely; gyúrás: a hógolyó a mancsban nő.
        step = StepUntil(director, s => s.Frame.Snowball is not null);
        Assert.True(step.Frame.Snowflakes.Count > 20);
        double small = step.Frame.Snowball!.Radius;
        step = Step(director);
        Assert.True(step.Frame.Snowball!.Radius > small);

        // Dobás: a hógolyó a képernyő közepe felé repül, és közben nő.
        step = StepUntil(director, s => s.Frame.Snowball is { Radius: > 8 });
        var flying = step.Frame.Snowball!;
        step = Step(director);
        Assert.True(step.Frame.Snowball!.Radius > flying.Radius);
        Assert.True(step.Frame.Snowball.X > flying.X);

        // Becsapódás a munkaterület közepén: a folt két másodpercig áll, aztán lefolyik.
        step = StepUntil(director, s => s.Frame.Splat is not null);
        var splat = step.Frame.Splat!;
        Assert.Equal(500, splat.CenterX, 3);
        Assert.Equal(280, splat.CenterY, 3);
        Assert.Equal(560 * 0.3, splat.Radius, 3);
        Assert.Null(step.Frame.Snowball);
        for (int i = 0; i < 20; i++)
        {
            Assert.Equal(0, Step(director).Frame.Splat!.Drip);
        }

        step = StepUntil(director, s => s.Frame.Splat is { Drip: > 0.5 });
        StepUntil(director, s => s.Frame.Splat is null);

        StepUntil(director, _ => !director.IsSceneRunning);
        Assert.Equal(MovementDirectiveKind.Free, _model.Directive.Kind);
    }

    [Fact]
    public void Scene_TurnsTowardsTheScreenCentre_First()
    {
        var director = Director();
        Land(director, x: 800);
        Assert.False(_model.IsFacingLeft);
        director.RequestSnowballScene();

        StepUntil(director, _ => _model.Directive.Kind == MovementDirectiveKind.Hold);

        Assert.True(_model.IsFacingLeft);
        Assert.InRange(_model.X, 770, 800);
    }

    [Fact]
    public void Scene_WithTheCharactersOwnFrames_ShowsThem()
    {
        var knead = new Animation([Upright], 8, 8);
        var toss = new Animation([Upright, Upright, Upright, Upright], 8, 8);
        var laugh = new Animation([Upright], 8, 8);
        var scenes = new SnowballSceneAnimations("mango", knead, toss, laugh, (0.7, 0.7), [(0.4, 0.4), (0.3, 0.3), (0.3, 0.2), (0.8, 0.3)], 3);
        var director = Director(scenes: [scenes]);
        Land(director);
        director.RequestSnowballScene();

        var step = StepUntil(director, s => s.MovementAnimation is not null);
        Assert.Same(knead, step.MovementAnimation);
        Assert.Equal(100, knead.GetWidth()); // a karakter méretére igazítva

        step = StepUntil(director, s => ReferenceEquals(s.MovementAnimation, toss));
        step = StepUntil(director, s => ReferenceEquals(s.MovementAnimation, laugh));
        Assert.True(step.Frame.Snowball is not null || step.Frame.Splat is not null);
    }

    [Fact]
    public void Scene_DoesNotStart_WhileAnActionRuns()
    {
        var director = Director();
        Land(director);
        _actionRunning = true;
        director.RequestSnowballScene();

        for (int i = 0; i < 20; i++)
        {
            Step(director);
            Assert.False(director.IsSceneRunning);
        }

        _actionRunning = false;
        StepUntil(director, _ => director.IsSceneRunning, max: 5);
    }

    [Fact]
    public void Scene_Aborts_WhenTheCharacterIsGrabbed()
    {
        var director = Director();
        Land(director);
        director.RequestSnowballScene();
        StepUntil(director, s => s.Frame.Snowball is not null);

        var step = Step(director, mouseDown: true, cursorX: 300, cursorY: 450);

        Assert.False(director.IsSceneRunning);
        Assert.Equal(MovementState.Dragging, _model.State);
        Assert.Null(step.Frame.Snowball);
    }

    [Fact]
    public void RandomScene_OnIdleStart_InSeasonOnly()
    {
        _random = 0.0; // minden esély teljesül
        _today = new DateTime(2026, 7, 1);
        var director = Director();
        Land(director);
        Assert.False(director.IsSceneRunning);

        _today = new DateTime(2026, 12, 24);
        var other = Director();
        Land(other, x: 600);
        Assert.True(other.IsSceneRunning);
    }

    private sealed class Body : ICharacterPhysicsModel, IDirectableMovement
    {
        public double X { get; set; }

        public double Y { get; set; }

        public MovementState State { get; set; } = MovementState.Idle;

        public bool IsFacingLeft { get; set; }

        public MovementDirective Directive { get; set; } = MovementDirective.Free;

        public bool IsAtTarget => false;

        public bool IsJumping => false;

        public void Update(TimeSpan deltaTime, IReadOnlyList<PlatformSegment> platforms, double cursorX, double cursorY,
            bool isMouseDown, int characterWidth, int characterHeight)
        {
        }
    }
}
