namespace OsEventEngine.Tests;

using System.Windows.Threading;
using Microsoft.Extensions.Time.Testing;
using MonkeyStack.Core.Character;
using MonkeyStack.Core.Events;
using OsEventEngine.Monitoring;
using OsEventEngine.Simulation;
using OsEventEngine.ViewModels;

/// <summary>
/// Az OS Mock View sorainak szinkronja a szimulációs modellel (natív hívás és ablak nélkül).
/// </summary>
public class ViewModelTests
{
    private static OsEventMonitorService CreateService() =>
        new(new OsEventNotifier(), OsEventEngineOptions.Default, new FakeTimeProvider(), _ => [new FakeSource(Metric.Cpu, 20)]);

    [Fact]
    public void PresetValueMovesTheSliderOnRefresh()
    {
        using var service = CreateService();
        var row = new MetricRowViewModel(MetricCatalog.Descriptor(Metric.Cpu), service);

        service.Simulation.ApplyPreset(new Dictionary<Metric, int> { [Metric.Cpu] = 95 });
        row.Refresh();

        Assert.True(row.IsSimulated);
        Assert.Equal(95, row.SliderValue);
        Assert.Equal("95 %", row.SliderText);
    }

    [Theory]
    [InlineData(true, CharacterActionKind.Hammock)]
    [InlineData(false, CharacterActionKind.Sunbathe)]
    public void SceneButtonRequestsTheSceneBeforeSimulatingInactivity(bool hammock, CharacterActionKind expected)
    {
        using var service = CreateFullService();
        using var viewModel = new OsMockViewModel(service, Dispatcher.CurrentDispatcher);
        var trigger = new FakeTrigger(() => service.Simulation.GetMode(Metric.Inactivity));
        viewModel.ActionTrigger = trigger;

        (hammock ? viewModel.HammockSceneCommand : viewModel.SunbatheSceneCommand).Execute(null);

        Assert.Equal([expected], trigger.Requests);
        Assert.Equal(SourceMode.Live, trigger.InactivityModeAtRequest);
        Assert.Equal(SourceMode.Simulated, service.Simulation.GetMode(Metric.Inactivity));
        Assert.Equal(30, service.SimulationController.GetSimulatedValue(Metric.Inactivity));
    }

    [Theory]
    [InlineData(true, "kérve")]
    [InlineData(false, "nincs bekapcsolva")]
    public void JumpButtonRequestsAJumpWithoutTouchingTheMetrics(bool accepts, string message)
    {
        using var service = CreateFullService();
        using var viewModel = new OsMockViewModel(service, Dispatcher.CurrentDispatcher);
        var trigger = new FakeTrigger(() => SourceMode.Live) { Accepts = accepts };
        viewModel.ActionTrigger = trigger;

        viewModel.JumpCommand.Execute(null);

        Assert.Equal(1, trigger.JumpRequests);
        Assert.False(service.IsMockModeEnabled);
        Assert.Contains(message, viewModel.LastEventText);
    }

    [Fact]
    public void RefusedSceneLeavesInactivityLiveAndTellsWhy()
    {
        using var service = CreateFullService();
        using var viewModel = new OsMockViewModel(service, Dispatcher.CurrentDispatcher);
        viewModel.ActionTrigger = new FakeTrigger(() => SourceMode.Live) { Accepts = false };

        viewModel.HammockSceneCommand.Execute(null);

        Assert.Equal(SourceMode.Live, service.Simulation.GetMode(Metric.Inactivity));
        Assert.Contains("nincs bekapcsolva", viewModel.LastEventText);
    }

    [Fact]
    public void SceneButtonsAreOnlyAvailableWithACharacter()
    {
        using var service = CreateFullService();
        using var viewModel = new OsMockViewModel(service, Dispatcher.CurrentDispatcher);
        Assert.False(viewModel.CanRequestScene);
        viewModel.SunbatheSceneCommand.Execute(null);
        Assert.Equal(SourceMode.Live, service.Simulation.GetMode(Metric.Inactivity));

        var changed = new List<string?>();
        viewModel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        viewModel.ActionTrigger = new FakeTrigger(() => SourceMode.Live);

        Assert.True(viewModel.CanRequestScene);
        Assert.Contains(nameof(OsMockViewModel.CanRequestScene), changed);
    }

    private static OsEventMonitorService CreateFullService() =>
        new(new OsEventNotifier(), OsEventEngineOptions.Default, new FakeTimeProvider(), _ => Enum.GetValues<Metric>().Select(m => new FakeSource(m, 1)));

    private sealed class FakeTrigger(Func<SourceMode> inactivityMode) : ICharacterActionTrigger
    {
        public bool Accepts { get; init; } = true;

        public List<CharacterActionKind> Requests { get; } = [];

        public SourceMode? InactivityModeAtRequest { get; private set; }

        public int JumpRequests { get; private set; }

        public bool RequestJump()
        {
            JumpRequests++;
            return Accepts;
        }

        public bool RequestBoredomScene(CharacterActionKind kind)
        {
            InactivityModeAtRequest = inactivityMode();
            Requests.Add(kind);
            return Accepts;
        }
    }

    [Fact]
    public void DraggedSliderKeepsItsValueOnRefresh()
    {
        using var service = CreateService();
        var row = new MetricRowViewModel(MetricCatalog.Descriptor(Metric.Cpu), service);

        row.SliderValue = 73;
        row.Refresh();

        Assert.True(row.IsSimulated);
        Assert.Equal(73, row.SliderValue);
        Assert.Equal(73, service.SimulationController.GetSimulatedValue(Metric.Cpu));
    }
}
