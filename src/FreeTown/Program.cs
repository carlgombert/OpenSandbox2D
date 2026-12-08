using FreeTown.Debug;
using FreeTown.Rendering;

if (args is ["--gen-ground-fx"])
{
    var root = FindRepoRoot();
    Palette.Load(Path.Combine(root, "content", "data", "palette.json"));
    var cfg = RenderFxConfig.LoadFromFile(Path.Combine(root, "content", "data", "render_fx.json"));
    var tilesDir = Path.Combine(root, "content", "tiles");
    foreach (var (key, count) in cfg.VariantCounts)
    {
        if (!cfg.VariantAccents.TryGetValue(key, out var accents))
            throw new InvalidDataException($"Missing variantAccents for '{key}'.");
        var fill = $"{key}_fill";
        TileVariantGenerator.WriteVariantsForFill(tilesDir, fill, count, accents);
        Console.WriteLine($"Wrote {fill} variants x{count}");
    }

    DecalGenerator.WriteAll(Path.Combine(root, "content", "decals"));
    Console.WriteLine("Wrote decals");
    return 0;
}

if (!HarnessArgs.TryParse(args, out var harness, out var error))
{
    Console.Error.WriteLine(error);
    return error == HarnessArgs.HelpText ? 0 : 1;
}

using var game = new FreeTown.Game1(harness);
game.Run();
return game.HarnessExitCode;

static string FindRepoRoot()
{
    var dir = new DirectoryInfo(AppContext.BaseDirectory);
    while (dir is not null)
    {
        if (File.Exists(Path.Combine(dir.FullName, "FreeTown.sln")) ||
            File.Exists(Path.Combine(dir.FullName, "AGENTS.md")))
            return dir.FullName;
        dir = dir.Parent;
    }

    return Directory.GetCurrentDirectory();
}
