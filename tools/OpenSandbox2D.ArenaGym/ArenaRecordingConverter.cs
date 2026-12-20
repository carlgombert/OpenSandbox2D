using System.Text.Json;
using System.Text.Json.Serialization;
using OpenSandbox2D.Arena;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;

namespace OpenSandbox2D.ArenaGym;

/// <summary>
/// <c>--convert-recordings &lt;recordingsDir&gt; &lt;outDir&gt;</c>: turns arena match recordings (the game's
/// <c>recordings/arena/*.jsonl</c>) into imitation data for layout-2 policies. Each match is replayed on the real
/// battleground geometry (walls and prop hitboxes as the game plays them) and, at the policy's decision rate,
/// writes the observation a neural bot would have had in the local player's place (sensing, enemy memory,
/// wall rays, cover features, legal-action mask) and the policy action that best reproduces what the player did.
/// <para>Output: <c>obs.f32</c> (N x ObsDim float32), <c>act.i32</c> (N x 3: move, aim, combat), <c>life.i32</c>
/// (N: life index, for recurrent sequences), <c>meta.json</c> (per match: mode, map, opponents, label counts and
/// how the player used walls and props).</para>
/// </summary>
public static class ArenaRecordingConverter
{
    private const float DecisionDt = ArenaHeadlessSim.DecisionDt;
    private const float CoverProbeRange = 400f;

