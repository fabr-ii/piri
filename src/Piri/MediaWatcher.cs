using System;
using System.Linq;
using System.Threading.Tasks;
using Windows.Media.Control;

namespace Piri;

/// <summary>Liest, was gerade läuft (Spotify bevorzugt, sonst jede andere Musik-App). Steuert nichts.</summary>
internal sealed class MediaWatcher
{
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private bool _failed;

    public sealed record NowPlaying(string Title, string Artist, bool IsSpotify);

    public async Task<NowPlaying?> ReadAsync()
    {
        if (_failed) return null;
        try
        {
            _manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var sessions = _manager.GetSessions();
            var playing = sessions
                .Where(s => s.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                .OrderByDescending(s => s.SourceAppUserModelId.Contains("Spotify", StringComparison.OrdinalIgnoreCase))
                .FirstOrDefault();
            if (playing == null) return null;

            var props = await playing.TryGetMediaPropertiesAsync();
            if (props == null || string.IsNullOrWhiteSpace(props.Title)) return null;
            return new NowPlaying(props.Title, props.Artist ?? "",
                playing.SourceAppUserModelId.Contains("Spotify", StringComparison.OrdinalIgnoreCase));
        }
        catch
        {
            _failed = true; // z. B. sehr altes Windows
            return null;
        }
    }
}
