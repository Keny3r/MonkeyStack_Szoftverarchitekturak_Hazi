namespace CharacterEngine.Actions;

using CharacterEngine.Physics;
using MonkeyStack.Core.Character;

/// <summary>
/// Egy földre tett kellék (pl. az elejtett kagyló) fizikai teste: ugyanazokkal a szabályokkal esik és landol, mint a
/// karakter (<see cref="IPhysicsEngine"/>), így ha az ablakot, amelyen fekszik, elmozdítják vagy bezárják, a következő
/// felületre esik. A pozíció a kellék talppontja (alsó-középső pont), mint a karakteré.
/// </summary>
internal sealed class PropBody
{
    private readonly IPhysicsEngine _physics;
    private double _velocityY;

    public PropBody(IPhysicsEngine physics, double x, double y)
    {
        _physics = physics;
        X = x;
        Y = y;
    }

    public double X { get; private set; }

    public double Y { get; private set; }

    /// <summary>Igaz, amíg esik (nincs alatta felület).</summary>
    public bool IsFalling { get; private set; }

    /// <summary>A felület, amelyen a kellék fekszik, vagy <c>null</c>, ha esik.</summary>
    public PlatformSegment? Support(IReadOnlyList<PlatformSegment> platforms) =>
        IsFalling ? null : _physics.FindSupportingPlatform(X, Y, platforms);

    /// <summary>Egy lépés: ha nincs alatta felület, esik, és a következőre landol (a karakter esésével azonos módon).</summary>
    public void Step(TimeSpan deltaTime, IReadOnlyList<PlatformSegment> platforms)
    {
        if (platforms.Count == 0)
        {
            return;
        }

        if (!IsFalling)
        {
            if (_physics.FindSupportingPlatform(X, Y, platforms) is { } support)
            {
                Y = support.Y;
                return;
            }

            IsFalling = true;
            _velocityY = 0;
        }

        if (_physics.FindFallbackGround(X, Y, platforms) is { } ground)
        {
            X = Math.Clamp(X, ground.LeftX, ground.RightX);
            Land(ground);
            return;
        }

        double previousY = Y;
        var (newY, newVelocity) = _physics.ApplyGravity(Y, _velocityY, deltaTime);
        if (_physics.FindLandingPlatform(X, previousY, newY, platforms) is { } landing)
        {
            Land(landing);
            return;
        }

        Y = newY;
        _velocityY = newVelocity;
    }

    private void Land(PlatformSegment platform)
    {
        Y = platform.Y;
        _velocityY = 0;
        IsFalling = false;
    }
}
