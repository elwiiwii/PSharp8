namespace PSharp8.Input;

public interface IInputManager
{
    int Btn();
    bool Btn(PicoButton button, int player);
    bool Btnp(PicoButton button, int player, bool repeat = true);
    PicoMouseState MouseState();
    bool InputBlocked { get; set; }
    void Update(TimeSpan elapsed);

    /// <summary>
    /// Resets all input state so that currently-held buttons do not register
    /// until they are released and pressed again. Called on scene transitions.
    /// </summary>
    void ResetInputStates();

    /// <summary>
    /// Clears latched pressed-this-frame state and snapshots the currently-held
    /// button state as the consumption baseline for edge detection.
    /// Called by <see cref="Scene.SceneManager"/> after each update callback
    /// fires, so that <c>Btnp()</c> returns <c>true</c> at most once per press.
    /// </summary>
    void ConsumePressedFlags();
}
