namespace ConfigurationEngine.Storage;

using System.IO;
using ConfigurationEngine.Model;
using ConfigurationEngine.Validation;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MonkeyStack.Core.Character;
using MonkeyStack.Core.Events;

/// <summary>
/// A konfiguráció tárolása helyi SQLite adatbázisban, EF Core-ral (Wrapper Facade: a hívó nem látja az EF Core-t
/// és az SQLite-ot). Az EF Core minden lekérdezést paraméterezve küld, nyers SQL-t nem írunk (SQL injection ellen).
/// A műveleteket egy zár sorosítja, így bármelyik szálról hívható (Thread-Safe Interface).
/// </summary>
/// <remarks>
/// Betöltés: migráció, beolvasás, validálás, a hibás sorok kihagyása (a rájuk hivatkozókkal együtt), hiányzó
/// vagy hibás beállítások és mozgási animációk helyett alapértékek, illetve a szállított alapanimáció. Sérült adatbázisfájlnál a fájl <c>.bak</c> kiterjesztéssel félrekerül,
/// és alapértékekkel új jön létre (schema.md, "Validálás"). Mentés: validálás, majd egy tranzakcióban a teljes
/// tárolt állapot lecserélése.
/// </remarks>
public sealed class SqliteConfigurationStore : IConfigurationStore
{
    /// <summary>SQLite hibakódok, amelyeknél a fájl nem használható adatbázisként.</summary>
    private const int SqliteCorrupt = 11;
    private const int SqliteNotADatabase = 26;

    private readonly IConfigurationValidator _validator;
    private readonly IMediaValidator? _mediaValidator;
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>Lefutott-e már a migráció ezen a példányon (csak a <see cref="_gate"/> alatt olvassuk és írjuk).</summary>
    private bool _migrated;

    /// <param name="databasePath">Az adatbázisfájl; ha <c>null</c>, <see cref="DefaultDatabasePath"/>.</param>
    /// <param name="validator">Ha <c>null</c>, <see cref="ConfigurationValidator"/>.</param>
    /// <param name="mediaValidator">
    /// Betöltéskor a gyors médiaellenőrzéshez (<see cref="MediaValidationDepth.Quick"/>); ha <c>null</c>, ez a lépés kimarad.
    /// </param>
    public SqliteConfigurationStore(
        string? databasePath = null,
        IConfigurationValidator? validator = null,
        IMediaValidator? mediaValidator = null)
    {
        DatabasePath = Path.GetFullPath(databasePath ?? DefaultDatabasePath);
        _validator = validator ?? new ConfigurationValidator();
        _mediaValidator = mediaValidator;
    }

    /// <summary><c>%LOCALAPPDATA%\MonkeyStack\config.db</c> (nem kell hozzá rendszergazdai jog).</summary>
    public static string DefaultDatabasePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MonkeyStack", "config.db");

    public string DatabasePath { get; }

    public event EventHandler? Changed;

