namespace OpenSandbox2D.Debug;

/// <summary>CLI for headless screenshot / contact-sheet / pixel-snap check. No MonoGame types.</summary>
public sealed class HarnessArgs
{
    public enum Mode
    {
        Interactive,
        Shot,
        ContactSheet,
        CheckPixelSnap
    }

    public Mode RunMode { get; init; } = Mode.Interactive;
    public string MapId { get; init; } = "";
    public float CenterX { get; init; }
    public float CenterY { get; init; }
    public string OutPath { get; init; } = "";
    public float? Hour { get; init; }
    public float? Daylight { get; init; }
    /// <summary>Optional season override for headless shots: "spring|summer|fall|winter[:day]".</summary>
    public string? Season { get; init; }
    /// <summary>Optional weather override for headless shots: "clear|overcast|rain|heavy|storm|fog|snow[:flash|dry]".</summary>
    public string? Weather { get; init; }
    public int Scale { get; init; } = 1;
    /// <summary>Open a casino table or the factory line before the shot: "blackjack|roulette|slots|factory[:step]|aquarium:exhibit[:step]" (factory steps: intro|run|amend|ledger).</summary>
    public string? Casino { get; init; }
    /// <summary>Show the HUD and stage a screen: hud | bag | shop | ticket | read | slots | decorate | dialogue[:npc].</summary>
    public string? Ui { get; init; }
    /// <summary>Front-end menu to stage: title, title:load, title:new, title:settings, pause, pause:save, pause:load, pause:settings, pause:controls.</summary>
    public string? Menu { get; init; }
    /// <summary>Fire a weapon before the shot: "pistol|shotgun|rifle[:seconds]".</summary>
    public string? Combat { get; init; }
    /// <summary>Stage a grab/throw scene before the shot: "carry|midflight|hit|chicken|body".</summary>
    public string? Throw { get; init; }
    /// <summary>Fish on the map's spot before the shot: ready|charge|cast|wait|bite|reel|catch.</summary>
    public string? Fishing { get; init; }
    /// <summary>Body pose lineup: comma-separated sprite ids, each optionally <c>@limbs</c> (larm+rarm+lleg+rleg).</summary>
    public string? Poses { get; init; }
    /// <summary>Kill the player for a screenshot: weapon[:head|body|leg|blast[:seconds]].</summary>
    public string? Death { get; init; }
    /// <summary>Melee showcase or move screenshot: showcase|strike|kick|guard|clinch|suplex|throw|ko.</summary>
    public string? Melee { get; init; }
    /// <summary>Run a cutscene to a timestamp before the shot: "train:from:to[:seconds]" or "id[:seconds]".</summary>
    public string? Cutscene { get; init; }
    /// <summary>Run the NPC AI for this many game seconds at <see cref="Hour"/> before the shot (to see schedules play out).</summary>
    public float? Settle { get; init; }
    /// <summary>Story flags to set before the shot (comma-separated), to stage a mission state.</summary>
    public IReadOnlyList<string> Flags { get; init; } = Array.Empty<string>();
    public IReadOnlyDictionary<string, bool> FxOverrides { get; init; } =
        new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

