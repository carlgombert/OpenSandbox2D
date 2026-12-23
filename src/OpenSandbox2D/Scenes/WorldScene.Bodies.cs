using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Rendering;

namespace OpenSandbox2D.Scenes;

/// <summary>Body animation: once a frame, after everyone has moved, every animator looks at what its body did.</summary>
public sealed partial class WorldScene
{
    private readonly HashSet<Npc> _bodiesTicked = new(ReferenceEqualityComparer.Instance);

    /// <param name="everyone">Every NPC in the world (other maps too: a LAN host sends their frames to guests there).</param>
    public void TickBodies(float dt, IReadOnlyList<Npc> everyone)
    {
        if (_combat.Frozen)
            dt = 0f;   // hit-stop holds the pose

        _player.Anim.Tick(dt, _player.AnimInput);
        if (_player.Anim is { Running: true, Footfall: true })
            _combat.Fx.FootDust(_player.X + Player.BodyWidth / 2f, _player.Y + Player.BodyHeight, _player.Anim.DirX, _player.Anim.DirY);

        _bodiesTicked.Clear();
        foreach (var npc in everyone)
            TickNpcBody(npc, dt);
        foreach (var npc in _npcs)
            TickNpcBody(npc, dt);
    }

    /// <summary>Seconds a dead player lies where they fell before getting up at the spawn.</summary>
    public const float RespawnSeconds = 5f;

    /// <summary>Counts down while the player lies dead (outside the arena and the scripted respawns).</summary>
    private float _deathTimer;

    public bool IsPlayerDowned => _deathTimer > 0f;

    /// <summary>Respawn countdown for the HUD, whichever system downed the player; null while alive.</summary>
    private float? RespawnSecondsLeft =>
        IsPlayerDowned ? _deathTimer
        : IsEncounterPlayerDown ? _encounterRun!.RespawnTimer
        : null;   // the aquarium defense and the arena draw their own countdowns

    private float RespawnSecondsTotal =>
        IsPlayerDowned ? RespawnSeconds
        : IsEncounterPlayerDown ? OpenSandbox2D.Combat.Encounters.EncounterRun.RespawnSeconds
        : 0f;

    private void TickDeath(float dt)
    {
        if (!IsPlayerDowned)
            return;
        _deathTimer -= dt;
        if (_deathTimer > 0f)
            return;
        _deathTimer = 0f;
        _player.SetPosition(_spawnX, _spawnY);
        _player.Health.ReviveFull();   // body damage resets and the player gets up (Health.Revived)
        _meleeSim.ResetActor(PlayerMeleeId);
        _combat.Reset();
        _footsteps.Reset();
    }

    /// <summary>A body that takes a hit and lives flinches.</summary>
    private void FlinchFrom(in CombatEvent e)
    {
        switch (e.Kind)
        {
            case CombatEventKind.NpcHit when e.Npc is { IsDead: false } npc && !e.PostMortem:
                npc.Anim.Flinch();
                break;
            case CombatEventKind.PlayerHit when !e.Deferred:   // a deferred hit flinches when the host confirms it
                _player.Anim.Flinch();
                break;
        }
    }

    /// <summary>The weapon the player can actually hold: none with both arms gone or while carrying an object.</summary>
    private Combat.Weapon? HandsFor(Combat.Weapon? weapon) =>
        _player.BodyDamage.IsDisarmed || IsPlayerCarrying ? null : weapon;

    private void TickNpcBody(Npc npc, float dt)
    {
        if (!_bodiesTicked.Add(npc) || npc.Anim.IsRemote || npc.IsDead || npc.InBed || npc.BeingCarried || npc.IsProneAlive)
            return;
        npc.Anim.Tick(dt, npc.AnimInput);
        if (npc.Anim is { Running: true, Footfall: true } &&
            string.Equals(npc.MapId, _map.Id, StringComparison.OrdinalIgnoreCase))
            _combat.Fx.FootDust(npc.X + Npc.BodyWidth / 2f, npc.Y + Npc.BodyHeight, npc.Anim.DirX, npc.Anim.DirY);
    }

