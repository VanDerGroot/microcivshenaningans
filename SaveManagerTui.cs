using Spectre.Console;
using Spectre.Console.Rendering;

public sealed class SaveManagerTui
{
    public int Run(string[] args)
    {
        if (Console.IsInputRedirected || Console.IsOutputRedirected)
        {
            Console.Error.WriteLine("This tool needs an interactive terminal. Run it from the launcher in a TTY.");
            return 1;
        }

        if (args.Length > 1)
        {
            ShowError(
                "Too many arguments",
                "Pass at most one directory path.",
                "The app checks the current working directory, the explicit directory, and the known save locations.");
            return 1;
        }

        try
        {
            while (true)
            {
                SaveWorkspace? workspace;
                try
                {
                    workspace = LoadWorkspace(args);
                }
                catch (Exception ex)
                {
                    ShowError(
                        "Unable to locate saves",
                        ex.Message,
                        "The app checked the current working directory, the explicit directory, and the known save locations.");
                    return 1;
                }

                if (workspace is null)
                {
                    return 0;
                }

                if (workspace.Slots.Count == 0)
                {
                    ShowInfo(
                        "No save slots found",
                        $"Saves were found in '{workspace.SaveRoot}', but no SaveGame* folders were present.",
                        "There is nothing for the TUI to manage.");
                    return 0;
                }

                var slot = PromptForSlot(workspace);
                if (slot is null)
                {
                    return 0;
                }

                while (true)
                {
                    var source = PromptForSource(slot);
                    if (source is null)
                    {
                        break;
                    }

                    if (source.Kind == SaveSourceKind.Current)
                    {
                        ShowInfo(
                            $"Current save for {slot.Name}",
                            $"Live save files: {slot.SaveFiles.Count}",
                            "No changes were made.");
                        break;
                    }

                    if (!AnsiConsole.Confirm(
                            $"Restore [yellow]{Markup.Escape(source.BackupArchive!.FileName)}[/]?",
                            false))
                    {
                        continue;
                    }

                    try
                    {
                        string backupPath = string.Empty;

                        AnsiConsole.Status()
                            .Spinner(Spinner.Known.Dots)
                            .Start("Restoring backup...", _ =>
                            {
                                backupPath = SaveOperations.RestoreFromBackupArchive(slot, source.BackupArchive!);
                            });

                        var refreshedWorkspace = SaveWorkspace.Load(workspace.WorkingDirectory);
                        var refreshedSlot = refreshedWorkspace.Slots.First(current => current.Name == slot.Name);

                        ShowSuccess(
                            "Restore complete",
                            $"Slot: {refreshedSlot.Name}",
                            $"Live save files: {refreshedSlot.SaveFiles.Count}",
                            $"Backed up previous state as: {Path.GetFileName(backupPath)}");
                    }
                    catch (Exception ex)
                    {
                        ShowError(
                            "Restore failed",
                            ex.Message,
                            "The restore operation should have rolled back any partial changes.");
                    }

                    break;
                }
            }
        }
        finally
        {
            Console.ResetColor();
        }
    }

    private static SaveWorkspace? LoadWorkspace(string[] args)
    {
        var discovered = BuildDiscoveredWorkspaces(args);

        if (discovered.Count == 0)
        {
            throw new DirectoryNotFoundException(
                "No save directory was found. Checked: " +
                string.Join(", ", BuildSearchCandidates(args).Select(candidate => $"'{candidate.Path}'")));
        }

        var usable = discovered
            .Where(candidate => candidate.Workspace.Slots.Count > 0)
            .ToList();

        if (usable.Count == 0)
        {
            return discovered[0].Workspace;
        }

        if (usable.Count == 1)
        {
            return usable[0].Workspace;
        }

        var selection = PromptForTableChoice(
            "[bold cyan]Multiple save locations found[/]",
            "Use Up/Down arrows, Enter to select, Esc to quit",
            new[] { "Source", "Save root", "Slots", "Files" },
            usable.Select(candidate => new TableChoice<SaveLocationCandidate>(
                candidate,
                new[]
                {
                    $"[white]{Markup.Escape(candidate.SourceLabel)}[/]",
                    $"[grey]{Markup.Escape(candidate.Workspace.SaveRoot)}[/]",
                    $"[cyan]{candidate.Workspace.Slots.Count}[/]",
                    $"[cyan]{candidate.TotalSaveFiles}[/]"
                })).ToList());

        return selection?.Workspace;
    }

