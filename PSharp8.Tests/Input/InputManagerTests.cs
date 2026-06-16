using FluentAssertions;
using Microsoft.Xna.Framework.Input;
using Moq;
using PSharp8.Input;
using Xunit;

namespace PSharp8.Tests.Input;

public class InputManagerTests
{
    // --------------------------------------------------------------------------
    #region Helpers
    // --------------------------------------------------------------------------

    private static readonly MouseState DefaultMouseState = default;

    /// <summary>Creates a mock provider reporting <paramref name="held"/> buttons as held.</summary>
    private static Mock<IInputProvider> ProviderWith(params PicoButton[] held)
    {
        var state = new bool[7];
        foreach (var b in held) state[(int)b] = true;
        var mock = new Mock<IInputProvider>();
        mock.Setup(p => p.GetHeldButtons()).Returns(state);
        mock.Setup(p => p.GetMouseState()).Returns(DefaultMouseState);
        return mock;
    }

    private static Mock<IInputProvider> NoButtonsHeld()
    {
        var mock = new Mock<IInputProvider>();
        mock.Setup(p => p.GetHeldButtons()).Returns(new bool[7]);
        mock.Setup(p => p.GetMouseState()).Returns(DefaultMouseState);
        return mock;
    }

    private static InputManager CreateSut(IInputProvider provider, BtnpConfig? config = null)
        => new(provider, config);

    // --------------------------------------------------------------------------
    #endregion
    #region Constructor
    // --------------------------------------------------------------------------

    [Fact]
    public void Constructor_ThrowsArgumentNullException_WhenProviderIsNull()
    {
        var act = () => new InputManager(provider: null!);

        act.Should().Throw<ArgumentNullException>()
           .WithParameterName("provider");
    }

    [Fact]
    public void Constructor_DoesNotThrow_WhenConfigIsNull()
    {
        var act = () => CreateSut(NoButtonsHeld().Object, config: null);

        act.Should().NotThrow();
    }

    // --------------------------------------------------------------------------
    #endregion
    #region Update
    // --------------------------------------------------------------------------

    [Fact]
    public void Update_DoesNotThrow_WhenNoButtonsHeld()
    {
        var sut = CreateSut(NoButtonsHeld().Object);

        var act = () => sut.Update(TimeSpan.FromMilliseconds(16));

        act.Should().NotThrow();
    }

    [Fact]
    public void Update_CallsGetHeldButtons_EachFrame()
    {
        var mock = NoButtonsHeld();
        var sut = CreateSut(mock.Object);

        sut.Update(TimeSpan.FromMilliseconds(16));
        sut.Update(TimeSpan.FromMilliseconds(16));

        mock.Verify(p => p.GetHeldButtons(), Times.Exactly(2));
    }

    // --------------------------------------------------------------------------
    #endregion
    #region Btn
    // --------------------------------------------------------------------------

    [Fact]
    public void Btn_ReturnsFalse_WhenInputBlocked()
    {
        var sut = CreateSut(ProviderWith(PicoButton.Left).Object);
        sut.Update(TimeSpan.FromMilliseconds(16));
        sut.InputBlocked = true;

        sut.Btn(PicoButton.Left, 0).Should().BeFalse();
    }

    [Fact]
    public void Btn_ReturnsFalse_WhenButtonNotHeld()
    {
        var sut = CreateSut(NoButtonsHeld().Object);
        sut.Update(TimeSpan.FromMilliseconds(16));

        sut.Btn(PicoButton.Left, 0).Should().BeFalse();
    }

    [Fact]
    public void Btn_ReturnsTrue_WhenButtonIsHeld()
    {
        var sut = CreateSut(ProviderWith(PicoButton.Left).Object);
        sut.Update(TimeSpan.FromMilliseconds(16));

        sut.Btn(PicoButton.Left, 0).Should().BeTrue();
    }

    [Fact]
    public void Btn_ReturnsFalse_AfterButtonReleased()
    {
        var mock = ProviderWith(PicoButton.Left);
        var sut = CreateSut(mock.Object);
        sut.Update(TimeSpan.FromMilliseconds(16));

        // Release the button
        mock.Setup(p => p.GetHeldButtons()).Returns(new bool[7]);
        sut.Update(TimeSpan.FromMilliseconds(16));

        sut.Btn(PicoButton.Left, 0).Should().BeFalse();
    }

    // --------------------------------------------------------------------------
    #endregion
    #region Btnp
    // --------------------------------------------------------------------------

