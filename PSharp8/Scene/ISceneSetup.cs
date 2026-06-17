namespace PSharp8.Scene;

public interface ISceneSetup
{
    (int Width, int Height) Resolution { get; set; }

    /// <summary>
    /// Registers an update callback. The callback fires once per game frame.
    /// </summary>
    /// <param name="callback">The action to invoke each frame.</param>
    /// <param name="fps">Ignored. All callbacks run at the game's fixed framerate.</param>
    /// <param name="pauseBehavior">Controls whether the callback runs when the scene is in the background.</param>
    IFunctionHandle RegisterUpdate(Action callback, double fps,
        PauseBehavior pauseBehavior = PauseBehavior.Pause);

    /// <summary>
    /// Registers a draw callback. The callback fires once per game frame.
    /// </summary>
    /// <param name="callback">The action to invoke each frame.</param>
    /// <param name="fps">Ignored. All callbacks run at the game's fixed framerate.</param>
    /// <param name="pauseBehavior">Controls whether the callback runs when the scene is in the background.</param>
    IFunctionHandle RegisterDraw(Action callback, double fps,
        PauseBehavior pauseBehavior = PauseBehavior.Pause);
}
