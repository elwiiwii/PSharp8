using Microsoft.Xna.Framework.Audio;

namespace PSharp8.Audio;

internal class PlaybackController
{
    private readonly string _musicDirectory;

    private OggStreamPlayer? _currentPlayer;
    private OggStreamPlayer? _outgoingPlayer;
    private int? _currentChannel;
    private Track? _currentTrack;

    internal PlaybackController(string musicDirectory)
    {
        _musicDirectory = musicDirectory ?? throw new ArgumentNullException(nameof(musicDirectory));
    }

    #region State Properties

    internal int CurrentPartIndex { get; private set; }
    internal int? CurrentTrackIndex { get; private set; }
    internal float CurrentVolume { get; private set; }
    internal int? OutgoingTrackIndex { get; private set; }
    internal double PlaybackPositionMs { get; set; }

    internal SoundEffectInstance? CurrentInstance => _currentPlayer?.Instance;
    internal SoundEffectInstance? OutgoingInstance => _outgoingPlayer?.Instance;
    internal bool HasCurrentInstance => _currentPlayer is not null;
    internal bool HasOutgoingInstance => _outgoingPlayer is not null;
    internal bool IsPlaying => CurrentTrackIndex is not null;
    internal bool NeedsPartAdvance =>
        _currentPlayer is not null && _currentTrack is not null
        && _currentPlayer.Instance.State == SoundState.Stopped;

    #endregion
    #region Instance Lifecycle

    internal void StartTrack(Track track, int trackIndex)
    {
        var sameChannel = _currentChannel.HasValue && _currentChannel.Value == track.Channel;
        if (!sameChannel)
            PlaybackPositionMs = 0.0;

        _currentPlayer = CreatePlayerFromPart(track.Parts[0]);
        CurrentTrackIndex = trackIndex;
        _currentChannel = track.Channel;
        CurrentPartIndex = 0;
        _currentTrack = track;
    }

    internal void Play() => _currentPlayer?.Instance.Play();

    internal void MoveCurrentToOutgoing()
    {
        _outgoingPlayer = _currentPlayer;
        _outgoingPlayer!.StopStreaming(); // no longer need audio data for a track being faded out
        _outgoingPlayer.Instance.Volume = 0f;
        OutgoingTrackIndex = CurrentTrackIndex;
        _currentPlayer = null;
    }

    internal void ReverseCrossfade(int trackIndex, Track track)
    {
        DisposePlayer(ref _currentPlayer);
        _currentPlayer = _outgoingPlayer;
        _outgoingPlayer = null;
        OutgoingTrackIndex = null;
        CurrentTrackIndex = trackIndex;
        _currentTrack = track;
        _currentChannel = track.Channel;
    }

    internal void DisposeOutgoing() => DisposePlayer(ref _outgoingPlayer);

    internal void DisposeCurrent() => DisposePlayer(ref _currentPlayer);

    internal void ApplyVolume(float volume)
    {
        CurrentVolume = volume;
        _currentPlayer?.Instance.Volume = volume;
    }

    /// <summary>
    /// Advances to the next part. Returns <c>true</c> if playback ended (no more parts).
    /// </summary>
    internal bool AdvancePart()
    {
        int nextIndex = CurrentPartIndex + 1;
        if (nextIndex >= _currentTrack!.Parts.Count)
        {
            StopAndDispose();
            return true;
        }

        DisposePlayer(ref _currentPlayer);
        CurrentPartIndex = nextIndex;
        _currentPlayer = CreatePlayerFromPart(_currentTrack.Parts[nextIndex]);
        _currentPlayer.Instance.Volume = CurrentVolume;
        _currentPlayer.Instance.Play();
        return false;
    }

    internal void StopAndDispose()
    {
        DisposePlayer(ref _outgoingPlayer);
        DisposePlayer(ref _currentPlayer);
        CurrentTrackIndex = null;
        _currentChannel = null;
        CurrentVolume = 0f;
        PlaybackPositionMs = 0.0;
        CurrentPartIndex = 0;
        _currentTrack = null;
        OutgoingTrackIndex = null;
    }

    #endregion
    #region Helpers

    private OggStreamPlayer CreatePlayerFromPart(TrackPart part)
    {
        string path = Path.Combine(_musicDirectory, part.Filename + ".ogg");
        if (!File.Exists(path))
            throw new FileNotFoundException(
                $"Music file '{part.Filename}' not found in directory '{_musicDirectory}'.", path);
        return new OggStreamPlayer(path, part.Loop);
    }

    private static void DisposePlayer(ref OggStreamPlayer? player)
    {
        player?.Dispose();
        player = null;
    }

    #endregion
}
