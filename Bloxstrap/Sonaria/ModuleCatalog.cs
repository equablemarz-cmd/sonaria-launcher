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
            Sha256 = "b411a6b4e97ba18d10dd026ceff7e5af32c505eb68e57f180177d54a0f80cd29",
            EntryPoint = @"TickTracker\TickTracker.exe",
            SingleInstanceMutex = "TickTracker_single_instance"
        };

        public static readonly ModuleInfo DamageCounter = new()
        {
            Id = "DamageCounter",
            Name = "Damage Counter",
            Version = "1.0.5",
            DownloadUrl = $"https://github.com/{App.ProjectRepository}/releases/download/damagecounter-1.0.5/DamageCounter-1.0.5.zip",
            Sha256 = "df5a4ea020f62a1177f94c92219c63339e6e7a7fd39427bfd65d1b5c0e726beb",
            EntryPoint = @"DamageCounter\DamageCounter.exe",
            SingleInstanceMutex = "DamageCounter_single_instance"
        };
    }
}
