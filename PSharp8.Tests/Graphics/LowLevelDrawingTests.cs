using FluentAssertions;
using PSharp8.Tests.Infrastructure;
using Xunit;

namespace PSharp8.Tests.Graphics;

[Collection("Fna")]
public class LowLevelDrawingTests(FnaFixture fixture) : GraphicsTestBase(fixture)
{
    // -------------------------------------------------------------------------
    #region DrawScaledPixel
    // -------------------------------------------------------------------------

    [Fact]
    public void DrawScaledPixel_PaintsExpectedColor_AtTargetCoordinate()
    {
        var pixels = RenderToTarget(20, 20, Black, gm =>
            gm.DrawScaledPixel(5, 7, Red));

        // pixel at (5, 7) → index = 7 * 20 + 5
        pixels[7 * 20 + 5].Should().Be(Red);
    }

    [Fact]
    public void DrawScaledPixel_FillsRectangle_WhenScaleXAndScaleYAreGreaterThanOne()
    {
        // Draw a 3 wide × 2 tall block at (4, 4) — covers x∈[4,6], y∈[4,5]
        var pixels = RenderToTarget(20, 20, Black, gm =>
            gm.DrawScaledPixel(4, 4, Red, scaleX: 3, scaleY: 2));

        pixels[4 * 20 + 4].Should().Be(Red);   // top-left corner
        pixels[4 * 20 + 5].Should().Be(Red);   // top-middle
        pixels[4 * 20 + 6].Should().Be(Red);   // top-right corner
        pixels[5 * 20 + 4].Should().Be(Red);   // bottom-left corner
        pixels[5 * 20 + 6].Should().Be(Red);   // bottom-right corner
        pixels[3 * 20 + 4].Should().Be(Black); // one row above — not painted
        pixels[6 * 20 + 4].Should().Be(Black); // one row below — not painted
        pixels[4 * 20 + 7].Should().Be(Black); // one column right — not painted
    }

    [Fact]
    public void DrawScaledPixel_DrawsNothingVisible_WhenScaleXIsZero()
    {
        // Float path: Math.Max(0.001f, 0f) → 0.001px wide — no pixel center falls
        // inside the rectangle, so nothing is painted.
        // Old Rectangle path: Math.Max(1,(int)0) = 1 → would have painted (5,5).
        var pixels = RenderToTarget(20, 20, Black, gm =>
            gm.DrawScaledPixel(5, 5, Red, scaleX: 0, scaleY: 1));

        pixels[5 * 20 + 5].Should().Be(Black); // nothing painted
        pixels[5 * 20 + 6].Should().Be(Black); // column to the right — also not painted
    }

    [Fact]
    public void DrawScaledPixel_DrawsNothingVisible_WhenScaleYIsZero()
    {
        // Float path: Math.Max(0.001f, 0f) → 0.001px tall — no pixel center falls
        // inside the rectangle, so nothing is painted.
        // Old Rectangle path: Math.Max(1,(int)0) = 1 → would have painted (5,5).
        var pixels = RenderToTarget(20, 20, Black, gm =>
            gm.DrawScaledPixel(5, 5, Red, scaleX: 1, scaleY: 0));

        pixels[5 * 20 + 5].Should().Be(Black); // nothing painted
        pixels[6 * 20 + 5].Should().Be(Black); // row below — also not painted
    }

    // --- Viewport scaling (handled by GameOrchestrator, not GraphicsManager) ---

    [Fact]
    public void DrawScaledPixel_DrawsAtNativeCoords_WhenViewportLargerThanCellGrid()
    {
        // GraphicsManager no longer applies viewport-to-cell scaling.
        // Cell (5,5) maps to pixel (5,5) regardless of viewport size vs cell resolution.
        var pixels = RenderToTarget(400, 400, Black,
            gm => gm.DrawScaledPixel(5, 5, Red),
            cellResolution: (100, 100));

        pixels[5 * 400 + 5].Should().Be(Red);    // native coordinate (5,5)
        pixels[20 * 400 + 20].Should().Be(Black); // scale-4 position — not painted
    }

    [Fact]
    public void DrawScaledPixel_BlockUsesNativeScaleParams_RegardlessOfCellResolution()
    {
        // scaleX=3, scaleY=2 always expands to a 3×2 native pixel block.
        // Viewport-to-cell scaling is not multiplied in.
        var pixels = RenderToTarget(400, 400, Black,
            gm => gm.DrawScaledPixel(0, 0, Red, scaleX: 3, scaleY: 2),
            cellResolution: (100, 100));

        pixels[0 * 400 + 0].Should().Be(Red);    // top-left
        pixels[0 * 400 + 2].Should().Be(Red);    // top-right of 3-wide block
        pixels[1 * 400 + 0].Should().Be(Red);    // bottom-left of 2-tall block
        pixels[0 * 400 + 3].Should().Be(Black);  // one pixel past 3-wide block
        pixels[2 * 400 + 0].Should().Be(Black);  // one row past 2-tall block
    }

    // -------------------------------------------------------------------------
    #endregion

    // -------------------------------------------------------------------------
    #region DrawScaledPixel — sub-pixel and fractional scale
    // -------------------------------------------------------------------------

    [Fact]
    public void DrawScaledPixel_FloorsPosition_WhenXIsPointFive()
    {
        // Float path: Vector2(0.5, 0) with scale=1 → rectangle [0.5, 1.5) × [0, 1).
        // Pixel (0,0) center at (0.5, 0.5): left boundary inclusive → painted.
        // Pixel (1,0) center at (1.5, 0.5): outside right boundary → not painted.
        // GPU uses floor-based rasterization, same visible result as old (int)0.5 = 0.
        var pixels = RenderToTarget(20, 20, Black, gm =>
            gm.DrawScaledPixel(0.5, 0, Red, scaleX: 1, scaleY: 1));

        pixels[0 * 20 + 0].Should().Be(Red);   // pixel (0,0) — painted
        pixels[0 * 20 + 1].Should().Be(Black); // pixel (1,0) — not painted
    }

    [Fact]
    public void DrawScaledPixel_PaintsHalfWidthBlock_WhenScaleXIsPointFive()
    {
        // NEW behaviour (Vector2 path): scaleX=0.5 draws a half-pixel-wide
        // rectangle — with PointClamp pixel (0,0) should not be fully red.
        // CURRENT behaviour (Rectangle path): Math.Max(1,(int)0.5)=1 → full Red
        // at (0,0).
        var pixels = RenderToTarget(20, 20, Black, gm =>
            gm.DrawScaledPixel(0, 0, Red, scaleX: 0.5, scaleY: 1));

        pixels[0 * 20 + 0].R.Should().BeLessThan(Red.R); // (0,0) not fully red
    }

    [Fact]
    public void DrawScaledPixel_FloorsPosition_WhenXIsOnePointFive()
    {
        // Float path: Vector2(1.5, 0) with scale=1 → rectangle [1.5, 2.5) × [0, 1).
        // Pixel (1,0) center at (1.5, 0.5): left boundary inclusive → painted.
        // Pixel (2,0) center at (2.5, 0.5): outside right boundary → not painted.
        // GPU uses floor-based rasterization, same visible result as old (int)1.5 = 1.
        var pixels = RenderToTarget(20, 20, Black, gm =>
            gm.DrawScaledPixel(1.5, 0, Red, scaleX: 1, scaleY: 1));

        pixels[0 * 20 + 1].Should().Be(Red);   // pixel (1,0) — painted
        pixels[0 * 20 + 2].Should().Be(Black); // pixel (2,0) — not painted
    }

    // -------------------------------------------------------------------------
    #endregion
}