    public static int Run(string repoRoot, string[] args)
    {
        if (args.Length < 3)
        {
            Console.Error.WriteLine("Usage: --convert-recordings <recordingsDir> <outDir>");
            return 1;
        }
        string inDir = args[1], outDir = args[2];
        Directory.CreateDirectory(outDir);

        var data = Path.Combine(repoRoot, "content", "data");
        var catalog = ArenaCatalog.LoadFromDataDir(data);
        var weapons = WeaponCatalog.LoadFromFile(Path.Combine(data, "weapons.json"));
        var propDefs = PropAtlas.LoadDefMap(Path.Combine(repoRoot, "content", "props"));
        var maps = new Dictionary<string, TileMap>(StringComparer.OrdinalIgnoreCase);
        TileMap MapFor(string id) => maps.TryGetValue(id, out var m) ? m
            : maps[id] = MapLoader.LoadFromFile(Path.Combine(repoRoot, "content", "maps", id + ".json"), propDefs);

        using var obsOut = new BinaryWriter(File.Create(Path.Combine(outDir, "obs.f32")));
        using var actOut = new BinaryWriter(File.Create(Path.Combine(outDir, "act.i32")));
        using var lifeOut = new BinaryWriter(File.Create(Path.Combine(outDir, "life.i32")));
        var matches = new List<object>();
        int total = 0, lifeIndex = 0;

        foreach (var file in Directory.EnumerateFiles(inDir, "*.jsonl").Order(StringComparer.Ordinal))
        {
            // Battle Royale recordings live in their own folder and are not training data; skip any that strayed here.
            if (Path.GetFileName(file).Contains($"_{OpenSandbox2D.Arena.ArenaModeKind.BattleRoyale}_", StringComparison.Ordinal))
            {
                Console.WriteLine($"{Path.GetFileName(file)}: skipped (Battle Royale)");
                continue;
            }
            var result = ConvertOne(file, catalog, weapons, MapFor, obsOut, actOut, lifeOut, ref lifeIndex);
            matches.Add(result.Meta);
            total += result.Decisions;
            Console.WriteLine($"{Path.GetFileName(file)}: {result.Decisions} decisions{(result.Skipped is { } why ? $" (skipped: {why})" : "")}");
        }

        File.WriteAllText(Path.Combine(outDir, "meta.json"), JsonSerializer.Serialize(new
        {
            format = 1,
            obsDim = ArenaNeuralObsV2.Dim,
            layout = 2,
            decisionDt = DecisionDt,
            decisions = total,
            lives = lifeIndex,
            actionHeads = new[] { ArenaNeuralPolicy.MoveActions, ArenaNeuralPolicy.AimActions, ArenaNeuralPolicy.CombatActions },
            matches
        }, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"{total} decisions from {matches.Count} recordings -> {outDir}");
        return 0;
    }

    private sealed record Converted(int Decisions, object Meta, string? Skipped);

    private static Converted ConvertOne(
        string file, ArenaCatalog catalog, IReadOnlyDictionary<string, Weapon> weapons, Func<string, TileMap> mapFor,
        BinaryWriter obsOut, BinaryWriter actOut, BinaryWriter lifeOut, ref int lifeIndex)
    {
        var lines = new List<JsonElement>();
        foreach (var l in File.ReadLines(file))
        {
            if (l.Length == 0) continue;
            try { lines.Add(JsonDocument.Parse(l).RootElement); }
            catch (JsonException) { break; }   // a line cut off by a crash ends the usable data
        }
        string name = Path.GetFileName(file);
        object Skip(string why) => new { file = name, skipped = why };
        if (lines.Count == 0 || lines[0].GetProperty("type").GetString() != "header")
            return new Converted(0, Skip("no header"), "no header");

        var header = lines[0];
        var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true, Converters = { new JsonStringEnumConverter() } };
        var config = header.GetProperty("config").Deserialize<ArenaMatchConfig>(opts)!;
        string localKey = header.GetProperty("localKey").GetString() ?? "";
        var map = mapFor(config.MapId);
        var fighters = header.GetProperty("fighters").EnumerateArray().ToList();

        // Rebuild the match: the same humans and bots, with the recorded teams, loadouts and roles.
        var lobby = new ArenaLobbyState { Config = config };
        foreach (var f in fighters.Where(f => f.GetProperty("key").GetString()!.StartsWith("p:")))
        {
            int simId = int.Parse(f.GetProperty("key").GetString()![2..]);
            lobby.JoinOrUpdate(simId, f.GetProperty("name").GetString() ?? "Player", LoadoutOf(f));
        }
        var match = new ArenaMatchState(config, catalog, weapons, looks: null, seed: 1);
        match.InitializeFromLobby(lobby, map);
        foreach (var f in fighters)
        {
            var c = match.Find(f.GetProperty("key").GetString());
            if (c is null)
                return new Converted(0, Skip("fighters differ from the rebuilt match"), "fighters differ from the rebuilt match");
            c.Team = Enum.Parse<ArenaTeam>(f.GetProperty("team").GetString()!);
            c.Loadout = LoadoutOf(f);
            c.IsManhuntHunter = f.GetProperty("hunter").GetBoolean();
        }
        var me = match.Find(localKey);
        if (me is null || match.Combatants.Count != fighters.Count)
            return new Converted(0, Skip("local player not found"), "local player not found");

        var brain = new ArenaBotBrain(seed: 1);
        var body = new Npc("replay_human", me.Name, me.Name, map.Id, 2, 2, map.TileSize, dialogueId: "", colorKey: "sky",
            panic: PanicKind.Fight, isBackground: false, maxHealth: me.MaxHealth, spriteId: "player")
        { IsDynamic = true, ArenaTeam = (int)me.Team };

        var frames = lines.Where(l => l.GetProperty("type").GetString() == "frame").ToList();
        var events = lines.Where(l => l.GetProperty("type").GetString() is "event" or "shot").ToList();
        int ev = 0;
        var obs = new float[ArenaNeuralObsV2.Dim];
        var counts = new int[3][] { new int[ArenaNeuralPolicy.MoveActions], new int[ArenaNeuralPolicy.AimActions], new int[ArenaNeuralPolicy.CombatActions] };
        var cover = new CoverStats();
        var aimErr = new List<float>();
        int decisions = 0, illegal = 0;
        bool wasAlive = false;
        int sinceLife = 0;
        float prevT = frames.Count > 0 ? frames[0].GetProperty("t").GetSingle() : 0f;
        var nav = new OpenSandbox2D.NpcAi.NavGrid(map);

        for (int i = 0; i < frames.Count; i++)
        {
            var f = frames[i];
            float t = f.GetProperty("t").GetSingle();
            float dt = Math.Clamp(t - prevT, 0.001f, 0.25f);
            prevT = t;
            var phase = Enum.Parse<ArenaMatchPhase>(f.GetProperty("phase").GetString()!);
            match.ApplyReplayClock(phase, f.GetProperty("timeLeft").GetSingle(), f.GetProperty("round").GetInt32(),
                f.GetProperty("alpha").GetInt32(), f.GetProperty("bravo").GetInt32());
            ApplyFighters(match, f, localKey);

            bool lifeStartEvent = false;
            for (; ev < events.Count && events[ev].GetProperty("t").GetSingle() <= t; ev++)
                lifeStartEvent |= ApplyEvent(match, events[ev], localKey);
            match.Radar.Step(dt, false, localKey, me.Team, config.IsTeamMode, match.Combatants);

            bool alive = me.Alive && phase == ArenaMatchPhase.Playing;
            if (!alive) { wasAlive = false; continue; }
            bool lifeStart = !wasAlive || lifeStartEvent;
            if (lifeStart) { lifeIndex++; sinceLife = 0; }
            wasAlive = true;

            body.X = me.X - Npc.BodyWidth * 0.5f;
            body.Y = me.Y - Npc.BodyHeight;
            var mine = f.GetProperty("me");
            var input = f.GetProperty("in");
            float aim = AimOf(input, me);
            me.AimAngle = aim;
            brain.ObserveRecorded(map, match, catalog.Bots, weapons, body, me, dt, aim,
                mine.GetProperty("ammo").GetInt32(), mine.GetProperty("reloading").GetBoolean(), lifeStart, obs);

            // One decision every DecisionDt (two frames at 20 Hz), labelled from what the player did next.
            if (sinceLife++ % 2 != 0 || i + 2 >= frames.Count) continue;
            var f1 = frames[i + 1]; var f2 = frames[i + 2];
            var in1 = f1.GetProperty("in"); var in2 = f2.GetProperty("in");
            if (!StillAlive(f2, localKey)) continue;
            string w0 = mine.GetProperty("w").GetString() ?? "", w2 = f2.GetProperty("me").GetProperty("w").GetString() ?? "";
            bool swapped = !string.Equals(w0, w2, StringComparison.OrdinalIgnoreCase)
                           && config.Mode is not (ArenaModeKind.GunGame or ArenaModeKind.Manhunt);
            var label = brain.LabelRecorded(body,
                in2.GetProperty("mx").GetInt32(), in2.GetProperty("my").GetInt32(),
                AimOfAt(in2, f2, localKey, me),
                in1.GetProperty("fire").GetBoolean() || in2.GetProperty("fire").GetBoolean(),
                in1.GetProperty("reload").GetBoolean() || in2.GetProperty("reload").GetBoolean(),
                swapped,
                in1.GetProperty("streak").GetBoolean() || in2.GetProperty("streak").GetBoolean(),
                DecisionDt);

            foreach (var v in obs) obsOut.Write(v);
            actOut.Write(label.Move); actOut.Write(label.Aim); actOut.Write(label.Combat);
            lifeOut.Write(lifeIndex);
            decisions++;
            counts[0][label.Move]++; counts[1][label.Aim]++; counts[2][label.Combat]++;
            aimErr.Add(label.AimErrorRadians);
            if (obs[ArenaNeuralObsV2.MaskMoveOffset + label.Move] <= 0.5f ||
                obs[ArenaNeuralObsV2.MaskAimOffset + label.Aim] <= 0.5f ||
                obs[ArenaNeuralObsV2.MaskCombatOffset + label.Combat] <= 0.5f)
                illegal++;
            cover.Add(match, nav, me, obs, label);
        }

        aimErr.Sort();
        var meta = new
        {
            file = name,
            mode = config.Mode.ToString(),
            map = config.MapId,
            opponents = config.BotDifficulty.ToString(),
            bots = config.BotCount,
            role = header.GetProperty("role").GetString(),
            hunter = me.IsManhuntHunter,
            decisions,
            labelsWithAnIllegalHead = illegal,
            aimLabelErrorDegMedian = aimErr.Count > 0 ? MathF.Round(aimErr[aimErr.Count / 2] * 180f / MathF.PI, 2) : 0f,
            moveCounts = counts[0],
            aimCounts = counts[1],
            combatCounts = counts[2],
            wallsAndProps = cover.Summary()
        };
        return new Converted(decisions, meta, null);
    }