    public static bool TryParse(string[] args, out HarnessArgs harness, out string? error)
    {
        harness = new HarnessArgs();
        error = null;
        if (args.Length == 0)
            return true;

        var i = 0;
        var a = args[i];
        if (a == "--shot")
        {
            if (i + 3 >= args.Length)
            {
                error = "Usage: --shot <mapId> <centerX>,<centerY> <outPath.png> [--hour H] [--scale N] [--ui SCREEN] [--fx name=on|off,...]";
                return false;
            }

            var mapId = args[++i];
            var center = args[++i];
            var outPath = args[++i];
            if (!TryParseCenter(center, out var cx, out var cy))
            {
                error = $"Invalid center '{center}' (expected x,y).";
                return false;
            }

            float? hour = null;
            float? daylight = null;
            string? season = null;
            string? weather = null;
            var scale = 1;
            string? casino = null;
            string? ui = null;
            string? menu = null;
            string? combat = null;
            string? throwMode = null;
            string? fishing = null;
            string? poses = null;
            string? death = null;
            string? melee = null;
            string? cutscene = null;
            float? settle = null;
            var flags = new List<string>();
            var fx = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

            while (i + 1 < args.Length && args[i + 1].StartsWith("--", StringComparison.Ordinal))
            {
                var flag = args[++i];
                if (flag == "--hour")
                {
                    if (i + 1 >= args.Length || !float.TryParse(args[++i], out var h))
                    {
                        error = "--hour requires a number.";
                        return false;
                    }

                    hour = h;
                }
                else if (flag == "--daylight")
                {
                    if (i + 1 >= args.Length || !float.TryParse(args[++i], out var d))
                    {
                        error = "--daylight requires a number 0..1.";
                        return false;
                    }

                    daylight = Math.Clamp(d, 0f, 1f);
                }
                else if (flag == "--season")
                {
                    if (i + 1 >= args.Length)
                    {
                        error = "--season requires spring|summer|fall|winter[:day].";
                        return false;
                    }

                    season = args[++i];
                }
                else if (flag == "--weather")
                {
                    if (i + 1 >= args.Length)
                    {
                        error = "--weather requires clear|overcast|rain|heavy|storm|fog|snow[:flash|dry].";
                        return false;
                    }

                    weather = args[++i];
                }
                else if (flag == "--scale")
                {
                    if (i + 1 >= args.Length || !int.TryParse(args[++i], out scale) || scale < 1)
                    {
                        error = "--scale requires an integer >= 1.";
                        return false;
                    }
                }
                else if (flag == "--casino")
                {
                    if (i + 1 >= args.Length)
                    {
                        error = "--casino requires blackjack|roulette|slots|factory[:step]|aquarium:exhibit[:step].";
                        return false;
                    }

                    casino = args[++i];
                }
                else if (flag == "--ui")
                {
                    if (i + 1 >= args.Length)
                    {
                        error = "--ui requires hud|bag|wardrobe|barber|clothes|shop|ticket|read|slots|decorate|dialogue[:npc].";
                        return false;
                    }

                    ui = args[++i];
                }
                else if (flag == "--menu")
                {
                    if (i + 1 >= args.Length)
                    {
                        error = "--menu requires title[:load|new|settings] or pause[:save|load|settings|controller|bindings|controls|stats].";
                        return false;
                    }

                    menu = args[++i];
                }
                else if (flag == "--combat")
                {
                    if (i + 1 >= args.Length)
                    {
                        error = "--combat requires pistol|shotgun|rifle[:seconds].";
                        return false;
                    }

                    combat = args[++i];
                }
                else if (flag == "--throw")
                {
                    if (i + 1 >= args.Length)
                    {
                        error = "--throw requires carry|midflight|hit|chicken|body.";
                        return false;
                    }

                    throwMode = args[++i];
                }
                else if (flag == "--poses")
                {
                    if (i + 1 >= args.Length)
                    {
                        error = "--poses requires sprite[@larm+rarm+lleg+rleg],...";
                        return false;
                    }

                    poses = args[++i];
                }
                else if (flag == "--death")
                {
                    if (i + 1 >= args.Length)
                    {
                        error = "--death requires weapon[:head|body|leg|blast[:seconds]].";
                        return false;
                    }

                    death = args[++i];
                }
                else if (flag == "--melee")
                {
                    if (i + 1 >= args.Length)
                    {
                        error = "--melee requires showcase|strike|kick|guard|clinch|suplex|throw|ko.";
                        return false;
                    }

                    melee = args[++i];
                }
                else if (flag == "--fishing")
                {
                    if (i + 1 >= args.Length)
                    {
                        error = "--fishing requires ready|charge|cast|wait|bite|reel|catch.";
                        return false;
                    }

                    fishing = args[++i];
                }
                else if (flag == "--cutscene")
                {
                    if (i + 1 >= args.Length)
                    {
                        error = "--cutscene requires train:from:to[:seconds] or id[:seconds].";
                        return false;
                    }

                    cutscene = args[++i];
                }
                else if (flag == "--settle")
                {
                    if (i + 1 >= args.Length ||
                        !float.TryParse(args[++i], System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture, out var s) || s < 0f)
                    {
                        error = "--settle requires a number of seconds >= 0.";
                        return false;
                    }

                    settle = s;
                }
                else if (flag == "--flags")
                {
                    if (i + 1 >= args.Length)
                    {
                        error = "--flags requires a comma-separated list of story flags.";
                        return false;
                    }

                    flags.AddRange(args[++i].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
                }
                else if (flag == "--fx")
                {
                    if (i + 1 >= args.Length)
                    {
                        error = "--fx requires name=on|off,...";
                        return false;
                    }

                    if (!TryParseFx(args[++i], fx, out error))
                        return false;
                }
                else
                {
                    error = $"Unknown flag after --shot: {flag}";
                    return false;
                }
            }

            harness = new HarnessArgs
            {
                RunMode = Mode.Shot,
                MapId = mapId,
                CenterX = cx,
                CenterY = cy,
                OutPath = outPath,
                Hour = hour,
                Daylight = daylight,
                Season = season,
                Weather = weather,
                Scale = scale,
                Casino = casino,
                Ui = ui,
                Menu = menu,
                Combat = combat,
                Throw = throwMode,
                Fishing = fishing,
                Poses = poses,
                Death = death,
                Melee = melee,
                Cutscene = cutscene,
                Settle = settle,
                Flags = flags,
                FxOverrides = fx
            };
            return true;
        }

        if (a == "--contact-sheet")
        {
            if (i + 1 >= args.Length)
            {
                error = "Usage: --contact-sheet <outPath.png>";
                return false;
            }

            harness = new HarnessArgs
            {
                RunMode = Mode.ContactSheet,
                OutPath = args[++i]
            };
            return true;
        }

        if (a == "--check-pixel-snap")
        {
            var outPath = i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal)
                ? args[++i]
                : Path.Combine("screenshots", "pixel_snap_check.png");
            harness = new HarnessArgs
            {
                RunMode = Mode.CheckPixelSnap,
                MapId = "town_center",
                CenterX = 240,
                CenterY = 135,
                OutPath = outPath,
                Scale = 1
            };
            return true;
        }

        if (a is "-h" or "--help")
        {
            error = HelpText;
            return false;
        }

        error = $"Unknown argument: {a}";
        return false;
    }

