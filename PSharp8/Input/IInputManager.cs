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
}
