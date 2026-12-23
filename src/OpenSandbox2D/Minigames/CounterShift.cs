namespace OpenSandbox2D.Minigames;

public enum CounterEventKind
{
    Arrived,
    Served,
    WrongOrder,
    WalkedOut,
    RushStarted,
    Over
}

public readonly record struct CounterEvent(CounterEventKind Kind, int Slot, bool Vip = false);

/// <summary>One customer at the counter: what they want and how long they'll wait.</summary>
public sealed class CounterCustomer
{
    public required IReadOnlyList<int> Order { get; init; }
    public required float Patience { get; init; }
    public float Waited { get; set; }
    public bool Vip { get; init; }
    public int Look { get; init; }

    public float PatienceLeft01 => Math.Clamp(1f - Waited / Patience, 0f, 1f);
}

/// <summary>
/// Covering a shift behind your own counter (pure rules, no MonoGame). Customers step up to one of
/// <see cref="Slots"/> places with an order of one to three items. Pick the items onto the tray, then serve the
/// customer whose order it matches. A wrong tray costs that customer a little patience; a customer who runs out
/// of patience walks out. Halfway through, a crowd comes in at once (the rush). Nobody fails a shift: when the
/// clock runs out, <see cref="Grade"/> says how it went.
/// </summary>
public sealed class CounterShift
{
    public const int Slots = 3;
    public const int MaxTray = 3;

    private readonly Random _rng;
    private readonly CounterCustomer?[] _slots = new CounterCustomer?[Slots];
    private readonly List<int> _tray = new();
    private float _spawnTimer = 1.2f;
    private bool _rushDone;
    private int _rushPending;

    public CounterShift(int productCount, int seed, float seconds = 60f)
    {
        ProductCount = Math.Clamp(productCount, 1, 4);
        Duration = Math.Max(10f, seconds);
        _rng = new Random(seed);
    }

    public int ProductCount { get; }
    public float Duration { get; }
    public float Elapsed { get; private set; }
    public float Remaining => Math.Max(0f, Duration - Elapsed);
    public bool IsOver => Elapsed >= Duration;
    public int Served { get; private set; }
    public int WalkedOut { get; private set; }
    public int Wrong { get; private set; }
    public int Streak { get; private set; }
    public int BestStreak { get; private set; }
    public int Hearts { get; private set; }
    public IReadOnlyList<int> Tray => _tray;
    public CounterCustomer? At(int slot) => slot is >= 0 and < Slots ? _slots[slot] : null;

    /// <summary>0..100: share of customers served, with a little credit for happy ones.</summary>
    public int Grade
    {
        get
        {
            var seen = Served + WalkedOut;
            if (seen == 0)
                return 0;
            var share = (Served - Wrong * 0.25) / seen;
            var warmth = Math.Min(1.0, Hearts / (double)Math.Max(1, Served * 3));
            return (int)Math.Round(Math.Clamp(share * 85.0 + warmth * 15.0, 0.0, 100.0));
        }
    }

    /// <summary>Puts a product on the tray. Returns false when the tray is full.</summary>
    public bool Pick(int product)
    {
        if (IsOver || product < 0 || product >= ProductCount || _tray.Count >= MaxTray)
            return false;
        _tray.Add(product);
        return true;
    }

    public void ClearTray() => _tray.Clear();

    /// <summary>The slot whose order the tray matches, or -1.</summary>
    public int MatchingSlot()
    {
        for (var i = 0; i < Slots; i++)
        {
            if (_slots[i] is { } c && SameItems(c.Order, _tray))
                return i;
        }
        return -1;
    }

