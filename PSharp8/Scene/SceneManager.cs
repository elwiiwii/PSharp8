namespace PSharp8.Scene;

internal class SceneManager
{
    private readonly IInputManager _inputManager;
    private readonly Action<IScene>? _onSceneCreated;
    private readonly Action<IScene>? _onBeforeSceneCallbacks;
    private readonly Action<IScene>? _onSceneRemoved;
    private readonly SceneSetup _setup = new();
    private Func<IScene>? _pendingScene;
    private IScene? _current;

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
            initialScene.Init(_setup);
            _current = initialScene;
        }
    }

    internal void ScheduleScene(Func<IScene> factory)
    {
        _pendingScene = factory;
    }

    internal void InternalUpdate(TimeSpan elapsed)
    {
        if (_pendingScene is not null)
        {
            var factory = _pendingScene;
            _pendingScene = null;

            if (_current is not null)
                _onSceneRemoved?.Invoke(_current);

            var scene = factory();
            _onSceneCreated?.Invoke(scene);
            scene.Init(_setup);
            _current = scene;

            _inputManager.ResetInputStates();
        }

        if (_current is null) return;

        _onBeforeSceneCallbacks?.Invoke(_current);
        _current.Update();

        // A single press generates at most one Btnp() hit per game frame.
        _inputManager.ConsumePressedFlags();
    }

    internal void InternalDraw(TimeSpan elapsed)
    {
        _current?.Draw();
    }

    internal (int Width, int Height) Resolution => _setup.Resolution;

    private sealed class SceneSetup : ISceneSetup
    {
        public (int Width, int Height) Resolution { get; set; } = (128, 128);
    }
}