# MicroCiv Shenanigans

MicroCiv Shenanigans is a small TUI tool for browsing and restoring `MicroCivilization` save slots.

It scans each save slot for live `.save` files and any backup `.zip` archives, then lets you pick which backup to restore.
The current live save is backed up automatically before replacement.

## Running

Run the app with standard .NET tools:

```bash
dotnet run --project MicroCivShenanigans.csproj
```

If you want to pass a save directory explicitly, add it after `--`:

```bash
dotnet run --project MicroCivShenanigans.csproj -- /path/to/save/location
```

## Install

For a simple local install, run the helper for your platform:

```bash
./install.sh
```

```powershell
powershell -ExecutionPolicy Bypass -File .\install.ps1
```

By default, the scripts publish to a user-owned folder and build an app named `mcivs`:

- Linux: `~/.local/share/mcivs`
- Windows: `%LOCALAPPDATA%\Programs\mcivs`

Add that folder to your `PATH`, then run `mcivs`.

If you want a different install location, pass it to the script:

```bash
./install.sh /path/to/mcivs
```

```powershell
powershell -ExecutionPolicy Bypass -File .\install.ps1 -InstallDir C:\path\to\mcivs
```

## Save location search

On startup, the app checks these locations:

1. The single directory argument, if one is provided
2. The current working directory
3. `%APPDATA%\MicroCivilization\Saves`
4. `~/.local/share/Steam/steamapps/compatdata/1822550/pfx/drive_c/users/steamuser/AppData/Roaming/MicroCivilization/Saves`

If more than one usable save location is found, the app asks which one to use.

## Notes

- This project was vibecoded with AI assistance, so please review the source before running it and especially before pointing it at saves you care about.
- You can build the project with `dotnet build` and run it with `dotnet run`.
- Local save data in `Saves/` is ignored by Git so personal game files do not get uploaded by accident.
