namespace OpenSandbox2D.Factory;

public enum ShiftPhase
{
    Running,
    /// <summary>Belt stopped while a new memo rule is read.</summary>
    Amendment,
    Over
}

public enum ShiftEndReason
{
    None,
    TimeUp,
    /// <summary>Too many reprimands.</summary>
    SentHome,
    WalkedOff
}

/// <summary>
/// One sorting shift, host-side and deterministic for a given <see cref="Random"/>. Items ride the
/// belt to the diverter and drop into whichever chute <see cref="Gate"/> points at; the memo decides
/// whether that was right. The belt speeds up over the shift and amendments arrive on schedule.
/// </summary>
public sealed class FactoryShift
{
    private readonly FactoryConfig _config;
    private readonly Random _rng;
    private readonly List<BeltItem> _items = new();
    private readonly List<ShiftEvent> _events = new();
    private float _spawnTimer = 0.5f;
    private float _pause;
    private int _nextAmendment;
    private int _serial;

    public FactoryShift(FactoryConfig config, SortMemo memo, int number, Random rng)
    {
        _config = config;
        _rng = rng;
        Memo = memo;
        Number = number;
    }

    public int Number { get; }
    public SortMemo Memo { get; }
    public ShiftPhase Phase { get; private set; } = ShiftPhase.Running;
    public ShiftEndReason EndReason { get; private set; }
    public SortBin Gate { get; set; } = SortBin.Press;
    public IReadOnlyList<BeltItem> Items => _items;
    public float BeltLength => _config.BeltLength;

    /// <summary>Seconds of belt time worked (pauses excluded).</summary>
    public float Elapsed { get; private set; }
    public float Remaining => Math.Max(0f, _config.ShiftSeconds - Elapsed);
    public float Progress => Math.Clamp(Elapsed / _config.ShiftSeconds, 0f, 1f);
    /// <summary>Seconds left on the current amendment pause.</summary>
    public float PauseLeft => Phase == ShiftPhase.Amendment ? _pause : 0f;

    public float Speed => Lerp(_config.SpeedStart, _config.SpeedEnd, Progress);
    public float SpawnInterval => Lerp(_config.SpawnStart, _config.SpawnEnd, Progress);

    public int Correct { get; private set; }
    public int Mistakes { get; private set; }
    public int Streak { get; private set; }
    public int BestStreak { get; private set; }
    /// <summary>Gross pay earned on the line, before fines.</summary>
    public int Wages { get; private set; }
    public int Fines { get; private set; }

    public int MaxStrikes => _config.MaxStrikes;
    public int StreakStepSize => _config.StreakStep;
    public int MaxMultiplier => _config.MaxMultiplier;
    public float AmendmentPause => _config.AmendmentPause;
    public int Plan => _config.Plan;
    public int PlanPercent => Correct * 100 / _config.Plan;
    public int Multiplier => MultiplierFor(Streak);

    public int MultiplierFor(int streak) =>
        1 + Math.Min(streak / _config.StreakStep, _config.MaxMultiplier - 1);

    /// <summary>Advance the shift. The returned list is reused and only valid until the next call.</summary>
    public IReadOnlyList<ShiftEvent> Update(float dt)
    {
        _events.Clear();
        if (Phase == ShiftPhase.Over || dt <= 0f)
            return _events;

        if (Phase == ShiftPhase.Amendment)
        {
            _pause -= dt;
            if (_pause <= 0f)
                Phase = ShiftPhase.Running;
            return _events;
        }

        Elapsed = Math.Min(_config.ShiftSeconds, Elapsed + dt);
        if (TryAmend())
            return _events;

        var speed = Speed;
        foreach (var item in _items)
        {
            item.X += speed * dt;
            item.Age += dt;
        }

        while (_items.Count > 0 && _items[0].X >= _config.BeltLength)
        {
            var item = _items[0];
            _items.RemoveAt(0);
            Sort(item);
            if (Phase == ShiftPhase.Over)
                return _events;
        }

        _spawnTimer -= dt;
        if (_spawnTimer <= 0f && (_items.Count == 0 || _items[^1].X >= _config.MinGap))
        {
            Spawn();
            _spawnTimer = SpawnInterval;
        }

        if (Elapsed >= _config.ShiftSeconds)
            End(ShiftEndReason.TimeUp);
        return _events;
    }

    /// <summary>Space during an amendment: get back to work early.</summary>
    public void SkipAmendment()
    {
        if (Phase == ShiftPhase.Amendment)
        {
            _pause = 0f;
            Phase = ShiftPhase.Running;
        }
    }

    public void WalkOff()
    {
        if (Phase != ShiftPhase.Over)
            End(ShiftEndReason.WalkedOff);
    }

    private bool TryAmend()
    {
        while (_nextAmendment < _config.Amendments.Count && Progress >= _config.Amendments[_nextAmendment])
        {
            _nextAmendment++;
            var rule = MemoBuilder.PickEffective(_config, Memo, _rng);
            if (rule is null)
                continue;
            Memo.Amend(rule);
            Phase = ShiftPhase.Amendment;
            _pause = _config.AmendmentPause;
            _events.Add(new ShiftEvent(ShiftEventKind.Amendment, Rule: rule));
            return true;
        }

        return false;
    }

    private void Sort(BeltItem item)
    {
        var rule = Memo.ResolveRule(item.Def.Tags);
        var bin = Gate;
        if (bin == rule.Bin)
        {
            var before = Multiplier;
            Correct++;
            Streak++;
            BestStreak = Math.Max(BestStreak, Streak);
            var pay = _config.PayPerItem * Multiplier;
            Wages += pay;
            _events.Add(new ShiftEvent(ShiftEventKind.Sorted, item, bin, rule.Bin, rule, pay));
            if (Multiplier > before)
                _events.Add(new ShiftEvent(ShiftEventKind.MultiplierUp));
            return;
        }

        Mistakes++;
        Streak = 0;
        Fines += _config.Fine;
        _events.Add(new ShiftEvent(ShiftEventKind.Sorted, item, bin, rule.Bin, rule, -_config.Fine));
        if (Mistakes >= _config.MaxStrikes)
            End(ShiftEndReason.SentHome);
    }

    private void Spawn()
    {
        var pool = _config.Items;
        if (Memo.Rules.Count > 0 && _rng.NextDouble() < _config.FocusChance)
        {
            var focused = pool.Where(i => Memo.Rules.Any(r => r.Matches(i.Tags))).ToList();
            if (focused.Count > 0)
                pool = focused;
        }

        _items.Add(new BeltItem(++_serial, PickWeighted(pool)));
    }

    private SortItemDef PickWeighted(IReadOnlyList<SortItemDef> pool)
    {
        var total = pool.Sum(i => i.Weight);
        var roll = _rng.Next(total);
        foreach (var item in pool)
        {
            roll -= item.Weight;
            if (roll < 0)
                return item;
        }

        return pool[^1];
    }

    private void End(ShiftEndReason reason)
    {
        Phase = ShiftPhase.Over;
        EndReason = reason;
        _items.Clear();
        _events.Add(new ShiftEvent(ShiftEventKind.Over));
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;
}
