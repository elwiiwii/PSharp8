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

    private static SceneManager BuildWithScene(Action<ISceneSetup> configure)
    {
        var mock = new Mock<IInputManager>();
        var scene = new TestScene(configure);
        return new SceneManager(mock.Object, initialScene: scene);
    }

    private sealed class TestScene : IScene
    {
        private readonly Action<ISceneSetup> _configure;

        public TestScene(Action<ISceneSetup> configure) => _configure = configure;

        public string? Name => null;
        public void Init(ISceneSetup setup) => _configure(setup);
        public string? SpritesPath => null;
        public string? MapPath => null;
        public string? FlagData => null;
        public IReadOnlyList<Soundtrack> Music => [];
        public IReadOnlyList<SfxPack> Sfx => [];
    }

    private static SceneManager BuildWithPushedScene(
        Action<ISceneSetup> configureA,
        Action<ISceneSetup> configureB)
    {
        var mock = new Mock<IInputManager>();
        var sceneA = new TestScene(configureA);
        var sut = new SceneManager(mock.Object, initialScene: sceneA);
        sut.PushScene(() => new TestScene(configureB));
        sut.InternalUpdate(TimeSpan.Zero); // applies the push
        return sut;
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

    // --------------------------------------------------------------
    #endregion
    #region Single callback — frame-rate-driven
    // --------------------------------------------------------------

    [Fact]
    public void InternalUpdate_DoesNotFireCallback_BeforeSceneIsApplied()
    {
        var callCount = 0;
        var mock = new Mock<IInputManager>();
        var sut = new SceneManager(mock.Object);

        // Queue a scene but never call InternalUpdate — scene never becomes active
        sut.ScheduleScene(() => new TestScene(setup => setup.RegisterUpdate(() => callCount++, fps: 10)));

        callCount.Should().Be(0);
    }

    // --------------------------------------------------------------
    #endregion
    #region Schedule/Push/Pop behavior
    // --------------------------------------------------------------

    [Fact]
    public void ScheduleScene_SwitchesToNewScene_WhenTickedAfterSchedule()
    {
        var aCount = 0;
        var bCount = 0;
        var sut = BuildWithScene(setup => setup.RegisterUpdate(() => aCount++, fps: 10));

        sut.ScheduleScene(() => new TestScene(setup => setup.RegisterUpdate(() => bCount++, fps: 10)));
        sut.InternalUpdate(TimeSpan.FromMilliseconds(100));

        aCount.Should().Be(0);
        bCount.Should().Be(1);
    }

    [Fact]
    public void ScheduleScene_ClearsEntireStack_WhenPushedScenesExist()
    {
        var aCount = 0;
        var bCount = 0;
        var cCount = 0;
        var sut = BuildWithPushedScene(
            configureA: setup => setup.RegisterUpdate(() => aCount++, fps: 10),
            configureB: setup => setup.RegisterUpdate(() => bCount++, fps: 10));

        // bCount was incremented during BuildWithPushedScene (B fired as top scene)
        var beforeA = aCount;
        var beforeB = bCount;

        sut.ScheduleScene(() => new TestScene(setup => setup.RegisterUpdate(() => cCount++, fps: 10)));
        sut.InternalUpdate(TimeSpan.FromMilliseconds(100));

        cCount.Should().Be(1);
        aCount.Should().Be(beforeA, "A was cleared by schedule and should not fire again");
        bCount.Should().Be(beforeB, "B was cleared by schedule and should not fire again");
    }

    [Fact]
    public void PushScene_NewSceneFires_WhenAtTopOfStack()
    {
        var bCount = 0;
        var sut = BuildWithPushedScene(
            configureA: setup => setup.RegisterUpdate(() => { }, fps: 10),
            configureB: setup => setup.RegisterUpdate(() => bCount++, fps: 10));

        // bCount was incremented once during BuildWithPushedScene (B as top scene)
        bCount.Should().Be(1);

        sut.InternalUpdate(TimeSpan.FromMilliseconds(100));

        bCount.Should().Be(2, "B fires again on the second InternalUpdate");
    }

    [Fact]
    public void PushScene_IsDeferred_UntilNextTick()
    {
        var bCount = 0;
        var mock = new Mock<IInputManager>();
        var sut = new SceneManager(mock.Object);
        sut.ScheduleScene(() => new TestScene(setup => setup.RegisterUpdate(() => { }, fps: 10)));
        sut.InternalUpdate(TimeSpan.Zero); // applies scene A

        sut.PushScene(() => new TestScene(setup => setup.RegisterUpdate(() => bCount++, fps: 10)));
        // deliberately NOT ticking — push not yet applied

        bCount.Should().Be(0);
    }

    [Fact]
    public void PopScene_RestoresPreviousScene_AfterPopping()
    {
        var aCount = 0;
        var sut = BuildWithPushedScene(
            configureA: setup => setup.RegisterUpdate(() => aCount++, fps: 10),
            configureB: setup => setup.RegisterUpdate(() => { }, fps: 10));

        sut.PopScene();
        sut.InternalUpdate(TimeSpan.Zero);  // applies the pop; A is now top and fires
        aCount.Should().Be(1);

        sut.InternalUpdate(TimeSpan.FromMilliseconds(100)); // A fires again
        aCount.Should().Be(2);
    }

    [Fact]
    public void PopScene_PoppedSceneNoLongerFires()
    {
        var bCount = 0;
        var sut = BuildWithPushedScene(
            configureA: setup => setup.RegisterUpdate(() => { }, fps: 10),
            configureB: setup => setup.RegisterUpdate(() => bCount++, fps: 10));

        // B fired once during BuildWithPushedScene (as top scene)
        var before = bCount;

        sut.PopScene();
        sut.InternalUpdate(TimeSpan.Zero);  // applies the pop — removes B
        sut.InternalUpdate(TimeSpan.FromMilliseconds(100));

        // B should not have fired again after pop
        bCount.Should().Be(before);
    }

    // --------------------------------------------------------------
    #endregion
    #region PauseBehavior routing
    // --------------------------------------------------------------

    [Fact]
    public void InternalUpdate_SkipsBackgroundCallback_WhenPauseBehaviorIsPause()
    {
        var aCount = 0;
        var sut = BuildWithPushedScene(
            configureA: setup => setup.RegisterUpdate(() => aCount++, fps: 10, PauseBehavior.Pause),
            configureB: setup => setup.RegisterUpdate(() => { }, fps: 10));

        sut.InternalUpdate(TimeSpan.FromMilliseconds(100));

        aCount.Should().Be(0);
    }

    [Fact]
    public void InternalUpdate_FiresBackgroundCallback_WhenPauseBehaviorIsContinue()
    {
        var aCount = 0;
        var sut = BuildWithPushedScene(
            configureA: setup => setup.RegisterUpdate(() => aCount++, fps: 10, PauseBehavior.Continue),
            configureB: setup => setup.RegisterUpdate(() => { }, fps: 10));

        // A fired once during BuildWithPushedScene (as background, Continue)
        sut.InternalUpdate(TimeSpan.FromMilliseconds(100));

        aCount.Should().Be(2, "A fires every frame as background with Continue");
    }

    [Fact]
    public void InternalUpdate_DoesNotBlockInputs_WhenBackgroundPauseBehaviorIsContinue()
    {
        var mock = new Mock<IInputManager>();
        mock.SetupProperty(m => m.InputBlocked);
        var sut = new SceneManager(mock.Object);
        var capturedInputBlocked = false;
        sut.ScheduleScene(() => new TestScene(setup =>
            setup.RegisterUpdate(() => capturedInputBlocked = mock.Object.InputBlocked, fps: 10, PauseBehavior.Continue)));
        sut.InternalUpdate(TimeSpan.Zero); // applies scene A

        sut.PushScene(() => new TestScene(setup => setup.RegisterUpdate(() => { }, fps: 10)));
        sut.InternalUpdate(TimeSpan.Zero); // applies push

        sut.InternalUpdate(TimeSpan.FromMilliseconds(100));

        capturedInputBlocked.Should().BeFalse();
    }

    [Fact]
    public void InternalUpdate_FiresBackgroundCallback_WhenPauseBehaviorIsContinueWithoutInputs()
    {
        var aCount = 0;
        var sut = BuildWithPushedScene(
            configureA: setup => setup.RegisterUpdate(() => aCount++, fps: 10, PauseBehavior.ContinueWithoutInputs),
            configureB: setup => setup.RegisterUpdate(() => { }, fps: 10));

        // A fired once during BuildWithPushedScene (as background, ContinueWithoutInputs)
        sut.InternalUpdate(TimeSpan.FromMilliseconds(100));

        aCount.Should().Be(2, "A fires every frame as background with ContinueWithoutInputs");
    }

    [Fact]
    public void InternalUpdate_BlocksInputsDuringBackgroundCallback_WhenContinueWithoutInputs()
    {
        var mock = new Mock<IInputManager>();
        mock.SetupProperty(m => m.InputBlocked);
        var sut = new SceneManager(mock.Object);
        var capturedInputBlocked = false;
        sut.ScheduleScene(() => new TestScene(setup =>
            setup.RegisterUpdate(() => capturedInputBlocked = mock.Object.InputBlocked, fps: 10, PauseBehavior.ContinueWithoutInputs)));
        sut.InternalUpdate(TimeSpan.Zero); // applies scene A

        sut.PushScene(() => new TestScene(setup => setup.RegisterUpdate(() => { }, fps: 10)));
        sut.InternalUpdate(TimeSpan.Zero); // applies push

        sut.InternalUpdate(TimeSpan.FromMilliseconds(100));

        capturedInputBlocked.Should().BeTrue();
    }

    [Fact]
    public void InternalUpdate_RestoresInputsAfterBackgroundCallback_WhenContinueWithoutInputs()
    {
        var mock = new Mock<IInputManager>();
        mock.SetupProperty(m => m.InputBlocked);
        var sut = new SceneManager(mock.Object);
        sut.ScheduleScene(() => new TestScene(setup =>
            setup.RegisterUpdate(() => { }, fps: 10, PauseBehavior.ContinueWithoutInputs)));
        sut.InternalUpdate(TimeSpan.Zero); // applies scene A

        sut.PushScene(() => new TestScene(setup => setup.RegisterUpdate(() => { }, fps: 10)));
        sut.InternalUpdate(TimeSpan.Zero); // applies push

        sut.InternalUpdate(TimeSpan.FromMilliseconds(100));

        mock.Object.InputBlocked.Should().BeFalse();
    }

    [Fact]
    public void InternalUpdate_TopSceneFires_EvenIfPauseBehaviorIsPause()
    {
        var aCount = 0;
        var sut = BuildWithScene(setup => setup.RegisterUpdate(() => aCount++, fps: 10, PauseBehavior.Pause));

        sut.InternalUpdate(TimeSpan.FromMilliseconds(100));

        aCount.Should().Be(1);
    }

    // --------------------------------------------------------------
    #endregion
    #region Handle mutability
    // --------------------------------------------------------------

    [Fact]
    public void InternalUpdate_StopsFireCallback_WhenHandleDisabled()
    {
        var count = 0;
        IFunctionHandle? handle = null;
        var sut = BuildWithScene(setup =>
        {
            handle = setup.RegisterUpdate(() => count++, fps: 10);
        });

        sut.InternalUpdate(TimeSpan.FromMilliseconds(100)); // fires once
        count.Should().Be(1);

        handle!.Enabled = false;
        sut.InternalUpdate(TimeSpan.FromMilliseconds(100)); // disabled — skipped

        count.Should().Be(1);
    }

    [Fact]
    public void InternalUpdate_ResumesFireCallback_WhenHandleReEnabled()
    {
        var count = 0;
        IFunctionHandle? handle = null;
        var sut = BuildWithScene(setup =>
        {
            handle = setup.RegisterUpdate(() => count++, fps: 10);
        });

        handle!.Enabled = false;
        sut.InternalUpdate(TimeSpan.FromMilliseconds(100)); // disabled — no fire

        handle.Enabled = true;
        sut.InternalUpdate(TimeSpan.FromMilliseconds(100)); // re-enabled — fires

        count.Should().Be(1);
    }

    [Fact]
    public void InternalUpdate_StartsFireBackgroundCallback_WhenPauseBehaviorChangedToContinue()
    {
        IFunctionHandle? handleA = null;
        var aCount = 0;
        var mock = new Mock<IInputManager>();
        var sut = new SceneManager(mock.Object);
        sut.ScheduleScene(() => new TestScene(setup =>
        {
            handleA = setup.RegisterUpdate(() => aCount++, fps: 10, PauseBehavior.Pause);
        }));
        sut.InternalUpdate(TimeSpan.Zero); // applies scene A; A fires once as top scene

        sut.PushScene(() => new TestScene(setup => setup.RegisterUpdate(() => { }, fps: 10)));
        sut.InternalUpdate(TimeSpan.Zero); // applies push; A is now background (Pause → skipped)

        // Reset count so we only measure from here
        aCount = 0;

        sut.InternalUpdate(TimeSpan.FromMilliseconds(100)); // A has Pause — skipped as background
        aCount.Should().Be(0);

        handleA!.PauseBehavior = PauseBehavior.Continue;
        sut.InternalUpdate(TimeSpan.FromMilliseconds(100)); // A now continues and fires

        aCount.Should().Be(1);
    }

    // --------------------------------------------------------------
    #endregion
    #region Resolution deferral
    // --------------------------------------------------------------

    [Fact]
    public void Resolution_IsActiveImmediately_WhenSetDuringInit()
    {
        SceneSetup? captured = null;
        _ = BuildWithScene(setup =>
        {
            setup.Resolution = (256, 256);
            captured = (SceneSetup)setup;
        });

        captured!.ActiveResolution.Should().Be((256, 256));
    }

    [Fact]
    public void Resolution_IsNotYetActive_WhenChangedAfterInit()
    {
        SceneSetup? captured = null;
        _ = BuildWithScene(setup =>
        {
            captured = (SceneSetup)setup;
        });

        captured!.Resolution = (400, 300);

        captured.ActiveResolution.Should().Be((128, 128));
    }

    [Fact]
    public void Resolution_BecomesActive_OnNextUpdate()
    {
        SceneSetup? captured = null;
        var sut = BuildWithScene(setup =>
        {
            captured = (SceneSetup)setup;
        });

        captured!.Resolution = (400, 300);
        sut.InternalUpdate(TimeSpan.Zero);

        captured.ActiveResolution.Should().Be((400, 300));
    }

    [Fact]
    public void Resolution_IsIndependentPerScene()
    {
        SceneSetup? setupA = null;
        SceneSetup? setupB = null;
        var mock = new Mock<IInputManager>();
        var sut = new SceneManager(mock.Object);
        sut.ScheduleScene(() => new TestScene(s =>
        {
            s.Resolution = (128, 128);
            setupA = (SceneSetup)s;
        }));
        sut.InternalUpdate(TimeSpan.Zero); // applies A
        sut.PushScene(() => new TestScene(s =>
        {
            s.Resolution = (256, 256);
            setupB = (SceneSetup)s;
        }));
        sut.InternalUpdate(TimeSpan.Zero); // applies push

        setupA!.ActiveResolution.Should().Be((128, 128));
        setupB!.ActiveResolution.Should().Be((256, 256));
    }

    // --------------------------------------------------------------
    #endregion
    #region initialScene constructor param
    // --------------------------------------------------------------

    [Fact]
    public void Constructor_WithInitialScene_SceneIsActiveOnFirstUpdate()
    {
        var callCount = 0;
        var mock = new Mock<IInputManager>();
        var scene = new TestScene(setup => setup.RegisterUpdate(() => callCount++, fps: 10));
        var sut = new SceneManager(mock.Object, initialScene: scene);

        sut.InternalUpdate(TimeSpan.FromMilliseconds(100));

        callCount.Should().Be(1);
    }

    [Fact]
    public void Constructor_WithInitialScene_DoesNotFireOnSceneCreated()
    {
        var fired = false;
        var mock = new Mock<IInputManager>();
        var scene = new TestScene(_ => { });
        _ = new SceneManager(mock.Object, initialScene: scene, onSceneCreated: _ => fired = true);

        fired.Should().BeFalse();
    }

    // --------------------------------------------------------------
    #endregion
    #region onSceneCreated callback
    // --------------------------------------------------------------

    [Fact]
    public void OnSceneCreated_IsInvokedWithScene_WhenScheduleTransitionApplied()
    {
        IScene? received = null;
        var mock = new Mock<IInputManager>();
        var sut = new SceneManager(mock.Object, onSceneCreated: s => received = s);
        var scene = new TestScene(_ => { });

        sut.ScheduleScene(() => scene);
        sut.InternalUpdate(TimeSpan.Zero);

        received.Should().BeSameAs(scene);
    }

    [Fact]
    public void OnSceneCreated_IsInvokedWithScene_WhenPushTransitionApplied()
    {
        var received = new List<IScene>();
        var mock = new Mock<IInputManager>();
        var sut = new SceneManager(mock.Object, onSceneCreated: s => received.Add(s));
        var sceneA = new TestScene(_ => { });
        var sceneB = new TestScene(_ => { });

        sut.ScheduleScene(() => sceneA);
        sut.InternalUpdate(TimeSpan.Zero);
        sut.PushScene(() => sceneB);
        sut.InternalUpdate(TimeSpan.Zero);

        received.Should().Equal(sceneA, sceneB);
    }

    [Fact]
    public void OnSceneCreated_IsNotInvoked_WhenPopOccurs()
    {
        var fireCount = 0;
        var mock = new Mock<IInputManager>();
        var sut = new SceneManager(mock.Object, onSceneCreated: _ => fireCount++);
        sut.ScheduleScene(() => new TestScene(_ => { }));
        sut.InternalUpdate(TimeSpan.Zero);  // fires once for schedule
        sut.PushScene(() => new TestScene(_ => { }));
        sut.InternalUpdate(TimeSpan.Zero);  // fires once for push
        fireCount = 0; // reset

        sut.PopScene();
        sut.InternalUpdate(TimeSpan.Zero);

        fireCount.Should().Be(0);
    }

    [Fact]
    public void OnSceneCreated_IsInvokedBeforeInit_WhenSceneCreated()
    {
        var order = new List<string>();
        var mock = new Mock<IInputManager>();
        var sut = new SceneManager(mock.Object, onSceneCreated: _ => order.Add("created"));
        sut.ScheduleScene(() => new TestScene(_ => order.Add("init")));

        sut.InternalUpdate(TimeSpan.Zero);

        order.Should().Equal("created", "init");
    }

    // --------------------------------------------------------------
    #endregion
    #region onBeforeSceneCallbacks callback
    // --------------------------------------------------------------

    [Fact]
    public void OnBeforeSceneCallbacks_IsInvokedWithScene_BeforeItsRegistrations()
    {
        var order = new List<string>();
        var mock = new Mock<IInputManager>();
        var scene = new TestScene(setup => setup.RegisterUpdate(() => order.Add("callback"), fps: 10));
        var sut = new SceneManager(mock.Object, onBeforeSceneCallbacks: _ => order.Add("before"));
        sut.ScheduleScene(() => scene);
        sut.InternalUpdate(TimeSpan.Zero); // applies scene
        order.Clear();

        sut.InternalUpdate(TimeSpan.FromMilliseconds(100));

        order.Should().Equal("before", "callback");
    }

    [Fact]
    public void OnBeforeSceneCallbacks_IsInvokedForEachScene_InStackOrder()
    {
        var received = new List<IScene>();
        var mock = new Mock<IInputManager>();
        var sceneA = new TestScene(_ => { });
        var sceneB = new TestScene(_ => { });
        var sut = new SceneManager(mock.Object, onBeforeSceneCallbacks: s => received.Add(s));
        sut.ScheduleScene(() => sceneA);
        sut.InternalUpdate(TimeSpan.Zero);
        sut.PushScene(() => sceneB);
        sut.InternalUpdate(TimeSpan.Zero);
        received.Clear();

        sut.InternalUpdate(TimeSpan.Zero);

        received.Should().Equal(sceneA, sceneB);
    }

    [Fact]
    public void OnBeforeSceneCallbacks_IsNotInvoked_WhenStackIsEmpty()
    {
        var fireCount = 0;
        var mock = new Mock<IInputManager>();
        var sut = new SceneManager(mock.Object, onBeforeSceneCallbacks: _ => fireCount++);

        sut.InternalUpdate(TimeSpan.Zero);

        fireCount.Should().Be(0);
    }

    [Fact]
    public void OnBeforeSceneCallbacks_IsInvoked_EvenWhenSceneHasNoRegistrations()
    {
        var fireCount = 0;
        var mock = new Mock<IInputManager>();
        var scene = new TestScene(_ => { }); // no RegisterUpdate calls
        var sut = new SceneManager(mock.Object, onBeforeSceneCallbacks: _ => fireCount++);
        sut.ScheduleScene(() => scene);
        sut.InternalUpdate(TimeSpan.Zero); // applies scene
        fireCount = 0; // reset

        sut.InternalUpdate(TimeSpan.Zero);

        fireCount.Should().Be(1);
    }

    // --------------------------------------------------------------
    #endregion
    #region onSceneRemoved callback
    // --------------------------------------------------------------

    [Fact]
    public void OnSceneRemoved_IsInvoked_WhenScheduleReplacesScene()
    {
        var removed = new List<IScene>();
        var mock = new Mock<IInputManager>();
        var sut = new SceneManager(mock.Object, onSceneRemoved: s => removed.Add(s));
        var sceneA = new TestScene(_ => { });
        sut.ScheduleScene(() => sceneA);
        sut.InternalUpdate(TimeSpan.Zero);

        sut.ScheduleScene(() => new TestScene(_ => { }));
        sut.InternalUpdate(TimeSpan.Zero);

        removed.Should().Equal(sceneA);
    }

    [Fact]
    public void OnSceneRemoved_IsInvokedForEachScene_WhenScheduleClearsStack()
    {
        var removed = new List<IScene>();
        var mock = new Mock<IInputManager>();
        var sut = new SceneManager(mock.Object, onSceneRemoved: s => removed.Add(s));
        var sceneA = new TestScene(_ => { });
        var sceneB = new TestScene(_ => { });
        sut.ScheduleScene(() => sceneA);
        sut.InternalUpdate(TimeSpan.Zero);
        sut.PushScene(() => sceneB);
        sut.InternalUpdate(TimeSpan.Zero);

        sut.ScheduleScene(() => new TestScene(_ => { }));
        sut.InternalUpdate(TimeSpan.Zero);

        removed.Should().Equal(sceneA, sceneB);
    }

    [Fact]
    public void OnSceneRemoved_IsInvoked_WhenPopRemovesTopScene()
    {
        var removed = new List<IScene>();
        var mock = new Mock<IInputManager>();
        var sut = new SceneManager(mock.Object, onSceneRemoved: s => removed.Add(s));
        var sceneA = new TestScene(_ => { });
        var sceneB = new TestScene(_ => { });
        sut.ScheduleScene(() => sceneA);
        sut.InternalUpdate(TimeSpan.Zero);
        sut.PushScene(() => sceneB);
        sut.InternalUpdate(TimeSpan.Zero);

        sut.PopScene();
        sut.InternalUpdate(TimeSpan.Zero);

        removed.Should().Equal(sceneB);
    }

    // --------------------------------------------------------------
    #endregion
    #region Frame-rate-driven behavior
    // --------------------------------------------------------------------------

    [Fact]
    public void InternalUpdate_FiresAllRegistrations_EveryFrame()
    {
        var aCount = 0;
        var bCount = 0;
        var sut = BuildWithScene(setup =>
        {
            setup.RegisterUpdate(() => aCount++, fps: 10);
            setup.RegisterUpdate(() => bCount++, fps: 30);
        });

        sut.InternalUpdate(TimeSpan.FromMilliseconds(16)); // both fire once
        sut.InternalUpdate(TimeSpan.FromMilliseconds(16)); // both fire again

        aCount.Should().Be(2);
        bCount.Should().Be(2);
    }

    [Fact]
    public void InternalUpdate_ConsumesInputAfterPrimaryCallback()
    {
        // Every frame: the primary registration's callback reads Btnp, then
        // SceneManager calls ConsumePressedFlags so Btnp returns false subsequently.
        var providerMock = new Mock<IInputProvider>();
        providerMock.Setup(p => p.GetHeldButtons()).Returns(new bool[7]);
        providerMock.Setup(p => p.GetMouseState()).Returns(default(MouseState));

        var inputManager = new InputManager(providerMock.Object);

        bool btnpResult = false;
        var sut = new SceneManager(inputManager);
        sut.ScheduleScene(() => new TestScene(setup =>
            setup.RegisterUpdate(() =>
            {
                btnpResult = inputManager.Btnp(PicoButton.Left, 0);
            }, fps: 30)));
        sut.InternalUpdate(TimeSpan.Zero); // apply scene

        // Frame 1 — press Left
        var held = new bool[7];
        held[(int)PicoButton.Left] = true;
        providerMock.Setup(p => p.GetHeldButtons()).Returns(held);
        inputManager.Update(TimeSpan.FromMilliseconds(16));
        sut.InternalUpdate(TimeSpan.FromMilliseconds(16)); // callback fires

        btnpResult.Should().BeTrue("fresh press detected");
        // SceneManager consumed after primary callback
        inputManager.Btnp(PicoButton.Left, 0).Should().BeFalse("SceneManager consumed after primary callback");
    }

    // --------------------------------------------------------------------------
    #endregion
    // --------------------------------------------------------------
}
