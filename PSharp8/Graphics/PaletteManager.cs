using Color = Microsoft.Xna.Framework.Color;

namespace PSharp8.Graphics;

internal class PaletteManager
{
    private Dictionary<Color, Color> _paletteMap;
    private int _paletteVersion;

    internal PaletteManager()
    {
        ResetPalette();
    }

    internal Dictionary<Color, Color> PaletteMap => _paletteMap;
    internal int PaletteVersion => _paletteVersion;

    internal Color GetMappedColor(Color color, bool ignoreTransparency = false)
    {
        if (_paletteMap.TryGetValue(color, out var mapped))
        {
            if (ignoreTransparency)
                mapped.A = 255;
            return mapped;
        }
        if (ignoreTransparency)
            color.A = 255;
        return color;
    }

    internal void SetPalette(Color key, Color value)
    {
        _paletteMap[key] = value;
        _paletteVersion++;
    }

    internal void SetTransparency(Color key, int opacity)
    {
        if (!_paletteMap.TryGetValue(key, out var existing))
            existing = key;

        existing.A = (byte)Math.Clamp(opacity, 0, 255);
        _paletteMap[key] = existing;
        _paletteVersion++;
    }

    internal void SetAllPalette(Color value)
    {
        foreach (var key in _paletteMap.Keys.ToList())
            _paletteMap[key] = value;
        _paletteVersion++;
    }

    internal void SetAllTransparency(int opacity)
    {
        byte a = (byte)Math.Clamp(opacity, 0, 255);
        foreach (Color key in _paletteMap.Keys.ToList())
        {
            Color c = _paletteMap[key];
            c.A = a;
            _paletteMap[key] = c;
        }
        _paletteVersion++;
    }

    [System.Diagnostics.CodeAnalysis.MemberNotNull(nameof(_paletteMap))]
    internal void ResetPalette()
    {
        _paletteMap = new(Pico8.BasePalette);
        _paletteVersion++;
    }

    internal void ResetTransparency()
    {
        _paletteMap[Color.Black] = new(0x00, 0x00, 0x00, 0);

        for (int i = 1; i < _paletteMap.Count; i++)
        {
            Color key = _paletteMap.ElementAt(i).Key;
            Color value = _paletteMap[key];
            value.A = 255;
            _paletteMap[key] = value;
        }
        _paletteVersion++;
    }
}
