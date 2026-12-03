namespace OsEventEngine.Tests;

using System.Windows.Threading;
using Microsoft.Extensions.Time.Testing;
using MonkeyStack.Core.Character;
using MonkeyStack.Core.Events;
using OsEventEngine.Simulation;
using OsEventEngine.ViewModels;

/// <summary>
/// Az OS Mock View „Hógolyó” és „Havazás” gombja (docs/character_engine/christmas.md): a karakter karácsonyi módjától kérik
/// a jelenetet, illetve a havazást; a szimulációhoz nem nyúlnak.
/// </summary>
public class ChristmasButtonsTests
{
    private static OsEventMonitorService CreateService() =>
        new(new OsEventNotifier(), OsEventEngineOptions.Default, new FakeTimeProvider(), _ => Enum.GetValues<Metric>().Select(m => new FakeSource(m, 1)));

    [Fact]
    public void Buttons_RequestFromTheCharacter()
    {
        using var service = CreateService();
        using var viewModel = new OsMockViewModel(service, Dispatcher.CurrentDispatcher);
        var trigger = new FakeChristmas { IsChristmasSeason = true };
        viewModel.ChristmasTrigger = trigger;

        viewModel.SnowballCommand.Execute(null);
        viewModel.SnowfallCommand.Execute(null);

        Assert.Equal(1, trigger.Snowballs);
        Assert.Equal(1, trigger.Snowfalls);
        Assert.StartsWith("Havazás: kérve", viewModel.LastEventText);
        Assert.Equal(SourceMode.Live, service.Simulation.GetMode(Metric.Inactivity));
    }

    [Fact]
    public void OutOfSeason_TheStatusSaysThereIsNoHat()
    {
        using var service = CreateService();
        using var viewModel = new OsMockViewModel(service, Dispatcher.CurrentDispatcher) { ChristmasTrigger = new FakeChristmas() };

        viewModel.SnowballCommand.Execute(null);

        Assert.Contains("nincs karácsonyi időszak", viewModel.LastEventText);
    }

    [Fact]
    public void WithoutACharacter_TheButtonsAreDisabled_AndDoNothing()
    {
        using var service = CreateService();
        using var viewModel = new OsMockViewModel(service, Dispatcher.CurrentDispatcher);
        var changed = new List<string?>();
        viewModel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        Assert.False(viewModel.CanRequestChristmas);
        viewModel.SnowballCommand.Execute(null);

        viewModel.ChristmasTrigger = new FakeChristmas();
        Assert.True(viewModel.CanRequestChristmas);
        Assert.Contains(nameof(OsMockViewModel.CanRequestChristmas), changed);
    }

    private sealed class FakeChristmas : IChristmasTrigger
    {
        public bool IsChristmasSeason { get; init; }

        public int Snowballs { get; private set; }

        public int Snowfalls { get; private set; }

        public void RequestSnowballScene() => Snowballs++;

        public void RequestSnowfall() => Snowfalls++;
    }
}