    private static IReadOnlyList<SaveLocationSearch> BuildSearchCandidates(string[] args)
    {
        var candidates = new List<SaveLocationSearch>();

        if (args.Length == 1 && !string.IsNullOrWhiteSpace(args[0]))
        {
            candidates.Add(new SaveLocationSearch("Command-line argument", Path.GetFullPath(args[0])));
        }

        candidates.Add(new SaveLocationSearch("Current working directory", Directory.GetCurrentDirectory()));

        var appData = Environment.GetEnvironmentVariable("APPDATA");
        if (!string.IsNullOrWhiteSpace(appData))
        {
            candidates.Add(new SaveLocationSearch(
                "%APPDATA%\\MicroCivilization\\Saves",
                Path.Combine(appData, "MicroCivilization", "Saves")));
        }

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrWhiteSpace(home))
        {
            candidates.Add(new SaveLocationSearch(
                "Steam Proton saves",
                Path.Combine(
                    home,
                    ".local",
                    "share",
                    "Steam",
                    "steamapps",
                    "compatdata",
                    "1822550",
                    "pfx",
                    "drive_c",
                    "users",
                    "steamuser",
                    "AppData",
                    "Roaming",
                    "MicroCivilization",
                    "Saves")));
        }

        return candidates
            .DistinctBy(candidate => candidate.Path, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static List<SaveLocationCandidate> BuildDiscoveredWorkspaces(string[] args)
    {
        var discovered = new List<SaveLocationCandidate>();

        foreach (var candidate in BuildSearchCandidates(args))
        {
            try
            {
                var workspace = SaveWorkspace.Load(candidate.Path);
                discovered.Add(new SaveLocationCandidate(candidate.Label, workspace));
            }
            catch (DirectoryNotFoundException)
            {
                // Keep scanning the remaining locations.
            }
        }

        return discovered;
    }

    private static SaveSlot? PromptForSlot(SaveWorkspace workspace)
    {
        var choices = workspace.Slots
            .Select(slot => new TableChoice<SaveSlot>(
                slot,
                new[]
                {
                    $"[white]{Markup.Escape(slot.Name)}[/]",
                    $"[cyan]{slot.SaveFiles.Count}[/]",
                    $"[cyan]{slot.BackupArchives.Count}[/]"
                }))
            .ToList();

        return PromptForTableChoice(
            "[bold cyan]Select a save slot[/]",
            "Use Up/Down arrows, Enter to select, Esc to quit",
            new[] { "Save slot", "Save files", "Backups" },
            choices);
    }

    private static SaveSourceChoice? PromptForSource(SaveSlot slot)
    {
        var options = BuildSourceChoices(slot);

        return PromptForTableChoice(
            $"[bold cyan]Select source for[/] [white]{Markup.Escape(slot.Name)}[/]",
            "Use Up/Down arrows, Enter to restore, Esc to go back",
            new[] { "Source", "Modified", "Size" },
            options);
    }

    private static IReadOnlyList<TableChoice<SaveSourceChoice>> BuildSourceChoices(SaveSlot slot)
    {
        var choices = new List<TableChoice<SaveSourceChoice>>
        {
            new(
                new SaveSourceChoice(
                    SaveSourceKind.Current,
                    null),
                new[]
                {
                    "[green]Current live save[/]",
                    $"[cyan]{slot.SaveFiles.Count} files[/]",
                    "[yellow]Will be backed up first[/]"
                })
        };

        choices.AddRange(slot.BackupArchives.Select(backup => new TableChoice<SaveSourceChoice>(
            new SaveSourceChoice(
                SaveSourceKind.Backup,
                backup),
            new[]
            {
                $"[cyan]{Markup.Escape(backup.FileName)}[/]",
                $"[grey]{backup.LastWriteTime:yyyy-MM-dd HH:mm:ss}[/]",
                $"[grey]{FormatBytes(backup.LengthBytes)}[/]"
            })));

        return choices;
    }

    private static T? PromptForTableChoice<T>(
        string title,
        string prompt,
        IReadOnlyList<string> headers,
        IReadOnlyList<TableChoice<T>> choices)
        where T : class
    {
        if (choices.Count == 0)
        {
            return null;
        }

        var selectedIndex = 0;

        try
        {
            AnsiConsole.Cursor.Hide();

            while (true)
            {
                AnsiConsole.Clear();
                RenderSelectionTable(title, prompt, headers, choices, selectedIndex);

                var key = Console.ReadKey(intercept: true);
                switch (key.Key)
                {
                    case ConsoleKey.UpArrow:
                        selectedIndex = selectedIndex == 0 ? choices.Count - 1 : selectedIndex - 1;
                        break;
                    case ConsoleKey.DownArrow:
                        selectedIndex = selectedIndex == choices.Count - 1 ? 0 : selectedIndex + 1;
                        break;
                    case ConsoleKey.Home:
                        selectedIndex = 0;
                        break;
                    case ConsoleKey.End:
                        selectedIndex = choices.Count - 1;
                        break;
                    case ConsoleKey.Enter:
                        AnsiConsole.Clear();
                        return choices[selectedIndex].Value;
                    case ConsoleKey.Escape:
                    case ConsoleKey.Backspace:
                    case ConsoleKey.Q:
                        AnsiConsole.Clear();
                        return null;
                }
            }
        }
        finally
        {
            AnsiConsole.Cursor.Show();
        }
    }

    private static void RenderSelectionTable<T>(
        string title,
        string prompt,
        IReadOnlyList<string> headers,
        IReadOnlyList<TableChoice<T>> choices,
        int selectedIndex)
        where T : class
    {
        var table = new Table
        {
            Border = TableBorder.Rounded,
            Expand = true,
            ShowRowSeparators = true,
            Title = new TableTitle(title),
            Caption = new TableTitle($"[grey]{Markup.Escape(prompt)}[/]")
        };

        table.AddColumn(new TableColumn(new Markup("[bold]#[/]")));

        foreach (var header in headers)
        {
            table.AddColumn(new TableColumn(new Markup($"[bold]{Markup.Escape(header)}[/]")));
        }

        for (var index = 0; index < choices.Count; index++)
        {
            var row = new List<IRenderable>
            {
                new Markup(StyleCell((index + 1).ToString(), index == selectedIndex))
            };

            row.AddRange(choices[index].Columns.Select(cell => (IRenderable)new Markup(StyleCell(cell, index == selectedIndex))));
            table.AddRow(row.ToArray());
        }

        AnsiConsole.Write(table);
        AnsiConsole.WriteLine();
    }

    private static string StyleCell(string text, bool selected)
    {
        return selected
            ? $"[black on cyan]{text}[/]"
            : text;
    }

    private static void ShowSuccess(string title, params string[] lines)
    {
        ShowMessage(title, Color.Green, lines);
    }

    private static void ShowInfo(string title, params string[] lines)
    {
        ShowMessage(title, Color.Cyan, lines);
    }

    private static void ShowError(string title, params string[] lines)
    {
        ShowMessage(title, Color.Red, lines);
    }

    private static void ShowMessage(string title, Color accent, params string[] lines)
    {
        var content = new Rows(lines.Select(line => (IRenderable)new Markup(Markup.Escape(line))));
        var headerColor = accent == Color.Green ? "green" : accent == Color.Red ? "red" : "cyan";

        AnsiConsole.Write(
            new Panel(content)
                .Header($"[bold {headerColor}]{Markup.Escape(title)}[/]")
                .Border(BoxBorder.Rounded)
                .BorderColor(accent));

        AnsiConsole.WriteLine();
        AnsiConsole.MarkupLine("[grey]Press any key to continue...[/]");
        Console.ReadKey(intercept: true);
        AnsiConsole.Clear();
    }

    private static string FormatBytes(long bytes)
    {
        var units = new[] { "B", "KB", "MB", "GB" };
        var size = (double)bytes;
        var unitIndex = 0;

        while (size >= 1024 && unitIndex < units.Length - 1)
        {
            size /= 1024;
            unitIndex++;
        }

        return unitIndex == 0 ? $"{bytes} {units[unitIndex]}" : $"{size:0.##} {units[unitIndex]}";
    }

    private enum SaveSourceKind
    {
        Current,
        Backup
    }

    private sealed record SaveLocationSearch(string Label, string Path);

    private sealed record SaveLocationCandidate(string SourceLabel, SaveWorkspace Workspace)
    {
        public int TotalSaveFiles => Workspace.Slots.Sum(slot => slot.SaveFiles.Count);
    }

    private sealed record SaveSourceChoice(SaveSourceKind Kind, SaveBackupArchive? BackupArchive);

    private sealed record TableChoice<T>(T Value, IReadOnlyList<string> Columns)
        where T : class;
}
