# MicroCiv Shenanigans

MicroCiv Shenanigans is a small TUI tool for browsing and restoring `MicroCivilization` save slots.

It scans each save slot for live `.save` files and any backup `.zip` archives, then lets you pick which backup to restore.
The current live save is backed up automatically before replacement.

## Running

```bash
./run.sh
```

You can also point it at a specific directory:

```bash
./run.sh /path/to/save/location
```

## Save location search

On startup, the app checks these locations:

1. The single directory argument, if one is provided
2. The current working directory
3. `%APPDATA%\MicroCivilization\Saves`
4. `~/.local/share/Steam/steamapps/compatdata/1822550/pfx/drive_c/users/steamuser/AppData/Roaming/MicroCivilization/Saves`

If more than one usable save location is found, the app asks which one to use.

## Notes

- The launcher builds with `dotnet build` only when the source files are newer than the last compiled binary.
- Compilation is forced to a single MSBuild node because the VS Code host has been flaky with parallel builds.
- Local save data in `Saves/` is ignored by Git so personal game files do not get uploaded by accident.
