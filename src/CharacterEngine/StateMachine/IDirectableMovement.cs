namespace CharacterEngine.StateMachine;

/// <summary>
/// A fizikai modell irányítható része az akciók számára (Extension Interface): a közös
/// <see cref="MonkeyStack.Core.Character.ICharacterPhysicsModel"/> szerződés változatlan marad, a
/// <see cref="CharacterPhysicsModel"/> pedig ezt is megvalósítja. A <c>RenderManager</c> a saját zárja alatt használja.
/// </summary>
public interface IDirectableMovement
{
    /// <inheritdoc cref="IMovementStateMachine.Directive"/>
    MovementDirective Directive { get; set; }

    /// <inheritdoc cref="IMovementStateMachine.IsAtTarget"/>
    bool IsAtTarget { get; }

    /// <inheritdoc cref="IMovementStateMachine.IsJumping"/>
    bool IsJumping { get; }
}
