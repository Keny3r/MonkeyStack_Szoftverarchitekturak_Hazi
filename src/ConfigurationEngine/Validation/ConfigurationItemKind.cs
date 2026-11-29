namespace ConfigurationEngine.Validation;

/// <summary>
/// A konfiguráció elemtípusai, amelyekre validálási hiba vonatkozhat.
/// </summary>
public enum ConfigurationItemKind
{
    AnimationSource,
    MovementAnimation,
    BehaviorRule,
    CharacterSettings,
    MetricPolling,
    CharacterAction
}
