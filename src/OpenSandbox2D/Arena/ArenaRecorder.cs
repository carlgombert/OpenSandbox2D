using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using OpenSandbox2D.Combat;

namespace OpenSandbox2D.Arena;

/// <summary>The local player's controls for one frame. Presses between two samples are merged, so a tap is never lost.</summary>
public readonly record struct ArenaInputSample(
    int MoveX, int MoveY, float AimX, float AimY, bool Fire, bool Reload, int WeaponSlot,
    int HotbarScroll, bool QuickMelee, bool ActivateStreak, bool Sprint);

/// <summary>The local player's gun and body, which the match state does not hold.</summary>
public readonly record struct ArenaLocalSample(
    string? WeaponId, int Ammo, int MagazineSize, bool Reloading, bool GunDrawn, ArenaBodySample Body);

/// <summary>Injuries of one fighter.</summary>
public readonly record struct ArenaBodySample(
    int Head, int Torso, int LeftArm, int RightArm, int LeftLeg, int RightLeg,
    int Severed, bool Bleeding, float SpeedScale)
{
    public static ArenaBodySample From(BodyDamageState b) => new(
        b.HeadDamage, b.TorsoDamage, b.LeftArmDamage, b.RightArmDamage, b.LeftLegDamage, b.RightLegDamage,
        (int)b.Severed, b.IsBleeding, b.MoveSpeedScale);
}

/// <summary>
/// Writes one arena match as JSON Lines: a header, then a frame every <see cref="SampleInterval"/> seconds of the
/// whole match state and the local player's controls, plus match events and gunshots as they happen. The
/// recording holds raw state rather than a network observation, so any later observation layout can be rebuilt
/// from it. A "map" line holds the battleground's walls and exact prop hitboxes as the game plays them (see
/// <see cref="ArenaMapGeometry"/>), and a "solids" line follows if the hitboxes ever change. Lines are kept in memory and handed to the writer as whole lines every <see cref="FlushInterval"/>
/// seconds, so a crash or force quit loses at most that much and leaves complete lines behind (a reader should
/// still skip a final line cut off mid-write). An "end" line marks a match that closed normally.
/// Pure C#: the caller supplies the writer and the samples.
/// </summary>
public sealed class ArenaRecorder : IDisposable
{
    /// <summary>2: adds the "map" line (walls and prop hitboxes) and "solids" lines.</summary>
    public const int FormatVersion = 2;
    public const float SampleInterval = 0.05f;
    public const float FlushInterval = 1f;

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly TextWriter _writer;
    private readonly StringBuilder _pending = new();
    private float _time;
    private float _sinceSample;
    private float _sinceFlush;
    private bool _ended;

    // Controls merged since the last frame
    private bool _fire, _reload, _melee, _streak, _sprint;
    private int _slot, _scroll;

    public ArenaRecorder(TextWriter writer) => _writer = writer;

    /// <summary>Set when a write fails; the recorder then stays silent instead of breaking the match.</summary>
    public Exception? Fault { get; private set; }
    public bool Ended => _ended;
    public int FramesWritten { get; private set; }

    public void Begin(ArenaMatchState match, string role, string localKey, DateTime startedUtc)
    {
        Write(new
        {
            type = "header",
            format = FormatVersion,
            sampleHz = (int)MathF.Round(1f / SampleInterval),
            startedUtc = startedUtc.ToString("o"),
            role,
            localKey,
            config = match.Config,
            fighters = match.Combatants.Select(c => new
            {
                key = c.Key,
                name = c.Name,
                botId = c.BotId,
                team = c.Team,
                hunter = c.IsManhuntHunter,
                primary = c.Loadout.PrimaryWeaponId,
                secondary = c.Loadout.SecondaryWeaponId,
                perk = c.Loadout.PerkId,
                maxHealth = c.MaxHealth
            })
        });
        Flush();
    }

    /// <summary>Call once per game frame. Writes a frame when a sample is due.</summary>
    public void Tick(float dt, ArenaMatchState match, in ArenaInputSample input, in ArenaLocalSample local,
        Func<string, ArenaBodySample?> botBody)
    {
        if (_ended) return;
        _time += dt;
        _sinceSample += dt;
        _sinceFlush += dt;
        _fire |= input.Fire;
        _reload |= input.Reload;
        _melee |= input.QuickMelee;
        _streak |= input.ActivateStreak;
        _sprint |= input.Sprint;
        if (input.WeaponSlot != 0) _slot = input.WeaponSlot;
        _scroll += input.HotbarScroll;

        if (_sinceSample >= SampleInterval)
        {
            _sinceSample %= SampleInterval;
            WriteFrame(match, input, local, botBody);
        }
        if (_sinceFlush >= FlushInterval)
        {
            _sinceFlush = 0f;
            Flush();
        }
    }

