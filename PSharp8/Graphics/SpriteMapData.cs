using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace PSharp8.Graphics;

internal class SpriteMapData
{
    private const int SpriteWidth = 8;
    private const int SpriteHeight = 8;
    private readonly Texture2D _originalSpritesheetTexture;
    private readonly Texture2D _originalMapTexture;
    private readonly int[] _mapData;
    private readonly int[] _originalFlags;
    private readonly int[] _flagData;

    internal int SpriteSheetWidth { get; }
    internal int SpriteSheetHeight { get; }
    internal int SpritesPerRow => SpriteSheetWidth / SpriteWidth;
    internal int SpriteCount { get; }
    internal int SpritesheetVersion { get; private set; }
    internal int MapWidth { get; }
    internal int MapHeight { get; }
    internal int MapVersion { get; private set; }
    internal Color[] SpritesheetData { get; }

    internal SpriteMapData(
        Texture2D spriteTexture,
        Texture2D mapTexture,
        string flagString)
    {
        if (spriteTexture.Width % SpriteWidth != 0 || spriteTexture.Height % SpriteHeight != 0)
            throw new ArgumentException(
                $"Sprite texture dimensions ({spriteTexture.Width}x{spriteTexture.Height}) must be multiples of {SpriteWidth}.",
                nameof(spriteTexture));

        if (mapTexture.Width % SpriteWidth != 0 || mapTexture.Height % SpriteHeight != 0)
            throw new ArgumentException(
                $"Map texture dimensions ({mapTexture.Width}x{mapTexture.Height}) must be multiples of {SpriteWidth}.",
                nameof(mapTexture));

        _originalSpritesheetTexture = spriteTexture ?? throw new ArgumentNullException(nameof(spriteTexture));
        SpriteSheetWidth = spriteTexture.Width;
        SpriteSheetHeight = spriteTexture.Height;
        SpriteCount = (SpriteSheetWidth / SpriteWidth) * (SpriteSheetHeight / SpriteHeight);
        _originalMapTexture = mapTexture ?? throw new ArgumentNullException(nameof(mapTexture));
        MapWidth = mapTexture.Width / SpriteWidth;
        MapHeight = mapTexture.Height / SpriteHeight;
        _originalFlags = flagString.Chunk(2)
            .Select(c => Convert.ToInt32(new string(c), 16))
            .Concat(Enumerable.Repeat(0, SpriteCount))
            .Take(SpriteCount)
            .ToArray();
        _flagData = (int[])_originalFlags.Clone();

        SpritesheetData = new Color[SpriteSheetWidth * SpriteSheetHeight];
        _mapData = new int[MapWidth * MapHeight];

        Reload();
    }

    internal void Reload()
    {
        _originalSpritesheetTexture.GetData(SpritesheetData);

        int mapTexWidth = _originalMapTexture.Width;
        Color[] mapPixels = new Color[_originalMapTexture.Width * _originalMapTexture.Height];
        _originalMapTexture.GetData(mapPixels);

        int spritesPerRow = SpriteSheetWidth / SpriteWidth;

        for (int cy = 0; cy < MapHeight; cy++)
        {
            for (int cx = 0; cx < MapWidth; cx++)
            {
                _mapData[cx + cy * MapWidth] = FindMatchingSpriteIndex(
                    mapPixels, mapTexWidth,
                    cx * SpriteWidth, cy * SpriteHeight,
                    spritesPerRow);
            }
        }

        Array.Copy(_originalFlags, _flagData, SpriteCount);
        SpritesheetVersion++;
        MapVersion++;
    }

    private int FindMatchingSpriteIndex(
        Color[] mapPixels, int mapTexWidth,
        int tileOriginX, int tileOriginY,
        int spritesPerRow)
    {
        for (int si = 0; si < SpriteCount; si++)
        {
            int spriteOriginX = (si % spritesPerRow) * SpriteWidth;
            int spriteOriginY = (si / spritesPerRow) * SpriteHeight;

            bool match = true;
            for (int py = 0; py < SpriteHeight && match; py++)
            {
                for (int px = 0; px < SpriteWidth && match; px++)
                {
                    Color mapColor    = mapPixels[(tileOriginX + px) + (tileOriginY + py) * mapTexWidth];
                    Color spriteColor = SpritesheetData[(spriteOriginX + px) + (spriteOriginY + py) * SpriteSheetWidth];
                    if (mapColor != spriteColor)
                    {
                        match = false;
                        break;
                    }
                }
                if (!match) break;
            }

            if (match) return si;
        }

        return 0;
    }

    internal Color GetSpritePixel(int x, int y)
    {
        if (x < 0 || x >= SpriteSheetWidth || y < 0 || y >= SpriteSheetHeight)
            return Color.Black;

        return SpritesheetData[x + y * SpriteSheetWidth];
    }

