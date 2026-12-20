using OpenSandbox2D.Arena;
using OpenSandbox2D.Core;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Scenes;

namespace OpenSandbox2D;

/// <summary>
/// Screenshot harness stages for Battle Royale (<c>--ui arena_royale_deploy | arena_royale | arena_royale_map</c>
/// on <c>royale_ribnita</c>): the deploy map, a fight near the storm edge with loot and a chest, and the full map.
/// </summary>
public partial class Game1
{
    private void StageHarnessRoyale(WorldScene world, string variant)
    {
        JoinLocalArenaLobby();
        var cfg = new ArenaMatchConfig(
            Mode: ArenaModeKind.BattleRoyale,
            MapId: world.Map.Id,
            BotCount: 15,
            BotDifficulty: BotDifficulty.Hardened,
            Lighting: ArenaLightingPreset.Day);
        _arenaLobby.Config = cfg;
        _arenaMatch = new ArenaMatchState(cfg, _arenaCatalog, _weapons, _lookCatalog, seed: 42)
        {
            LocalViewerSimId = LocalArenaSimId
        };
        _arenaMatch.InitializeFromLobby(_arenaLobby, world.Map);
        AttachArenaMatchToScene(world);
        var match = _arenaMatch;
        if (match.Royale is not { } royale)
        {
            _log.Error("Harness: map has no Battle Royale data");
            return;
        }
        var key = ArenaCombatant.PlayerKey(LocalArenaSimId);

        if (variant == "deploy")
        {
            match.SetLandingPick(key, _harness.CenterX, _harness.CenterY);
            match.Step(4f, world.Map);
            return;
        }

        // Into the match, then on to the first shrink so the storm has an edge.
        while (match.Phase == ArenaMatchPhase.Warmup)
            match.Step(0.1f, world.Map);
        ProcessArenaMatchEvents(world);
        for (int i = 0; i < 1200 && !(royale.Storm.Phase >= 1 && royale.Storm.Shrinking); i++)
            royale.Step(0.1f);
        for (int i = 0; i < 80; i++)
            royale.Step(0.1f);

        // Stand just inside the zone edge, at the walkable spot nearest the harness centre.
        float best = float.MaxValue, px = _harness.CenterX, py = _harness.CenterY;
        var s = royale.Storm;
        for (int a = 0; a < 720; a++)
        {
            float ang = a / 720f * MathF.Tau;
            float x = s.CenterX + MathF.Cos(ang) * (s.Radius - 40f);
            float y = s.CenterY + MathF.Sin(ang) * (s.Radius - 40f);
            if (!ArenaMatchState.FeetWalkable(world.Map, x, y))
                continue;
            float d = (x - _harness.CenterX) * (x - _harness.CenterX) + (y - _harness.CenterY) * (y - _harness.CenterY);
            if (d < best) { best = d; px = x; py = y; }
        }
        var me = match.FindPlayer(LocalArenaSimId)!;
        me.X = px;
        me.Y = py;
        world.TeleportPlayerFeet(px, py);
        world.CenterCamera(px, py);

        // A carried kit: two guns, ammo, heals.
        var kit = me.Royale!;
        var inv = kit.Inventory;
        inv.Give(RoyaleCatalog.WeaponItemId("rifle", RoyaleRarity.Epic));
        inv.Give(RoyaleCatalog.WeaponItemId("shotgun", RoyaleRarity.Rare));
        inv.Give("br_bandage", 4);
        inv.Give("br_shield_plate", 2);
        kit.Ammo.Add("br_ammo_medium", 84);
        kit.Ammo.Add("br_ammo_shells", 12);
        kit.Ammo.Add("br_ammo_light", 45);
        inv.SelectHotbar(0);
        me.Health = 74;
        me.ArmorHp = 35;
        world.Player.Health.Set(74);

        // Loot on the ground, an opened chest with its burst, and one being opened.
        float ox = MathF.Sign(s.CenterX - px), oy = MathF.Sign(s.CenterY - py);
        royale.World.Spawn(RoyaleCatalog.WeaponItemId("sniper", RoyaleRarity.Legendary), 1, px + 14f, py + 4f, pop: false);
        royale.World.Spawn(RoyaleCatalog.WeaponItemId("smg", RoyaleRarity.Uncommon), 1, px - 40f, py + 26f, pop: false);
        royale.World.Spawn("br_ammo_light", 30, px - 26f, py + 30f, pop: false);
        royale.World.Spawn("br_shield_vest", 1, px + 46f, py - 30f, pop: false);
        royale.World.Spawn("br_medkit", 1, px + 60f, py - 22f, pop: false);
        var opened = royale.World.AddChest("supply_crate", px - 70f * (ox == 0 ? 1 : ox), py - 34f);
        royale.OpenChest(opened, new[] { "br_ammo_medium" });
        opened.OpenAge = 0.25f;
        var closed = royale.World.AddChest("footlocker", px + 64f, py + 34f);
        closed.OpenProgress = 0.35f;
        royale.World.ClearEvents();
        royale.ClearEvents();

        // A bot nearby with a shot fired, so the minimap shows gunfire.
        var bot = match.Combatants.FirstOrDefault(c => c.IsBot && c.Alive);
        if (bot is not null)
        {
            bot.X = px + 150f;
            bot.Y = py - 60f;
            match.Radar.RecordShot(bot.Key, bot.X, bot.Y, _weapons["rifle"]);
            var npc = _arenaBotNpcs.FirstOrDefault(n => n.Id == bot.BotId);
            if (npc is not null)
            {
                npc.X = bot.X - Npc.BodyWidth * 0.5f;
                npc.Y = bot.Y - Npc.BodyHeight;
            }
        }
        var victims = match.Combatants.Where(c => c.IsBot && c.Alive && c != bot).Take(3).ToList();
        if (victims.Count == 3)
        {
            match.RecordKill(victims[0].Key, victims[1].Key, "shotgun");
            match.RecordKill(key, victims[2].Key, "rifle", headshot: true);
        }

        world.Combat.KeepGunDrawn = true;
        var aim = new PlayerIntent(0, 0, 0, false, pointerActive: true,
            pointerX: VirtualWidth / 2f + 80f, pointerY: VirtualHeight / 2f - 30f, aimX: px + 80f, aimY: py - 30f);
        world.Combat.UpdatePointer(aim);
        world.Player.Update(world.Map, aim, 0.016f, Facing.East);

        _royaleHud.Banner("SAFE ZONE SHRINKING", "Get inside the white circle", "violet");
        _royaleHud.Feed("br_ammo_medium", 30);
        _royaleHud.Feed(RoyaleCatalog.WeaponItemId("shotgun", RoyaleRarity.Rare), 1);
        UpdateRoyale(0.016f, world, PlayerIntent.None(0));
        _royaleHud.Tick(0.3f);
        _royaleMapOpen = variant == "map";
        if (variant == "bag")
            OpenRoyaleBag(kit);
    }
}