    private static LoadoutDef LoadoutOf(JsonElement f) => new(
        "recorded", "recorded",
        f.GetProperty("primary").GetString() ?? "",
        f.GetProperty("secondary").GetString() ?? "",
        f.GetProperty("perk").GetString() ?? "");

    private static void ApplyFighters(ArenaMatchState match, JsonElement frame, string localKey)
    {
        var mine = frame.GetProperty("me");
        foreach (var x in frame.GetProperty("f").EnumerateArray())
        {
            var c = match.Find(x.GetProperty("k").GetString());
            if (c is null) continue;
            c.X = x.GetProperty("x").GetSingle();
            c.Y = x.GetProperty("y").GetSingle();
            c.AimAngle = x.GetProperty("a").GetSingle();
            c.Alive = x.GetProperty("alive").GetBoolean();
            c.Health = x.GetProperty("hp").GetInt32();
            c.ArmorHp = x.GetProperty("ar").GetInt32();
            c.Kills = x.GetProperty("kills").GetInt32();
            c.Deaths = x.GetProperty("deaths").GetInt32();
            c.CurrentStreak = x.GetProperty("streak").GetInt32();
            c.GunGameTier = x.GetProperty("tier").GetInt32();
            c.SpawnProtection = x.GetProperty("prot").GetBoolean() ? 0.5f : 0f;
            c.IsManhuntHunter = x.GetProperty("hunter").GetBoolean();
            string w = x.GetProperty("w").GetString() ?? "";
            var (pri, sec) = match.EffectiveWeaponsFor(c);
            if (string.Equals(w, sec, StringComparison.OrdinalIgnoreCase) && !string.Equals(w, pri, StringComparison.OrdinalIgnoreCase))
                c.ActivePrimary = false;
            else if (string.Equals(w, pri, StringComparison.OrdinalIgnoreCase))
                c.ActivePrimary = true;
            var bodyJson = c.Key == localKey ? mine.GetProperty("body")
                : x.TryGetProperty("body", out var b) && b.ValueKind == JsonValueKind.Object ? b : default;
            if (bodyJson.ValueKind == JsonValueKind.Object)
            {
                int severed = bodyJson.GetProperty("severed").GetInt32();
                const int arms = (int)(DismemberedParts.LeftArm | DismemberedParts.RightArm);
                c.BodySpeedScale = bodyJson.GetProperty("speedScale").GetSingle();
                c.Disarmed = (severed & arms) == arms;
                c.OneArmed = (severed & arms) != 0 && !c.Disarmed;
                c.Bleeding = bodyJson.GetProperty("bleeding").GetBoolean();
            }
        }
    }