    /// <summary>
    /// Harness: every sheet column in every facing, one block of four rows per sprite, around (cx, cy).
    /// <paramref name="spec"/>: comma-separated sprite ids, each optionally <c>@larm+rarm+lleg+rleg</c> to show limb loss.
    /// </summary>
    public void DebugStagePoses(string spec, float cx, float cy)
    {
        var facings = new[] { Facing.South, Facing.East, Facing.West, Facing.North };
        var entries = spec.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        const float colStep = 18f;
        const float rowStep = 26f;
        var left = cx - (BodyFrames.Count - 1) * colStep / 2f;
        var top = cy - (entries.Length * 4 - 1) * rowStep / 2f;
        _player.SetPosition(-200f, -200f);
        for (var e = 0; e < entries.Length; e++)
        {
            var parts = entries[e].Split('@', 2);
            var limbs = parts.Length > 1 ? ParseLimbs(parts[1]) : DismemberedParts.None;
            for (var d = 0; d < 4; d++)
            for (var c = 0; c < BodyFrames.Count; c++)
            {
                var npc = new Npc($"pose_{e}_{d}_{c}", "", "", _map.Id, 0, 0, _map.TileSize, "", "steel", spriteId: parts[0])
                {
                    IsDynamic = true
                };
                npc.X = left + c * colStep - Npc.BodyWidth / 2f;
                npc.Y = top + (e * 4 + d) * rowStep - Npc.BodyHeight;
                npc.BodyDamage.SetSeveredLimbs(limbs);
                npc.Anim.SetRemote(BodyFrames.Pack(c, 0), facings[d]);
                _npcWorld.AddDynamicNpc(npc);
            }
        }

        RefreshVisibleNpcs();
    }

    /// <summary>
    /// Harness: kill the player where they stand with <c>weapon[:head|body|leg|blast[:seconds]]</c>, then run the
    /// world on so the gore lands, the body falls and the respawn countdown shows.
    /// </summary>
    public bool DebugStageDeath(string spec, float cx, float cy, IReadOnlyDictionary<string, Weapon> weapons)
    {
        var parts = spec.Split(':');
        if (!weapons.TryGetValue(parts[0], out var weapon))
            return false;
        var where = parts.Length > 1 ? parts[1] : "head";
        var seconds = parts.Length > 2 && float.TryParse(parts[2], System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var s) ? s : 0.8f;

        _player.SetPosition(cx - Player.BodyWidth / 2f, cy - Player.BodyHeight / 2f);
        var footX = _player.X + Player.BodyWidth / 2f;
        var footY = _player.Y + Player.BodyHeight;
        if (where == "blast")
        {
            _combat.System.ResolveExplosion(footX, footY, MathF.Max(40f, weapon.BlastRadius),
                Math.Max(145, weapon.BlastDamage), 0.65f, weapon.Id, -1, isRemote: false, fromAlly: false,
                _map, _npcs, _player, directPlayer: true, ownerNpcId: "__harness");
        }
        else
        {
            _combat.System.DebugShootPlayer(_player, weapon.Id, where switch { "head" => -7f, "leg" => 6f, _ => 0f });
        }

        const float dt = 1f / 60f;
        for (var t = 0f; t < seconds; t += dt)
        {
            StepCombat(OpenSandbox2D.Core.PlayerIntent.None(_player.PlayerId), dt);
            TickBodies(dt, _npcWorld.All);
        }

        return true;
    }

    private static DismemberedParts ParseLimbs(string text)
    {
        var parts = DismemberedParts.None;
        foreach (var name in text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            parts |= name switch
            {
                "larm" => DismemberedParts.LeftArm,
                "rarm" => DismemberedParts.RightArm,
                "lleg" => DismemberedParts.LeftLeg,
                "rleg" => DismemberedParts.RightLeg,
                _ => DismemberedParts.None
            };
        }

        return parts;
    }
}
