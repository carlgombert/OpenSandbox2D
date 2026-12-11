namespace FreeTown.Combat;

[Flags]
public enum GunTick
{
    None = 0,
    Fired = 1,
    DryFire = 2,
    ReloadStarted = 4,
    ReloadFinished = 8
}

/// <summary>
/// Runtime state of one gun: magazine, cadence, reload and accuracy bloom. Pure; driven by dt.
/// Semi-auto guns buffer a click briefly so fast tapping never drops a shot.
/// </summary>
public sealed class GunState
{
    public const float TriggerBuffer = 0.14f;

    private float _buffer;
    private bool _wasHeld;

    public Weapon Weapon { get; }
    public int Ammo { get; private set; }
    public float Cooldown { get; private set; }
    public float ReloadRemaining { get; private set; }
    /// <summary>Extra spread from sustained fire, degrees.</summary>
    public float Bloom { get; private set; }

    public bool IsReloading => ReloadRemaining > 0f;
    public float ReloadProgress => IsReloading ? 1f - ReloadRemaining / Weapon.ReloadTime : 1f;
    /// <summary>Current aim cone (full width), degrees.</summary>
    public float SpreadDegrees => Weapon.SpreadMin + Bloom;

    public GunState(Weapon weapon)
    {
        Weapon = weapon;
        Ammo = weapon.MagazineSize;
    }

    public GunTick Update(float dt, bool triggerHeld, bool reloadPressed)
    {
        var result = GunTick.None;
        Cooldown = MathF.Max(-dt, Cooldown - dt);
        Bloom = MathF.Max(0f, Bloom - Weapon.SpreadRecovery * dt);

        var pressed = triggerHeld && !_wasHeld;
        _wasHeld = triggerHeld;
        if (pressed)
            _buffer = TriggerBuffer;
        else
            _buffer = MathF.Max(0f, _buffer - dt);

        if (IsReloading)
        {
            ReloadRemaining -= dt;
            if (ReloadRemaining <= 0f)
            {
                ReloadRemaining = 0f;
                Ammo = Weapon.MagazineSize;
                result |= GunTick.ReloadFinished;
                // A tap during the reload should not fire the instant it ends.
                _buffer = 0f;
            }

            return result;
        }

        if (reloadPressed && Ammo < Weapon.MagazineSize)
        {
            StartReload();
            return result | GunTick.ReloadStarted;
        }

        var wantsShot = _buffer > 0f || (Weapon.Automatic && triggerHeld);
        if (!wantsShot || Cooldown > 0f)
            return result;

        if (Ammo <= 0)
        {
            _buffer = 0f;
            StartReload();
            return result | GunTick.DryFire | GunTick.ReloadStarted;
        }

        Ammo--;
        _buffer = 0f;
        Cooldown += Weapon.FireInterval;
        Bloom = MathF.Min(Weapon.SpreadMax, Bloom + Weapon.SpreadPerShot);
        result |= GunTick.Fired;

        if (Ammo == 0)
        {
            StartReload();
            result |= GunTick.ReloadStarted;
        }

        return result;
    }

    /// <summary>Holstering or swapping abandons a reload in progress; the magazine keeps what it had.</summary>
    public void CancelReload()
    {
        ReloadRemaining = 0f;
        _buffer = 0f;
    }

    public void Refill()
    {
        Ammo = Weapon.MagazineSize;
        ReloadRemaining = 0f;
        Bloom = 0f;
        Cooldown = 0f;
        _buffer = 0f;
        _wasHeld = false;
    }

    private void StartReload() => ReloadRemaining = Weapon.ReloadTime;
}
