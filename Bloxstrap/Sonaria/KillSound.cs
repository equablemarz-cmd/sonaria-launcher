using System.Windows.Media;
using System.Windows.Threading;

namespace Bloxstrap.Sonaria
{
    /// <summary>
    /// Plays the kill sound: a sound file the player chose in settings. There is no built-in sound.
    /// It only plays a sound on this PC. Nothing here touches Roblox.
    /// </summary>
    public static class KillSound
    {
        public const long MaxBytes = 5 * 1024 * 1024;

        public const string FileFilter = "Sounds|*.mp3;*.wav";

        // sounds still playing at once before the oldest is cut off (kills can't come faster than every 2 seconds)
        private const int MaxPlaying = 3;

        private static readonly object _lock = new();

        private static Dispatcher? _dispatcher;

        // only ever touched on the sound thread
        private static readonly List<MediaPlayer> _playing = new();

        public static bool IsUsable(string? path)
        {
            try
            {
                if (String.IsNullOrEmpty(path) || !File.Exists(path))
                    return false;

                string extension = Path.GetExtension(path);

                if (!extension.Equals(".mp3", StringComparison.OrdinalIgnoreCase) && !extension.Equals(".wav", StringComparison.OrdinalIgnoreCase))
                    return false;

                return new FileInfo(path).Length <= MaxBytes;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// Plays the sound from the player's settings, if the kill sound is switched on
        /// </summary>
        public static void PlayForKill()
        {
            if (App.Settings.Prop.KillSoundEnabled)
                Play(App.Settings.Prop.KillSoundPath, App.Settings.Prop.KillSoundVolume);
        }

        /// <summary>
        /// Plays the chosen sound file. Does nothing if there isn't one (or it has gone missing)
        /// </summary>
        /// <param name="volume">0 to 100</param>
        public static void Play(string? file, int volume)
        {
            const string LOG_IDENT = "KillSound::Play";

            try
            {
                if (volume <= 0)
                    return;

                if (file is null || !IsUsable(file))
                    return;

                double level = Math.Clamp(volume, 0, 100) / 100.0;

                GetDispatcher().BeginInvoke(() => Start(file, level));
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, "Could not play the kill sound");
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        private static Dispatcher GetDispatcher()
        {
            lock (_lock)
            {
                if (_dispatcher is not null)
                    return _dispatcher;

                using var ready = new ManualResetEventSlim();
                Dispatcher? dispatcher = null;

                var thread = new Thread(() =>
                {
                    dispatcher = Dispatcher.CurrentDispatcher;
                    ready.Set();
                    Dispatcher.Run();
                })
                {
                    IsBackground = true,
                    Name = "KillSound"
                };

                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
                ready.Wait();

                _dispatcher = dispatcher!;

                return _dispatcher;
            }
        }

        // runs on the sound thread
        private static void Start(string file, double level)
        {
            const string LOG_IDENT = "KillSound::Start";

            try
            {
                while (_playing.Count >= MaxPlaying)
                    Finish(_playing[0]);

                var player = new MediaPlayer();

                player.MediaEnded += (_, _) => Finish(player);

                player.MediaFailed += (_, e) =>
                {
                    App.Logger.WriteLine(LOG_IDENT, $"The sound could not be played ({e.ErrorException?.GetType().Name})");
                    Finish(player);
                };

                _playing.Add(player);

                player.Volume = level;
                player.Open(new Uri(file));
                player.Play();
            }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        private static void Finish(MediaPlayer player)
        {
            _playing.Remove(player);

            try
            {
                player.Close();
            }
            catch (Exception)
            {
                // already gone
            }
        }
    }
}