    /// <summary>Applies one recorded event or shot. Returns true when it starts a new life of the local player.</summary>
    private static bool ApplyEvent(ArenaMatchState match, JsonElement e, string localKey)
    {
        if (e.GetProperty("type").GetString() == "shot")
        {
            match.RecordShotForRadar(e.GetProperty("k").GetString()!, e.GetProperty("x").GetSingle(),
                e.GetProperty("y").GetSingle(), e.GetProperty("w").GetString() ?? "");
            return false;
        }
        string kind = e.GetProperty("kind").GetString() ?? "";
        string? actor = e.TryGetProperty("actor", out var a) ? a.GetString() : null;
        string? target = e.TryGetProperty("target", out var tg) ? tg.GetString() : null;
        int value = e.TryGetProperty("value", out var v) ? v.GetInt32() : 0;
        var killer = match.Find(actor);
        switch (kind)
        {
            case "CombatantKilled":
                var victim = match.Find(target);
                if (killer is not null && victim is not null && killer != victim &&
                    !(match.Config.HasTeams && killer.Team != ArenaTeam.None && killer.Team == victim.Team))
                    killer.KillsByVictim[victim.Key] = killer.KillsOn(victim.Key) + 1;
                if (victim is not null)
                    victim.UavReady = victim.FlakReady = victim.MortarReady = false;
                return false;
            case "StreakEarned" when killer is not null:
                SetStreak(killer, value, true);
                return false;
            case "StreakActivated" when killer is not null:
                SetStreak(killer, value, false);
                return false;
            case "CombatantRespawned":
                return actor == localKey;
            default:
                return false;
        }
    }