    public async Task<ConfigurationLoadResult> LoadAsync(CancellationToken cancellationToken = default)
    {
        ConfigurationData stored;
        bool wasReset;

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // Az SQLite a 0 bájtos fájlt üres adatbázisként nyitja meg, ezért azt is hiányzónak tekintjük
            // (pl. megszakadt létrehozás után), különben a hívó nem tudná meg, hogy alapértékek töltődtek be.
            wasReset = !File.Exists(DatabasePath) || new FileInfo(DatabasePath).Length == 0;
            try
            {
                stored = await ReadAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (IsCorruptDatabase(ex))
            {
                ResetDatabase();
                wasReset = true;
                stored = await ReadAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            _gate.Release();
        }

        // Mint mentéskor: egy kívülről szerkesztett adatbázisban is trimmelt nevek, az üres kizáró csoport null.
        ModelCopies.Normalize(stored);
        return await RemoveInvalidItemsAsync(stored, wasReset, cancellationToken).ConfigureAwait(false);
    }

    public async Task SaveAsync(ConfigurationData data, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(data);

        // Másolaton normalizálunk és validálunk, így érvénytelen konfigurációnál a hívó objektumai nem változnak.
        var normalized = data.Copy();
        ModelCopies.Normalize(normalized);
        var validation = _validator.Validate(normalized);
        if (!validation.IsValid)
        {
            throw new ConfigurationValidationException(validation);
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await WriteAsync(normalized, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }

        ModelCopies.ApplySaved(normalized, data);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Kapcsolatot nyit, és ha kell, lefuttatja a migrációt: példányonként egyszer, illetve újra, ha az
    /// adatbázisfájl közben eltűnt vagy helyreállítás miatt új jön létre. Csak a <see cref="_gate"/> alatt hívható.
    /// </summary>
    private async Task<ConfigurationDbContext> OpenContextAsync(CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath)!);
        var needsMigration = !_migrated || !File.Exists(DatabasePath);
        var context = ConfigurationDbContext.Create(DatabasePath);
        if (!needsMigration)
        {
            return context;
        }

        try
        {
            await context.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await context.DisposeAsync().ConfigureAwait(false);
            throw;
        }

        _migrated = true;
        return context;
    }

    private async Task<ConfigurationData> ReadAsync(CancellationToken cancellationToken)
    {
        await using var context = await OpenContextAsync(cancellationToken).ConfigureAwait(false);

        // AsNoTracking: az ismeretlen felsorolás-értékű kulcsok (-1) ütközhetnének a követésben.
        return new ConfigurationData
        {
            AnimationSources = await context.AnimationSources.AsNoTracking().OrderBy(x => x.Id).ToListAsync(cancellationToken).ConfigureAwait(false),
            MovementAnimations = await context.MovementAnimations.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false),
            BehaviorRules = await context.BehaviorRules.AsNoTracking().OrderBy(x => x.Id).ToListAsync(cancellationToken).ConfigureAwait(false),
            Character = await context.CharacterSettings.AsNoTracking().SingleOrDefaultAsync(x => x.Id == 1, cancellationToken).ConfigureAwait(false)
                ?? ConfigurationDefaults.CreateCharacterSettings(),
            MetricPollings = await context.MetricPollings.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false),
            CharacterActions = await context.CharacterActions.AsNoTracking()
                .Include(x => x.Animations)
                .OrderBy(x => x.Id)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false)
        };
    }

    /// <summary>
    /// A tárolt állapot lecserélése egy tranzakcióban. A szabályokra, a mozgási animációkra és a beállításokra semmi
    /// nem hivatkozik, ezért ezek törlés után újra bekerülnek (a meglévő azonosítók megmaradnak). A forrásoknál a
    /// törölteket töröljük, a meglévőket frissítjük, az újakat beszúrjuk, majd a negatív ideiglenes azonosítókra mutató
    /// hivatkozásokat a kapott azonosítókra cseréljük. A meglévő azonosítójú sorok mindig az újak előtt kerülnek be,
    /// különben egy generált azonosító ütközhetne egy még be nem szúrt meglévővel.
    /// </summary>
    private async Task WriteAsync(ConfigurationData data, CancellationToken cancellationToken)
    {
        await using var context = await OpenContextAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        await context.CharacterActionAnimations.ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await context.CharacterActions.ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await context.BehaviorRules.ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await context.MovementAnimations.ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await context.CharacterSettings.ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await context.MetricPollings.ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);

        var keptSourceIds = data.AnimationSources.Where(s => s.Id > 0).Select(s => s.Id).ToList();
        await context.AnimationSources.Where(s => !keptSourceIds.Contains(s.Id)).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        var existingSourceIds = (await context.AnimationSources.Select(s => s.Id).ToListAsync(cancellationToken).ConfigureAwait(false)).ToHashSet();

        var newSources = new List<(AnimationSource Original, AnimationSource Entity)>();
        foreach (var source in data.AnimationSources)
        {
            var entity = source.Copy();
            if (source.Id <= 0)
            {
                entity.Id = 0;
                newSources.Add((source, entity));
            }
            else if (existingSourceIds.Contains(source.Id))
            {
                context.AnimationSources.Update(entity);
            }
            else
            {
                context.AnimationSources.Add(entity);
            }
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        context.AnimationSources.AddRange(newSources.Select(x => x.Entity));
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var sourceIdMap = newSources
            .Where(x => x.Original.Id < 0)
            .ToDictionary(x => x.Original.Id, x => x.Entity.Id);
        int MapSourceId(int id) => id < 0 ? sourceIdMap[id] : id;

        var newRules = new List<(BehaviorRule Original, BehaviorRule Entity)>();
        foreach (var rule in data.BehaviorRules)
        {
            var entity = rule.Copy();
            entity.AnimationSourceId = MapSourceId(rule.AnimationSourceId);
            if (rule.Id <= 0)
            {
                entity.Id = 0;
                newRules.Add((rule, entity));
            }
            else
            {
                context.BehaviorRules.Add(entity);
            }
        }

        foreach (var movement in data.MovementAnimations)
        {
            var entity = movement.Copy();
            entity.AnimationSourceId = MapSourceId(movement.AnimationSourceId);
            context.MovementAnimations.Add(entity);
        }

        context.CharacterSettings.Add(data.Character.Copy());
        context.MetricPollings.AddRange(data.MetricPollings.Select(p => p.Copy()));

        // Az akciók a szabályokhoz hasonlóan: a meglévő azonosítójúak előbb, az újak utána kapnak azonosítót. A
        // fázisanimációk az akcióval együtt kerülnek be (az EF Core a navigáción keresztül tölti ki az akció azonosítóját).
        var newActions = new List<(CharacterAction Original, CharacterAction Entity)>();
        foreach (var action in data.CharacterActions)
        {
            var entity = action.Copy();
            foreach (var animation in entity.Animations)
            {
                animation.AnimationSourceId = MapSourceId(animation.AnimationSourceId);
                animation.CharacterActionId = action.Id > 0 ? action.Id : 0;
            }

            if (action.Id <= 0)
            {
                entity.Id = 0;
                newActions.Add((action, entity));
            }
            else
            {
                context.CharacterActions.Add(entity);
            }
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        context.BehaviorRules.AddRange(newRules.Select(x => x.Entity));
        context.CharacterActions.AddRange(newActions.Select(x => x.Entity));
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

        // Csak sikeres commit után frissítjük a mentett objektumokat (a SaveAsync innen írja vissza a hívóéiba).
        foreach (var (original, entity) in newSources)
        {
            original.Id = entity.Id;
        }

        foreach (var (original, entity) in newRules)
        {
            original.Id = entity.Id;
        }

        foreach (var rule in data.BehaviorRules)
        {
            rule.AnimationSourceId = MapSourceId(rule.AnimationSourceId);
        }

        foreach (var movement in data.MovementAnimations)
        {
            movement.AnimationSourceId = MapSourceId(movement.AnimationSourceId);
        }

        foreach (var (original, entity) in newActions)
        {
            original.Id = entity.Id;
        }

        foreach (var action in data.CharacterActions)
        {
            foreach (var animation in action.Animations)
            {
                animation.CharacterActionId = action.Id;
                animation.AnimationSourceId = MapSourceId(animation.AnimationSourceId);
            }
        }
    }

    /// <summary>
    /// A betöltött adatból kihagyja az érvénytelen elemeket. Egy érvénytelen forrás a rá hivatkozó szabályokat és
    /// mozgási animációkat is viszi; a hibás karakter- és mintavételezési beállítások helyett alapértékek, a hiányzó
    /// vagy hibás mozgási animációk helyett a szállított alapanimáció kerül be.
    /// </summary>
    private async Task<ConfigurationLoadResult> RemoveInvalidItemsAsync(
        ConfigurationData stored,
        bool wasReset,
        CancellationToken cancellationToken)
    {
        var errorsByItem = _validator.Validate(stored).Errors.ToLookup(e => (e.Kind, e.ItemKey));
        var dropped = new List<DroppedItem>();
        var result = new ConfigurationData();

        var droppedSourceNames = new Dictionary<int, string>();
        for (var i = 0; i < stored.AnimationSources.Count; i++)
        {
            var source = stored.AnimationSources[i];
            var key = ItemKeys.For(source, i);
            var reasons = errorsByItem[(ConfigurationItemKind.AnimationSource, key)].ToList();

            if (reasons.Count == 0 && _mediaValidator is not null)
            {
                reasons.AddRange(await _mediaValidator
                    .ValidateAsync(source, MediaValidationDepth.Quick, cancellationToken)
                    .ConfigureAwait(false));
            }

            if (reasons.Count > 0)
            {
                dropped.Add(new DroppedItem(ConfigurationItemKind.AnimationSource, key, source.Name, reasons));
                droppedSourceNames[source.Id] = source.Name;
            }
            else
            {
                result.AnimationSources.Add(source);
            }
        }

        List<ValidationError> ReasonsWithSource(ConfigurationItemKind kind, string key, int sourceId, string propertyName)
        {
            var reasons = errorsByItem[(kind, key)].ToList();
            if (droppedSourceNames.TryGetValue(sourceId, out var sourceName))
            {
                reasons.Add(new ValidationError(kind, key, propertyName, $"A hivatkozott animációs forrás („{sourceName}”) érvénytelen."));
            }

            return reasons;
        }

        foreach (var movement in stored.MovementAnimations)
        {
            var key = ItemKeys.For(movement.MovementState);
            var reasons = ReasonsWithSource(ConfigurationItemKind.MovementAnimation, key, movement.AnimationSourceId, nameof(MovementAnimation.AnimationSourceId));
            if (reasons.Count == 0)
            {
                result.MovementAnimations.Add(movement);
                continue;
            }

            if (Enum.IsDefined(movement.MovementState))
            {
                reasons.Add(DefaultsApplied(ConfigurationItemKind.MovementAnimation, key));
            }

            dropped.Add(new DroppedItem(ConfigurationItemKind.MovementAnimation, key, key, reasons));
        }

        // A hiányzó (vagy hibás) mozgásállapotok a szállított alapanimációt kapják, így mindig mind a négy szerepel.
        foreach (var state in Enum.GetValues<MovementState>())
        {
            if (!result.MovementAnimations.Any(m => m.MovementState == state))
            {
                var sourceId = DefaultMovementSourceId(result.AnimationSources, state);
                result.MovementAnimations.Add(ConfigurationDefaults.CreateMovementAnimation(state, sourceId));
            }
        }

        result.MovementAnimations.Sort((a, b) => a.MovementState.CompareTo(b.MovementState));

        for (var i = 0; i < stored.BehaviorRules.Count; i++)
        {
            var rule = stored.BehaviorRules[i];
            var key = ItemKeys.For(rule, i);
            var reasons = ReasonsWithSource(ConfigurationItemKind.BehaviorRule, key, rule.AnimationSourceId, nameof(BehaviorRule.AnimationSourceId));
            if (reasons.Count > 0)
            {
                dropped.Add(new DroppedItem(ConfigurationItemKind.BehaviorRule, key, rule.Name, reasons));
            }
            else
            {
                result.BehaviorRules.Add(rule);
            }
        }

        for (var i = 0; i < stored.CharacterActions.Count; i++)
        {
            var action = stored.CharacterActions[i];
            var key = ItemKeys.For(action, i);
            var reasons = errorsByItem[(ConfigurationItemKind.CharacterAction, key)].ToList();
            foreach (var animation in action.Animations)
            {
                if (droppedSourceNames.TryGetValue(animation.AnimationSourceId, out var sourceName))
                {
                    reasons.Add(new ValidationError(
                        ConfigurationItemKind.CharacterAction,
                        key,
                        nameof(CharacterAction.Animations),
                        $"A(z) {animation.Phase} fázis animációs forrása („{sourceName}”) érvénytelen."));
                }
            }

            if (reasons.Count > 0)
            {
                dropped.Add(new DroppedItem(ConfigurationItemKind.CharacterAction, key, action.Name, reasons));
            }
            else
            {
                result.CharacterActions.Add(action);
            }
        }

        var characterErrors = errorsByItem[(ConfigurationItemKind.CharacterSettings, ItemKeys.CharacterSettings)].ToList();
        if (characterErrors.Count > 0)
        {
            characterErrors.Add(DefaultsApplied(ConfigurationItemKind.CharacterSettings, ItemKeys.CharacterSettings));
            dropped.Add(new DroppedItem(ConfigurationItemKind.CharacterSettings, ItemKeys.CharacterSettings, "Karakter beállítások", characterErrors));
            result.Character = ConfigurationDefaults.CreateCharacterSettings();
        }
        else
        {
            result.Character = stored.Character;
        }

        foreach (var polling in stored.MetricPollings)
        {
            var key = ItemKeys.For(polling.Metric);
            var reasons = errorsByItem[(ConfigurationItemKind.MetricPolling, key)].ToList();
            if (reasons.Count == 0)
            {
                result.MetricPollings.Add(polling);
                continue;
            }

            if (Enum.IsDefined(polling.Metric))
            {
                reasons.Add(DefaultsApplied(ConfigurationItemKind.MetricPolling, key));
            }

            dropped.Add(new DroppedItem(ConfigurationItemKind.MetricPolling, key, key, reasons));
        }

        // A hiányzó (vagy hibás) metrikák alapértéket kapnak, így mindig mind a hét szerepel.
        foreach (var metric in Enum.GetValues<Metric>())
        {
            if (!result.MetricPollings.Any(p => p.Metric == metric))
            {
                result.MetricPollings.Add(ConfigurationDefaults.CreateMetricPolling(metric));
            }
        }

        result.MetricPollings.Sort((a, b) => a.Metric.CompareTo(b.Metric));
        return new ConfigurationLoadResult(result, dropped, wasReset);
    }

    private static ValidationError DefaultsApplied(ConfigurationItemKind kind, string key) =>
        new(kind, key, null, "Helyette az alapértékek érvényesek.");

    /// <summary>
    /// A mozgásállapot szállított alapanimációjának forrása a betöltött források közül: az azonos típusú és útvonalú,
    /// ennek híján az azonos nevű (két forrásnak nem lehet azonos neve). Ha egyik sincs, a forrás új elemként, ideiglenes
    /// negatív azonosítóval visszakerül, és a következő mentéskor tárolódik.
    /// </summary>
    private static int DefaultMovementSourceId(List<AnimationSource> sources, MovementState state)
    {
        var preset = ConfigurationDefaults.CreateMovementSource(state);
        var source = sources.FirstOrDefault(s => s.SourceType == preset.SourceType && SamePath(s.Path, preset.Path))
            ?? sources.FirstOrDefault(s => string.Equals(s.Name.Trim(), preset.Name, StringComparison.InvariantCultureIgnoreCase));
        if (source is not null)
        {
            return source.Id;
        }

        preset.Id = Math.Min(0, sources.Select(s => s.Id).DefaultIfEmpty(0).Min()) - 1;
        sources.Add(preset);
        return preset.Id;
    }

    private static bool SamePath(string a, string b) =>
        string.Equals(a.Trim().Replace('\\', '/'), b, StringComparison.OrdinalIgnoreCase);

    private static bool IsCorruptDatabase(Exception exception)
    {
        for (var ex = exception; ex is not null; ex = ex.InnerException)
        {
            if (ex is SqliteException { SqliteErrorCode: SqliteCorrupt or SqliteNotADatabase })
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// A sérült fájlt a naplófájljaival együtt <c>.bak</c>-ként félreteszi; a következő megnyitás új adatbázist hoz létre.
    /// Egy korábbi <c>.bak</c> nem íródik felül, hanem időbélyeggel félrekerül, mert lehet, hogy az az utolsó jó másolat.
    /// </summary>
    private void ResetDatabase()
    {
        SqliteConnection.ClearAllPools();
        _migrated = false;

        var backupPath = DatabasePath + ".bak";
        if (File.Exists(backupPath))
        {
            MoveWithSidecars(backupPath, $"{backupPath}.{DateTime.UtcNow:yyyyMMddHHmmssfff}");
        }

        MoveWithSidecars(DatabasePath, backupPath);
    }

    /// <summary>
    /// Áthelyez egy adatbázisfájlt a <c>-wal</c> és <c>-journal</c> naplójával együtt (az SQLite a naplót a fájlnév
    /// alapján keresi), így a félretett másolat a még vissza nem írt tranzakciókkal együtt nyitható meg. A <c>-shm</c>
    /// csak a WAL megosztott indexe, újra létrejön, ezért töröljük.
    /// </summary>
    internal static void MoveWithSidecars(string from, string to)
    {
        File.Move(from, to, overwrite: true);

        foreach (var suffix in new[] { "-wal", "-journal" })
        {
            if (File.Exists(from + suffix))
            {
                File.Move(from + suffix, to + suffix, overwrite: true);
            }
            else
            {
                // Egy régi, máshoz tartozó napló ne kerüljön az új másolat mellé.
                File.Delete(to + suffix);
            }
        }

        File.Delete(from + "-shm");
    }
}
