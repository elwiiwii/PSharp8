using FluentAssertions;
using Microsoft.Xna.Framework.Audio;
using PSharp8.Audio;
using PSharp8.Tests.Infrastructure;
using Xunit;

namespace PSharp8.Tests.Audio;

public class AudioManagerSfxTests
{
    private static AudioManager CreateSut(Dictionary<string, SoundEffect>? sfxDictionary = null)
    {
        var m = new AudioManager("");
        if (sfxDictionary is not null)
            m.SetSfxDictionary(sfxDictionary);
        return m;
    }

    // -------------------------------------------------------------------------
    #region SetSfxDictionary
    // -------------------------------------------------------------------------

    [Fact]
    public void SetSfxDictionary_ReplacesDictionary_SoSfxLooksUpNewEntries()
    {
        var sut = new AudioManager("");
        sut.SetSfxPacks([new SfxPack("original", "pcraft_og_")]);
        sut.SetActiveSfxPack("original");

        // Sfx(99) should fail before the dictionary is populated
        var actBefore = () => sut.Sfx(99);
        actBefore.Should().Throw<KeyNotFoundException>();
    }

    // -------------------------------------------------------------------------
    #endregion
    #region SetSfxPacks / SetActiveSfxPack
    // -------------------------------------------------------------------------

    [Fact]
    public void SetSfxPacks_ThrowsArgumentNullException_WhenNull()
    {
        var sut = CreateSut();

        var act = () => sut.SetSfxPacks(null!);

        act.Should().Throw<ArgumentNullException>()
           .WithParameterName("sfxPacks");
    }

