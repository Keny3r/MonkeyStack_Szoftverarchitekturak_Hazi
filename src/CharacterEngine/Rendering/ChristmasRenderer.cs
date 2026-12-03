namespace CharacterEngine.Rendering;

using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using CharacterEngine.Seasonal;

/// <summary>
/// A karácsonyi mód kirajzolója (docs/character_engine/christmas.md): a <see cref="ChristmasFrame"/> alapján a sapkát, a
/// hópelyheket, a hógolyót, a képernyőre csapódott hófoltot és a felületre hullott havat rajzolja saját rétegekre. A
/// WPF elemeket újrahasznosítja (a hópelyhekhez egy készletből), így képkockánként nem jönnek létre új elemek. Csak a UI
/// szálon használható.
/// </summary>
internal sealed class ChristmasRenderer
{
    private static readonly Brush FlakeBrush = Frozen(new RadialGradientBrush(
        Color.FromArgb(255, 255, 255, 255), Color.FromArgb(210, 214, 226, 240)));

    private static readonly Brush SnowBrush = Frozen(new RadialGradientBrush(
        new GradientStopCollection
        {
            new(Color.FromRgb(255, 255, 255), 0.0),
            new(Color.FromRgb(246, 249, 252), 0.6),
            new(Color.FromRgb(224, 233, 243), 1.0),
        })
    { GradientOrigin = new Point(0.4, 0.35) });

    private static readonly Brush BallBrush = Frozen(new RadialGradientBrush(
        new GradientStopCollection
        {
            new(Color.FromRgb(255, 255, 255), 0.0),
            new(Color.FromRgb(236, 242, 248), 0.55),
            new(Color.FromRgb(190, 206, 222), 1.0),
        })
    { GradientOrigin = new Point(0.35, 0.3) });

    private static readonly Brush EdgeBrush = Frozen(new SolidColorBrush(Color.FromRgb(176, 194, 214)));

    private readonly List<Ellipse> _flakes = [];
    private Canvas? _target;
    private Canvas? _groundLayer;
    private Canvas? _hatLayer;
    private Canvas? _frontLayer;
    private Canvas? _splatLayer;

    private Rectangle? _ground;
    private Image? _hat;
    private ScaleTransform? _hatFlip;
    private RotateTransform? _hatRotate;
    private Ellipse? _ball;
    private Path? _splat;
    private ScaleTransform? _splatScale;
    private TranslateTransform? _splatMove;
    private int _splatSeed = -1;
    private SplatShape? _splatShape;

    public void Render(Canvas target, ChristmasFrame? frame)
    {
        if (frame is null)
        {
            Hide();
            return;
        }

        Attach(target);
        DrawGround(frame.GroundSnow);
        DrawHat(frame.Hat);
        DrawFlakes(frame.Snowflakes);
        DrawBall(frame.Snowball);
        DrawSplat(frame.Splat);
    }

    public void Hide()
    {
        foreach (var layer in Layers())
        {
            layer.Visibility = Visibility.Collapsed;
        }
    }

    public void Detach()
    {
        if (_target is not null)
        {
            foreach (var layer in Layers())
            {
                _target.Children.Remove(layer);
            }

            _target = null;
        }
    }

    private IEnumerable<Canvas> Layers() =>
        new[] { _groundLayer, _hatLayer, _frontLayer, _splatLayer }.OfType<Canvas>();

    private void Attach(Canvas target)
    {
        if (!ReferenceEquals(_target, target))
        {
            Detach();
            _groundLayer ??= Layer(-2);
            _hatLayer ??= Layer(2);
            _frontLayer ??= Layer(3);
            _splatLayer ??= Layer(4);
            foreach (var layer in Layers())
            {
                target.Children.Add(layer);
            }

            _target = target;
        }

        foreach (var layer in Layers())
        {
            layer.Visibility = Visibility.Visible;
        }
    }

    private static Canvas Layer(int zIndex)
    {
        var layer = new Canvas { IsHitTestVisible = false };
        Panel.SetZIndex(layer, zIndex);
        return layer;
    }

    private void DrawGround(GroundSnow? snow)
    {
        if (snow is null)
        {
            if (_ground is not null)
            {
                _ground.Visibility = Visibility.Collapsed;
            }

            return;
        }

        if (_ground is null)
        {
            _ground = new Rectangle { Fill = SnowBrush, Stroke = EdgeBrush, StrokeThickness = 1 };
            _groundLayer!.Children.Add(_ground);
        }

        double height = Math.Max(1.0, snow.Height);
        _ground.Visibility = Visibility.Visible;
        _ground.Width = Math.Max(1.0, snow.Right - snow.Left);
        _ground.Height = height + 2;
        _ground.RadiusX = Math.Min(height * 2.5, _ground.Width / 2);
        _ground.RadiusY = height;
        Canvas.SetLeft(_ground, snow.Left);
        Canvas.SetTop(_ground, snow.Y - height);
    }

