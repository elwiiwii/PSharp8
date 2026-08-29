namespace PSharp8.Scene;

public interface IScene
{
    string? Name { get; }
    void Init(ISceneSetup setup);
    void Update();
    void Draw();
    string? SpritesPath { get; }
    string? MapPath { get; }
    string? FlagData { get; }
    IReadOnlyList<Soundtrack> Music { get; }
    IReadOnlyList<SfxPack> Sfx { get; }
}

