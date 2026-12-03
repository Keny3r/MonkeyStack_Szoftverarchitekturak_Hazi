namespace ConfigurationEngine.View.Tabs;

using ConfigurationEngine.Model;
using ConfigurationEngine.Validation;
using MonkeyStack.Core.Character;

/// <summary>
/// Egy akció sora az „Akciók” fülön (docs/configuration_engine/actions_view.md): a bekapcsolás és a gyakoriság
/// (esély vagy unatkozós akciónál inaktivitás és súly), a szünet és a változó hosszú szakasz időtartama. A fázisok
/// animációi itt nem szerkeszthetők.
/// </summary>
public sealed class ActionRowViewModel : EditableItemViewModel
{
    private readonly int _index;

    public ActionRowViewModel(ConfigurationWindowViewModel owner, CharacterAction action, int index)
        : base(owner)
    {
        Action = action ?? throw new ArgumentNullException(nameof(action));
        _index = index;
        ChancePercent = IntField(nameof(CharacterAction.ChancePercent), () => Action.ChancePercent, v => Action.ChancePercent = v);
        InactivityMinutes = IntField(nameof(CharacterAction.InactivityMinutes), () => Action.InactivityMinutes, v => Action.InactivityMinutes = v);
        CooldownSeconds = IntField(nameof(CharacterAction.CooldownSeconds), () => Action.CooldownSeconds, v => Action.CooldownSeconds = v);
        MinDurationSeconds = IntField(nameof(CharacterAction.MinDurationSeconds), () => Action.MinDurationSeconds, v => Action.MinDurationSeconds = v);
        MaxDurationSeconds = IntField(nameof(CharacterAction.MaxDurationSeconds), () => Action.MaxDurationSeconds, v => Action.MaxDurationSeconds = v);
    }

    public CharacterAction Action { get; }

    public override ConfigurationItemKind Kind => ConfigurationItemKind.CharacterAction;

    public override string ItemKey => ItemKeys.For(Action, _index);

    public string Name => string.IsNullOrWhiteSpace(Action.Name) ? "(névtelen akció)" : Action.Name;

    /// <summary>Unatkozós akció: a felhasználó inaktivitására indul, nem véletlenül.</summary>
    public bool IsBoredom => Enum.IsDefined(Action.Kind) && CharacterActionPhases.IsBoredom(Action.Kind);

    /// <summary>Mikor indul, egy mondatban (a név alatt).</summary>
    public string TriggerText => Action.Kind switch
    {
        CharacterActionKind.PropDrop => "Séta indulásakor, az esély szerint",
        CharacterActionKind.Pool => "Tétlenség kezdetén, az esély szerint",
        CharacterActionKind.Jump => "Séta helyett, az esély szerint, ha van elérhető ablak vagy tálca",
        CharacterActionKind.Sunbathe or CharacterActionKind.Hammock => "Unatkozáskor (felhasználói inaktivitás)",
        _ => "Ismeretlen fajta"
    };

    /// <summary>A gyakoriság oszlop felirata: esély, vagy unatkozós akciónál súly a többi unatkozós akcióhoz képest.</summary>
    public string ChanceLabel => IsBoredom ? "súly" : "% esély";

    public string ChanceToolTip => IsBoredom
        ? "Ha több unatkozós akció is be van kapcsolva, ennek arányában választ közülük (0: soha)."
        : "Ennyi százalék eséllyel indul minden kiváltó pillanatban (0: soha, 100: mindig).";

    /// <summary>Bekapcsolás. A kikapcsolt akció mezői megmaradnak, csak nem indul.</summary>
    public bool IsEnabled
    {
        get => Action.IsEnabled;
        set
        {
            if (Action.IsEnabled == value)
            {
                return;
            }

            Action.IsEnabled = value;
            OnPropertyChanged();
            Edited();
        }
    }

    /// <summary>Esély (%), unatkozós akciónál súly (0–100).</summary>
    public InputField ChancePercent { get; }

    /// <summary>Unatkozós akciónál: ennyi perc inaktivitás után indul (1–1440).</summary>
    public InputField InactivityMinutes { get; }

    /// <summary>Szünet a vége után, másodperc (0–3600).</summary>
    public InputField CooldownSeconds { get; }

    /// <summary>A változó hosszú szakasz legrövidebb hossza, másodperc (1–600).</summary>
    public InputField MinDurationSeconds { get; }

    /// <summary>A változó hosszú szakasz leghosszabb hossza, másodperc (1–600).</summary>
    public InputField MaxDurationSeconds { get; }

    /// <summary>Mit jelent az időtartam ennél a fajtánál.</summary>
    public string DurationHint => Action.Kind switch
    {
        CharacterActionKind.PropDrop => "kagyló nélkül",
        CharacterActionKind.Pool => "úszás",
        CharacterActionKind.Sunbathe => "napozás",
        CharacterActionKind.Hammock => "hintázás",
        CharacterActionKind.Jump => "nincs szerepe",
        _ => string.Empty
    };

    /// <summary>Visszaállítás a szállított alapértékekre (ha az akció a szállítottak egyike).</summary>
    public bool ResetToDefaults()
    {
        if (KagyloDefaults.CreateActionRows().FirstOrDefault(a => a.Id == Action.Id && a.Kind == Action.Kind) is not { } defaults)
        {
            return false;
        }

        Action.ChancePercent = defaults.ChancePercent;
        Action.InactivityMinutes = defaults.InactivityMinutes;
        Action.CooldownSeconds = defaults.CooldownSeconds;
        Action.MinDurationSeconds = defaults.MinDurationSeconds;
        Action.MaxDurationSeconds = defaults.MaxDurationSeconds;
        foreach (var field in Fields)
        {
            Owner.SetInputError(Kind, ItemKey, field.PropertyName, null);
            field.Reset();
        }

        return true;
    }
}
