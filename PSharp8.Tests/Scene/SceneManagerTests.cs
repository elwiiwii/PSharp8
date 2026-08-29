using FluentAssertions;
using Microsoft.Xna.Framework.Input;
using Moq;
using PSharp8.Audio;
using PSharp8.Input;
using PSharp8.Scene;
using Xunit;

namespace PSharp8.Tests.Scene;

public class SceneManagerTests
{
    // --------------------------------------------------------------
    #region Helpers
    // --------------------------------------------------------------

    private sealed class TestScene : IScene
    {
        private readonly Action<ISceneSetup> _init;
        private readonly Action _update;
        private readonly Action _draw;

        public TestScene(Action<ISceneSetup>? init = null, Action? update = null, Action? draw = null)
        {
            _init = init ?? (_ => { });
            _update = update ?? (() => { });
            _draw = draw ?? (() => { });
        }

        public string? Name => null;
        public void Init(ISceneSetup setup) => _init(setup);
        public void Update() => _update();
        public void Draw() => _draw();
        public string? SpritesPath => null;
        public string? MapPath => null;
        public string? FlagData => null;
        public IReadOnlyList<Soundtrack> Music => [];
        public IReadOnlyList<SfxPack> Sfx => [];
    }

    private static SceneManager BuildWithScene(
        Action<ISceneSetup>? init = null, Action? update = null, Action? draw = null)
    {
        var mock = new Mock<IInputManager>();
        return new SceneManager(mock.Object, initialScene: new TestScene(init, update, draw));
    }

    // --------------------------------------------------------------
    #endregion
    #region Constructor
    // --------------------------------------------------------------

    [Fact]
    public void Constructor_ThrowsArgumentNullException_WhenInputManagerIsNull()
    {
        var act = () => new SceneManager(inputManager: null!);

        act.Should().Throw<ArgumentNullException>()
           .WithParameterName("inputManager");
    }

    [Fact]
    public void Constructor_WithInitialScene_SceneFiresOnFirstUpdate()
    {
        var callCount = 0;
        var mock = new Mock<IInputManager>();
        var sut = new SceneManager(mock.Object, initialScene: new TestScene(update: () => callCount++));

        sut.InternalUpdate(TimeSpan.FromMilliseconds(100));

        callCount.Should().Be(1);
    }

    [Fact]
    public void Constructor_WithInitialScene_DoesNotInvokeOnSceneCreated()
    {
        var fired = false;
        var mock = new Mock<IInputManager>();
        var scene = new TestScene();
        _ = new SceneManager(mock.Object, initialScene: scene, onSceneCreated: _ => fired = true);

        fired.Should().BeFalse();
    }

    // --------------------------------------------------------------
    #endregion
    #region ScheduleScene
    // --------------------------------------------------------------

    [Fact]
    public void ScheduleScene_IsNotApplied_UntilNextUpdate()
    {
        var bCount = 0;
        var mock = new Mock<IInputManager>();
        var sut = new SceneManager(mock.Object);
        sut.ScheduleScene(() => new TestScene(update: () => bCount++));

        bCount.Should().Be(0);
    }

    [Fact]
    public void ScheduleScene_ReplacesCurrentScene_WhenApplied()
    {
        var aCount = 0;
        var bCount = 0;
        var sut = BuildWithScene(update: () => aCount++);

        sut.ScheduleScene(() => new TestScene(update: () => bCount++));
        sut.InternalUpdate(TimeSpan.FromMilliseconds(100)); // applies switch; B fires

        aCount.Should().Be(0, "A was replaced by schedule and should not fire again");
        bCount.Should().Be(1);
    }

    [Fact]
    public void ScheduleScene_InvokesOnSceneRemoved_ForPreviousScene()
    {
        var removed = new List<IScene>();
        var mock = new Mock<IInputManager>();
        var sut = new SceneManager(mock.Object, onSceneRemoved: s => removed.Add(s));
        var sceneA = new TestScene();
        sut.ScheduleScene(() => sceneA);
        sut.InternalUpdate(TimeSpan.Zero);

        sut.ScheduleScene(() => new TestScene());
        sut.InternalUpdate(TimeSpan.Zero);

        removed.Should().Equal(sceneA);
    }

    [Fact]
    public void ScheduleScene_InvokesOnSceneCreated_ForNewScene()
    {
        IScene? received = null;
        var mock = new Mock<IInputManager>();
        var sut = new SceneManager(mock.Object, onSceneCreated: s => received = s);
        var scene = new TestScene();

        sut.ScheduleScene(() => scene);
        sut.InternalUpdate(TimeSpan.Zero);

        received.Should().BeSameAs(scene);
    }

    [Fact]
    public void ScheduleScene_InvokesOnSceneCreated_BeforeInit()
    {
        var order = new List<string>();
        var mock = new Mock<IInputManager>();
        var sut = new SceneManager(mock.Object, onSceneCreated: _ => order.Add("created"));
        sut.ScheduleScene(() => new TestScene(init: _ => order.Add("init")));

        sut.InternalUpdate(TimeSpan.Zero);

        order.Should().Equal("created", "init");
    }