    [Fact]
    public void Btnp_ReturnsFalse_WhenInputBlocked()
    {
        var sut = CreateSut(ProviderWith(PicoButton.Left).Object);
        sut.Update(TimeSpan.FromMilliseconds(16));
        sut.InputBlocked = true;

        sut.Btnp(PicoButton.Left, 0).Should().BeFalse();
    }

    [Fact]
    public void Btnp_ReturnsTrue_OnFreshPress()
    {
        var sut = CreateSut(ProviderWith(PicoButton.Left).Object);
        sut.Update(TimeSpan.FromMilliseconds(16));

        sut.Btnp(PicoButton.Left, 0).Should().BeTrue();
    }

    [Fact]
    public void Btnp_ReturnsFalse_OnSecondFrame_WhileHeld_BeforeInitialRepeat()
    {
        // Frame 1: not-held → held = fresh press (Btnp true)
        // Consume the press (simulating what SceneManager does after a callback)
        // Frame 2: held → held = no fresh press, no repeat yet (Btnp false)
        var config = new BtnpConfig(InitialRepeatMs: 100.0, SubsequentRepeatMs: 50.0);
        var mock = ProviderWith(PicoButton.Left);
        var sut = CreateSut(mock.Object, config);
        sut.Update(TimeSpan.FromMilliseconds(16));  // fresh press fires
        sut.ConsumePressedFlags();                  // consume — clears latched press
        sut.Update(TimeSpan.FromMilliseconds(50));  // 50ms held < 100ms initial repeat

        sut.Btnp(PicoButton.Left, 0).Should().BeFalse();
    }

    [Fact]
    public void Btnp_ReturnsTrue_AfterInitialRepeat()
    {
        var config = new BtnpConfig(InitialRepeatMs: 100.0, SubsequentRepeatMs: 50.0);
        var mock = ProviderWith(PicoButton.Left);
        var sut = CreateSut(mock.Object, config);
        sut.Update(TimeSpan.FromMilliseconds(16));   // fresh press
        sut.ConsumePressedFlags();                    // consume — Btnp goes through auto-repeat path
        sut.Update(TimeSpan.FromMilliseconds(200));  // 200ms >= 100ms → repeat fires

        sut.Btnp(PicoButton.Left, 0).Should().BeTrue();
    }

    [Fact]
    public void Btnp_ReturnsTrue_AtSubsequentRepeatIntervals()
    {
        var config = new BtnpConfig(InitialRepeatMs: 100.0, SubsequentRepeatMs: 50.0);
        var mock = ProviderWith(PicoButton.Left);
        var sut = CreateSut(mock.Object, config);
        sut.Update(TimeSpan.FromMilliseconds(16));   // fresh press
        sut.ConsumePressedFlags();                    // consume
        sut.Update(TimeSpan.FromMilliseconds(200));  // initial repeat fires
        sut.Update(TimeSpan.FromMilliseconds(100));  // 100ms >= 50ms → subsequent repeat

        sut.Btnp(PicoButton.Left, 0).Should().BeTrue();
    }

    [Fact]
    public void Btnp_Pause_ReturnsFalse_WhenHeld()
    {
        // Pause has no auto-repeat — only the first-press frame fires Btnp
        var config = new BtnpConfig(InitialRepeatMs: 100.0, SubsequentRepeatMs: 50.0);
        var mock = ProviderWith(PicoButton.Pause);
        var sut = CreateSut(mock.Object, config);
        sut.Update(TimeSpan.FromMilliseconds(16));   // first frame fires
        sut.ConsumePressedFlags();                    // consume
        sut.Update(TimeSpan.FromMilliseconds(200));  // held for 200ms > InitialRepeatMs

        sut.Btnp(PicoButton.Pause, 0).Should().BeFalse();
    }

    [Fact]
    public void Btnp_ReturnsFalse_OnSecondFrame_WhenAlreadyHeld()
    {
        // Frame 1: not-held → held = fresh press (Btnp true)
        // Frame 2: held → held = no fresh press, no repeat yet (Btnp false)
        var config = new BtnpConfig(InitialRepeatMs: 500.0, SubsequentRepeatMs: 50.0);
        var mock = ProviderWith(PicoButton.Left);
        var sut = CreateSut(mock.Object, config);
        sut.Update(TimeSpan.FromMilliseconds(16)); // fresh press
        sut.ConsumePressedFlags();                  // consume
        sut.Update(TimeSpan.FromMilliseconds(16)); // still held, repeat not reached

        sut.Btnp(PicoButton.Left, 0).Should().BeFalse();
    }