    /// <summary>Hands the tray to the customer at <paramref name="slot"/> (-1: whoever it matches, else the longest waiting).</summary>
    public CounterEvent? Serve(int slot = -1)
    {
        if (IsOver || _tray.Count == 0)
            return null;
        if (slot < 0)
            slot = MatchingSlot() is var m and >= 0 ? m : LongestWaiting();
        if (slot < 0 || _slots[slot] is not { } c)
            return null;

        if (SameItems(c.Order, _tray))
        {
            Served++;
            Streak++;
            BestStreak = Math.Max(BestStreak, Streak);
            Hearts += 1 + (int)MathF.Round(c.PatienceLeft01 * 2f) + (c.Vip ? 2 : 0);
            _slots[slot] = null;
            _tray.Clear();
            return new CounterEvent(CounterEventKind.Served, slot, c.Vip);
        }

        Wrong++;
        Streak = 0;
        c.Waited = Math.Min(c.Patience - 0.5f, c.Waited + 3f);
        _tray.Clear();
        return new CounterEvent(CounterEventKind.WrongOrder, slot, c.Vip);
    }

    public IReadOnlyList<CounterEvent> Update(float dt)
    {
        var events = new List<CounterEvent>();
        if (IsOver)
            return events;

        Elapsed = Math.Min(Duration, Elapsed + dt);

        for (var i = 0; i < Slots; i++)
        {
            if (_slots[i] is not { } c)
                continue;
            c.Waited += dt;
            if (c.Waited >= c.Patience)
            {
                _slots[i] = null;
                WalkedOut++;
                Streak = 0;
                events.Add(new CounterEvent(CounterEventKind.WalkedOut, i, c.Vip));
            }
        }

        var t = Elapsed / Duration;
        if (!_rushDone && t >= 0.45f)
        {
            _rushDone = true;
            _rushPending = Slots;
            events.Add(new CounterEvent(CounterEventKind.RushStarted, -1));
        }

        _spawnTimer -= dt;
        if (_spawnTimer <= 0f || _rushPending > 0)
        {
            var slot = FreeSlot();
            if (slot >= 0)
            {
                var c = NewCustomer(t);
                _slots[slot] = c;
                events.Add(new CounterEvent(CounterEventKind.Arrived, slot, c.Vip));
                if (_rushPending > 0)
                    _rushPending--;
            }
            _spawnTimer = SpawnGap(t);
        }

        if (IsOver)
            events.Add(new CounterEvent(CounterEventKind.Over, -1));
        return events;
    }

    private CounterCustomer NewCustomer(float t)
    {
        // Orders grow from one item to up to three as the shift goes on.
        var maxItems = t < 0.25f ? 1 : t < 0.6f ? 2 : 3;
        var count = 1 + _rng.Next(maxItems);
        var order = new List<int>(count);
        for (var i = 0; i < count; i++)
            order.Add(_rng.Next(ProductCount));
        return new CounterCustomer
        {
            Order = order,
            Patience = 13f + count * 2.5f - t * 3f,
            Vip = _rng.NextDouble() < 0.1,
            Look = _rng.Next(1000)
        };
    }

    private float SpawnGap(float t)
    {
        var busy = t is > 0.4f and < 0.8f ? 2.6f : 4.0f;
        return busy + (float)_rng.NextDouble() * 1.2f;
    }

    private int FreeSlot()
    {
        var free = Enumerable.Range(0, Slots).Where(i => _slots[i] is null).ToList();
        return free.Count == 0 ? -1 : free[_rng.Next(free.Count)];
    }

    private int LongestWaiting()
    {
        var best = -1;
        var waited = -1f;
        for (var i = 0; i < Slots; i++)
        {
            if (_slots[i] is { } c && c.Waited > waited)
            {
                best = i;
                waited = c.Waited;
            }
        }
        return best;
    }

    private static bool SameItems(IReadOnlyList<int> a, IReadOnlyList<int> b) =>
        a.Count == b.Count && a.OrderBy(x => x).SequenceEqual(b.OrderBy(x => x));

    /// <summary>Screenshot harness / tests: play the shift by itself for <paramref name="seconds"/>, serving well.</summary>
    public void Simulate(float seconds, float step = 0.1f)
    {
        for (var s = 0f; s < seconds && !IsOver; s += step)
        {
            Update(step);
            if (MatchingSlot() >= 0 || _tray.Count > 0)
                continue;
            var target = LongestWaiting();
            if (target < 0 || _slots[target] is not { } c || c.Waited < 1.5f)
                continue;
            foreach (var p in c.Order)
                Pick(p);
            Serve(target);
        }
    }
}