    private void DrawHat(HatPlacement? hat)
    {
        if (hat is null)
        {
            if (_hat is not null)
            {
                _hat.Visibility = Visibility.Collapsed;
            }

            return;
        }

        if (_hat is null)
        {
            _hatFlip = new ScaleTransform();
            _hatRotate = new RotateTransform();
            _hat = new Image { Stretch = Stretch.Fill, RenderTransform = new TransformGroup { Children = { _hatFlip, _hatRotate } } };
            _hatLayer!.Children.Add(_hat);
        }

        double pivotX = hat.Size * hat.PivotX;
        double pivotY = hat.Size * hat.PivotY;
        _hat.Visibility = Visibility.Visible;
        _hat.Source = hat.Image;
        _hat.Width = hat.Size;
        _hat.Height = hat.Size;

        // Tükrözéskor a kép a forgáspont függőleges tengelye körül fordul meg, így a forgáspont a helyén marad.
        _hatFlip!.ScaleX = hat.Flip ? -1.0 : 1.0;
        _hatFlip.CenterX = pivotX;
        _hatRotate!.Angle = hat.Angle;
        _hatRotate.CenterX = pivotX;
        _hatRotate.CenterY = pivotY;
        Canvas.SetLeft(_hat, hat.X - pivotX);
        Canvas.SetTop(_hat, hat.Y - pivotY);
    }

    private void DrawFlakes(IReadOnlyList<Snowflake> flakes)
    {
        while (_flakes.Count < flakes.Count)
        {
            var ellipse = new Ellipse { Fill = FlakeBrush };
            _flakes.Add(ellipse);
            _frontLayer!.Children.Add(ellipse);
        }

        for (int i = 0; i < _flakes.Count; i++)
        {
            var ellipse = _flakes[i];
            if (i >= flakes.Count)
            {
                ellipse.Visibility = Visibility.Collapsed;
                continue;
            }

            var flake = flakes[i];
            ellipse.Visibility = Visibility.Visible;
            ellipse.Width = flake.Radius * 2;
            ellipse.Height = flake.Radius * 2;
            ellipse.Opacity = flake.Opacity;
            Canvas.SetLeft(ellipse, flake.X - flake.Radius);
            Canvas.SetTop(ellipse, flake.Y - flake.Radius);
        }
    }

    private void DrawBall(SnowballState? ball)
    {
        if (ball is null || ball.Radius <= 0.1)
        {
            if (_ball is not null)
            {
                _ball.Visibility = Visibility.Collapsed;
            }

            return;
        }

        if (_ball is null)
        {
            _ball = new Ellipse { Fill = BallBrush, Stroke = EdgeBrush };
            Panel.SetZIndex(_ball, 1);
            _frontLayer!.Children.Add(_ball);
        }

        _ball.Visibility = Visibility.Visible;
        _ball.Width = ball.Radius * 2;
        _ball.Height = ball.Radius * 2;
        _ball.StrokeThickness = Math.Clamp(ball.Radius / 12.0, 0.8, 3.0);
        Canvas.SetLeft(_ball, ball.X - ball.Radius);
        Canvas.SetTop(_ball, ball.Y - ball.Radius);
    }

