using Bloxstrap.AppData;
using Bloxstrap.Integrations;
using Bloxstrap.Models;

namespace Bloxstrap
{
    public class Watcher : IDisposable
    {
        private readonly InterProcessLock _lock = new("Watcher");

        private readonly WatcherData? _watcherData;
        
        private readonly NotifyIconWrapper? _notifyIcon;

        public readonly ActivityWatcher? ActivityWatcher;

        public readonly DiscordRichPresence? RichPresence;

        public readonly Sonaria.CosIntegration? CosIntegration;

        public Watcher()
        {
            const string LOG_IDENT = "Watcher";

            if (!_lock.IsAcquired)
            {
                App.Logger.WriteLine(LOG_IDENT, "Watcher instance already exists");
                return;
            }

            string? watcherDataArg = App.LaunchSettings.WatcherFlag.Data;

            if (String.IsNullOrEmpty(watcherDataArg))
            {
#if DEBUG
                string path = new RobloxPlayerData().ExecutablePath;
                if (!File.Exists(path))
                    throw new ApplicationException("Roblox player is not been installed");

                using var gameClientProcess = Process.Start(path);

                _watcherData = new() { ProcessId = gameClientProcess.Id };
#else
                throw new Exception("Watcher data not specified");
#endif
            }
            else
            {
                _watcherData = JsonSerializer.Deserialize<WatcherData>(Encoding.UTF8.GetString(Convert.FromBase64String(watcherDataArg)));
            }

            if (_watcherData is null)
                throw new Exception("Watcher data is invalid");

            // everything the watcher does (reading Roblox's log, counting kills, Discord status) can wait
            // a moment, so it gives way to the game whenever the processor is busy
            try
            {
                using var self = Process.GetCurrentProcess();
                self.PriorityClass = ProcessPriorityClass.BelowNormal;
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Could not lower the watcher's priority ({ex.GetType().Name}), carrying on");
            }

            // TickTracker needs to know when Creatures of Sonaria is joined or left, which comes from the activity watcher
            bool tickTrackerOn = App.Settings.Prop.TickTrackerEnabled && Sonaria.RemoteConfig.TickTrackerAllowed;
            bool tickTrackerNeedsActivity = tickTrackerOn && App.Settings.Prop.TickTrackerOnlyInCos;
            // the Damage Counter only ever runs inside Creatures of Sonaria, so it always needs to know where you are
            bool damageCounterOn = App.Settings.Prop.DamageCounterEnabled && Sonaria.RemoteConfig.DamageCounterAllowed;

            // the kill leaderboard needs to know you're in Creatures of Sonaria and which Roblox account is playing
            bool killLeaderboardOn = Sonaria.RemoteConfig.KillLeaderboardAllowed;

            if (App.Settings.Prop.EnableActivityTracking || tickTrackerNeedsActivity || damageCounterOn || killLeaderboardOn)
                ActivityWatcher = new(_watcherData.LogFile);

            if (ActivityWatcher is not null || tickTrackerOn)
                CosIntegration = new(ActivityWatcher);

            if (ActivityWatcher is not null && App.Settings.Prop.EnableActivityTracking)
            {
                if (App.Settings.Prop.UseDisableAppPatch)
                {
                    ActivityWatcher.OnAppClose += delegate
                    {
                        App.Logger.WriteLine(LOG_IDENT, "Received desktop app exit, closing Roblox");
                        using var process = Process.GetProcessById(_watcherData.ProcessId);
                        process.CloseMainWindow();
                    };
                }

                if (App.Settings.Prop.UseDiscordRichPresence && App.DiscordApplicationId.Length > 0)
                    RichPresence = new(ActivityWatcher);
            }

            _notifyIcon = new(this);
        }

        public void KillRobloxProcess() => CloseProcess(_watcherData!.ProcessId, true);

        public void CloseProcess(int pid, bool force = false)
        {
            const string LOG_IDENT = "Watcher::CloseProcess";

            try
            {
                using var process = Process.GetProcessById(pid);

                App.Logger.WriteLine(LOG_IDENT, $"Killing process '{process.ProcessName}' (pid={pid}, force={force})");

                if (process.HasExited)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"PID {pid} has already exited");
                    return;
                }

                if (force)
                    process.Kill();
                else
                    process.CloseMainWindow();
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"PID {pid} could not be closed");
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        public async Task Run()
        {
            if (!_lock.IsAcquired || _watcherData is null)
                return;

            ActivityWatcher?.Start();

            Sonaria.FreezeFinder? freezeFinder = null;

            if (Sonaria.RemoteConfig.FreezeFinderAllowed)
            {
                freezeFinder = new Sonaria.FreezeFinder(_watcherData.ProcessId);
                freezeFinder.Start();
            }

            await WaitForRobloxToClose(_watcherData.ProcessId);

            freezeFinder?.Dispose();

            if (_watcherData.AutoclosePids is not null)
            {
                foreach (int pid in _watcherData.AutoclosePids)
                    CloseProcess(pid);
            }

            if (App.LaunchSettings.TestModeFlag.Active)
                Process.Start(Paths.Process, "-settings -testmode");
        }

        /// <summary>
        /// Waits until Roblox has closed. Windows tells us the moment it does, so nothing has to be checked
        /// while you play. (It used to list every program running on the PC once a second for as long as
        /// Roblox was open, which is a small burst of work each time.)
        /// </summary>
        private static async Task WaitForRobloxToClose(int pid)
        {
            const string LOG_IDENT = "Watcher::WaitForRobloxToClose";

            try
            {
                using var process = Process.GetProcessById(pid);
                await process.WaitForExitAsync();
                return;
            }
            catch (ArgumentException)
            {
                // it has already closed
                return;
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Could not wait on Roblox directly ({ex.GetType().Name}), checking every few seconds instead");
            }

            while (IsRunning(pid))
                await Task.Delay(3000);
        }

        private static bool IsRunning(int pid)
        {
            try
            {
                using var process = Process.GetProcessById(pid);
                return !process.HasExited;
            }
            catch (ArgumentException)
            {
                return false;
            }
            catch (Exception)
            {
                // can't tell (no access to it): fall back to looking through the list of running programs
                return Utilities.GetProcessesSafe().Any(x => x.Id == pid);
            }
        }

        public void Dispose()
        {
            App.Logger.WriteLine("Watcher::Dispose", "Disposing Watcher");

            CosIntegration?.Dispose();
            _notifyIcon?.Dispose();
            RichPresence?.Dispose();

            GC.SuppressFinalize(this);
        }
    }
}
