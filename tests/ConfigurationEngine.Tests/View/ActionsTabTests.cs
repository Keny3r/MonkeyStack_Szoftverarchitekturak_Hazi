namespace ConfigurationEngine.Tests.View;

using ConfigurationEngine.Model;
using ConfigurationEngine.View;
using ConfigurationEngine.View.Fakes;
using ConfigurationEngine.View.Tabs;
using MonkeyStack.Core.Character;

/// <summary>
/// Az „Akciók” fül (docs/configuration_engine/actions_view.md) a minta konfigurációval és Kagyló szállított akcióival.
/// </summary>
public sealed class ActionsTabTests : IDisposable
{
    private readonly FakeConfigurationEditor _editor;
    private readonly ConfigurationWindowViewModel _viewModel;

    public ActionsTabTests()
    {
        var data = FakeConfigurationEditor.SampleData();
        data.AnimationSources.AddRange(KagyloDefaults.CreateSources());
        data.CharacterActions = KagyloDefaults.CreateActions();
        _editor = new FakeConfigurationEditor(data, droppedItems: []);
        _viewModel = new ConfigurationWindowViewModel(_editor, new AcceptingDialogs());
    }

    private ActionsTabViewModel Tab => _viewModel.ActionsTab;

    public void Dispose() => _editor.Dispose();

    [Fact]
    public async Task Load_ShowsOneRowPerActionWithItsTrigger()
    {
        await _viewModel.LoadAsync();

        Assert.Equal(
            [KagyloDefaults.PropDropActionId, KagyloDefaults.PoolActionId, KagyloDefaults.SunbatheActionId, KagyloDefaults.HammockActionId, KagyloDefaults.JumpActionId],
            Tab.Rows.Select(r => r.Action.Id));
        Assert.False(Row(KagyloDefaults.PoolActionId).IsBoredom);
        Assert.Equal("% esély", Row(KagyloDefaults.PoolActionId).ChanceLabel);
        Assert.True(Row(KagyloDefaults.HammockActionId).IsBoredom);
        Assert.Equal("súly", Row(KagyloDefaults.HammockActionId).ChanceLabel);
        Assert.Equal("5", Row(KagyloDefaults.SunbatheActionId).InactivityMinutes.Text);
        Assert.Equal("120", Row(KagyloDefaults.SunbatheActionId).MinDurationSeconds.Text);
    }

    [Fact]
    public async Task EnablingAndChangingFrequency_IsSaved()
    {
        await _viewModel.LoadAsync();
        var pool = Row(KagyloDefaults.PoolActionId);

        pool.IsEnabled = true;
        pool.ChancePercent.Text = "60";
        Row(KagyloDefaults.HammockActionId).InactivityMinutes.Text = "2";
        await _viewModel.SaveCommand.ExecuteAsync();

        var stored = (await _editor.LoadAsync()).Data.CharacterActions;
        Assert.True(stored.Single(a => a.Id == KagyloDefaults.PoolActionId).IsEnabled);
        Assert.Equal(60, stored.Single(a => a.Id == KagyloDefaults.PoolActionId).ChancePercent);
        Assert.Equal(2, stored.Single(a => a.Id == KagyloDefaults.HammockActionId).InactivityMinutes);
    }

    [Fact]
    public async Task InvalidValue_IsShownOnTheFieldAndTheTabHeader()
    {
        await _viewModel.LoadAsync();
        var sunbathe = Row(KagyloDefaults.SunbatheActionId);

        sunbathe.InactivityMinutes.Text = "0";

        Assert.True(sunbathe.InactivityMinutes.HasErrors);
        Assert.True(sunbathe.HasAnyError);
        Assert.Equal("Akciók (1)", _viewModel.ActionsTabHeader);
        Assert.False(_viewModel.CanSave);

        _viewModel.GoToFirstErrorCommand.Execute(null);

        Assert.Equal(ConfigurationWindowViewModel.ActionsTabIndex, _viewModel.SelectedTabIndex);
        Assert.Equal(nameof(CharacterAction.InactivityMinutes), sunbathe.PendingFocus);
    }

    [Fact]
    public async Task ResetDefaults_RestoresFrequenciesButKeepsTheSwitch()
    {
        await _viewModel.LoadAsync();
        var pool = Row(KagyloDefaults.PoolActionId);
        pool.IsEnabled = true;
        pool.ChancePercent.Text = "99";
        pool.CooldownSeconds.Text = "abc";

        Tab.ResetDefaultsCommand.Execute(null);

        Assert.True(pool.IsEnabled);
        Assert.Equal("20", pool.ChancePercent.Text);
        Assert.Equal("90", pool.CooldownSeconds.Text);
        Assert.Equal(0, _viewModel.ErrorCount);
    }

    [Fact]
    public void ActionErrors_BelongToTheActionsTab() =>
        Assert.Equal(
            ConfigurationWindowViewModel.ActionsTabIndex,
            ConfigurationWindowViewModel.TabOf(ConfigurationEngine.Validation.ConfigurationItemKind.CharacterAction));

    private ActionRowViewModel Row(int id) => Tab.Rows.Single(r => r.Action.Id == id);

    private sealed class AcceptingDialogs : IUserDialogs
    {
        public bool Confirm(string title, string message) => true;

        public CloseDecision AskUnsavedChanges() => CloseDecision.Discard;
    }
}
