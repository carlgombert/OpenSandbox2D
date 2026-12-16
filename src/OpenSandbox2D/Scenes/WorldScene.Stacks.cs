using OpenSandbox2D.Core;
using OpenSandbox2D.Entities;
using OpenSandbox2D.World;
using OpenSandbox2D.World.Stacks;

namespace OpenSandbox2D.Scenes;

/// <summary>
/// The rolling stacks (content/data/stacks.json): compact shelving carriages that roll along rails to open one
/// aisle at a time. E in the cross-aisle at their south end cranks the aisle open where you stand; a grad student
/// at the master panel opens aisles too, after a buzzer. The safety sweep is broken: be in an aisle when it closes
/// and the shelves squeeze you out, loudly.
/// </summary>
public sealed partial class WorldScene
{
    private ShelfBank? _stacks;
    private StacksOperator? _stacksOperator;
    private bool _nearStacksCrank;
    private int _stacksCrankSlot;
    private float _stacksHum;

    /// <summary>Is the grad student at the panel working now? (story decides; nobody runs the shelves by default)</summary>
    public Func<StacksOperatorDef, bool>? StacksOperatorWorking { get; set; }

    /// <summary>Can the shelves move at all? Off in a LAN game: the carriages are not synced, so they stay put.</summary>
    public Func<bool>? StacksEnabled { get; set; }

    private bool StacksCanMove => StacksEnabled?.Invoke() ?? true;

    /// <summary>Install the stacks bank for this map (or none). Sets the carriages' collision at once.</summary>
    public void InstallStacks(StacksDef? def)
    {
        _stacks = def is null ? null : new ShelfBank(def);
        _stacksOperator = def?.Operator is { } op ? new StacksOperator(op, Environment.TickCount) : null;
        ApplyStacksSolids();
        _npcWorld.InvalidateMapNav(_map.Id);
    }

    private MapProp CarriageProp(ShelfBank bank, int i)
    {
        var ts = _map.TileSize;
        var def = bank.Def;
        return new MapProp($"{def.SpritePrefix}{i}", (bank.CarriageX(i) + def.Width / 2f) * ts, def.Bottom * ts - 1, solid: true);
    }

    /// <summary>The carriages as props, for the Y-sorted draw pass.</summary>
    private IEnumerable<MapProp> StacksProps()
    {
        if (_stacks is not { } bank)
            yield break;
        for (var i = 0; i < bank.Count; i++)
            yield return CarriageProp(bank, i);
    }

    private void ApplyStacksSolids()
    {
        if (_stacks is not { } bank)
        {
            _map.SetDynamicSolids(Array.Empty<WorldSolidBox>());
            return;
        }

        var boxes = new WorldSolidBox[bank.Count];
        for (var i = 0; i < bank.Count; i++)
        {
            var p = CarriageProp(bank, i);
            boxes[i] = MapLoader.SolidBoxFor(p.PropId, p.X, p.Y, _props.Defs);
        }

        _map.SetDynamicSolids(boxes);
    }

    private bool StacksOperatorPresent(StacksOperatorDef op) =>
        op.Npc is not { } id ||
        _npcs.Any(n => string.Equals(n.Id, id, StringComparison.OrdinalIgnoreCase) && !n.IsDead);

