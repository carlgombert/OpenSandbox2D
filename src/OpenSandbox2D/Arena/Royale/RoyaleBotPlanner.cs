using OpenSandbox2D.Combat;

namespace OpenSandbox2D.Arena;

/// <summary>What a bot did with the loot layer this frame (the host plays sounds and tells guests).</summary>
public readonly record struct RoyaleBotDeed(string BotKey, RoyaleBotDeedKind Kind, string ItemId = "", int ChestId = -1);

public enum RoyaleBotDeedKind
{
    PickedUp,
    OpenedChest,
    Healed
}

/// <summary>
/// The Battle Royale strategy layer for bots (pure, host side). The combat brains know nothing of loot or the
/// storm; this picks where to walk when nothing needs shooting (outrun the storm, loot, hold the safe zone),
/// picks things up, opens chests and heals when it is quiet. The brain reads the goal from the kit.
/// </summary>
public sealed class RoyaleBotPlanner
{
    private const float ThinkInterval = 0.35f;
    private const float LootSearch = 220f;
    private const float ChestSearch = 300f;
    private const float QuietSeconds = 2.5f;
    private const float EnemyCloseForHeal = 170f;
    private const float GiveUpSeconds = 14f;

    private readonly Random _rng;
    private readonly Dictionary<string, PlanState> _state = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<RoyaleBotDeed> _deeds = new();

    public IReadOnlyList<RoyaleBotDeed> Deeds => _deeds;

    public RoyaleBotPlanner(int seed = 977) => _rng = new Random(seed);

    public void Reset() => _state.Clear();

    public void ClearDeeds() => _deeds.Clear();

    /// <summary>
    /// One frame for one living bot. Healing finishes onto the combatant (match regen flow pushes it to the body).
    /// </summary>
    public void Step(float dt, ArenaMatchState match, RoyaleMatch royale, ArenaCombatant bot, IReadOnlyDictionary<string, Weapon> weapons)
    {
        if (bot.Royale is not { } kit || !bot.Alive)
            return;
        if (!_state.TryGetValue(bot.Key, out var st))
        {
            st = new PlanState();
            _state[bot.Key] = st;
        }

        var cat = royale.Catalog;
        float x = bot.X, y = bot.Y;
        var held = kit.BotWeapons(cat, weapons);
        kit.BotArmed = !string.Equals(held.Primary, "combat_knife", StringComparison.OrdinalIgnoreCase);

        float nearestEnemy = NearestEnemyDistance(match, bot);
        bool threatened = bot.TimeSinceDamaged < QuietSeconds || nearestEnemy < EnemyCloseForHeal;
        kit.SinceThreat = threatened ? 0f : kit.SinceThreat + dt;

        // --- Pick up what is underfoot ---
        var item = royale.World.NearestLoot(x, y, RoyaleMatch.LootReach,
            l => l.PickupDelay <= 0f && RoyaleActions.Wants(cat, kit, l.ItemId));
        if (item is not null)
        {
            var got = RoyaleActions.Pickup(royale, kit, item);
            if (got.Took)
                _deeds.Add(new RoyaleBotDeed(bot.Key, RoyaleBotDeedKind.PickedUp, got.ItemId));
        }

        // --- Open a chest it stands at (not while being shot at) ---
        bool busy = false;
        var chest = threatened ? null : royale.World.NearestClosedChest(x, y, RoyaleMatch.ChestReach);
        var tick = RoyaleActions.StepChest(royale, kit, bot.Key, chest, chest is not null, dt);
        if (tick == RoyaleChestTick.Opening)
            busy = true;
        else if (tick == RoyaleChestTick.Opened && chest is not null)
            _deeds.Add(new RoyaleBotDeed(bot.Key, RoyaleBotDeedKind.OpenedChest, chest.Kind, chest.Id));

        // --- Heal or shield up when it is quiet ---
        if (threatened || royale.Storm.IsOutside(x, y))
        {
            kit.CancelUse();
        }
        else if (!busy)
        {
            if (!kit.IsUsing && kit.SinceThreat > 1f && PickHeal(cat, kit, bot) is { } heal)
                RoyaleActions.BeginUse(cat, kit, heal, bot.Health, bot.MaxHealth, bot.ArmorHp);
            if (kit.IsUsing)
            {
                busy = true;
                if (RoyaleActions.StepUse(cat, kit, dt, bot.Health, bot.MaxHealth, bot.ArmorHp, out int h, out int s, out var used))
                {
                    bot.Health = h;
                    bot.ArmorHp = Math.Min(s, bot.MaxArmorHp);
                    _deeds.Add(new RoyaleBotDeed(bot.Key, RoyaleBotDeedKind.Healed, used!.ItemId));
                }
            }
        }
        kit.BotBusy = busy;

        // --- Where to walk ---
        st.Think -= dt;
        st.GoalAge += dt;
        if (st.Think > 0f)
            return;
        st.Think = ThinkInterval + (float)_rng.NextDouble() * 0.1f;
        ChooseGoal(royale, bot, kit, st, cat);
    }

