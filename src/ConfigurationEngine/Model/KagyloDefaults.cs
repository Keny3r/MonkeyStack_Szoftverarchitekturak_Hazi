namespace ConfigurationEngine.Model;

using MonkeyStack.Core.Character;

/// <summary>
/// A második szállított karakter, Kagyló (tengeri vidra) forrásai és alapakciói (docs/configuration_engine/kagylo.md).
/// Minden kép az <c>assets/characters/kagylo</c> alatt van. A források csak felkínálódnak (Mangó marad az alapkarakter),
/// az akciók pedig kikapcsolva érkeznek, mert Kagyló képeit használják: Kagylóra váltás után kell bekapcsolni őket.
/// </summary>
/// <remarks>
/// Az azonosítók rögzítettek, és szándékosan messze vannak a Mangó-forrásoktól (1–14): az SQLite a következő generált
/// azonosítót a legnagyobb meglévő után adja, így a felhasználó saját forrásai ezek után kapnak helyet.
/// </remarks>
public static class KagyloDefaults
{
    private const string Root = "characters/kagylo";

    // Forrásazonosítók.
    private const int V1Idle = 101, V1Walking = 102, V1Falling = 103, V1Dragging = 104;
    private const int V2Idle = 105, V2Walking = 106, V2Falling = 107, V2Dragging = 108;
    private const int Goz = 109, Kagylokupac = 110, Hinarpokroc = 111, Buborekok = 112, Tengericsillag = 113;
    private const int Drop = 114, Startle = 115, Run = 116, Sad = 117, PickUp = 118, Prop = 119;
    private const int EmptyIdle = 120, EmptyWalking = 121, EmptyFalling = 122, EmptyDragging = 123;
    private const int PoolStart = 124, PoolLoop = 125, PoolEnd = 126;
    private const int SunStart = 127, SunLoop = 128, SunEnd = 129;
    private const int HammockStart = 130, HammockLoop = 131, HammockEnd = 132, PalmLeft = 133, PalmRight = 134;
    private const int JumpCrouch = 135, JumpFlight = 136, JumpLanding = 137;

    /// <summary>A kagylóelhagyás akció azonosítója.</summary>
    public const int PropDropActionId = 1;

    /// <summary>A medencézés akció azonosítója.</summary>
    public const int PoolActionId = 2;

    /// <summary>Az unatkozós napozás (medence, napszemüveg) akció azonosítója.</summary>
    public const int SunbatheActionId = 3;

    /// <summary>Az unatkozós függőágyazás (két pálmafa között) akció azonosítója.</summary>
    public const int HammockActionId = 4;

    /// <summary>Az ugrás (séta helyett egy másik ablakra vagy a tálcára) akció azonosítója.</summary>
    public const int JumpActionId = 5;