    // --------------------------------------------------------------------------
    #endregion
    #region ConsumePressedFlags — input latching
    // --------------------------------------------------------------------------

    [Fact]
    public void Btnp_LatchesAcrossMultipleUpdates_UntilConsumed()
    {
        // Press on frame 1, keep held for frames 2-3.
        // Without a consumption the latched press should remain visible.
        var mock = ProviderWith(PicoButton.Left);
        var sut = CreateSut(mock.Object);
        sut.Update(TimeSpan.FromMilliseconds(16));  // fresh press: Btnp true

        sut.Btnp(PicoButton.Left, 0).Should().BeTrue();

        sut.Update(TimeSpan.FromMilliseconds(16));  // frame 2 — still held, no consumption

        sut.Btnp(PicoButton.Left, 0).Should().BeTrue("press was never consumed");

        sut.Update(TimeSpan.FromMilliseconds(16));  // frame 3 — still held

        sut.Btnp(PicoButton.Left, 0).Should().BeTrue("press still not consumed");

        sut.ConsumePressedFlags();

        sut.Btnp(PicoButton.Left, 0).Should().BeFalse("press was consumed");
    }

    [Fact]
    public void ConsumePressedFlags_ClearsLatchedPress()
    {
        var mock = ProviderWith(PicoButton.Left);
        var sut = CreateSut(mock.Object);
        sut.Update(TimeSpan.FromMilliseconds(16));  // fresh press

        sut.ConsumePressedFlags();

        sut.Btnp(PicoButton.Left, 0).Should().BeFalse();
    }

    [Fact]
    public void ConsumePressedFlags_MarksPressConsumed_ForContinuedHolding()
    {
        // Press, consume (consumedSincePress = true for Left).
        // Keep held — no fresh press because consumedSincePress is true.
        var mock = ProviderWith(PicoButton.Left);
        var sut = CreateSut(mock.Object);
        sut.Update(TimeSpan.FromMilliseconds(16));  // press
        sut.ConsumePressedFlags();                   // marks Left as consumed

        sut.Update(TimeSpan.FromMilliseconds(16));  // still held — no new press edge

        sut.Btnp(PicoButton.Left, 0).Should().BeFalse("press was already consumed");
    }

    [Fact]
    public void ConsumePressedFlags_AllowsNewPress_AfterReleaseAndRePress()
    {
        var mock = ProviderWith(PicoButton.Left);
        var sut = CreateSut(mock.Object);
        sut.Update(TimeSpan.FromMilliseconds(16));  // press
        sut.ConsumePressedFlags();                   // consume

        // Release
        var released = new bool[7];
        mock.Setup(p => p.GetHeldButtons()).Returns(released);
        sut.Update(TimeSpan.FromMilliseconds(16));

        // Re-press — the new press edge resets _consumedSincePress to false
        var held = new bool[7];
        held[(int)PicoButton.Left] = true;
        mock.Setup(p => p.GetHeldButtons()).Returns(held);
        sut.Update(TimeSpan.FromMilliseconds(16));

        sut.Btnp(PicoButton.Left, 0).Should().BeTrue("re-press after release is a fresh press");
    }

    // --------------------------------------------------------------------------
    #endregion
    #region MouseState — button transitions
    // --------------------------------------------------------------------------

    private static Mock<IInputProvider> MouseProvider(MouseState state)
    {
        var mock = new Mock<IInputProvider>();
        mock.Setup(p => p.GetHeldButtons()).Returns(new bool[7]);
        mock.Setup(p => p.GetMouseState()).Returns(state);
        return mock;
    }

    private static MouseState MouseWithButtons(ButtonState left, ButtonState right,
        ButtonState middle, ButtonState x1, ButtonState x2)
    {
        return new MouseState(0, 0, 0, left, middle, right, x1, x2);
    }

    [Fact]
    public void MouseState_AllButtonsReleased_WhenMouseIdle()
    {
        var sut = CreateSut(MouseProvider(DefaultMouseState).Object);
        sut.Update(TimeSpan.FromMilliseconds(16));

        var ms = sut.MouseState();
        ms.LeftButton.Should().Be(InputState.Released);
        ms.RightButton.Should().Be(InputState.Released);
        ms.MiddleButton.Should().Be(InputState.Released);
        ms.XButton1.Should().Be(InputState.Released);
        ms.XButton2.Should().Be(InputState.Released);
    }