    private static void SetStreak(ArenaCombatant c, int kind, bool ready)
    {
        switch ((ArenaStreakKind)kind)
        {
            case ArenaStreakKind.UavRecon: c.UavReady = ready; break;
            case ArenaStreakKind.HeavyFlakVest: c.FlakReady = ready; break;
            case ArenaStreakKind.MortarStrike: c.MortarReady = ready; break;
        }
    }

    private static float AimOf(JsonElement input, ArenaCombatant me) =>
        MathF.Atan2(input.GetProperty("ay").GetSingle() - me.Y, input.GetProperty("ax").GetSingle() - me.X);

    private static float AimOfAt(JsonElement input, JsonElement frame, string localKey, ArenaCombatant fallback)
    {
        foreach (var x in frame.GetProperty("f").EnumerateArray())
            if (x.GetProperty("k").GetString() == localKey)
                return MathF.Atan2(input.GetProperty("ay").GetSingle() - x.GetProperty("y").GetSingle(),
                                   input.GetProperty("ax").GetSingle() - x.GetProperty("x").GetSingle());
        return AimOf(input, fallback);
    }

    private static bool StillAlive(JsonElement frame, string localKey)
    {
        foreach (var x in frame.GetProperty("f").EnumerateArray())
            if (x.GetProperty("k").GetString() == localKey)
                return x.GetProperty("alive").GetBoolean();
        return false;
    }

    /// <summary>How the player used walls and props, measured at each decision on the real geometry.</summary>
    private sealed class CoverStats
    {
        private int _n, _hidden, _coverTowardThreat, _blockedByProp, _blockedByWall, _moveCover, _hurt, _hurtHidden, _reloads, _reloadsHidden;

        public void Add(ArenaMatchState match, OpenSandbox2D.NpcAi.NavGrid nav, ArenaCombatant me, float[] obs, ArenaBotBrain.RecordedAction act)
        {
            var enemies = match.Combatants.Where(c => c != me && c.Alive &&
                (!match.Config.HasTeams || me.Team == ArenaTeam.None || c.Team != me.Team)).ToList();
            var near = enemies.Where(c => Dist(c, me) < CoverProbeRange).ToList();
            if (near.Count == 0) return;
            _n++;
            float ey = -8f;   // chest height above the feet
            bool hidden = near.All(c => !nav.HasClearSight(me.X, me.Y + ey, c.X, c.Y + ey));
            if (hidden) _hidden++;
            if (obs[63] > 0.5f) _coverTowardThreat++;
            var n = near.MinBy(c => Dist(c, me))!;
            if (!nav.HasClearSight(me.X, me.Y + ey, n.X, n.Y + ey))
            {
                bool tile = BulletSweep.SegmentTiles(nav.Map, nav.IsBulletBlockedTile, me.X, me.Y + ey, n.X, n.Y + ey, out _, out _, out _, out _, out _);
                if (tile) _blockedByWall++; else _blockedByProp++;
            }
            bool hurt = me.Health < me.MaxHealth / 2;
            if (hurt) { _hurt++; if (hidden) _hurtHidden++; }
            if (act.Combat == ArenaNeuralPolicy.CombatReload) { _reloads++; if (hidden) _reloadsHidden++; }
            if (act.Move < 8)
            {
                // Did the chosen direction step toward a wall or prop (a ray in that direction shorter than 48 px)?
                int ray = (int)MathF.Round(act.Move * 12f / 8f) % 12;
                if (obs[47 + ray] < 48f / ArenaNeuralObs.MaxRaycastDist) _moveCover++;
            }
        }

        private static float Dist(ArenaCombatant a, ArenaCombatant b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
        private static double P(int a, int b) => b == 0 ? 0 : Math.Round(100.0 * a / b, 1);

        public object Summary() => new
        {
            decisionsWithEnemyWithin400px = _n,
            hiddenFromAllNearbyEnemiesPct = P(_hidden, _n),
            inCoverFromThreatPct = P(_coverTowardThreat, _n),
            sightToNearestBlockedByPropPct = P(_blockedByProp, _n),
            sightToNearestBlockedByWallPct = P(_blockedByWall, _n),
            hiddenWhenHurtPct = P(_hurtHidden, _hurt),
            reloadsWhileHiddenPct = P(_reloadsHidden, _reloads),
            movesTowardAdjacentWallOrPropPct = P(_moveCover, _n)
        };
    }
}
