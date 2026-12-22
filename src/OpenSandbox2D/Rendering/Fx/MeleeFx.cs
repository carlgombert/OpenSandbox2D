using OpenSandbox2D.Audio;
using OpenSandbox2D.Combat.Melee;

namespace OpenSandbox2D.Rendering.Fx;

public enum MeleeBurstKind : byte
{
    Hit,
    Counter,
    Block,
    Slam,
    Ko,
    BreakFree
}

public sealed class MeleeBurstFx
{
    public MeleeBurstKind Kind;
    public float X;
    public float Y;
    public float DirX;
    public float DirY;
    public float Life;
    public float MaxLife;
    public float Radius;
    public float Age01 => MaxLife <= 0f ? 1f : Math.Clamp(1f - Life / MaxLife, 0f, 1f);
}

public sealed class MeleeArcFx
{
    public MeleeMove Move;
    public float X;
    public float Y;
    public float DirX;
    public float DirY;
    public float Life;
    public float MaxLife;
    public float Reach;
    public float Age01 => MaxLife <= 0f ? 1f : Math.Clamp(1f - Life / MaxLife, 0f, 1f);
}

public sealed class MeleeDustFx
{
    public float X;
    public float Y;
    public float Life;
    public float MaxLife;
    public float MaxRadius;
    public float Age01 => MaxLife <= 0f ? 1f : Math.Clamp(1f - Life / MaxLife, 0f, 1f);
}

/// <summary>
/// Transient visual and audio feedback for melee combat: hit bursts, motion arcs, landing dust rings,
/// silhouette flashes and synthesized SFX.
/// </summary>
public sealed class MeleeFx
{
    private readonly ISfxSink? _sfx;
    private readonly List<MeleeBurstFx> _bursts = new();
    private readonly List<MeleeArcFx> _arcs = new();
    private readonly List<MeleeDustFx> _dusts = new();
    private readonly Dictionary<string, (float Timer, bool Block)> _flashes = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<MeleeBurstFx> Bursts => _bursts;
    public IReadOnlyList<MeleeArcFx> Arcs => _arcs;
    public IReadOnlyList<MeleeDustFx> Dusts => _dusts;
    public float Clock { get; private set; }

    public MeleeFx(ISfxSink? sfx = null)
    {
        _sfx = sfx;
    }

    public bool TryGetFlash(string actorId, out float intensity, out bool isBlock)
    {
        if (_flashes.TryGetValue(actorId, out var entry) && entry.Timer > 0f)
        {
            intensity = Math.Clamp(entry.Timer / 0.14f, 0f, 1f);
            isBlock = entry.Block;
            return true;
        }

        intensity = 0f;
        isBlock = false;
        return false;
    }