    private void ChooseGoal(RoyaleMatch royale, ArenaCombatant bot, RoyaleKit kit, PlanState st, RoyaleCatalog cat)
    {
        float x = bot.X, y = bot.Y;
        var storm = royale.Storm;

        // 1. The storm: get inside now, or head for the next circle before it closes.
        bool outside = storm.IsOutside(x, y);
        bool nextKnown = !storm.Closed && storm.NextRadius < storm.Radius - 1f;
        bool headInward = nextKnown && storm.DistanceOutsideNext(x, y) > 0f &&
                          (storm.Shrinking || storm.Timer < 22f || storm.DistanceOutsideNext(x, y) > storm.NextRadius);
        if (outside || headInward)
        {
            float cx = outside && !nextKnown ? storm.CenterX : storm.NextX;
            float cy = outside && !nextKnown ? storm.CenterY : storm.NextY;
            float r = outside && !nextKnown ? storm.Radius : storm.NextRadius;
            float dx = x - cx, dy = y - cy;
            float len = MathF.Max(1f, MathF.Sqrt(dx * dx + dy * dy));
            float inset = MathF.Min(len, r * 0.55f);
            SetGoal(kit, st, cx + dx / len * inset, cy + dy / len * inset, -1, urgent: outside || storm.Shrinking);
            return;
        }

        // 2. Loot worth having, inside the safe zone.
        var loot = royale.World.NearestLoot(x, y, LootSearch,
            l => !st.Ignored.Contains(LootKey(l.Id)) && !storm.IsOutside(l.X, l.Y) && RoyaleActions.Wants(cat, kit, l.ItemId));
        if (loot is not null)
        {
            if (TrackGoal(st, LootKey(loot.Id)))
            {
                SetGoal(kit, st, loot.X, loot.Y, LootKey(loot.Id), urgent: false);
                return;
            }
        }

        // 3. An unopened chest.
        var chest = NearestChest(royale, x, y, st);
        if (chest is not null && TrackGoal(st, ChestKey(chest.Id)))
        {
            SetGoal(kit, st, chest.X, chest.Y + 6f, ChestKey(chest.Id), urgent: false);
            return;
        }

        // 4. Roam the safe zone (toward its middle as it gets small).
        float dGoal = (kit.BotGoalX - x) * (kit.BotGoalX - x) + (kit.BotGoalY - y) * (kit.BotGoalY - y);
        kit.BotWanderTimer -= ThinkInterval;
        if (!kit.HasBotGoal || st.GoalId != WanderId || kit.BotWanderTimer <= 0f || dGoal < 24f * 24f)
        {
            float zx = nextKnown ? storm.NextX : storm.CenterX;
            float zy = nextKnown ? storm.NextY : storm.CenterY;
            float zr = (nextKnown ? storm.NextRadius : storm.Radius) * 0.6f;
            zr = MathF.Min(zr, royale.WorldWidth * 0.35f);
            float a = (float)(_rng.NextDouble() * Math.PI * 2);
            float d = MathF.Sqrt((float)_rng.NextDouble()) * zr;
            float gx = Math.Clamp(zx + MathF.Cos(a) * d, royale.TileSize * 3f, royale.WorldWidth - royale.TileSize * 3f);
            float gy = Math.Clamp(zy + MathF.Sin(a) * d, royale.TileSize * 3f, royale.WorldHeight - royale.TileSize * 3f);
            kit.BotWanderTimer = 7f + (float)_rng.NextDouble() * 6f;
            SetGoal(kit, st, gx, gy, WanderId, urgent: false);
        }
        else
        {
            kit.BotGoalUrgent = false;
        }
    }