    public const string HelpText =
        """
        OpenSandbox2D harness:
          --shot <mapId> <centerX>,<centerY> <outPath.png> [--hour H] [--season spring|summer|fall|winter[:day]] [--weather clear|overcast|rain|heavy|storm|fog|snow[:flash|dry]] [--daylight 0..1] [--scale N] [--fx name=on|off,...] [--casino blackjack|roulette|slots|factory[:step]|aquarium:exhibit[:step]] [--ui hud|bag|shop|ticket|read|slots|decorate|sleep|dialogue[:npc]] [--combat weapon[:seconds]] [--settle seconds] [--flags a,b,...] [--poses sprite[@limbs],...] [--death weapon[:head|body|leg|blast[:seconds]]]
          --contact-sheet <outPath.png>
          --check-pixel-snap [outPath.png]
        """;

    private static bool TryParseCenter(string text, out float x, out float y)
    {
        x = y = 0;
        var parts = text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2)
            return false;
        return float.TryParse(parts[0], out x) && float.TryParse(parts[1], out y);
    }

    private static bool TryParseFx(string text, Dictionary<string, bool> dest, out string? error)
    {
        error = null;
        foreach (var piece in text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var eq = piece.IndexOf('=');
            if (eq <= 0)
            {
                error = $"Invalid --fx entry '{piece}' (expected name=on|off).";
                return false;
            }

            var name = piece[..eq].Trim();
            var val = piece[(eq + 1)..].Trim();
            if (string.Equals(val, "on", StringComparison.OrdinalIgnoreCase))
                dest[name] = true;
            else if (string.Equals(val, "off", StringComparison.OrdinalIgnoreCase))
                dest[name] = false;
            else
            {
                error = $"Invalid --fx value '{val}' for '{name}' (use on|off).";
                return false;
            }
        }

        return true;
    }
}