    public void Handle(IReadOnlyList<MeleeEvent> events, CameraFeel? camera = null)
    {
        for (var i = 0; i < events.Count; i++)
        {
            var e = events[i];
            if (e.Trauma > 0f)
                camera?.AddTrauma(e.Trauma);

            switch (e.Kind)
            {
                case MeleeEventKind.Swing:
                    if (MeleeMoves.IsStrike(e.Move) || e.Move == MeleeMove.Shove || e.Move == MeleeMove.Grab)
                    {
                        _arcs.Add(new MeleeArcFx
                        {
                            Move = e.Move,
                            X = e.X,
                            Y = e.Y,
                            DirX = e.DirX,
                            DirY = e.DirY,
                            Life = 0.13f,
                            MaxLife = 0.13f,
                            Reach = e.Move == MeleeMove.Kick ? 15f : e.Move == MeleeMove.Hook ? 14f : 11f
                        });
                        _sfx?.Play(WorldSfx.MeleeWhoosh, 0.55f);
                    }
                    break;

                case MeleeEventKind.Hit:
                {
                    var isCounter = e.Result == HitResult.Counter;
                    var heavy = isCounter || e.Move is MeleeMove.Hook or MeleeMove.Kick or MeleeMove.Knee or MeleeMove.GroundPound or MeleeMove.Tackle;
                    _bursts.Add(new MeleeBurstFx
                    {
                        Kind = isCounter ? MeleeBurstKind.Counter : MeleeBurstKind.Hit,
                        X = e.X,
                        Y = e.Y - 9f,
                        DirX = e.DirX,
                        DirY = e.DirY,
                        Life = heavy ? 0.18f : 0.13f,
                        MaxLife = heavy ? 0.18f : 0.13f,
                        Radius = isCounter ? 9f : (heavy ? 7.5f : 5.5f)
                    });
                    if (e.OtherId is not null)
                        _flashes[e.OtherId] = (0.14f, false);
                    _sfx?.Play(heavy ? WorldSfx.MeleeHeavy : WorldSfx.MeleeHit, heavy ? 0.85f : 0.72f);
                    break;
                }

                case MeleeEventKind.Blocked:
                    _bursts.Add(new MeleeBurstFx
                    {
                        Kind = MeleeBurstKind.Block,
                        X = e.X,
                        Y = e.Y - 9f,
                        DirX = e.DirX,
                        DirY = e.DirY,
                        Life = 0.14f,
                        MaxLife = 0.14f,
                        Radius = 6f
                    });
                    if (e.OtherId is not null)
                        _flashes[e.OtherId] = (0.11f, true);
                    _sfx?.Play(WorldSfx.MeleeBlock, 0.7f);
                    break;

                case MeleeEventKind.Grabbed:
                    _dusts.Add(new MeleeDustFx { X = e.X, Y = e.Y, Life = 0.18f, MaxLife = 0.18f, MaxRadius = 6f });
                    _sfx?.Play(WorldSfx.MeleeGrab, 0.75f);
                    break;

                case MeleeEventKind.BreakFree:
                    _bursts.Add(new MeleeBurstFx
                    {
                        Kind = MeleeBurstKind.BreakFree,
                        X = e.X,
                        Y = e.Y - 8f,
                        DirX = e.DirX,
                        DirY = e.DirY,
                        Life = 0.18f,
                        MaxLife = 0.18f,
                        Radius = 8f
                    });
                    _sfx?.Play(WorldSfx.MeleeBlock, 0.75f);
                    break;

                case MeleeEventKind.Thrown:
                    _dusts.Add(new MeleeDustFx { X = e.X, Y = e.Y, Life = 0.22f, MaxLife = 0.22f, MaxRadius = 8f });
                    _sfx?.Play(WorldSfx.MeleeWhoosh, 0.78f);
                    break;

                case MeleeEventKind.Landed:
                    _bursts.Add(new MeleeBurstFx
                    {
                        Kind = MeleeBurstKind.Slam,
                        X = e.X,
                        Y = e.Y - 2f,
                        DirX = e.DirX,
                        DirY = e.DirY,
                        Life = 0.22f,
                        MaxLife = 0.22f,
                        Radius = e.Move == MeleeMove.Suplex ? 12f : 9f
                    });
                    _dusts.Add(new MeleeDustFx
                    {
                        X = e.X,
                        Y = e.Y,
                        Life = 0.3f,
                        MaxLife = 0.3f,
                        MaxRadius = e.Move == MeleeMove.Suplex ? 15f : 11f
                    });
                    _flashes[e.ActorId] = (0.15f, false);
                    _sfx?.Play(WorldSfx.MeleeSlam, 0.9f);
                    break;

                case MeleeEventKind.KnockedDown:
                    _dusts.Add(new MeleeDustFx { X = e.X, Y = e.Y, Life = 0.24f, MaxLife = 0.24f, MaxRadius = 9f });
                    break;

                case MeleeEventKind.KnockedOut:
                    _bursts.Add(new MeleeBurstFx
                    {
                        Kind = MeleeBurstKind.Ko,
                        X = e.X,
                        Y = e.Y - 7f,
                        DirX = e.DirX,
                        DirY = e.DirY,
                        Life = 0.28f,
                        MaxLife = 0.28f,
                        Radius = 11f
                    });
                    _dusts.Add(new MeleeDustFx { X = e.X, Y = e.Y, Life = 0.32f, MaxLife = 0.32f, MaxRadius = 11f });
                    if (!string.IsNullOrEmpty(e.ActorId))
                        _flashes[e.ActorId] = (0.18f, false);
                    _sfx?.Play(WorldSfx.MeleeKo, 0.9f);
                    break;

                case MeleeEventKind.Dodged:
                    _dusts.Add(new MeleeDustFx { X = e.X, Y = e.Y, Life = 0.16f, MaxLife = 0.16f, MaxRadius = 6f });
                    _sfx?.Play(WorldSfx.MeleeWhoosh, 0.4f);
                    break;
            }
        }
    }

    public void Update(float dt)
    {
        if (dt <= 0f)
            return;
        Clock += dt;

        for (var i = _bursts.Count - 1; i >= 0; i--)
        {
            _bursts[i].Life -= dt;
            if (_bursts[i].Life <= 0f)
                _bursts.RemoveAt(i);
        }

        for (var i = _arcs.Count - 1; i >= 0; i--)
        {
            _arcs[i].Life -= dt;
            if (_arcs[i].Life <= 0f)
                _arcs.RemoveAt(i);
        }

        for (var i = _dusts.Count - 1; i >= 0; i--)
        {
            _dusts[i].Life -= dt;
            if (_dusts[i].Life <= 0f)
                _dusts.RemoveAt(i);
        }

        if (_flashes.Count > 0)
        {
            List<string>? remove = null;
            foreach (var kv in _flashes)
            {
                var next = kv.Value.Timer - dt;
                if (next <= 0f)
                    (remove ??= new List<string>()).Add(kv.Key);
                else
                    _flashes[kv.Key] = (next, kv.Value.Block);
            }

            if (remove is not null)
            {
                for (var i = 0; i < remove.Count; i++)
                    _flashes.Remove(remove[i]);
            }
        }
    }

    public void Reset()
    {
        _bursts.Clear();
        _arcs.Clear();
        _dusts.Clear();
        _flashes.Clear();
    }
}
