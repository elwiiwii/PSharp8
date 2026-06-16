namespace PSharp8.Audio;

internal class FadeController
{
    private int _fadeTotalMs;
    private float _fadeStartVolume;
    private float _fadeTargetVolume;

    internal bool IsFading { get; private set; }
    internal bool IsFadingOut { get; private set; }
    internal double FadeElapsedMs { get; private set; }

    internal bool IsComplete => IsFading && FadeElapsedMs >= _fadeTotalMs;

    internal void BeginFade(int fadeMs, float startVolume, float targetVolume, bool fadingOut)
    {
        IsFading = true;
        IsFadingOut = fadingOut;
        _fadeTotalMs = fadeMs;
        FadeElapsedMs = 0;
        _fadeStartVolume = startVolume;
        _fadeTargetVolume = targetVolume;
    }

    internal float? Update(double elapsedMs)
    {
        if (!IsFading)
            return null;

        FadeElapsedMs += elapsedMs;
        float progress = (float)Math.Min(FadeElapsedMs / _fadeTotalMs, 1.0);
        float volume = _fadeStartVolume + (_fadeTargetVolume - _fadeStartVolume) * progress;

        if (progress >= 1f)
            return null; // caller should call Complete()

        return volume;
    }

    internal float? Complete()
    {
        if (!IsFading)
            return null;

        float? target = _fadeTargetVolume;
        Reset();
        return target;
    }

    internal void Reset()
    {
        IsFading = false;
        IsFadingOut = false;
        _fadeTotalMs = 0;
        FadeElapsedMs = 0;
        _fadeStartVolume = 0f;
        _fadeTargetVolume = 0f;
    }
}