    [Fact]
    public void MouseState_ReturnsPress_OnFirstFrameOfButtonDown()
    {
        var mock = MouseProvider(DefaultMouseState);
        var sut = CreateSut(mock.Object);

        // Frame 1: idle
        sut.Update(TimeSpan.FromMilliseconds(16));

        // Frame 2: left button pressed
        mock.Setup(p => p.GetMouseState())
            .Returns(MouseWithButtons(ButtonState.Pressed, ButtonState.Released,
                ButtonState.Released, ButtonState.Released, ButtonState.Released));
        sut.Update(TimeSpan.FromMilliseconds(16));

        sut.MouseState().LeftButton.Should().Be(InputState.Press);
    }

    [Fact]
    public void MouseState_ReturnsPressed_OnSubsequentFramesWhileHeld()
    {
        var mock = MouseProvider(DefaultMouseState);
        var sut = CreateSut(mock.Object);

        // Frame 1: idle
        sut.Update(TimeSpan.FromMilliseconds(16));

        // Frame 2: press down
        var pressedState = MouseWithButtons(ButtonState.Pressed, ButtonState.Released,
            ButtonState.Released, ButtonState.Released, ButtonState.Released);
        mock.Setup(p => p.GetMouseState()).Returns(pressedState);
        sut.Update(TimeSpan.FromMilliseconds(16));

        // Frame 3: still held
        sut.Update(TimeSpan.FromMilliseconds(16));

        sut.MouseState().LeftButton.Should().Be(InputState.Pressed);
    }

    [Fact]
    public void MouseState_ReturnsRelease_OnFrameOfButtonUp()
    {
        var mock = MouseProvider(DefaultMouseState);
        var sut = CreateSut(mock.Object);

        // Frame 1: idle
        sut.Update(TimeSpan.FromMilliseconds(16));

        // Frame 2: press down
        var pressedState = MouseWithButtons(ButtonState.Pressed, ButtonState.Released,
            ButtonState.Released, ButtonState.Released, ButtonState.Released);
        mock.Setup(p => p.GetMouseState()).Returns(pressedState);
        sut.Update(TimeSpan.FromMilliseconds(16));

        // Frame 3: release
        mock.Setup(p => p.GetMouseState()).Returns(DefaultMouseState);
        sut.Update(TimeSpan.FromMilliseconds(16));

        sut.MouseState().LeftButton.Should().Be(InputState.Release);
    }

    [Fact]
    public void MouseState_ReturnsReleased_AfterButtonUp_OnSubsequentFrames()
    {
        var mock = MouseProvider(DefaultMouseState);
        var sut = CreateSut(mock.Object);

        // Frame 1: idle
        sut.Update(TimeSpan.FromMilliseconds(16));

        // Frame 2: press
        var pressedState = MouseWithButtons(ButtonState.Pressed, ButtonState.Released,
            ButtonState.Released, ButtonState.Released, ButtonState.Released);
        mock.Setup(p => p.GetMouseState()).Returns(pressedState);
        sut.Update(TimeSpan.FromMilliseconds(16));

        // Frame 3: release
        mock.Setup(p => p.GetMouseState()).Returns(DefaultMouseState);
        sut.Update(TimeSpan.FromMilliseconds(16));

        // Frame 4: still released
        sut.Update(TimeSpan.FromMilliseconds(16));

        sut.MouseState().LeftButton.Should().Be(InputState.Released);
    }

    [Fact]
    public void MouseState_TracksAllFiveButtons_Independently()
    {
        // Press left and X1, keep right/middle/X2 released
        var state = new MouseState(0, 0, 0,
            ButtonState.Pressed,   // left
            ButtonState.Released,  // middle
            ButtonState.Released,  // right
            ButtonState.Pressed,   // X1
            ButtonState.Released); // X2

        var mock = MouseProvider(DefaultMouseState);
        var sut = CreateSut(mock.Object);

        sut.Update(TimeSpan.FromMilliseconds(16)); // idle
        mock.Setup(p => p.GetMouseState()).Returns(state);
        sut.Update(TimeSpan.FromMilliseconds(16)); // press

        var ms = sut.MouseState();
        ms.LeftButton.Should().Be(InputState.Press);
        ms.RightButton.Should().Be(InputState.Released);
        ms.MiddleButton.Should().Be(InputState.Released);
        ms.XButton1.Should().Be(InputState.Press);
        ms.XButton2.Should().Be(InputState.Released);
    }

