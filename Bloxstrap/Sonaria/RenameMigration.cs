using Microsoft.Win32;

namespace Bloxstrap.Sonaria
{
    /// <summary>
    /// The launcher was called "Sonaria Software Launcher" up to 3.4.x and is KoStrap from 3.5.0. This moves an install
    /// made under the old name over to the new one: install folder, executable, uninstall entry and shortcuts.
    /// Settings, Roblox and everything else in the folder come along with it.
    /// </summary>
    internal static class RenameMigration
    {
#if QA_BUILD
        public const string OldName = "Sonaria Software Launcher-QA";
#else
        public const string OldName = "Sonaria Software Launcher";
#endif

        private static string OldUninstallKey => $@"Software\Microsoft\Windows\CurrentVersion\Uninstall\{OldName}";

        private static string TaskbarPins => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar"
        );

        /// <summary>
        /// Returns the folder an old install now lives in, or null when there is nothing to move over
        /// (a fresh install, or one already moved)
        /// </summary>
        public static string? Run()
        {
            const string LOG_IDENT = "RenameMigration::Run";

            try
            {
                using (var newKey = Registry.CurrentUser.OpenSubKey(App.UninstallKey))
                {
                    if (newKey?.GetValue("InstallLocation") is string)
                        return null;
                }

                string? oldLocation;

                using (var oldKey = Registry.CurrentUser.OpenSubKey(OldUninstallKey))
                    oldLocation = oldKey?.GetValue("InstallLocation") as string;

                if (String.IsNullOrEmpty(oldLocation) || !Directory.Exists(oldLocation))
                    return null;

                oldLocation = oldLocation.TrimEnd('\\', '/');

                App.Logger.WriteLine(LOG_IDENT, $"Moving the install at '{oldLocation}' over to {App.ProjectName}");

                WaitForOldLauncher();

                string location = oldLocation;

                // only a folder named after the launcher is renamed. one the player picked themselves stays as it is
                if (Path.GetFileName(oldLocation).Equals(OldName, StringComparison.OrdinalIgnoreCase)
                    && Directory.GetParent(oldLocation)?.FullName is string parent)
                {
                    string newLocation = Path.Combine(parent, App.ProjectName);

                    if (!Directory.Exists(newLocation) && !File.Exists(newLocation))
                    {
                        try
                        {
                            Directory.Move(oldLocation, newLocation);
                            location = newLocation;
                            App.Logger.WriteLine(LOG_IDENT, $"Moved the folder to '{newLocation}'");
                        }
                        catch (Exception ex)
                        {
                            // something in it is still open (Roblox, a tool). the install keeps working where it is
                            App.Logger.WriteLine(LOG_IDENT, "Could not move the folder, keeping it where it is");
                            App.Logger.WriteException(LOG_IDENT, ex);
                        }
                    }
                }

                string newExe = Path.Combine(location, $"{App.ProjectName}.exe");

                try
                {
                    string oldExe = Path.Combine(location, $"{OldName}.exe");

                    if (File.Exists(oldExe))
                        File.Delete(oldExe);
                }
                catch (Exception ex)
                {
                    App.Logger.WriteException(LOG_IDENT, ex);
                }

                // shortcuts are only made where the player already had one
                ReplaceShortcut(Path.Combine(Paths.Desktop, $"{OldName}.lnk"), Path.Combine(Paths.Desktop, $"{App.ProjectName}.lnk"), newExe);
                ReplaceShortcut(Path.Combine(Paths.WindowsStartMenu, $"{OldName}.lnk"), Path.Combine(Paths.WindowsStartMenu, $"{App.ProjectName}.lnk"), newExe);

                // a taskbar pin keeps its file so it stays pinned, it just opens KoStrap now
                string pin = Path.Combine(TaskbarPins, $"{OldName}.lnk");
                ReplaceShortcut(pin, pin, newExe);

                return location;
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, "Moving the old install over failed");
                App.Logger.WriteException(LOG_IDENT, ex);
                return null;
            }
        }

        /// <summary>
        /// Called once the install has been registered under the new name
        /// </summary>
        public static void Finish()
        {
            const string LOG_IDENT = "RenameMigration::Finish";

            try
            {
                Registry.CurrentUser.DeleteSubKeyTree(OldUninstallKey, false);
                App.Logger.WriteLine(LOG_IDENT, $"Removed the old '{OldName}' entry from installed apps");
            }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        /// <summary>
        /// An update to 3.5.0 is started by the old launcher, which may take a moment to close
        /// </summary>
        private static void WaitForOldLauncher()
        {
            // the old launcher holds this until it exits after starting an update (the lock name hasn't changed)
            using (new InterProcessLock("AutoUpdater", TimeSpan.FromSeconds(5))) { }

            var deadline = DateTime.Now.AddSeconds(10);

            foreach (var process in Process.GetProcessesByName(OldName))
            {
                try
                {
                    int remaining = (int)Math.Max(0, (deadline - DateTime.Now).TotalMilliseconds);
                    process.WaitForExit(remaining);
                }
                catch { }
                finally
                {
                    process.Dispose();
                }
            }
        }

        private static void ReplaceShortcut(string oldPath, string newPath, string exePath)
        {
            const string LOG_IDENT = "RenameMigration::ReplaceShortcut";

            if (!File.Exists(oldPath))
                return;

            try
            {
                File.Delete(oldPath);
            }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
                return;
            }

            Shortcut.Create(exePath, "", newPath);
        }
    }
}
