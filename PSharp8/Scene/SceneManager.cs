namespace PSharp8.Scene;

internal class SceneManager
{
    /// <summary>
    /// Maximum number of fixed-timestep iterations per <c>InternalUpdate</c>
    /// call. Prevents the "spiral of death" where a long frame hitch causes
    /// the accumulator to fire dozens of catch-up steps, tanking performance
    /// and making input unresponsive. If the limit is exceeded, the remaining
    /// accumulator time is discarded and the scene resumes fresh on the next
    /// frame.
    /// </summary>
    private const int MaxStepsPerFrame = 5;

    private readonly IInputManager _inputManager;
    private readonly Action<IScene>? _onSceneCreated;
    private readonly Action<IScene>? _onBeforeSceneCallbacks;
    private readonly Action<IScene>? _onSceneRemoved;
    private Func<IScene>? _pendingSchedule;
    private Func<IScene>? _pendingPush;
    private bool _pendingPop;
    private readonly List<(IScene Scene, SceneSetup Setup)> _stack = [];

    internal SceneManager(
        IInputManager inputManager,
        IScene? initialScene = null,
        Action<IScene>? onSceneCreated = null,
        Action<IScene>? onBeforeSceneCallbacks = null,
        Action<IScene>? onSceneRemoved = null)
    {
        _inputManager = inputManager ?? throw new ArgumentNullException(nameof(inputManager));
        _onSceneCreated = onSceneCreated;
        _onBeforeSceneCallbacks = onBeforeSceneCallbacks;
        _onSceneRemoved = onSceneRemoved;

        if (initialScene is not null)
        {
            var setup = new SceneSetup();
            initialScene.Init(setup);
            setup.ApplyPendingResolution();
            _stack.Add((initialScene, setup));
        }
    }

    internal void ScheduleScene(Func<IScene> factory)
    {
        _pendingSchedule = factory;
        _pendingPush = null;
        _pendingPop = false;
    }

    internal void PushScene(Func<IScene> factory)
    {
        _pendingPush = factory;
    }

    internal void PopScene()
    {
        _pendingPop = true;
    }

    internal void InternalUpdate(TimeSpan elapsed)
    {
        bool sceneChanged = false;

        if (_pendingSchedule is not null)
        {
            var factory = _pendingSchedule;
            _pendingSchedule = null;
            foreach (var entry in _stack)
                _onSceneRemoved?.Invoke(entry.Scene);
            _stack.Clear();
            _stack.Add(CreateAndInitScene(factory));
            sceneChanged = true;
        }
        else if (_pendingPush is not null)
        {
            var factory = _pendingPush;
            _pendingPush = null;
            _stack.Add(CreateAndInitScene(factory));
            sceneChanged = true;
        }
        else if (_pendingPop)
        {
            _pendingPop = false;
            if (_stack.Count > 0)
            {
                _onSceneRemoved?.Invoke(_stack[^1].Scene);
                _stack.RemoveAt(_stack.Count - 1);
                sceneChanged = true;
            }
            if (_stack.Count > 0)
                _stack[^1].Setup.ResetAccumulators();
        }

        if (sceneChanged)
            _inputManager.ResetInputStates();

        if (_stack.Count == 0) return;

        foreach (var entry in _stack)
            entry.Setup.ApplyPendingResolution();

        for (int i = 0; i < _stack.Count; i++)
        {
            _onBeforeSceneCallbacks?.Invoke(_stack[i].Scene);
            bool isTop = i == _stack.Count - 1;
            SceneSetup setup = _stack[i].Setup;
            foreach (var reg in setup.UpdateRegistrations)
            {
                if (!reg.Enabled) continue;
                if (!isTop && reg.PauseBehavior == PauseBehavior.Pause) continue;
                reg.Accumulator += elapsed;
                TimeSpan interval = TimeSpan.FromSeconds(1.0 / reg.Fps);
                int steps = 0;
                while (reg.Accumulator >= interval && steps < MaxStepsPerFrame)
                {
                    reg.Accumulator -= interval;
                    steps++;
                    if (!isTop && reg.PauseBehavior == PauseBehavior.ContinueWithoutInputs)
                    {
                        _inputManager.InputBlocked = true;
                        reg.Callback();
                        _inputManager.InputBlocked = false;
                    }
                    else
                    {
                        reg.Callback();
                    }

                    // Consume input state after the primary registration's
                    // callback on the top scene. This ensures a single press
                    // generates at most one Btnp() hit per fixed-timestep step.
                    if (isTop && reg.ReceivesInput)
                        _inputManager.ConsumePressedFlags();
                }

                // Spiral-of-death guard: discard remainder when max steps hit
                if (steps >= MaxStepsPerFrame)
                    reg.Accumulator = TimeSpan.Zero;
            }
        }
    }

    internal void InternalDraw(TimeSpan elapsed)
    {
        if (_stack.Count == 0) return;

        for (int i = 0; i < _stack.Count; i++)
        {
            bool isTop = i == _stack.Count - 1;
            var setup = _stack[i].Setup;
            foreach (var reg in setup.DrawRegistrations)
            {
                if (!reg.Enabled) continue;
                if (!isTop && reg.PauseBehavior == PauseBehavior.Pause) continue;
                reg.Accumulator += elapsed;
                var interval = TimeSpan.FromSeconds(1.0 / reg.Fps);
                int steps = 0;
                while (reg.Accumulator >= interval && steps < MaxStepsPerFrame)
                {
                    reg.Accumulator -= interval;
                    steps++;
                    reg.Callback();
                }

                // Spiral-of-death guard: discard remainder when max steps hit
                if (steps >= MaxStepsPerFrame)
                    reg.Accumulator = TimeSpan.Zero;
            }
        }
    }

    private (IScene Scene, SceneSetup Setup) CreateAndInitScene(Func<IScene> factory)
    {
        var setup = new SceneSetup();
        var scene = factory();
        _onSceneCreated?.Invoke(scene);
        scene.Init(setup);
        setup.ApplyPendingResolution();
        return (scene, setup);
    }

    internal (int Width, int Height) TopResolution
        => _stack.Count > 0 ? _stack[^1].Setup.ActiveResolution : (128, 128);
}