    // --------------------------------------------------------------------------
    #endregion
    #region MouseState — scene position
    // --------------------------------------------------------------------------

    [Fact]
    public void MouseState_ScenePosition_ReturnsMinusOne_WhenScaleIsZero()
    {
        var sut = CreateSut(MouseProvider(DefaultMouseState).Object);
        // No SetPresentationTransform call → scale remains 0
        sut.Update(TimeSpan.FromMilliseconds(16));

        var (x, y) = sut.MouseState().ScenePosition;
        x.Should().Be(-1f);
        y.Should().Be(-1f);
    }

    [Theory]
    [InlineData(256, 256, 4, 0, 0, 64f, 64f)]            // center, no letterbox
    [InlineData(0, 0, 4, 0, 0, 0f, 0f)]                  // top-left, no letterbox
    [InlineData(512, 512, 4, 0, 0, 128f, 128f)]           // beyond bottom-right
    [InlineData(128, 48, 3, 128, 48, 0f, 0f)]             // top-left after letterbox
    [InlineData(320, 240, 3, 128, 48, 64f, 64f)]          // center after letterbox
    public void MouseState_ScenePosition_TransformsCorrectly(
        int mouseX, int mouseY, int scale, int offsetX, int offsetY,
        float expectedX, float expectedY)
    {
        var mock = MouseProvider(new MouseState(mouseX, mouseY, 0,
            ButtonState.Released, ButtonState.Released,
            ButtonState.Released, ButtonState.Released, ButtonState.Released));
        var sut = CreateSut(mock.Object);

        sut.SetPresentationTransform(scale, offsetX, offsetY);
        sut.Update(TimeSpan.FromMilliseconds(16));

        var (x, y) = sut.MouseState().ScenePosition;
        x.Should().Be(expectedX);
        y.Should().Be(expectedY);
    }

    // --------------------------------------------------------------------------
    #endregion
    #region MouseState — scroll wheel
    // --------------------------------------------------------------------------

    [Fact]
    public void MouseState_PassesThroughScrollWheelValue()
    {
        const int expectedScroll = 42;
        var mock = MouseProvider(new MouseState(0, 0, expectedScroll,
            ButtonState.Released, ButtonState.Released,
            ButtonState.Released, ButtonState.Released, ButtonState.Released));
        var sut = CreateSut(mock.Object);
        sut.Update(TimeSpan.FromMilliseconds(16));

        sut.MouseState().ScrollWheelValue.Should().Be(expectedScroll);
    }

    // --------------------------------------------------------------------------
    #endregion
    #region ScenePositionFromPresentation (static)
    // --------------------------------------------------------------------------

    [Theory]
    [InlineData(0, 0, 0, 0, 0, -1f, -1f)]
    [InlineData(256, 256, 4, 0, 0, 64f, 64f)]
    [InlineData(0, 0, 4, 0, 0, 0f, 0f)]
    [InlineData(512, 512, 4, 0, 0, 128f, 128f)]
    [InlineData(128, 48, 3, 128, 48, 0f, 0f)]
    [InlineData(320, 240, 3, 128, 48, 64f, 64f)]
    public void ScenePositionFromPresentation_ReturnsExpected_GivenInputs(
        int mouseX, int mouseY, int scale, int offsetX, int offsetY,
        float expectedX, float expectedY)
    {
        var result = InputManager.ScenePositionFromPresentation(
            mouseX, mouseY, scale, offsetX, offsetY);

        result.X.Should().Be(expectedX);
        result.Y.Should().Be(expectedY);
    }

    [Fact]
    public void ScenePositionFromPresentation_ReturnsApproximate_WhenMouseInLetterboxBand()
    {
        var result = InputManager.ScenePositionFromPresentation(
            mouseX: 0, mouseY: 0, scale: 3, offsetX: 128, offsetY: 48);

        result.X.Should().BeApproximately(-42.67f, precision: 0.01f);
        result.Y.Should().BeApproximately(-16f, precision: 0.01f);
    }

    // --------------------------------------------------------------------------
    #endregion
    #region ResetInputStates — scene-change input suppression
    // --------------------------------------------------------------------------

    [Fact]
    public void ResetInputStates_BtnReturnsFalse_ForHeldButton()
    {
        var mock = ProviderWith(PicoButton.Left);
        var sut = CreateSut(mock.Object);
        sut.Update(TimeSpan.FromMilliseconds(16)); // left is held

        sut.ResetInputStates();

        sut.Btn(PicoButton.Left, 0).Should().BeFalse();
    }

