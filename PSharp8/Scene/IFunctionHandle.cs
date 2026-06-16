namespace PSharp8.Scene;

public interface IFunctionHandle
{
    double Fps { get; set; }
    PauseBehavior PauseBehavior { get; set; }
    bool Enabled { get; set; }

    /// <summary>
    /// When <c>true</c>, this registration is the input-receiving registration
    /// for its scene. Only the top scene's primary registration triggers a call
    /// to <see cref="IInputManager.ConsumePressedFlags"/> after its callback.
    /// The first <c>RegisterUpdate</c> call on a scene is automatically marked
    /// as the input receiver; subsequent calls default to <c>false</c>.
    /// </summary>
    bool ReceivesInput { get; set; }
}