    private const int WanderId = -2;
    private static int LootKey(int id) => id;
    private static int ChestKey(int id) => -1000 - id;

    /// <summary>False when this goal was chased too long (unreachable): it is ignored from now on.</summary>
    private static bool TrackGoal(PlanState st, int id)
    {
        if (st.GoalId != id)
            return true;
        if (st.GoalAge < GiveUpSeconds)
            return true;
        st.Ignored.Add(id);
        return false;
    }

    private static RoyaleChest? NearestChest(RoyaleMatch royale, float x, float y, PlanState st)
    {
        RoyaleChest? best = null;
        float bestD = ChestSearch * ChestSearch;
        foreach (var c in royale.World.Chests)
        {
            if (c.IsOpen || !c.Landed || st.Ignored.Contains(ChestKey(c.Id)) || royale.Storm.IsOutside(c.X, c.Y))
                continue;
            float dx = c.X - x, dy = c.Y - y;
            float d = dx * dx + dy * dy;
            if (d < bestD)
            {
                bestD = d;
                best = c;
            }
        }
        return best;
    }

    private static void SetGoal(RoyaleKit kit, PlanState st, float gx, float gy, int id, bool urgent)
    {
        float moved = (kit.BotGoalX - gx) * (kit.BotGoalX - gx) + (kit.BotGoalY - gy) * (kit.BotGoalY - gy);
        if (!kit.HasBotGoal || st.GoalId != id || moved > 16f * 16f)
        {
            kit.BotGoalChanged = true;
            if (st.GoalId != id)
                st.GoalAge = 0f;
        }
        kit.HasBotGoal = true;
        kit.BotGoalX = gx;
        kit.BotGoalY = gy;
        kit.BotGoalUrgent = urgent;
        st.GoalId = id;
    }

    /// <summary>The heal that fits best: shields first when health is fine, a medkit when badly hurt.</summary>
    private static string? PickHeal(RoyaleCatalog cat, RoyaleKit kit, ArenaCombatant bot)
    {
        string? best = null;
        int bestScore = 0;
        foreach (var def in cat.Consumables)
        {
            if (!kit.Inventory.Has(def.ItemId) || !RoyaleConsumables.CanUse(def, bot.Health, bot.MaxHealth, bot.ArmorHp))
                continue;
            var (h, s) = RoyaleConsumables.Apply(def, bot.Health, bot.MaxHealth, bot.ArmorHp);
            int gain = (h - bot.Health) + (s - bot.ArmorHp);
            // Prefer the item that wastes least of itself, then the quicker one.
            int score = gain * 10 - (int)(def.UseSeconds * 4f);
            if (score > bestScore)
            {
                bestScore = score;
                best = def.ItemId;
            }
        }
        return bestScore >= 60 ? best : null;
    }

    private static float NearestEnemyDistance(ArenaMatchState match, ArenaCombatant self)
    {
        float best = float.MaxValue;
        foreach (var c in match.Combatants)
        {
            if (!c.Alive || c.Departed || ReferenceEquals(c, self))
                continue;
            float dx = c.X - self.X, dy = c.Y - self.Y;
            float d = dx * dx + dy * dy;
            if (d < best) best = d;
        }
        return best == float.MaxValue ? best : MathF.Sqrt(best);
    }

    private sealed class PlanState
    {
        public float Think;
        public float GoalAge;
        public int GoalId = int.MinValue;
        public readonly HashSet<int> Ignored = new();
    }
}
