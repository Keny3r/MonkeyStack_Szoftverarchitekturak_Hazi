namespace CharacterEngine.Tests.Rendering;

using CharacterEngine.Actions;
using CharacterEngine.Physics;
using CharacterEngine.Rendering;
using CharacterEngine.StateMachine;
using CharacterEngine.Tests.Actions;
using CharacterEngine.Tests.Fakes;
using MonkeyStack.Core.Character;
using MonkeyStack.Core.Events;

/// <summary>A <see cref="RenderManager"/> és az akciók összekötése (docs/character_engine/actions.md).</summary>
public class RenderManagerActionTests
{
    private static readonly PlatformSegment[] Floor = [new(Y: 300, LeftX: 0, RightX: 1000)];

    [Fact]
    public void RunningAction_OverridesTheMovementAnimationInTheSnapshot()
    {
        var provider = new FakeActionProvider { Actions = [FakeActionProvider.Pool(chance: 100)] };
        var (manager, configService) = Create(provider);

        var snapshot = Settle(manager);

        Assert.Same(provider.Actions[0].Animations[CharacterActionPhase.Start], snapshot.MovementAnimation);
        Assert.NotSame(configService.MovementAnimation, snapshot.MovementAnimation);
    }

    [Fact]
    public void WithoutController_TheMovementAnimationIsUnchanged()
    {
        var (manager, configService) = Create(provider: null);

        var snapshot = Settle(manager);

        Assert.Same(configService.MovementAnimation, snapshot.MovementAnimation);
        Assert.Null(snapshot.Props);
    }

    [Fact]
    public void PhysicsModelThatCannotBeDirected_IgnoresTheController()
    {
        var provider = new FakeActionProvider { Actions = [FakeActionProvider.Pool(chance: 100)] };
        var configService = new FakeConfigurationService { MovementAnimation = new FakeAnimation(40, 60) };
        var coordinator = new CharacterEventCoordinator(configService, new FakeOsEventNotifier());
        var manager = new RenderManager(new FakePhysicsModel(), coordinator, actions: new CharacterActionController(provider));

        var snapshot = manager.StepSimulation(TimeSpan.FromMilliseconds(100), Floor, -1000, -1000, false);

        Assert.Same(configService.MovementAnimation, snapshot.MovementAnimation);
    }

    [Fact]
    public void BoredomScene_HidesTheBoredomOverlayAndDrawsBothPalms()
    {
        var starfish = new FakeAnimation();
        var fire = new FakeAnimation();
        var provider = new FakeActionProvider { Actions = [FakeActionProvider.Hammock()] };
        provider.MetricOverlays[Metric.Inactivity] = [starfish];
        var registry = new OsEventDataRegistry { Inactivity = new InactivityEventData { InactivityMinutes = 10 } };
        var (manager, configService) = Create(provider, registry);
        configService.OverlayAnimations = [fire, starfish];
        configService.TriggerConfigurationChanged();

        var snapshot = Settle(manager);
        snapshot = manager.StepSimulation(TimeSpan.FromMilliseconds(50), Floor, -1000, -1000, false);

        Assert.Equal([fire], snapshot.OverlayAnimations);
        Assert.Equal(2, snapshot.Props!.Count);
    }

    private static (RenderManager Manager, FakeConfigurationService Config) Create(FakeActionProvider? provider, OsEventDataRegistry? registry = null)
    {
        var physicsEngine = new PhysicsEngine();
        var physics = new CharacterPhysicsModel(new MovementStateMachine(physicsEngine, () => false, () => TimeSpan.FromHours(1)));
        physics.SetPosition(500, 280);
        var configService = new FakeConfigurationService { MovementAnimation = new FakeAnimation(40, 60) };
        var coordinator = new CharacterEventCoordinator(configService, new FakeOsEventNotifier(), registry);
        var controller = provider is null ? null : new CharacterActionController(provider, physicsEngine, () => 0.0);
        return (new RenderManager(physics, coordinator, actions: controller), configService);
    }

    /// <summary>Leejti a karaktert a talajra (néhány lépés), és visszaadja a landolás utáni pillanatképet.</summary>
    private static CharacterRenderSnapshot Settle(RenderManager manager)
    {
        CharacterRenderSnapshot snapshot = manager.LatestSnapshot;
        for (int i = 0; i < 30 && manager.Physics.State != MovementState.Idle; i++)
        {
            snapshot = manager.StepSimulation(TimeSpan.FromMilliseconds(50), Floor, -1000, -1000, false);
        }

        Assert.Equal(MovementState.Idle, manager.Physics.State);
        return snapshot;
    }
}