    /// <summary>Kagyló összes szállított forrása (képsorozat-mappák), rögzített azonosítóval.</summary>
    public static List<AnimationSource> CreateSources() =>
    [
        Folder(V1Idle, "Kagyló v1 – Idle", "v1/idle"),
        Folder(V1Walking, "Kagyló v1 – Walking", "v1/walking"),
        Folder(V1Falling, "Kagyló v1 – Falling", "v1/falling"),
        Folder(V1Dragging, "Kagyló v1 – Dragging", "v1/dragging"),
        Folder(V2Idle, "Kagyló v2 – Idle", "v2/idle"),
        Folder(V2Walking, "Kagyló v2 – Walking", "v2/walking"),
        Folder(V2Falling, "Kagyló v2 – Falling", "v2/falling"),
        Folder(V2Dragging, "Kagyló v2 – Dragging", "v2/dragging"),
        Folder(Goz, "Kagyló – Gőz", "overlays/goz"),
        Folder(Kagylokupac, "Kagyló – Kagylókupac", "overlays/kagylokupac"),
        Folder(Hinarpokroc, "Kagyló – Hínárpokróc", "overlays/hinarpokroc"),
        Folder(Buborekok, "Kagyló – Buborékok", "overlays/buborekok"),
        Folder(Tengericsillag, "Kagyló – Tengeri csillag", "overlays/tengericsillag"),
        Folder(Drop, "Kagyló v2 – Elejtés", "v2/actions/elejt"),
        Folder(Startle, "Kagyló v2 – Megrémül", "v2/actions/megremul"),
        Folder(Run, "Kagyló v2 – Rohan", "v2/actions/rohan"),
        Folder(Sad, "Kagyló v2 – Szomorú", "v2/actions/szomoru"),
        Folder(PickUp, "Kagyló v2 – Felveszi", "v2/actions/felvesz"),
        Folder(Prop, "Kagyló v2 – Kagyló a földön", "v2/actions/kagylo_foldon"),
        Folder(EmptyIdle, "Kagyló v2 – Idle kagyló nélkül", "v2/actions/ures_idle"),
        Folder(EmptyWalking, "Kagyló v2 – Walking kagyló nélkül", "v2/actions/ures_walking"),
        Folder(EmptyFalling, "Kagyló v2 – Falling kagyló nélkül", "v2/actions/ures_falling"),
        Folder(EmptyDragging, "Kagyló v2 – Dragging kagyló nélkül", "v2/actions/ures_dragging"),
        Folder(PoolStart, "Kagyló v2 – Medence elő", "v2/actions/medence_elo"),
        Folder(PoolLoop, "Kagyló v2 – Úszik", "v2/actions/medence_uszik"),
        Folder(PoolEnd, "Kagyló v2 – Medence el", "v2/actions/medence_el"),
        Folder(SunStart, "Kagyló v2 – Napozás eleje", "v2/actions/napozas_elo"),
        Folder(SunLoop, "Kagyló v2 – Napozik", "v2/actions/napozas"),
        Folder(SunEnd, "Kagyló v2 – Napozás vége", "v2/actions/napozas_el"),
        Folder(HammockStart, "Kagyló v2 – Függőágy eleje", "v2/actions/fuggoagy_elo"),
        Folder(HammockLoop, "Kagyló v2 – Hintázik", "v2/actions/fuggoagy"),
        Folder(HammockEnd, "Kagyló v2 – Függőágy vége", "v2/actions/fuggoagy_el"),
        Folder(PalmLeft, "Kagyló – Pálmafa (bal)", "v2/actions/palma_bal"),
        Folder(PalmRight, "Kagyló – Pálmafa (jobb)", "v2/actions/palma_jobb"),
        Folder(JumpCrouch, "Kagyló v2 – Ugrás (guggol)", "v2/actions/ugras_elo"),
        Folder(JumpFlight, "Kagyló v2 – Ugrás (repül)", "v2/actions/ugras"),
        Folder(JumpLanding, "Kagyló v2 – Ugrás (landol)", "v2/actions/ugras_le"),
    ];

    /// <summary>Az alapakciók a fázisaik animációival (kikapcsolva).</summary>
    public static List<CharacterAction> CreateActions()
    {
        var actions = CreateActionRows();
        foreach (var action in actions)
        {
            action.Animations = CreateActionAnimations().Where(a => a.CharacterActionId == action.Id).ToList();
        }

        return actions;
    }

