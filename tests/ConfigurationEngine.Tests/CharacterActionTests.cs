namespace ConfigurationEngine.Tests;

using System.IO;
using ConfigurationEngine.Media;
using ConfigurationEngine.Model;
using ConfigurationEngine.Storage;
using ConfigurationEngine.Validation;
using Microsoft.Data.Sqlite;
using MonkeyStack.Core.Character;

/// <summary>
/// A karakter akciói a Konfigurációs motorban (docs/configuration_engine/actions_schema.md): a szállított Kagyló-képek,
/// a validálás, a tárolás és a futó konfiguráció (<see cref="MonkeyStack.Core.Configuration.ICharacterActionProvider"/>).
/// </summary>
public sealed class CharacterActionTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "MonkeyStackTests", Guid.NewGuid().ToString("N"));
    private readonly ConfigurationValidator _validator = new();

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (DirectoryNotFoundException)
        {
        }
    }

    // --- Szállított képek és alapértékek ---

    [Fact]
    public async Task KagyloSources_PassFullValidation()
    {
        var validator = new MediaValidator();

        foreach (var source in KagyloDefaults.CreateSources())
        {
            Assert.Empty(await validator.ValidateAsync(source, MediaValidationDepth.Full));
        }
    }

    [Fact]
    public async Task KagyloSources_AreLoadable()
    {
        var loader = new FrameLoader();

        foreach (var source in KagyloDefaults.CreateSources())
        {
            Assert.NotEmpty(await loader.LoadFramesAsync(source, 100, 100));
        }
    }

    [Fact]
    public void ShippedDefaultsWithActions_HaveNoErrors()
    {
        var result = _validator.Validate(ShippedData());

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Errors));
    }

    [Fact]
    public void ShippedActions_CoverEveryPhaseOfTheirKindAndAreDisabled()
    {
        foreach (var action in KagyloDefaults.CreateActions())
        {
            Assert.False(action.IsEnabled);
            Assert.Equal(
                CharacterActionPhases.For(action.Kind).OrderBy(p => p),
                action.Animations.Select(a => a.Phase).OrderBy(p => p));
        }
    }

    // --- Validálás ---

    [Fact]
    public void MissingPhase_IsAnError()
    {
        var data = ShippedData();
        var action = data.CharacterActions[0];
        action.Animations.RemoveAll(a => a.Phase == CharacterActionPhase.Run);

        var errors = ErrorsFor(data, action);

        Assert.Contains(errors, e => e.PropertyName == nameof(CharacterAction.Animations) && e.Message.Contains("Run"));
    }

    [Fact]
    public void PhaseOfAnotherKind_IsAnError()
    {
        var data = ShippedData();
        var pool = data.CharacterActions.Single(a => a.Kind == CharacterActionKind.Pool);
        pool.Animations.Add(new CharacterActionAnimation { CharacterActionId = pool.Id, Phase = CharacterActionPhase.Drop, AnimationSourceId = 114 });

        Assert.Contains(ErrorsFor(data, pool), e => e.Message.Contains("Drop"));
    }

    [Fact]
    public void UnknownSource_IsAnError()
    {
        var data = ShippedData();
        var action = data.CharacterActions[0];
        action.Animations[0].AnimationSourceId = 9999;

        Assert.Contains(ErrorsFor(data, action), e => e.Message.Contains("nem létezik"));
    }

    [Theory]
    [InlineData(-1, 60, 5, 20, nameof(CharacterAction.ChancePercent))]
    [InlineData(101, 60, 5, 20, nameof(CharacterAction.ChancePercent))]
    [InlineData(15, 4000, 5, 20, nameof(CharacterAction.CooldownSeconds))]
    [InlineData(15, 60, 0, 20, nameof(CharacterAction.MinDurationSeconds))]
    [InlineData(15, 60, 30, 20, nameof(CharacterAction.MaxDurationSeconds))]
    public void OutOfRangeValues_AreErrors(int chance, int cooldown, int min, int max, string property)
    {
        var data = ShippedData();
        var action = data.CharacterActions[0];
        (action.ChancePercent, action.CooldownSeconds, action.MinDurationSeconds, action.MaxDurationSeconds) = (chance, cooldown, min, max);

        Assert.Contains(ErrorsFor(data, action), e => e.PropertyName == property);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1441)]
    public void BoredomAction_InactivityOutOfRange_IsAnError(int minutes)
    {
        var data = ShippedData();
        var hammock = data.CharacterActions.Single(a => a.Kind == CharacterActionKind.Hammock);
        hammock.InactivityMinutes = minutes;

        Assert.Contains(ErrorsFor(data, hammock), e => e.PropertyName == nameof(CharacterAction.InactivityMinutes));
    }

    [Fact]
    public void RandomAction_IgnoresInactivity()
    {
        var data = ShippedData();
        var pool = data.CharacterActions.Single(a => a.Kind == CharacterActionKind.Pool);
        pool.InactivityMinutes = 0;

        Assert.Empty(ErrorsFor(data, pool));
    }

    [Fact]
    public void HammockWithoutPalms_IsAnError()
    {
        var data = ShippedData();
        var hammock = data.CharacterActions.Single(a => a.Kind == CharacterActionKind.Hammock);
        hammock.Animations.RemoveAll(a => a.Phase == CharacterActionPhase.LeftProp);

        Assert.Contains(ErrorsFor(data, hammock), e => e.Message.Contains("LeftProp"));
    }

    // --- Tárolás ---

    [Fact]
    public async Task Save_InactivityMinutes_SurvivesReload()
    {
        var store = new SqliteConfigurationStore(Path.Combine(_directory, "config.db"));
        var data = (await store.LoadAsync()).Data;
        var sunbathe = data.CharacterActions.Single(a => a.Id == KagyloDefaults.SunbatheActionId);
        (sunbathe.IsEnabled, sunbathe.InactivityMinutes) = (true, 3);

        await store.SaveAsync(data);
        var reloaded = (await store.LoadAsync()).Data.CharacterActions.Single(a => a.Id == KagyloDefaults.SunbatheActionId);

        Assert.True(reloaded.IsEnabled);
        Assert.Equal(3, reloaded.InactivityMinutes);
    }

    [Fact]
    public async Task FirstLoad_SeedsKagyloSourcesAndDisabledActions()
    {
        var store = new SqliteConfigurationStore(Path.Combine(_directory, "config.db"));

        var loaded = await store.LoadAsync();

        Assert.Empty(loaded.DroppedItems);
        Assert.All(KagyloDefaults.CreateSources(), s => Assert.Contains(loaded.Data.AnimationSources, x => x.Id == s.Id && x.Path == s.Path));
        Assert.Equal(
            [KagyloDefaults.PropDropActionId, KagyloDefaults.PoolActionId, KagyloDefaults.SunbatheActionId, KagyloDefaults.HammockActionId, KagyloDefaults.JumpActionId],
            loaded.Data.CharacterActions.Select(a => a.Id));
        Assert.All(loaded.Data.CharacterActions, a =>
        {
            Assert.False(a.IsEnabled);
            Assert.Equal(CharacterActionPhases.For(a.Kind).Count, a.Animations.Count);
        });
    }

    [Fact]
    public async Task Save_StoresEnabledAndNewActionsWithNewSources()
    {
        var store = new SqliteConfigurationStore(Path.Combine(_directory, "config.db"));
        var data = (await store.LoadAsync()).Data;
        data.CharacterActions.Single(a => a.Id == KagyloDefaults.PoolActionId).IsEnabled = true;
        data.CharacterActions.Single(a => a.Id == KagyloDefaults.PoolActionId).ChancePercent = 75;

        // Új forrás (ideiglenes negatív azonosítóval) és egy új akció, amely azt használja.
        data.AnimationSources.Add(new AnimationSource { Id = -1, Name = "Saját medence", SourceType = AnimationSourceType.ImageFolder, Path = "characters/kagylo/v2/actions/medence_uszik" });
        data.CharacterActions.Add(new CharacterAction
        {
            Id = -1,
            Name = "Saját medence",
            Kind = CharacterActionKind.Pool,
            ChancePercent = 5,
            CooldownSeconds = 10,
            MinDurationSeconds = 2,
            MaxDurationSeconds = 4,
            Animations =
            [
                new() { Phase = CharacterActionPhase.Start, AnimationSourceId = 124 },
                new() { Phase = CharacterActionPhase.Loop, AnimationSourceId = -1 },
                new() { Phase = CharacterActionPhase.End, AnimationSourceId = 126 },
            ]
        });

        await store.SaveAsync(data);
        var newSourceId = data.AnimationSources[^1].Id;
        var newActionId = data.CharacterActions[^1].Id;
        var reloaded = (await store.LoadAsync()).Data;

        Assert.True(newSourceId > 0);
        Assert.True(newActionId > KagyloDefaults.PoolActionId);
        var pool = reloaded.CharacterActions.Single(a => a.Id == KagyloDefaults.PoolActionId);
        Assert.True(pool.IsEnabled);
        Assert.Equal(75, pool.ChancePercent);
        var added = reloaded.CharacterActions.Single(a => a.Id == newActionId);
        Assert.Equal(newSourceId, added.Animations.Single(a => a.Phase == CharacterActionPhase.Loop).AnimationSourceId);
        Assert.All(added.Animations, a => Assert.Equal(newActionId, a.CharacterActionId));
    }

    [Fact]
    public async Task Save_DeletedAction_IsGoneAfterReload()
    {
        var store = new SqliteConfigurationStore(Path.Combine(_directory, "config.db"));
        var data = (await store.LoadAsync()).Data;
        data.CharacterActions.RemoveAll(a => a.Id == KagyloDefaults.PropDropActionId);

        await store.SaveAsync(data);
        var reloaded = (await store.LoadAsync()).Data;

        Assert.Equal(
            [KagyloDefaults.PoolActionId, KagyloDefaults.SunbatheActionId, KagyloDefaults.HammockActionId, KagyloDefaults.JumpActionId],
            reloaded.CharacterActions.Select(a => a.Id));
    }

    // --- Futó konfiguráció ---

    [Fact]
    public async Task Service_EnabledAction_IsProvidedWithAnAnimationForEveryPhase()
    {
        using var service = await ServiceWith(enabled: true);

        var action = Assert.Single(service.GetActions(), a => a.Kind == CharacterActionKind.Pool);

        Assert.Equal(CharacterActionPhases.For(CharacterActionKind.Pool).OrderBy(p => p), action.Animations.Keys.OrderBy(p => p));
        Assert.Equal(TimeSpan.FromSeconds(90), action.Cooldown);
        Assert.Equal(20, action.ChancePercent);
        Assert.Same(service.GetActions(), service.GetActions());
    }

    [Fact]
    public async Task Service_DisabledActions_AreNotProvided()
    {
        using var service = await ServiceWith(enabled: false);

        Assert.Empty(service.GetActions());
    }

    [Fact]
    public async Task Service_ActionWithUnloadableSource_IsLeftOut()
    {
        var loader = new FakeFrameLoader();
        loader.Failing.Add("characters/kagylo/v2/actions/medence_uszik");

        using var service = await ServiceWith(enabled: true, loader);

        Assert.DoesNotContain(service.GetActions(), a => a.Kind == CharacterActionKind.Pool);
        Assert.Contains(service.GetActions(), a => a.Kind == CharacterActionKind.PropDrop);
    }

    [Fact]
    public async Task Service_RestartAnimation_StartsTheActionAnimationFromTheFirstFrame()
    {
        var loader = new FakeFrameLoader();
        loader.FrameCounts["characters/kagylo/v2/actions/medence_elo"] = 8;
        var frameLoop = new ManualFrameLoop();
        using var service = await ServiceWith(enabled: true, loader, frameLoop);
        var start = service.GetActions().Single(a => a.Kind == CharacterActionKind.Pool).Animations[CharacterActionPhase.Start];

        frameLoop.Step(TimeSpan.FromSeconds(0.35)); // 10 képkocka/s: a 3. képkockánál tart
        Assert.Equal(3, start.CurrentFrameIndex);

        service.RestartAnimation(start);

        Assert.Equal(0, start.CurrentFrameIndex);
    }

    [Fact]
    public async Task Service_BoredomAction_HasItsInactivityThresholdAndPalms()
    {
        using var service = await ServiceWith(enabled: true);

        var hammock = Assert.Single(service.GetActions(), a => a.Kind == CharacterActionKind.Hammock);

        Assert.Equal(5, hammock.InactivityMinutes);
        Assert.Equal(TimeSpan.FromSeconds(120), hammock.MinDuration);
        Assert.Contains(CharacterActionPhase.LeftProp, hammock.Animations.Keys);
        Assert.Contains(CharacterActionPhase.RightProp, hammock.Animations.Keys);
    }

    [Fact]
    public async Task Service_OverlayAnimationsForInactivity_AreTheBoredomRulesOverlays()
    {
        using var service = await ServiceWith(enabled: false);
        var registry = new MonkeyStack.Core.Events.OsEventDataRegistry
        {
            Inactivity = new MonkeyStack.Core.Events.InactivityEventData { InactivityMinutes = 30 }
        };

        var forInactivity = service.GetOverlayAnimationsFor(MonkeyStack.Core.Events.Metric.Inactivity);

        Assert.NotEmpty(forInactivity);
        Assert.All(forInactivity, a => Assert.Contains(a, service.GetOverlayAnimations(registry)));
        Assert.Empty(service.GetOverlayAnimationsFor(MonkeyStack.Core.Events.Metric.Disk).Intersect(forInactivity));
    }

    private static async Task<ConfigurationService> ServiceWith(bool enabled, FakeFrameLoader? loader = null, ManualFrameLoop? frameLoop = null)
    {
        var data = ShippedData();
        data.CharacterActions.ForEach(a => a.IsEnabled = enabled);
        var service = new ConfigurationService(new FakeStore { Data = data }, loader ?? new FakeFrameLoader(), new FakeMediaValidator(), frameLoop ?? new ManualFrameLoop());
        await service.InitializeAsync();
        return service;
    }

    private static ConfigurationData ShippedData() => new()
    {
        AnimationSources =
        [
            .. ConfigurationDefaults.CreateMovementSources(),
            .. ConfigurationDefaults.CreateOverlaySources(),
            .. KagyloDefaults.CreateSources()
        ],
        MovementAnimations = ConfigurationDefaults.CreateMovementAnimations(),
        BehaviorRules = ConfigurationDefaults.CreateDefaultRules(),
        Character = ConfigurationDefaults.CreateCharacterSettings(),
        MetricPollings = ConfigurationDefaults.CreateMetricPollings(),
        CharacterActions = KagyloDefaults.CreateActions()
    };

    private List<ValidationError> ErrorsFor(ConfigurationData data, CharacterAction action) =>
        _validator.Validate(data).Errors
            .Where(e => e.Kind == ConfigurationItemKind.CharacterAction && e.ItemKey == action.Id.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .ToList();
}