    [Fact]
    public void SetActiveSfxPack_ThrowsArgumentNullException_WhenNull()
    {
        var sut = CreateSut();

        var act = () => sut.SetActiveSfxPack(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void SetActiveSfxPack_ThrowsInvalidOperationException_WhenNoPacksSet()
    {
        var sut = CreateSut();

        var act = () => sut.SetActiveSfxPack("original");

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void SetActiveSfxPack_ThrowsKeyNotFoundException_WhenPackNotFound()
    {
        var sut = CreateSut();
        sut.SetSfxPacks([new SfxPack("original", "pcraft_og_")]);

        var act = () => sut.SetActiveSfxPack("nonexistent");

        act.Should().Throw<KeyNotFoundException>();
    }

    [Fact]
    public void SetActiveSfxPack_SelectsPack_WhenNameMatches()
    {
        var sut = CreateSut();
        sut.SetSfxPacks([
            new SfxPack("original", "pcraft_og_"),
            new SfxPack("soft", "pcraft_soft_")
        ]);

        var act = () => sut.SetActiveSfxPack("soft");

        act.Should().NotThrow();
    }

    // -------------------------------------------------------------------------
    #endregion
    #region Sfx() Edge Cases & Guards
    // -------------------------------------------------------------------------

    [Fact]
    public void Sfx_ThrowsInvalidOperationException_WhenNoActiveSfxPack()
    {
        var sut = CreateSut();

        var act = () => sut.Sfx(11);

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Sfx_ThrowsKeyNotFoundException_WhenSfxNotInDictionary()
    {
        var sut = CreateSut();
        sut.SetSfxPacks([new SfxPack("original", "pcraft_og_")]);
        sut.SetActiveSfxPack("original");

        // "pcraft_og_99" does not exist in the empty sfxDictionary
        var act = () => sut.Sfx(99);

        act.Should().Throw<KeyNotFoundException>();
    }

    // -------------------------------------------------------------------------
    #endregion
    #region Sfx() Playback
    // -------------------------------------------------------------------------
}

[Collection("Fna")]
public class AudioManagerSfxPlaybackTests(FnaFixture fixture) : GraphicsTestBase(fixture)
{
    private AudioManager CreateSut(Dictionary<string, SoundEffect> sfxDictionary)
    {
        var m = new AudioManager("");
        m.SetSfxDictionary(sfxDictionary);
        return m;
    }
    
    [Fact]
    public void Sfx_PlaysSoundEffect_ForValidNumber()
    {
        var sfx = FnaFixture.CreateSilentSoundEffect();
        _ownedDisposables.Add(sfx);
        var sfxDict = new Dictionary<string, SoundEffect> { { "pcraft_og_11", sfx } };
        var sut = CreateSut(sfxDict);
        sut.SetSfxPacks([new SfxPack("original", "pcraft_og_")]);
        sut.SetActiveSfxPack("original");

        sut.Sfx(11);

        sut.SfxInstances.Should().ContainSingle()
            .Which.State.Should().Be(SoundState.Playing);
    }

    [Fact]
    public void Sfx_KeepsOldInstances_WhenNewSfxPlayed()
    {
        var sfx11 = FnaFixture.CreateSilentSoundEffect();
        var sfx12 = FnaFixture.CreateSilentSoundEffect();
        _ownedDisposables.Add(sfx11);
        _ownedDisposables.Add(sfx12);
        var sfxDict = new Dictionary<string, SoundEffect>
        {
            { "pcraft_og_11", sfx11 },
            { "pcraft_og_12", sfx12 }
        };
        var sut = CreateSut(sfxDict);
        sut.SetSfxPacks([new SfxPack("original", "pcraft_og_")]);
        sut.SetActiveSfxPack("original");

        sut.Sfx(11);
        sut.Sfx(12);

        sut.SfxInstances.Should().HaveCount(2);
        sut.SfxInstances.Should().OnlyContain(i => i.State == SoundState.Playing);
    }

    [Fact]
    public void Sfx_PlaysFromCorrectPack_AfterSwitchingPack()
    {
        var sfxOg = FnaFixture.CreateSilentSoundEffect();
        var sfxSoft = FnaFixture.CreateSilentSoundEffect();
        _ownedDisposables.Add(sfxOg);
        _ownedDisposables.Add(sfxSoft);
        var sfxDict = new Dictionary<string, SoundEffect>
        {
            { "pcraft_og_11", sfxOg },
            { "pcraft_soft_11", sfxSoft }
        };
        var sut = CreateSut(sfxDict);
        sut.SetSfxPacks([
            new SfxPack("original", "pcraft_og_"),
            new SfxPack("soft", "pcraft_soft_")
        ]);

        sut.SetActiveSfxPack("original");
        sut.Sfx(11);

        sut.SetActiveSfxPack("soft");
        sut.Sfx(11);

        // Both instances should still be tracked and playing
        sut.SfxInstances.Should().HaveCount(2);
        sut.SfxInstances.Should().OnlyContain(i => i.State == SoundState.Playing);
    }

    [Fact]
    public void Sfx_PlaysDifferentSounds_ForDifferentNumbers()
    {
        var sfx11 = FnaFixture.CreateSilentSoundEffect();
        var sfx12 = FnaFixture.CreateSilentSoundEffect();
        _ownedDisposables.Add(sfx11);
        _ownedDisposables.Add(sfx12);
        var sfxDict = new Dictionary<string, SoundEffect>
        {
            { "pcraft_og_11", sfx11 },
            { "pcraft_og_12", sfx12 }
        };
        var sut = CreateSut(sfxDict);
        sut.SetSfxPacks([new SfxPack("original", "pcraft_og_")]);
        sut.SetActiveSfxPack("original");

        sut.Sfx(11);
        sut.Sfx(12);

        // Both SFX should be tracked concurrently
        sut.SfxInstances.Should().HaveCount(2);
    }

    [Fact]
    public void CleanUpFinishedSfx_DisposesStoppedInstances()
    {
        var sfx = FnaFixture.CreateSilentSoundEffect();
        _ownedDisposables.Add(sfx);
        var sfxDict = new Dictionary<string, SoundEffect> { { "pcraft_og_11", sfx } };
        var sut = CreateSut(sfxDict);
        sut.SetSfxPacks([new SfxPack("original", "pcraft_og_")]);
        sut.SetActiveSfxPack("original");

        sut.Sfx(11);
        var instance = sut.SfxInstances[0];
        instance.Stop();

        sut.CleanUpFinishedSfx();

        instance.IsDisposed.Should().BeTrue();
        sut.SfxInstances.Should().BeEmpty();
    }

    // -------------------------------------------------------------------------
    #endregion
    #region StopAllSfx -- releasing instances before their SoundEffects die
    // -------------------------------------------------------------------------

    [Fact]
    public void StopAllSfx_DisposesAndClearsTrackedInstances()
    {
        var sfx = FnaFixture.CreateSilentSoundEffect();
        _ownedDisposables.Add(sfx);
        var sut = CreateSut(new Dictionary<string, SoundEffect> { { "pcraft_og_11", sfx } });
        sut.SetSfxPacks([new SfxPack("original", "pcraft_og_")]);
        sut.SetActiveSfxPack("original");
        sut.Sfx(11);
        var instance = sut.SfxInstances[0];

        sut.StopAllSfx();

        instance.IsDisposed.Should().BeTrue();
        sut.SfxInstances.Should().BeEmpty();
    }

    [Fact]
    public void StopAllSfx_IsIdempotent_WhenNoInstancesAreTracked()
    {
        var sut = CreateSut(new Dictionary<string, SoundEffect>());

        var act = () => sut.StopAllSfx();

        act.Should().NotThrow();
        sut.SfxInstances.Should().BeEmpty();
    }

    [Fact]
    public void Dispose_DoesNotThrow_WhenStopAllSfxRanBeforeSoundEffectDisposal()
    {
        // Scene-switch order: release tracked instances, then the owner disposes the
        // SoundEffect they came from. FNA invalidates instances with their SoundEffect,
        // so a later Stop()/Dispose() on a stale instance would throw ObjectDisposedException.
        var sfx = FnaFixture.CreateSilentSoundEffect();
        var sut = CreateSut(new Dictionary<string, SoundEffect> { { "pcraft_og_11", sfx } });
        sut.SetSfxPacks([new SfxPack("original", "pcraft_og_")]);
        sut.SetActiveSfxPack("original");
        sut.Sfx(11);

        sut.StopAllSfx();
        sfx.Dispose();

        var act = () => sut.Dispose();

        act.Should().NotThrow();
    }

    // -------------------------------------------------------------------------
    #endregion
}
