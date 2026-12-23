using OpenSandbox2D.Minigames;
using OpenSandbox2D.Scenes;
using OpenSandbox2D.Story;
using OpenSandbox2D.Ui;
using OpenSandbox2D.Ui.Minigames;

namespace OpenSandbox2D;

/// <summary>
/// Story minigames: <c>{"minigame":"safe:barbu"}</c> opens a dial safe from safes.json; any other id is a
/// minigames.json entry whose <c>kind</c> picks the screen. Endings apply that entry's story effects.
/// </summary>
public partial class Game1
{
    private SafeCatalog _safes = SafeCatalog.Empty;
    private MinigameCatalog _minigames = MinigameCatalog.Empty;
    private int _safeSeed;

    private void LoadMinigameCatalogs(string contentRoot)
    {
        _safes = SafeCatalog.LoadFromFile(Path.Combine(contentRoot, "data", "safes.json"));
        _minigames = MinigameCatalog.Merge(
            MinigameCatalog.LoadFromFile(Path.Combine(contentRoot, "data", "minigames.json")),
            MinigameCatalog.LoadFromFile(Path.Combine(contentRoot, "data", "business", "minigames.json")));
    }

    private void StartMinigame(string id)
    {
        if (_scenes.Current is not WorldScene world)
            return;

        if (id.StartsWith("safe:", StringComparison.OrdinalIgnoreCase))
        {
            if (!_safes.TryGet(id[5..], out var safe))
            {
                _log.Error($"Safe not found: {id}");
                return;
            }

            var screen = new SafeScreen(new UiPainter(_sprites), _sfx);
            screen.Open(safe.NewLock(++_safeSeed), safe.TitleEn, safe.HintEn);
            world.OpenMinigame(screen, (outcome, _) =>
            {
                if (outcome == MinigameOutcome.Won)
                    ApplyMinigameEffects(safe.OnOpen);
            });
            return;
        }

        if (!_minigames.TryGet(id, out var def))
        {
            _log.Error($"Minigame not found: {id}");
            return;
        }

        var game = CreateMinigame(def);
        if (game is null)
        {
            _log.Error($"Minigame kind not built: {def.Kind} ({id})");
            return;
        }

        world.OpenMinigame(game, (outcome, score) => FinishMinigame(def, outcome, score));
    }

    private IMinigame? CreateMinigame(MinigameDef def) => def.Kind switch
    {
        "keypad" => new KeypadScreen(new UiPainter(_sprites), _sfx, def.Str("code", "0000"), def.TitleEn, def.HintEn,
            def.Float("lockSeconds", 4f)),
        "queue" => new QueueScreen(new UiPainter(_sprites), _sfx, def.TitleEn, def.Str("window", "WINDOW 7"),
            def.Int("place", 8), def.Float("seconds", 50f), def.Float("serveEvery", 4.2f), ++_safeSeed * 31 + Environment.TickCount % 997),
        "squat" => new SquatScreen(new UiPainter(_sprites), _sfx,
            new SquatSet(def.Int("reps", 8), def.Int("strikes", 3), def.Float("cycle", 1.9f), def.Float("fatigue", 0.06f),
                def.Float("zone", 0.2f), def.Float("zoneShrink", 0.012f), def.Float("minZone", 0.09f), def.Float("rest", 0.45f)),
            def.TitleEn, def.HintEn, ++_safeSeed * 17 + Environment.TickCount % 991),
        "darts" => new DartsScreen(new UiPainter(_sprites), _sfx,
            new DartsMatch(++_safeSeed * 13 + Environment.TickCount % 983, def.Float("drift", 0.42f), def.Float("driftGrow", 0.12f),
                def.Float("steady", 1f)),
            def.TitleEn, def.HintEn, ++_safeSeed * 19 + Environment.TickCount % 977),
        "counter" => CreateCounterShift(def),
        _ => null
    };

    /// <summary>A shift behind the counter of an owned business; products and colours come from business/companies.json.</summary>
    private IMinigame? CreateCounterShift(MinigameDef def)
    {
        var ticker = def.Str("ticker", "");
        if (_businessConfig.Company(ticker) is not { } company)
            return null;
        var name = _marketConfig.Stock(ticker)?.DisplayShortName ?? ticker;
        return new CounterShiftScreen(new UiPainter(_sprites), _sfx, company, name, def.TitleEn, def.HintEn,
            def.Str("rush", "A crowd just walked in."), ++_safeSeed * 23 + Environment.TickCount % 971);
    }

    private void FinishMinigame(MinigameDef def, MinigameOutcome outcome, int score)
    {
        _log.Info($"Minigame {def.Id}: {outcome} ({score})");
        if (outcome == MinigameOutcome.Won)
            RecordBusinessJobScore(def.Id, score);
        switch (outcome)
        {
            case MinigameOutcome.Won:
                if (def.ScoreCash > 0 && score > 0)
                    ApplyMinigameEffects(new StoryEffect[] { new GiveCashEffect(Math.Max(1, score * def.ScoreCash / 100)) });
                ApplyMinigameEffects(def.OnWin);
                break;
            case MinigameOutcome.Lost:
                ApplyMinigameEffects(def.OnLose);
                break;
            case MinigameOutcome.Quit:
                ApplyMinigameEffects(def.OnQuit);
                break;
        }
    }

    /// <summary>Flags go straight into the story state; everything else is carried out by the host.</summary>
    private void ApplyMinigameEffects(IEnumerable<StoryEffect> effects)
    {
        var host = new List<StoryEffect>();
        foreach (var e in effects)
        {
            switch (e)
            {
                case SetFlagEffect set when _storyState is not null:
                    _storyState.SetFlag(set.Flag);
                    break;
                case ClearFlagEffect clear when _storyState is not null:
                    _storyState.ClearFlag(clear.Flag);
                    break;
                case AddStatEffect stat when _storyState is not null:
                    _storyState.AddStat(stat.StatId, stat.Delta);
                    break;
                default:
                    host.Add(e);
                    break;
            }
        }

        ApplyStoryEffects(host, seamless: false);
    }
}
