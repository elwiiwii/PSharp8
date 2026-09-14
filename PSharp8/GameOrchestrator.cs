using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace PSharp8;

public class GameOrchestrator : IDisposable
{
    private record SceneAssets(
        SpriteMapData Data,
        SpriteTextureManager TextureManager,
        Texture2D SpriteTexture,
        Texture2D MapTexture,
        Dictionary<string, SoundEffect> Sfx);

    private SpriteMapData? _currentSmData;
    private readonly GraphicsDevice _graphicsDevice;
    private readonly MemoryManager? _memoryManager; // TODO
    private readonly PaletteManager _paletteManager;
    private readonly Texture2D _pixel;
    private readonly IInputProvider _provider;
    private RenderTarget2D _renderTarget;
    private readonly Dictionary<IScene, SceneAssets> _sceneAssets = new();
    private readonly string _sfxDirectory;
    private readonly SpriteBatch _spriteBatch;
    private readonly TextureCache _textureCache;
    private readonly string _texturesDirectory;

    public GameOrchestrator(
        string musicDirectory,
        string sfxDirectory,
        string texturesDirectory,
        IScene defaultScene,
        GraphicsDevice graphicsDevice,
        GraphicsDeviceManager graphicsDeviceManager,
        GameWindow window,
        IInputProvider? inputProvider = null,
        BtnpConfig? btnpConfig = null,
        IInputManager? inputManager = null)
    {
        AudioManager = new AudioManager(
            musicDirectory ?? throw new ArgumentNullException(nameof(musicDirectory)));
        _sfxDirectory = sfxDirectory ?? throw new ArgumentNullException(nameof(sfxDirectory));
        _texturesDirectory = texturesDirectory ?? throw new ArgumentNullException(nameof(texturesDirectory));
        _provider = inputProvider ?? new NullInputProvider();
        InputManager = inputManager ?? new InputManager(_provider, btnpConfig);

        ArgumentNullException.ThrowIfNull(defaultScene);
        ArgumentNullException.ThrowIfNull(graphicsDevice);
        ArgumentNullException.ThrowIfNull(graphicsDeviceManager);
        ArgumentNullException.ThrowIfNull(window);

        _graphicsDevice = graphicsDevice;
        _spriteBatch = new SpriteBatch(graphicsDevice);
        _paletteManager = new PaletteManager();
        _textureCache = new TextureCache(graphicsDevice, texturesDirectory);

        var pixel = new Texture2D(graphicsDevice, 1, 1);
        pixel.SetData([Color.White]);
        _pixel = pixel;

        SpriteTextureManager stm = LoadSceneAssets(defaultScene);
        _currentSmData = _sceneAssets[defaultScene].Data;

        GraphicsManager = new GraphicsManager(
            _spriteBatch,
            () => (128, 128),
            graphicsDeviceManager,
            graphicsDevice,
            _paletteManager,
            pixel,
            stm,
            _textureCache,
            window);

        SceneManager = new SceneManager(
            InputManager,
            initialScene: defaultScene,
            onSceneCreated: s => LoadSceneAssets(s),
            onBeforeSceneCallbacks: s =>
            {
                if (_sceneAssets.TryGetValue(s, out var assets))
                {
                    GraphicsManager.SetSpriteTextureManager(assets.TextureManager);
                    AudioManager.SetSfxDictionary(assets.Sfx);
                    _currentSmData = assets.Data;
                }
            },
            onSceneRemoved: RemoveSceneAssets);

        var (rtW, rtH) = SceneManager.Resolution;
        _renderTarget = CreateGameRenderTarget(rtW, rtH);

        MathManager = new MathManager();
        _memoryManager = null; // TODO

        Initialize();
    }

    internal AudioManager AudioManager { get; }
    internal GraphicsManager GraphicsManager { get; }
    internal IInputManager InputManager { get; }
    internal MathManager MathManager { get; }
    internal MemoryManager MemoryManager => _memoryManager!;
    internal SceneManager SceneManager { get; }
    internal SpriteMapData SmManager => _currentSmData!;

    private void Initialize()
    {
        Pico8.Initialize(this);
    }