    [Fact]
    public void ResetInputStates_BtnpReturnsFalse_ForHeldButton()
    {
        var mock = ProviderWith(PicoButton.Left);
        var sut = CreateSut(mock.Object);
        sut.Update(TimeSpan.FromMilliseconds(16)); // left fresh press

        // First frame after reset — button still held
        sut.ResetInputStates();

        sut.Btnp(PicoButton.Left, 0).Should().BeFalse();
    }

    [Fact]
    public void ResetInputStates_BtnReturnsTrue_AfterButtonReleasedAndRePressed()
    {
        var mock = ProviderWith(PicoButton.Left);
        var sut = CreateSut(mock.Object);
        sut.Update(TimeSpan.FromMilliseconds(16)); // held frame 1

        sut.ResetInputStates();

        // Release the button
        var released = new bool[7];
        mock.Setup(p => p.GetHeldButtons()).Returns(released);
        sut.Update(TimeSpan.FromMilliseconds(16)); // released — block clears

        // Re-press
        var held = new bool[7];
        held[(int)PicoButton.Left] = true;
        mock.Setup(p => p.GetHeldButtons()).Returns(held);
        sut.Update(TimeSpan.FromMilliseconds(16));

        sut.Btn(PicoButton.Left, 0).Should().BeTrue();
    }

    [Fact]
    public void ResetInputStates_BtnpReturnsTrue_AfterButtonReleasedAndRePressed()
    {
        var mock = ProviderWith(PicoButton.Left);
        var sut = CreateSut(mock.Object);
        sut.Update(TimeSpan.FromMilliseconds(16)); // held frame 1

        sut.ResetInputStates();

        // Release the button
        var released = new bool[7];
        mock.Setup(p => p.GetHeldButtons()).Returns(released);
        sut.Update(TimeSpan.FromMilliseconds(16)); // released — block clears

        // Re-press
        var held = new bool[7];
        held[(int)PicoButton.Left] = true;
        mock.Setup(p => p.GetHeldButtons()).Returns(held);
        sut.Update(TimeSpan.FromMilliseconds(16));

        sut.Btnp(PicoButton.Left, 0).Should().BeTrue();
    }

    [Fact]
    public void ResetInputStates_DoesNotAffect_NonHeldButtons()
    {
        var mock = ProviderWith(PicoButton.Left);
        var sut = CreateSut(mock.Object);
        sut.Update(TimeSpan.FromMilliseconds(16)); // left held

        sut.ResetInputStates();

        // Right was never held — should be unaffected
        sut.Btn(PicoButton.Right, 0).Should().BeFalse();

        // Left is suppressed
        sut.Btn(PicoButton.Left, 0).Should().BeFalse();
    }

    [Fact]
    public void ResetInputStates_ReturnsReleased_ForHeldMouseButton()
    {
        var pressedMouse = new MouseState(0, 0, 0,
            ButtonState.Pressed, ButtonState.Released,
            ButtonState.Released, ButtonState.Released, ButtonState.Released);
        var mock = MouseProvider(pressedMouse);
        var sut = CreateSut(mock.Object);
        sut.Update(TimeSpan.FromMilliseconds(16)); // left held

        sut.ResetInputStates();

        sut.MouseState().LeftButton.Should().Be(InputState.Released);
    }

    [Fact]
    public void ResetInputStates_MouseButton_ReturnsPress_AfterReleasedAndRePressed()
    {
        var pressedMouse = new MouseState(0, 0, 0,
            ButtonState.Pressed, ButtonState.Released,
            ButtonState.Released, ButtonState.Released, ButtonState.Released);
        var mock = MouseProvider(pressedMouse);
        var sut = CreateSut(mock.Object);
        sut.Update(TimeSpan.FromMilliseconds(16)); // left held

        sut.ResetInputStates();

        // Release
        mock.Setup(p => p.GetMouseState()).Returns(DefaultMouseState);
        sut.Update(TimeSpan.FromMilliseconds(16)); // released → block clears, prev=Released → shows Release

        // Re-press
        mock.Setup(p => p.GetMouseState()).Returns(pressedMouse);
        sut.Update(TimeSpan.FromMilliseconds(16));

        sut.MouseState().LeftButton.Should().Be(InputState.Press);
    }

    // --------------------------------------------------------------------------
    #endregion
}