    /// <summary>Az alapakciók sorai az animációk nélkül (az adatbázis kezdőadataihoz).</summary>
    public static List<CharacterAction> CreateActionRows() =>
    [
        new()
        {
            Id = PropDropActionId,
            Name = "Kagylóelhagyás",
            IsEnabled = false,
            Kind = CharacterActionKind.PropDrop,
            ChancePercent = 15,
            CooldownSeconds = 60,
            MinDurationSeconds = 5,
            MaxDurationSeconds = 20,
        },
        new()
        {
            Id = PoolActionId,
            Name = "Medencézés",
            IsEnabled = false,
            Kind = CharacterActionKind.Pool,
            ChancePercent = 20,
            CooldownSeconds = 90,
            MinDurationSeconds = 6,
            MaxDurationSeconds = 12,
        },
        new()
        {
            Id = SunbatheActionId,
            Name = "Napozás (unatkozás)",
            IsEnabled = false,
            Kind = CharacterActionKind.Sunbathe,
            ChancePercent = 50,
            CooldownSeconds = 60,
            MinDurationSeconds = 120,
            MaxDurationSeconds = 180,
            InactivityMinutes = 5,
        },
        new()
        {
            Id = HammockActionId,
            Name = "Függőágy (unatkozás)",
            IsEnabled = false,
            Kind = CharacterActionKind.Hammock,
            ChancePercent = 50,
            CooldownSeconds = 60,
            MinDurationSeconds = 120,
            MaxDurationSeconds = 180,
            InactivityMinutes = 5,
        },
        new()
        {
            Id = JumpActionId,
            Name = "Ugrás másik ablakra",
            IsEnabled = false,
            Kind = CharacterActionKind.Jump,
            ChancePercent = 25,
            CooldownSeconds = 15,
            MinDurationSeconds = 1,
            MaxDurationSeconds = 1,
            FramesPerSecond = 12.0,
        },
    ];

    /// <summary>Az alapakciók fázisainak animációi.</summary>
    public static List<CharacterActionAnimation> CreateActionAnimations() =>
    [
        Phase(PropDropActionId, CharacterActionPhase.Drop, Drop),
        Phase(PropDropActionId, CharacterActionPhase.Startle, Startle),
        Phase(PropDropActionId, CharacterActionPhase.Run, Run),
        Phase(PropDropActionId, CharacterActionPhase.Sad, Sad),
        Phase(PropDropActionId, CharacterActionPhase.PickUp, PickUp),
        Phase(PropDropActionId, CharacterActionPhase.Prop, Prop),
        Phase(PropDropActionId, CharacterActionPhase.EmptyIdle, EmptyIdle),
        Phase(PropDropActionId, CharacterActionPhase.EmptyWalking, EmptyWalking),
        Phase(PropDropActionId, CharacterActionPhase.EmptyFalling, EmptyFalling),
        Phase(PropDropActionId, CharacterActionPhase.EmptyDragging, EmptyDragging),
        Phase(PoolActionId, CharacterActionPhase.Start, PoolStart),
        Phase(PoolActionId, CharacterActionPhase.Loop, PoolLoop),
        Phase(PoolActionId, CharacterActionPhase.End, PoolEnd),
        Phase(SunbatheActionId, CharacterActionPhase.Start, SunStart),
        Phase(SunbatheActionId, CharacterActionPhase.Loop, SunLoop),
        Phase(SunbatheActionId, CharacterActionPhase.End, SunEnd),
        Phase(HammockActionId, CharacterActionPhase.Start, HammockStart),
        Phase(HammockActionId, CharacterActionPhase.Loop, HammockLoop),
        Phase(HammockActionId, CharacterActionPhase.End, HammockEnd),
        Phase(HammockActionId, CharacterActionPhase.LeftProp, PalmLeft),
        Phase(HammockActionId, CharacterActionPhase.RightProp, PalmRight),
        Phase(JumpActionId, CharacterActionPhase.Start, JumpCrouch),
        Phase(JumpActionId, CharacterActionPhase.Loop, JumpFlight),
        Phase(JumpActionId, CharacterActionPhase.End, JumpLanding),
    ];

    private static AnimationSource Folder(int id, string name, string folder) => new()
    {
        Id = id,
        Name = name,
        SourceType = AnimationSourceType.ImageFolder,
        Path = $"{Root}/{folder}"
    };

    private static CharacterActionAnimation Phase(int actionId, CharacterActionPhase phase, int sourceId) => new()
    {
        CharacterActionId = actionId,
        Phase = phase,
        AnimationSourceId = sourceId
    };
}