    private SpriteTextureManager LoadSceneAssets(IScene scene)
    {
        Texture2D spriteTexture;
        Texture2D mapTexture;

        if (scene.SpritesPath is not null)
        {
            string spritesFullPath = Path.Combine(_texturesDirectory, scene.SpritesPath + ".png");
            using var spriteStream = File.OpenRead(spritesFullPath);
            spriteTexture = Texture2D.FromStream(_graphicsDevice, spriteStream);
        }
        else
        {
            spriteTexture = new Texture2D(_graphicsDevice, 128, 128);
        }

        if (scene.MapPath is not null)
        {
            string mapFullPath = Path.Combine(_texturesDirectory, scene.MapPath + ".png");
            using var mapStream = File.OpenRead(mapFullPath);
            mapTexture = Texture2D.FromStream(_graphicsDevice, mapStream);
        }
        else
        {
            mapTexture = new Texture2D(_graphicsDevice, 128 * 8, 64 * 8);
        }

        string flagString = scene.FlagData is not null ? File.ReadAllText(scene.FlagData) : "";

        var smData = new SpriteMapData(spriteTexture, mapTexture, flagString);
        var lru = new LruCache<SpriteSnapshot, Texture2D>();
        var stm = new SpriteTextureManager(_graphicsDevice, _paletteManager, smData, lru);

        var sfx = new Dictionary<string, SoundEffect>();
        if (Directory.Exists(_sfxDirectory))
        {
            foreach (var sfxPack in scene.Sfx)
            {
                foreach (var wavPath in Directory.EnumerateFiles(_sfxDirectory, "*.wav"))
                {
                    string filename = Path.GetFileNameWithoutExtension(wavPath);
                    if (filename.StartsWith(sfxPack.Prefix, StringComparison.OrdinalIgnoreCase))
                    {
                        using var stream = File.OpenRead(wavPath);
                        sfx[filename] = SoundEffect.FromStream(stream);
                    }
                }
            }
        }

        _sceneAssets[scene] = new SceneAssets(smData, stm, spriteTexture, mapTexture, sfx);
        return stm;
    }

    private void RemoveSceneAssets(IScene scene)
    {
        if (_sceneAssets.TryGetValue(scene, out var assets))
        {
            AudioManager.StopAllSfx();

            assets.TextureManager.Dispose();
            assets.SpriteTexture.Dispose();
            assets.MapTexture.Dispose();
            foreach (var sfx in assets.Sfx.Values)
                sfx.Dispose();
            _sceneAssets.Remove(scene);
        }
    }

    public void UpdateInput(TimeSpan elapsed)
        => InputManager.Update(elapsed);

    /// <inheritdoc cref="UpdateInput(TimeSpan)"/>
    [Obsolete(
        "Pass events via IInputProvider instead. " +
        "Use UpdateInput(TimeSpan elapsed) with a PollingInputProvider or custom IInputProvider. " +
        "If reactivating this overload, ensure base.Update() is called before UpdateInput() — " +
        "see EventInputManager remarks for details.")]
    public void UpdateInput(TimeSpan elapsed, IReadOnlyList<InputEvent> events)
    {
        // Delegate to the polling overload; event list is intentionally ignored.
        // Reactivate EventInputManager to restore full event-path behaviour.
        InputManager.Update(elapsed);
    }

    public void Update(TimeSpan elapsed)
    {
        SceneManager.InternalUpdate(elapsed);
        AudioManager.Update(elapsed);
    }

