namespace OpenSandbox2D.Combat;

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
    private int _burstRemaining;
    private float _burstTimer;
    private float _reloadDuration;

    public Weapon Weapon { get; }
    public int Ammo { get; private set; }
    public float Cooldown { get; private set; }
    public float ReloadRemaining { get; private set; }
    /// <summary>Extra spread from sustained fire, degrees.</summary>
    public float Bloom { get; private set; }
    /// <summary>Remaining shots queued in an active multi-round burst.</summary>
    public int BurstRemaining => _burstRemaining;

    public bool IsReloading => ReloadRemaining > 0f;
    public float ReloadProgress => IsReloading && _reloadDuration > 0f ? 1f - ReloadRemaining / _reloadDuration : 1f;
    /// <summary>Current aim cone (full width), degrees.</summary>
    public float SpreadDegrees => Weapon.SpreadMin + Bloom;

    public GunState(Weapon weapon)
    {
        Weapon = weapon;
        Ammo = weapon.MagazineSize;
        _reloadDuration = weapon.ReloadTime;
    }

    /// <summary>Rounds the last finished reload took from the reserve.</summary>
    public int LastLoaded { get; private set; }

    /// <summary>
    /// <paramref name="reserve"/> is how many rounds the shooter carries for this gun outside the magazine
    /// (-1 = unlimited, the default). With none left a reload never starts and an empty trigger only clicks.
    /// </summary>
    public GunTick Update(float dt, bool triggerHeld, bool reloadPressed, float reloadSpeedScale = 1f, int reserve = -1)
    {
        var result = GunTick.None;
        LastLoaded = 0;
        var canReload = reserve != 0;
        Cooldown = MathF.Max(-dt, Cooldown - dt);
        Bloom = MathF.Max(0f, Bloom - Weapon.SpreadRecovery * dt);

        var pressed = triggerHeld && !_wasHeld;
        _wasHeld = triggerHeld;
        if (pressed)
            _buffer = TriggerBuffer;
        else
            _buffer = MathF.Max(0f, _buffer - dt);

        // Melee weapons never consume ammo or reload; they swing cleanly on cooldown.
        if (Weapon.IsMelee)
        {
            var wantsSwing = _buffer > 0f || (Weapon.Automatic && triggerHeld);
            if (!wantsSwing || Cooldown > 0f)
                return result;
            _buffer = 0f;
            Cooldown = Weapon.FireInterval;
            return result | GunTick.Fired;
        }

        if (IsReloading)
        {
            ReloadRemaining -= dt;
            if (ReloadRemaining <= 0f)
            {
                ReloadRemaining = 0f;
                var need = Math.Max(0, Weapon.MagazineSize - Ammo);
                LastLoaded = reserve < 0 ? need : Math.Min(need, reserve);
                Ammo += LastLoaded;
                result |= GunTick.ReloadFinished;
                // A tap during the reload should not fire the instant it ends.
                _buffer = 0f;
            }

            return result;
        }

        if (reloadPressed && Ammo < Weapon.MagazineSize && canReload)
        {
            _burstRemaining = 0;
            _burstTimer = 0f;
            StartReload(reloadSpeedScale);
            return result | GunTick.ReloadStarted;
        }

        // Continue an active multi-round burst even if the player released the trigger.
        if (_burstRemaining > 0)
        {
            _burstTimer -= dt;
            if (_burstTimer > 0f)
                return result;

            if (Ammo <= 0)
            {
                _burstRemaining = 0;
                _burstTimer = 0f;
                if (!canReload)
                    return result;
                StartReload(reloadSpeedScale);
                return result | GunTick.ReloadStarted;
            }

            Ammo--;
            _burstRemaining--;
            Bloom = MathF.Min(Weapon.SpreadMax, Bloom + Weapon.SpreadPerShot);
            result |= GunTick.Fired;

            if (Ammo == 0)
            {
                _burstRemaining = 0;
                _burstTimer = 0f;
                Cooldown = Weapon.FireInterval;
                if (canReload)
                {
                    StartReload(reloadSpeedScale);
                    result |= GunTick.ReloadStarted;
                }
            }
            else if (_burstRemaining > 0)
            {
                _burstTimer += Weapon.BurstInterval;
                Cooldown = _burstTimer;
            }
            else
            {
                _burstTimer = 0f;
                Cooldown = Weapon.FireInterval;
            }

            return result;
        }

        var wantsShot = _buffer > 0f || (Weapon.Automatic && triggerHeld);
        if (!wantsShot || Cooldown > 0f)
            return result;

        if (Ammo <= 0)
        {
            _buffer = 0f;
            if (!canReload)
            {
                Cooldown = MathF.Max(Cooldown, 0.25f);
                return result | GunTick.DryFire;
            }
            StartReload(reloadSpeedScale);
            return result | GunTick.DryFire | GunTick.ReloadStarted;
        }

        Ammo--;
        _buffer = 0f;
        Bloom = MathF.Min(Weapon.SpreadMax, Bloom + Weapon.SpreadPerShot);
        result |= GunTick.Fired;

        if (Ammo == 0)
        {
            Cooldown = Weapon.FireInterval;
            if (canReload)
            {
                StartReload(reloadSpeedScale);
                result |= GunTick.ReloadStarted;
            }
        }
        else if (Weapon.BurstCount > 1)
        {
            _burstRemaining = Math.Min(Weapon.BurstCount - 1, Ammo);
            _burstTimer = Weapon.BurstInterval;
            Cooldown = Weapon.BurstInterval;
        }
        else
        {
            Cooldown += Weapon.FireInterval;
        }

        return result;
    }

    /// <summary>Holstering or swapping abandons a reload or burst in progress; the magazine keeps what it had.</summary>
    public void CancelReload()
    {
        ReloadRemaining = 0f;
        _buffer = 0f;
        _burstRemaining = 0;
        _burstTimer = 0f;
    }

    /// <summary>Sets the magazine (picking up a dropped gun keeps the rounds it had); ends any reload.</summary>
    public void SetAmmo(int rounds)
    {
        CancelReload();
        Ammo = Math.Clamp(rounds, 0, Weapon.MagazineSize);
    }

    public void Refill()
    {
        Ammo = Weapon.MagazineSize;
        ReloadRemaining = 0f;
        Bloom = 0f;
        Cooldown = 0f;
        _buffer = 0f;
        _wasHeld = false;
        _burstRemaining = 0;
        _burstTimer = 0f;
    }

    private void StartReload(float speedScale)
    {
        var scale = Math.Clamp(speedScale <= 0f ? 1f : speedScale, 0.25f, 2f);
        _reloadDuration = MathF.Max(0.05f, Weapon.ReloadTime * scale);
        ReloadRemaining = _reloadDuration;
    }
}
