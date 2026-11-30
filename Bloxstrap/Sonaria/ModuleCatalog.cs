namespace Bloxstrap.Sonaria
{
    /// <summary>
    /// The modules this version of the launcher knows about, pinned by version and SHA-256.
    /// </summary>
    public static class ModuleCatalog
    {
        public static readonly ModuleInfo TickTracker = new()
        {
            Id = "TickTracker",
            Name = "TickTracker",
            Version = "4.3.1",
            DownloadUrl = $"https://github.com/{App.ProjectRepository}/releases/download/ticktracker-4.3.1/TickTracker-4.3.1.zip",
            Sha256 = "6eba52f32b7b218fdd3969be9021b6ab050133c8dd052d033c10c2f7a82f07c8",
            EntryPoint = @"TickTracker\TickTracker.exe",
            SingleInstanceMutex = "TickTracker_single_instance"
        };

        public static readonly ModuleInfo DamageCounter = new()
        {
            Id = "DamageCounter",
            Name = "Damage Counter",
            Version = "1.0.5",
            DownloadUrl = $"https://github.com/{App.ProjectRepository}/releases/download/damagecounter-1.0.5/DamageCounter-1.0.5.zip",
            Sha256 = "f3ad4ad9aac1d8e80c4b03f16f22f0bb2b136a947d272f4b0802d3e28f88a50e",
            EntryPoint = @"DamageCounter\DamageCounter.exe",
            SingleInstanceMutex = "DamageCounter_single_instance"
        };
    }
}