    private void UpdateStacks(float dt)
    {
        if (_stacks is not { } bank)
            return;
        if (_stacksOperator is { } op && bank.Def.Operator is { } opDef)
        {
            var working = StacksCanMove && StacksOperatorPresent(opDef) && (StacksOperatorWorking?.Invoke(opDef) ?? false);
            switch (op.Update(dt, bank, working))
            {
                case StacksOperatorEvent.Warn:
                    _sfx?.Play("keypad_beep", 0.7f, -0.4f);
                    CasingNotice($"BZZT. The panel buzzes: someone's opening aisle {op.Pending + 1}. Clear the aisles.");
                    break;
                case StacksOperatorEvent.Go:
                    _sfx?.Play("roller_door", 0.55f, -0.3f);
                    break;
            }

            if (op.Pending is not null && ((int)(op.WarnLeft * 4f) & 1) == 0 && op.WarnLeft > 0.1f && _stacksHum <= 0f)
            {
                _sfx?.Play("keypad_beep", 0.35f, -0.7f);
                _stacksHum = 0.5f;
            }
        }

        var wasMoving = bank.Moving;
        var arrived = bank.Update(dt);
        if (wasMoving)
            ApplyStacksSolids();
        _stacksHum -= dt;
        if (bank.Moving && _stacksHum <= 0f)
        {
            _sfx?.Play("gear_grind", 0.25f, -0.5f);
            _stacksHum = 0.45f;
        }

        if (arrived)
        {
            _sfx?.Play("factory_gate", 0.45f, -0.2f);
            _npcWorld.InvalidateMapNav(_map.Id);
        }

        if (bank.Moving)
            SqueezeCheck(bank);
    }

    /// <summary>The aisle closed on you: hurt, shoved out to the cross-aisle, and everyone heard it.</summary>
    private void SqueezeCheck(ShelfBank bank)
    {
        var ts = (float)_map.TileSize;
        var x0 = _player.X / ts;
        var y0 = _player.Y / ts;
        var x1 = (_player.X + Player.BodyWidth) / ts;
        var y1 = (_player.Y + Player.BodyHeight) / ts;
        var hit = bank.Overlapping(x0, y0, x1, y1);
        if (hit < 0 || _player.Health.IsDead)
            return;
        var cx = (x0 + x1) / 2f;
        var cy = (y0 + y1) / 2f;
        _player.Health.Damage(bank.Def.SqueezeDamage, minHealth: 1);
        var outY = bank.Def.Bottom * ts + 3f;
        _player.SetPosition(_player.X, outY);
        _sfx?.Play("hurt");
        _sfx?.Play("limb_thud", 0.8f);
        _events.Publish(new HudToast(SqueezeLine(hit), "ui_heart_half"));
        CasingNoise(cx, cy, 3f, bank.Def.NoiseRadius * 1.5f, bump: 0.45f);
    }

    private static readonly string[] DeweyNames =
    {
        "General Works", "Philosophy", "Religion", "Social Sciences", "Language", "Science", "Technology", "Arts",
        "Literature"
    };

    private static string SqueezeLine(int carriage) =>
        carriage < DeweyNames.Length
            ? $"Squeezed by {DeweyNames[carriage]}. The safety sweep is broken. You yelp."
            : "The shelves close on you. You yelp.";

    /// <summary>Stand in the cross-aisle at the bank's south end: can you crank an aisle open here?</summary>
    private bool FindStacksCrank()
    {
        _nearStacksCrank = false;
        if (_stacks is not { } bank || !StacksCanMove)
            return false;
        var ts = (float)_map.TileSize;
        var px = (_player.X + Player.BodyWidth / 2f) / ts;
        var py = (_player.Y + Player.BodyHeight / 2f) / ts;
        if (px < bank.Def.X || px >= bank.Def.Right || py < bank.Def.Bottom || py > bank.Def.Bottom + 1.4f)
            return false;
        _stacksCrankSlot = bank.SlotAt(px);
        _nearStacksCrank = true;
        return true;
    }

    private string StacksPrompt() =>
        _stacks is { Moving: true } ? "The shelves are moving"
        : _stacks is { } bank && bank.Gap == _stacksCrankSlot ? "Aisle open"
        : "Crank the shelves: open this aisle";

    /// <summary>E in the cross-aisle: roll the shelves to open the aisle where you stand. It is not quiet.</summary>
    private bool TryCrankStacks()
    {
        if (!_nearStacksCrank || _stacks is not { } bank)
            return false;
        if (bank.Moving || !bank.Request(_stacksCrankSlot))
            return true;
        _sfx?.Play("roller_door", 0.7f, -0.1f);
        CasingNoise(bank.SlotCenterX(_stacksCrankSlot), bank.Def.Bottom, 2.4f, bank.Def.NoiseRadius);
        return true;
    }
}
