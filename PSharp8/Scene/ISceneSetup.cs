namespace PSharp8.Scene;

public interface ISceneSetup
{
    (int Width, int Height) Resolution { get; set; }
}
