using Microsoft.Xna.Framework.Input;

namespace PSharp8.Input;

internal class InputManager : IInputManager
{
    private const int ButtonCount = 7; // PicoButton values 0–6
    private const int MouseButtonCount = 5; // Left, Right, Middle, X1, X2

    private readonly IInputProvider _provider;
    private BtnpConfig _config;

    private readonly bool[] _heldNow = new bool[ButtonCount];
    private readonly bool[] _wasHeld = new bool[ButtonCount];
    private readonly bool[] _pressedThisFrame = new bool[ButtonCount];

    /// <summary>Tracks whether the current press for each button has already
    /// been seen by a <c>Btnp()</c> check after the last <see cref="ConsumePressedFlags"/>.
    /// Reset to <c>false</c> automatically when a new press edge is detected
    /// (not-held → held transition).</summary>
    private readonly bool[] _consumedSincePress = new bool[ButtonCount];

    private readonly double[] _heldMs = new double[ButtonCount];
    private readonly double[] _lastRepeatMs = new double[ButtonCount];

    // Block-until-release flags for scene-change input reset
    private readonly bool[] _blockUntilRelease = new bool[ButtonCount];
    private readonly bool[] _mouseBlockUntilRelease = new bool[MouseButtonCount];

    // Mouse state tracking (XNA ButtonState → Pico 4-state InputState)
    private readonly ButtonState[] _mousePrev = new ButtonState[MouseButtonCount];
    private readonly ButtonState[] _mouseCurr = new ButtonState[MouseButtonCount];
    private int _mouseScrollWheel;
    private int _mouseX;
    private int _mouseY;
    private int _presentScale;
    private int _presentOffsetX;
    private int _presentOffsetY;

    public InputManager(IInputProvider provider, BtnpConfig? config = null)
    {
        _provider = provider ?? throw new ArgumentNullException(nameof(provider));
        _config = config ?? new BtnpConfig();
    }

    public bool InputBlocked { get; set; }

