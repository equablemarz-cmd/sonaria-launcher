# Modules

The source of the tools KoStrap downloads and runs: TickTracker and the Damage Counter.

Each module's zip is the previous release's zip (Python's own runtime, numpy, Pillow, OpenCV) with the
files under `files/` put over the top. Pushing a tag named `ticktracker-<version>` or
`damagecounter-<version>` builds the zip and publishes it as a pre-release (see
`.github/workflows/modules.yml`). The launcher only runs a module whose SHA-256 is written in
`Bloxstrap/Sonaria/ModuleCatalog.cs`, so after a module is published its hash goes in there and a
launcher release follows.

To release a module: change the files, bump `VERSION` in its main file and the README, push the tag.
For the release after that, point `module.json` at the newest zip (tag, file name, SHA-256).