    public void RecordEvents(IReadOnlyList<ArenaMatchEvent> events)
    {
        if (_ended) return;
        foreach (var e in events)
        {
            if (e.Kind == ArenaMatchEventKind.CountdownTick) continue;
            Write(new
            {
                type = "event",
                t = R3(_time),
                kind = e.Kind,
                actor = Nullify(e.ActorKey),
                target = Nullify(e.TargetKey),
                detail = Nullify(e.Detail),
                value = e.Value,
                x = R1(e.X),
                y = R1(e.Y)
            });
        }
    }

    /// <summary>The battleground's collision geometry. Written once, as soon as the match's map is loaded.</summary>
    public void RecordMap(ArenaMapGeometry geometry)
    {
        if (_ended) return;
        Write(new
        {
            type = "map",
            t = R3(_time),
            id = geometry.Id,
            width = geometry.Width,
            height = geometry.Height,
            tileSize = geometry.TileSize,
            legend = "# wall, ~ solid tile bullets pass through, . floor; props are in solids as [x, y, w, h]",
            walls = geometry.Walls,
            solids = geometry.Solids,
            props = geometry.Props
        });
    }

    /// <summary>The prop hitboxes changed during the match (moving solids): the full new list.</summary>
    public void RecordSolids(IReadOnlyList<float[]> solids)
    {
        if (_ended) return;
        Write(new { type = "solids", t = R3(_time), solids });
    }

    public void RecordShot(string shooterKey, float x, float y, string weaponId)
    {
        if (_ended) return;
        Write(new { type = "shot", t = R3(_time), k = shooterKey, x = R1(x), y = R1(y), w = weaponId });
    }

    /// <summary>Writes the end line and flushes. Later calls do nothing.</summary>
    public void End(string reason, ArenaMatchState? match)
    {
        if (_ended) return;
        Write(new
        {
            type = "end",
            t = R3(_time),
            reason,
            alpha = match?.AlphaScore,
            bravo = match?.BravoScore,
            fighters = match?.Combatants.Select(c => new { k = c.Key, kills = c.Kills, deaths = c.Deaths })
        });
        _ended = true;
        Flush();
    }

    public void Dispose()
    {
        try { _writer.Dispose(); }
        catch (Exception ex) { Fault ??= ex; }
    }

    private void WriteFrame(ArenaMatchState match, in ArenaInputSample input, in ArenaLocalSample local,
        Func<string, ArenaBodySample?> botBody)
    {
        var fighters = new List<object>(match.Combatants.Count);
        foreach (var c in match.Combatants)
        {
            fighters.Add(new
            {
                k = c.Key,
                x = R1(c.X),
                y = R1(c.Y),
                a = R3(c.AimAngle),
                alive = c.Alive,
                hp = c.Health,
                ar = c.ArmorHp,
                w = match.ActiveWeaponIdFor(c),
                kills = c.Kills,
                deaths = c.Deaths,
                streak = c.CurrentStreak,
                tier = c.GunGameTier,
                prot = c.SpawnProtection > 0f,
                hunter = c.IsManhuntHunter,
                body = c.IsBot ? botBody(c.BotId!) : null
            });
        }

        Write(new
        {
            type = "frame",
            t = R3(_time),
            phase = match.Phase,
            timeLeft = R1(match.TimeRemaining),
            round = match.RoundNumber,
            alpha = match.AlphaScore,
            bravo = match.BravoScore,
            @in = new
            {
                mx = input.MoveX,
                my = input.MoveY,
                ax = R1(input.AimX),
                ay = R1(input.AimY),
                fire = _fire,
                reload = _reload,
                slot = _slot,
                scroll = _scroll,
                melee = _melee,
                streak = _streak,
                sprint = _sprint
            },
            me = new
            {
                w = local.WeaponId,
                ammo = local.Ammo,
                mag = local.MagazineSize,
                reloading = local.Reloading,
                drawn = local.GunDrawn,
                body = local.Body
            },
            f = fighters
        });
        FramesWritten++;
        _fire = _reload = _melee = _streak = _sprint = false;
        _slot = 0;
        _scroll = 0;
    }

    private void Write(object line)
    {
        if (Fault is not null) return;
        try { _pending.Append(JsonSerializer.Serialize(line, Json)).Append('\n'); }
        catch (Exception ex) { Fault = ex; }
    }

    private void Flush()
    {
        if (Fault is not null) return;
        try
        {
            _writer.Write(_pending.ToString());
            _writer.Flush();
        }
        catch (Exception ex) { Fault = ex; }
        finally { _pending.Clear(); }
    }

    private static string? Nullify(string s) => string.IsNullOrEmpty(s) ? null : s;
    private static float R1(float v) => MathF.Round(v, 1);
    private static float R3(float v) => MathF.Round(v, 3);
}