    internal void UpdateConfig(BtnpConfig config)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
    }

    public void Update(TimeSpan elapsed)
    {
        // Snapshot held state for edge detection (per-frame, used by timing)
        Array.Copy(_heldNow, _wasHeld, ButtonCount);

        // NOTE: _pressedThisFrame is NOT cleared here — it latches across
        // frames until ConsumePressedFlags() is called. This ensures a press
        // detected on frame N is still visible to a 30fps scene callback
        // that fires on frame N+1 or later.

        // Poll the provider for current held state
        bool[] held = _provider.GetHeldButtons();
        for (int i = 0; i < ButtonCount; i++)
        {
            _heldNow[i] = held[i];

            if (held[i] && !_wasHeld[i])
            {
                // New press detected — latch it and mark as not-yet-consumed
                _pressedThisFrame[i] = true;
                _consumedSincePress[i] = false;
            }

            // Clear block-until-release when button is released
            if (_blockUntilRelease[i] && !held[i])
                _blockUntilRelease[i] = false;
        }

        // Update hold timing
        double elapsedMs = elapsed.TotalMilliseconds;
        for (int i = 0; i < ButtonCount; i++)
            UpdateButtonTiming(i, elapsedMs);

        // Poll the provider for raw mouse state
        MouseState raw = _provider.GetMouseState();
        _mouseCurr.AsSpan().CopyTo(_mousePrev); // shift current → previous
        _mouseCurr[0] = raw.LeftButton;
        _mouseCurr[1] = raw.RightButton;
        _mouseCurr[2] = raw.MiddleButton;
        _mouseCurr[3] = raw.XButton1;
        _mouseCurr[4] = raw.XButton2;
        _mouseScrollWheel = raw.ScrollWheelValue;
        _mouseX = raw.X;
        _mouseY = raw.Y;

        // Clear block-until-release for released mouse buttons
        for (int j = 0; j < MouseButtonCount; j++)
        {
            if (_mouseBlockUntilRelease[j] && _mouseCurr[j] == ButtonState.Released)
                _mouseBlockUntilRelease[j] = false;
        }
    }

    private void UpdateButtonTiming(int i, double elapsedMs)
    {
        if (_heldNow[i])
        {
            _heldMs[i] += elapsedMs;
        }
        else
        {
            _heldMs[i] = 0.0;
            _lastRepeatMs[i] = 0.0;
        }

        // Reset repeat baseline on fresh press
        if (_pressedThisFrame[i] && !_wasHeld[i])
            _lastRepeatMs[i] = _heldMs[i];
    }

    public int Btn()
    {
        if (InputBlocked) return 0;

        int result = 0;
        for (int i = 0; i < ButtonCount; i++)
        {
            if (_heldNow[i] && !_blockUntilRelease[i])
                result |= (1 << i);
        }
        return result;
    }

    public bool Btn(PicoButton button, int player)
    {
        int i = (int)button;
        return !InputBlocked && _heldNow[i] && !_blockUntilRelease[i];
    }

    public bool Btnp(PicoButton button, int player, bool repeat = true)
    {
        if (InputBlocked) return false;
        int i = (int)button;
        if (_blockUntilRelease[i]) return false;

        // Pause never auto-repeats
        if (!repeat || button == PicoButton.Pause)
            return _pressedThisFrame[i] && !_consumedSincePress[i];

        // Fresh press (not yet consumed since this press edge was detected)
        if (_pressedThisFrame[i] && !_consumedSincePress[i])
            return true;

        // Auto-repeat
        if (!_heldNow[i] || !(_heldMs[i] >= _config.InitialRepeatMs)) return false;
        if (!(_heldMs[i] - _lastRepeatMs[i] >= _config.SubsequentRepeatMs)) return false;
        _lastRepeatMs[i] = _heldMs[i];
        return true;
    }

    public PicoMouseState MouseState()
    {
        float sceneX, sceneY;
        if (_presentScale <= 0)
        {
            sceneX = -1f;
            sceneY = -1f;
        }
        else
        {
            sceneX = (_mouseX - _presentOffsetX) / (float)_presentScale;
            sceneY = (_mouseY - _presentOffsetY) / (float)_presentScale;
        }

        return new PicoMouseState(
            sceneX, sceneY,
            _mouseScrollWheel,
            ToInputState(0),
            ToInputState(2),
            ToInputState(1),
            ToInputState(3),
            ToInputState(4));
    }

    /// <summary>
    /// Derives the 4-state <see cref="InputState"/> for a mouse button index
    /// from the previous and current XNA <see cref="ButtonState"/>.
    /// </summary>
    private InputState ToInputState(int buttonIndex)
    {
        if (_mouseBlockUntilRelease[buttonIndex])
            return _mouseCurr[buttonIndex] == ButtonState.Pressed
                ? InputState.Released
                : InputState.Release;

        bool wasPressed = _mousePrev[buttonIndex] == ButtonState.Pressed;
        bool isPressed = _mouseCurr[buttonIndex] == ButtonState.Pressed;

        return wasPressed switch
        {
            true when isPressed => InputState.Pressed,
            true when !isPressed => InputState.Release,
            false when isPressed => InputState.Press,
            _ => InputState.Released
        };
    }

    /// <summary>
    /// Resets all input state so that currently-held buttons do not register
    /// until they are released and pressed again.
    /// </summary>
    public void ResetInputStates()
    {
        // Block Pico buttons that are currently held
        for (int i = 0; i < ButtonCount; i++)
            _blockUntilRelease[i] = _heldNow[i];

        // Clear latched press state and consumption tracking
        Array.Clear(_pressedThisFrame, 0, ButtonCount);
        Array.Clear(_consumedSincePress, 0, ButtonCount);

        // Block mouse buttons that are currently pressed
        for (int j = 0; j < MouseButtonCount; j++)
            _mouseBlockUntilRelease[j] = _mouseCurr[j] == ButtonState.Pressed;

        // Clear accumulated hold timing so auto-repeat restarts fresh
        Array.Clear(_heldMs, 0, ButtonCount);
        Array.Clear(_lastRepeatMs, 0, ButtonCount);
    }

    /// <summary>
    /// Marks all currently-latched presses as consumed so that <c>Btnp()</c>
    /// will not return <c>true</c> again for the same press edge.
    /// Called by <see cref="Scene.SceneManager"/> after each update callback
    /// fires, ensuring a single press generates at most one <c>Btnp()</c> hit
    /// per scene update step.
    /// </summary>
    public void ConsumePressedFlags()
    {
        for (int i = 0; i < ButtonCount; i++)
        {
            if (_pressedThisFrame[i])
                _consumedSincePress[i] = true;
        }
    }

    /// <summary>Stores the letterbox presentation transform for scene-position computation.</summary>
    internal void SetPresentationTransform(int scale, int offsetX, int offsetY)
    {
        _presentScale = scale;
        _presentOffsetX = offsetX;
        _presentOffsetY = offsetY;
    }

    /// <summary>
    /// Pure inverse-transform from window pixel to scene pixel.
    /// </summary>
    internal static (float X, float Y) ScenePositionFromPresentation(
        int mouseX, int mouseY, int scale, int offsetX, int offsetY)
    {
        return scale <= 0
            ? (-1f, -1f)
            : ((mouseX - offsetX) / (float)scale, (mouseY - offsetY) / (float)scale);
    }
}