    private void DrawSplat(SplatState? splat)
    {
        if (splat is null)
        {
            if (_splat is not null)
            {
                _splat.Visibility = Visibility.Collapsed;
            }

            _splatSeed = -1;
            return;
        }

        if (_splat is null)
        {
            _splatScale = new ScaleTransform();
            _splatMove = new TranslateTransform();
            _splat = new Path
            {
                Fill = SnowBrush,
                Stroke = EdgeBrush,
                RenderTransform = new TransformGroup { Children = { _splatScale, _splatMove } },
            };
            _splatLayer!.Children.Add(_splat);
        }

        if (splat.Seed != _splatSeed)
        {
            _splatSeed = splat.Seed;
            _splatShape = new SplatShape(splat.Radius, splat.Seed);
        }

        var shape = _splatShape!;
        double r = splat.Radius;
        _splat.Visibility = Visibility.Visible;
        _splat.StrokeThickness = Math.Max(1.5, r / 120.0);
        _splat.Data = shape.Build(splat.Drip);

        // Szétterülés: kicsiből kissé túllőve teljes méretre. Lefolyás: lecsúszik, megnyúlik, és elhalványul.
        double appear = EaseOutBack(splat.Appear);
        double drip = splat.Drip;
        _splatScale!.CenterX = r;
        _splatScale.CenterY = r;
        _splatScale.ScaleX = appear * (1.0 - (drip * 0.08));
        _splatScale.ScaleY = appear * (1.0 + (drip * 0.35));
        _splatMove!.Y = drip * drip * r * 0.9;
        _splat.Opacity = drip < 0.45 ? 1.0 : Math.Max(0.0, 1.0 - ((drip - 0.45) / 0.55));
        Canvas.SetLeft(_splat, splat.CenterX - r);
        Canvas.SetTop(_splat, splat.CenterY - r);
    }

    private static double EaseOutBack(double t)
    {
        t = Math.Clamp(t, 0.0, 1.0);
        const double c1 = 1.70158;
        const double c3 = c1 + 1;
        return 0.55 + (0.45 * (1 + (c3 * Math.Pow(t - 1, 3)) + (c1 * Math.Pow(t - 1, 2))));
    }

    private static T Frozen<T>(T freezable)
        where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }

    /// <summary>
    /// A hófolt alakja egy véletlenmagból: egy kör szabálytalan, csomós széllel, körülötte fröccsenésekkel, alul
    /// lecsorgó csíkokkal. A folt a (0, 0)–(2r, 2r) négyzetben van; a csíkok a lefolyással (0–1) nőnek.
    /// </summary>
    private sealed class SplatShape
    {
        private readonly double _radius;
        private readonly Geometry _body;
        private readonly (double X, double Y, double Width, double Length)[] _drips;
        private double _lastDrip = -1;
        private Geometry? _last;

        public SplatShape(double radius, int seed)
        {
            _radius = radius;
            var random = new Random(seed);
            double r = radius;
            Geometry body = new EllipseGeometry(new Point(r, r), r * 0.86, r * 0.86);
            int lumps = 11 + random.Next(4);
            for (int i = 0; i < lumps; i++)
            {
                double a = ((i + (random.NextDouble() * 0.6)) / lumps) * Math.PI * 2;
                double size = r * (0.12 + (random.NextDouble() * 0.12));
                double distance = r * (0.8 + (random.NextDouble() * 0.12));
                body = Geometry.Combine(body,
                    new EllipseGeometry(new Point(r + (Math.Cos(a) * distance), r + (Math.Sin(a) * distance)), size, size),
                    GeometryCombineMode.Union, null);
            }

            for (int i = 0; i < 9; i++)
            {
                double a = random.NextDouble() * Math.PI * 2;
                double distance = r * (1.08 + (random.NextDouble() * 0.35));
                double size = r * (0.02 + (random.NextDouble() * 0.045));
                body = Geometry.Combine(body,
                    new EllipseGeometry(new Point(r + (Math.Cos(a) * distance), r + (Math.Sin(a) * distance)), size, size),
                    GeometryCombineMode.Union, null);
            }

            body.Freeze();
            _body = body;

            // A csíkok a folt alsó feléből indulnak (lefelé: 40°–140°, a képernyőn az y lefelé nő).
            _drips = new (double, double, double, double)[5];
            for (int i = 0; i < _drips.Length; i++)
            {
                double a = (40 + (100.0 * (i + random.NextDouble()) / _drips.Length)) * Math.PI / 180.0;
                _drips[i] = (r + (Math.Cos(a) * r * 0.8), r + (Math.Sin(a) * r * 0.8),
                    r * (0.06 + (random.NextDouble() * 0.07)), r * (0.35 + (random.NextDouble() * 0.75)));
            }
        }

        public Geometry Build(double drip)
        {
            if (_last is not null && Math.Abs(drip - _lastDrip) < 0.01)
            {
                return _last;
            }

            Geometry result = _body;
            foreach (var (x, y, width, length) in _drips)
            {
                double l = (_radius * 0.12) + (length * drip);
                var rect = new RectangleGeometry(new Rect(x - (width / 2), y - (width / 2), width, l + (width / 2)), width / 2, width / 2);
                result = Geometry.Combine(result, rect, GeometryCombineMode.Union, null);
            }

            result.Freeze();
            _lastDrip = drip;
            _last = result;
            return result;
        }
    }
}
