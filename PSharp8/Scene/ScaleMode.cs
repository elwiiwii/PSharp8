namespace PSharp8.Scene;

/// <summary>
/// Controls how the game render target is scaled and presented to the window.
/// </summary>
public enum ScaleMode
{
    /// <summary>
    /// Scales by the largest integer factor that fits inside the window.
    /// Uses PointClamp sampling — crisp, pixel-perfect appearance.
    /// This is the default and matches legacy behaviour.
    /// </summary>
    IntegerMultiple,

    /// <summary>
    /// Scales by the largest fractional factor that fits inside the window
    /// without cropping. Uses LinearClamp sampling for a smooth result.
    /// </summary>
    ClosestFit,

    /// <summary>
    /// Stretches the render target to fill the entire window, ignoring aspect ratio.
    /// Uses LinearClamp sampling.
    /// </summary>
    Stretch,

    /// <summary>
    /// The render target is created at window resolution rather than game resolution.
    /// Draw calls use floating-point coordinates. Enables sub-pixel and sub-scale
    /// rendering. Required for the alpha-punch spotlight effect.
    /// </summary>
    HighDef,
}