    internal void SetSpritePixel(int x, int y, Color color)
    {
        if (x < 0 || x >= SpriteSheetWidth || y < 0 || y >= SpriteSheetHeight)
            return;

        SpritesheetData[x + y * SpriteSheetWidth] = color;
        SpritesheetVersion++;
    }

    internal int GetFlag(int n)
    {
        if (n < 0 || n >= SpriteCount) return 0;
        return _flagData[n];
    }

    internal bool GetFlag(int n, int bit)
    {
        if (n < 0 || n >= SpriteCount) return false;
        if (bit is < 0 or > 7) return false;
        return (_flagData[n] >> bit & 1) == 1;
    }

    internal void SetFlag(int n, int value)
    {
        if (n < 0 || n >= SpriteCount) return;
        _flagData[n] = value & 0xFF;
    }

    internal void SetFlag(int n, int bit, bool v)
    {
        if (n < 0 || n >= SpriteCount) return;
        if (bit is < 0 or > 7) return;
        if (v)
            _flagData[n] |= 1 << bit;
        else
            _flagData[n] &= ~(1 << bit);
    }

    internal int GetMapTile(int x, int y)
    {
        if (x < 0 || x >= MapWidth || y < 0 || y >= MapHeight)
            return 0;

        return _mapData[x + y * MapWidth];
    }

    internal void SetMapTile(int x, int y, int spriteNumber)
    {
        if (x < 0 || x >= MapWidth || y < 0 || y >= MapHeight)
            return;

        if (spriteNumber < 0 || spriteNumber >= SpriteCount)
            return;

        _mapData[x + y * MapWidth] = spriteNumber;
        MapVersion++;
    }

    internal void MapToSpritesheet1D(
        int cellX = 0,
        int cellY = 32,
        int destX = 0,
        int destY = 64,
        int length = 8192,
        int @base = 16)
    {
        if (length <= 0 || @base <= 0)
            return;

        int mapStartIndex = cellX + (cellY * MapWidth);
        int spriteStartIndex = destX + (destY * SpriteSheetWidth);
        int pixelsWritten = 0;

        for (int pixelOffset = 0; pixelOffset < length; pixelOffset++)
        {
            int mapIndex = mapStartIndex + (pixelOffset / 2);
            int spriteIndex = spriteStartIndex + pixelOffset;

            if (mapIndex < 0 || mapIndex >= _mapData.Length)
                break;

            if (spriteIndex < 0 || spriteIndex >= SpritesheetData.Length)
                break;

            int tile = _mapData[mapIndex];
            int splitValue = (pixelOffset % 2 == 0) ? (tile % @base) : (tile / @base);
            Color color = Pico8.BasePalette.ElementAt(splitValue % @base).Key;
            SpritesheetData[spriteIndex] = color;
            pixelsWritten++;
        }

        if (pixelsWritten > 0)
            SpritesheetVersion++;
    }

    internal void MapToSpritesheet2D(
        int cellX = 0,
        int cellY = 32,
        int cellW = 128,
        int cellH = 32,
        int destX = 0,
        int destY = 64,
        int destW = 128,
        int destH = 64,
        int @base = 16)
    {
        if (cellW <= 0 || cellH <= 0 || destW <= 0 || destH <= 0 || @base <= 0)
            return;

        int sourcePixels = cellW * cellH * 2;
        int destinationPixels = destW * destH;
        int copyPixels = Math.Min(sourcePixels, destinationPixels);
        int pixelsWritten = 0;

        for (int i = 0; i < copyPixels; i++)
        {
            int sourceCellOffset = i / 2;
            int sourceCellX = cellX + (sourceCellOffset % cellW);
            int sourceCellY = cellY + (sourceCellOffset / cellW);

            if (sourceCellX < 0 || sourceCellX >= MapWidth || sourceCellY < 0 || sourceCellY >= MapHeight)
                break;

            int destinationX = destX + (i % destW);
            int destinationY = destY + (i / destW);

            if (destinationX < 0 || destinationX >= SpriteSheetWidth || destinationY < 0 || destinationY >= SpriteSheetHeight)
                break;

            int tile = _mapData[sourceCellX + (sourceCellY * MapWidth)];
            int splitValue = (i % 2 == 0) ? (tile % @base) : (tile / @base);
            Color color = Pico8.BasePalette.ElementAt(splitValue % @base).Key;
            SpritesheetData[destinationX + (destinationY * SpriteSheetWidth)] = color;
            pixelsWritten++;
        }

        if (pixelsWritten > 0)
            SpritesheetVersion++;
    }

    internal Rectangle GetSpriteSourceRect(int spriteIndex, int widthSprites = 1, int heightSprites = 1)
    {
        int spritesPerRow = SpriteSheetWidth / SpriteWidth;
        return new Rectangle(
            (spriteIndex % spritesPerRow) * SpriteWidth,
            (spriteIndex / spritesPerRow) * SpriteHeight,
            widthSprites * SpriteWidth,
            heightSprites * SpriteHeight);
    }
}