    [Fact]
    public void ScheduleScene_ResetsInputStates_WhenApplied()
    {
        var mock = new Mock<IInputManager>();
        var sut = new SceneManager(mock.Object);
        sut.ScheduleScene(() => new TestScene());

        sut.InternalUpdate(TimeSpan.Zero);

        mock.Verify(m => m.ResetInputStates(), Times.Once);
    }

    // --------------------------------------------------------------
    #endregion
    #region Update / Draw
    // --------------------------------------------------------------

    [Fact]
    public void InternalUpdate_CallsUpdate_EveryFrame()
    {
        var count = 0;
        var sut = BuildWithScene(update: () => count++);

        sut.InternalUpdate(TimeSpan.FromMilliseconds(16));
        sut.InternalUpdate(TimeSpan.FromMilliseconds(16));

        count.Should().Be(2);
    }

    [Fact]
    public void InternalDraw_CallsDraw_EveryFrame()
    {
        var count = 0;
        var sut = BuildWithScene(draw: () => count++);

        sut.InternalDraw(TimeSpan.FromMilliseconds(16));
        sut.InternalDraw(TimeSpan.FromMilliseconds(16));

        count.Should().Be(2);
    }

    [Fact]
    public void InternalUpdate_DoesNothing_WhenNoSceneActive()
    {
        var mock = new Mock<IInputManager>();
        var sut = new SceneManager(mock.Object);

        var act = () => sut.InternalUpdate(TimeSpan.Zero);

        act.Should().NotThrow();
        mock.Verify(m => m.ConsumePressedFlags(), Times.Never);
    }

    [Fact]
    public void InternalDraw_DoesNothing_WhenNoSceneActive()
    {
        var mock = new Mock<IInputManager>();
        var sut = new SceneManager(mock.Object);

        var act = () => sut.InternalDraw(TimeSpan.Zero);

        act.Should().NotThrow();
    }

    [Fact]
    public void OnBeforeSceneCallbacks_IsInvoked_BeforeUpdate()
    {
        var order = new List<string>();
        var mock = new Mock<IInputManager>();
        var sut = new SceneManager(mock.Object, onBeforeSceneCallbacks: _ => order.Add("before"));
        sut.ScheduleScene(() => new TestScene(update: () => order.Add("update")));
        sut.InternalUpdate(TimeSpan.Zero); // apply scene
        order.Clear();

        sut.InternalUpdate(TimeSpan.FromMilliseconds(100));

        order.Should().Equal("before", "update");
    }

    [Fact]
    public void OnBeforeSceneCallbacks_IsNotInvoked_WhenNoSceneActive()
    {
        var fireCount = 0;
        var mock = new Mock<IInputManager>();
        var sut = new SceneManager(mock.Object, onBeforeSceneCallbacks: _ => fireCount++);

        sut.InternalUpdate(TimeSpan.Zero);

        fireCount.Should().Be(0);
    }

    [Fact]
    public void InternalUpdate_ConsumesInputAfterUpdate()
    {
        var providerMock = new Mock<IInputProvider>();
        providerMock.Setup(p => p.GetHeldButtons()).Returns(new bool[7]);
        providerMock.Setup(p => p.GetMouseState()).Returns(default(MouseState));

        var inputManager = new InputManager(providerMock.Object);

        bool btnpResult = false;
        var sut = new SceneManager(inputManager);
        sut.ScheduleScene(() => new TestScene(update: () => btnpResult = inputManager.Btnp(PicoButton.Left, 0)));
        sut.InternalUpdate(TimeSpan.Zero); // apply scene

        // Frame 1 — press Left
        var held = new bool[7];
        held[(int)PicoButton.Left] = true;
        providerMock.Setup(p => p.GetHeldButtons()).Returns(held);
        inputManager.Update(TimeSpan.FromMilliseconds(16));
        sut.InternalUpdate(TimeSpan.FromMilliseconds(16)); // update callback reads Btnp

        btnpResult.Should().BeTrue("fresh press detected");
        inputManager.Btnp(PicoButton.Left, 0).Should().BeFalse("SceneManager consumed after update");
    }

    // --------------------------------------------------------------
    #endregion
    #region Resolution
    // --------------------------------------------------------------

    [Fact]
    public void Resolution_IsActiveImmediately_WhenSetDuringInit()
    {
        var sut = BuildWithScene(init: setup => setup.Resolution = (256, 256));

        sut.Resolution.Should().Be((256, 256));
    }

    [Fact]
    public void Resolution_DefaultsTo128_WhenNotSet()
    {
        var sut = BuildWithScene();

        sut.Resolution.Should().Be((128, 128));
    }

    [Fact]
    public void Resolution_ReflectsScheduledScene_AfterSwitch()
    {
        var mock = new Mock<IInputManager>();
        var sut = new SceneManager(mock.Object);
        sut.ScheduleScene(() => new TestScene(init: setup => setup.Resolution = (400, 300)));

        sut.InternalUpdate(TimeSpan.Zero);

        sut.Resolution.Should().Be((400, 300));
    }

    // --------------------------------------------------------------
    #endregion
    // --------------------------------------------------------------
}
