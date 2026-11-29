namespace Bloxstrap.Sonaria
{
    /// <summary>
    /// A personal swap of Creatures of Sonaria's Shimmer mutation icon. It only exists on a PC where a prepared copy of
    /// Roblox's cache entry for the mutation icon strip has been put in the launcher's TexturePack folder by hand.
    /// Nothing for it ships with the launcher, so for everyone else the option stays hidden and this does nothing.
    /// </summary>
    public static class ShimmerSwap
    {
        // Roblox's cache entry for CoS's mutation icon strip (nine icons, Shimmer is the fifth). Asset files on Roblox never
        // change, so this entry always holds the same strip.
        private const string CacheFolder = "93";
        private const string CacheFile = "93db190f6146cfd698a4ad75090fb875";

        private static string Folder => Path.Combine(Paths.Base, "TexturePack");

        /// <summary>
        /// The prepared cache entry: the strip with the custom Shimmer icon in it and a matching checksum
        /// </summary>
        private static string SwappedFile => Path.Combine(Folder, "Shimmer.rbxh");

        /// <summary>
        /// Roblox's own strip, kept the last time the swap was put in so it can be put back when switched off
        /// </summary>
        private static string OriginalFile => Path.Combine(Folder, "Shimmer.original.rbxh");

        private static string CacheLocation => Path.Combine(Paths.LocalAppData, "Roblox", "rbx-storage", CacheFolder, CacheFile);

        public static bool IsAvailable => Paths.Initialized && File.Exists(SwappedFile);

        /// <summary>
        /// Puts the custom icon in Roblox's cache, or takes it back out, to match the setting.
        /// Called just before Roblox starts, since Roblox only reads the strip when it opens.
        /// </summary>
        public static void Apply()
        {
            const string LOG_IDENT = "ShimmerSwap::Apply";

            if (!IsAvailable)
                return;

            try
            {
                byte[] swapped = File.ReadAllBytes(SwappedFile);
                byte[]? current = File.Exists(CacheLocation) ? File.ReadAllBytes(CacheLocation) : null;
                bool isSwapped = current is not null && current.AsSpan().SequenceEqual(swapped);

                if (App.Settings.Prop.ShimmerSwapEnabled)
                {
                    if (isSwapped)
                        return;

                    // keep Roblox's own strip so switching off can put it straight back
                    if (current is not null)
                        File.WriteAllBytes(OriginalFile, current);

                    Directory.CreateDirectory(Path.GetDirectoryName(CacheLocation)!);
                    File.WriteAllBytes(CacheLocation, swapped);

                    App.Logger.WriteLine(LOG_IDENT, "Put the custom Shimmer icon in place");
                }
                else
                {
                    if (!isSwapped)
                        return;

                    if (File.Exists(OriginalFile))
                    {
                        File.WriteAllBytes(CacheLocation, File.ReadAllBytes(OriginalFile));
                        App.Logger.WriteLine(LOG_IDENT, "Put Roblox's own Shimmer icon back");
                    }
                    else
                    {
                        // no copy of the original yet: Roblox downloads the strip again when it finds it missing
                        File.Delete(CacheLocation);
                        App.Logger.WriteLine(LOG_IDENT, "Removed the custom Shimmer icon, Roblox will download its own again");
                    }
                }
            }
            catch (Exception ex)
            {
                // most likely Roblox is already open and has the file in use; the next launch tries again
                App.Logger.WriteLine(LOG_IDENT, "Could not change the Shimmer icon this time");
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }
    }
}
