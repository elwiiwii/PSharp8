namespace PSharp8.Audio;

public class SfxPack(string name, string prefix)
{
    internal string Name { get; } = name ?? throw new ArgumentNullException(nameof(name));
    internal string Prefix { get; } = prefix ?? throw new ArgumentNullException(nameof(prefix));
}