    /// <summary>Start a draw frame (idempotent: no-op if already in a frame).</summary>
    public void BeginFrame()
    {
        if (IsDrawing) return;
        IsDrawing = true;
        _spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend,
            SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone);
    }

    /// <summary>End the current draw frame (no-op if not in a frame).</summary>
    public void EndFrame()
    {
        if (!IsDrawing) return;
        IsDrawing = false;
        _spriteBatch.End();
    }

    /// <summary>True while a draw frame is active (between BeginFrame and EndFrame).</summary>
    public bool IsDrawing { get; private set; }

    public void Draw(TimeSpan elapsed)
    {
        var (resW, resH) = SceneManager.Resolution;
        if (_renderTarget.Width != resW || _renderTarget.Height != resH)
        {
            _renderTarget.Dispose();
            _renderTarget = CreateGameRenderTarget(resW, resH);
        }

        _graphicsDevice.SetRenderTarget(_renderTarget);
        BeginFrame();
        SceneManager.InternalDraw(elapsed);
        EndFrame();
        _graphicsDevice.SetRenderTarget(null);

        PresentGameToScreen();

        _textureCache.Tick();
        foreach (var assets in _sceneAssets.Values)
            assets.TextureManager.Tick();
    }

    private RenderTarget2D CreateGameRenderTarget(int w, int h)
        => new(_graphicsDevice, w, h, false,
            SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);

    private void PresentGameToScreen()
    {
        var pp = _graphicsDevice.PresentationParameters;
        int windowW = pp.BackBufferWidth;
        int windowH = pp.BackBufferHeight;
        int rtW = _renderTarget.Width;
        int rtH = _renderTarget.Height;

        int scale = Math.Max(1, Math.Min(windowW / rtW, windowH / rtH));
        int scaledW = rtW * scale;
        int scaledH = rtH * scale;
        int offsetX = (windowW - scaledW) / 2;
        int offsetY = (windowH - scaledH) / 2;

        var mgr = (InputManager)InputManager;
        mgr.SetPresentationTransform(scale, offsetX, offsetY);

        _graphicsDevice.Clear(Color.Black);
        _spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Opaque,
            SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone);
        _spriteBatch.Draw(_renderTarget,
            new Rectangle(offsetX, offsetY, scaledW, scaledH),
            Color.White);
        _spriteBatch.End();
    }

    public void ApplyInputSettings(InputBindings bindings, BtnpConfig? btnpConfig = null)
    {
        ArgumentNullException.ThrowIfNull(bindings);
        _provider.SetBindings(bindings);
        if (btnpConfig is not null && InputManager is InputManager realManager)
            realManager.UpdateConfig(btnpConfig);
    }

    public void ApplyAudioSettings(int musicVolume, int sfxVolume)
    {
        if (musicVolume < 0 || musicVolume > 100)
            throw new ArgumentOutOfRangeException(nameof(musicVolume), musicVolume, "Must be 0–100.");
        if (sfxVolume < 0 || sfxVolume > 100)
            throw new ArgumentOutOfRangeException(nameof(sfxVolume), sfxVolume, "Must be 0–100.");

        AudioManager.SetMusicVolume(musicVolume / 100f);
        AudioManager.SetSfxVolume(sfxVolume / 100f);
    }

    public void LoadSoundtracks(IReadOnlyList<Soundtrack> soundtracks, string activeSoundtrack)
    {
        ArgumentNullException.ThrowIfNull(soundtracks);
        ArgumentNullException.ThrowIfNull(activeSoundtrack);

        AudioManager.SetSoundtracks(soundtracks.ToList());
        AudioManager.SetActiveSoundtrack(activeSoundtrack);
    }

    public void LoadSfxPacks(IReadOnlyList<SfxPack> sfxPacks, string activePack)
    {
        ArgumentNullException.ThrowIfNull(sfxPacks);
        ArgumentNullException.ThrowIfNull(activePack);
        AudioManager.SetSfxPacks(sfxPacks.ToList());
        AudioManager.SetActiveSfxPack(activePack);
    }

    public void Dispose()
    {
        AudioManager.Dispose();

        foreach (var scene in _sceneAssets.Keys.ToList())
            RemoveSceneAssets(scene);
        _pixel.Dispose();
        _spriteBatch.Dispose();
        _textureCache.Dispose();
        _renderTarget.Dispose();
    }

    /// <summary>
    /// Default <see cref="IInputProvider"/> used when the caller does not supply one.
    /// Reports all buttons as not held and ignores binding changes.
    /// Returns default mouse state.
    /// </summary>
    private sealed class NullInputProvider : IInputProvider
    {
        public bool[] GetHeldButtons() => new bool[7];
        public void SetBindings(InputBindings bindings) { }
        public MouseState GetMouseState() => default;
    }
}

