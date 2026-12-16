using OpenSandbox2D.Arena;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Looks;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Arena;

public enum LoadoutEvent
{
    None,
    Changed,
    Saved,
    Closed
}

/// <summary>
/// Full-screen 480x270 Armory Loadout editor styled to match WardrobeScreen:
/// - Left column: full 3x turning operator preview + Arena Outfit &amp; Headgear selectors
/// - Right column: Primary &amp; Secondary weapon pickers, spacious weapon showcase + stat bars, and Combat Perk card
/// - Top bar: 5 custom class tabs + inline rename
/// </summary>
public sealed class LoadoutScreen
{
    private const string PreviewSpriteId = "arena_loadout_preview";

    private static readonly Rectangle Window = new(24, 14, 432, 242);
    private static readonly Rectangle Stage = new(34, 58, 122, 110);
    private static readonly Rectangle ShowcaseBox = new(166, 118, 280, 62);
    private static readonly Rectangle BtnRename = new(34, 232, 58, 16);
    private static readonly Rectangle BtnReset = new(98, 232, 58, 16);
    private static readonly Rectangle BtnClose = new(288, 232, 68, 16);
    private static readonly Rectangle BtnSave = new(362, 232, 84, 16);

    private static readonly Facing[] TurnOrder = { Facing.South, Facing.East, Facing.North, Facing.West };
    private const float TurnEvery = 1.8f;
    private const float FrameTime = 0.16f;

    private readonly UiPainter _paint;
    private readonly IReadOnlyDictionary<string, Weapon> _weapons;
    private readonly IReadOnlyList<Weapon> _primaries;
    private readonly IReadOnlyList<Weapon> _secondaries;
    private readonly LookCatalog _looks;
    private readonly PlayerLookComposer _composer;

    private readonly List<string?> _outfitOptions = new();
    private readonly List<string?> _headgearOptions = new();

    private LoadoutProfile _working = new();
    private PlayerAppearance _baseLook;
    private int _selectedSlot;
    private int _focusRow; // 0=primary, 1=secondary, 2=perk, 3=outfit, 4=headgear
    private bool _inspectSecondary;
    private bool _renaming;
    private string _renameBuffer = "";
    private string? _hover;
    private float _time;

    public LoadoutScreen(
        UiPainter paint,
        IReadOnlyDictionary<string, Weapon> weapons,
        LookCatalog looks,
        PlayerLookComposer composer)
    {
        _paint = paint;
        _weapons = weapons;
        _looks = looks;
        _composer = composer;
        _primaries = LoadoutCatalog.PrimaryWeapons(weapons);
        _secondaries = LoadoutCatalog.SecondaryWeapons(weapons);
        _baseLook = looks.Default;

        _outfitOptions.Add(null);
        foreach (var opt in looks.Options(LookSlot.Outfit).OrderByDescending(o => o.Id.StartsWith("mil_", StringComparison.OrdinalIgnoreCase)))
            _outfitOptions.Add(opt.Id);

        _headgearOptions.Add(null);
        foreach (var opt in looks.Options(LookSlot.Headgear))
            _headgearOptions.Add(opt.Id);
    }

    public bool IsOpen { get; private set; }
    public bool IsRenaming => IsOpen && _renaming;
    public LoadoutProfile WorkingProfile => _working;

    public void Open(LoadoutProfile profile, PlayerAppearance baseLook)
    {
        _baseLook = _looks.Normalize(baseLook);
        _working = new LoadoutProfile
        {
            ActiveIndex = Math.Clamp(profile.ActiveIndex, 0, LoadoutProfile.SlotCount - 1),
            Slots = profile.Slots.Select(s => s with { }).ToList()
        };
        _working = LoadoutCatalog.SanitizeProfile(_working, _weapons, _looks);
        _selectedSlot = _working.ActiveIndex;
        _focusRow = 0;
        _inspectSecondary = false;
        _renaming = false;
        _renameBuffer = "";
        _hover = null;
        _time = 0f;
        IsOpen = true;
        RefreshPreview();
    }

    public void Close()
    {
        IsOpen = false;
        _renaming = false;
    }

    public void Tick(float dt)
    {
        if (!IsOpen) return;
        _time += dt;
    }

    public void HandleTextChar(char ch)
    {
        if (!IsOpen || !_renaming) return;
        if (ch == '\b')
        {
            if (_renameBuffer.Length > 0)
                _renameBuffer = _renameBuffer[..^1];
            return;
        }
        if (ch == '\r' || ch == '\n')
        {
            CommitRename();
            return;
        }
        if (ch >= 32 && ch < 127 && _renameBuffer.Length < LoadoutCatalog.MaxNameLength)
            _renameBuffer += ch;
    }

    public LoadoutEvent Handle(in UiInput ui)
    {
        if (!IsOpen) return LoadoutEvent.None;

        if (_renaming)
        {
            if (ui.Cancel)
            {
                _renaming = false;
                return LoadoutEvent.None;
            }
            if (ui.Confirm)
            {
                CommitRename();
                return LoadoutEvent.Changed;
            }
        }

        if (ui.Cancel)
        {
            Close();
            return LoadoutEvent.Closed;
        }

        if (ui.Confirm && !_renaming)
        {
            _working.ActiveIndex = _selectedSlot;
            Close();
            return LoadoutEvent.Saved;
        }

        if (ui.NavY != 0 && !_renaming)
        {
            _focusRow = (_focusRow + ui.NavY + 5) % 5;
            if (_focusRow == 0) _inspectSecondary = false;
            else if (_focusRow == 1) _inspectSecondary = true;
        }

        if (ui.NavX != 0 && !_renaming)
            return StepRow(_focusRow, ui.NavX);

        _hover = HitTest(ui);
        if (!ui.Click || _hover is null)
            return LoadoutEvent.None;

        if (_renaming && _hover != "rename")
            CommitRename();

        if (_hover.StartsWith("slot:", StringComparison.Ordinal))
        {
            int idx = int.Parse(_hover[5..]);
            if (idx != _selectedSlot)
            {
                _selectedSlot = Math.Clamp(idx, 0, LoadoutProfile.SlotCount - 1);
                _working.ActiveIndex = _selectedSlot;
                RefreshPreview();
                return LoadoutEvent.Changed;
            }
            return LoadoutEvent.None;
        }

        switch (_hover)
        {
            case "save":
                _working.ActiveIndex = _selectedSlot;
                Close();
                return LoadoutEvent.Saved;
            case "close":
                Close();
                return LoadoutEvent.Closed;
            case "rename":
                if (_renaming) CommitRename();
                else
                {
                    _renaming = true;
                    _renameBuffer = CurrentSlot.Name;
                }
                return LoadoutEvent.None;
            case "reset":
                var defaults = LoadoutCatalog.CreateDefault(_weapons, _looks);
                _working.Slots[_selectedSlot] = defaults.Slots[_selectedSlot];
                RefreshPreview();
                return LoadoutEvent.Changed;
        }

        var parts = _hover.Split(':');
        if (parts.Length == 2 && int.TryParse(parts[1], out int row))
        {
            _focusRow = row;
            if (row == 0) _inspectSecondary = false;
            else if (row == 1) _inspectSecondary = true;
            return parts[0] switch
            {
                "prev" => StepRow(row, -1),
                "next" => StepRow(row, +1),
                _ => LoadoutEvent.None
            };
        }

        return LoadoutEvent.None;
    }

    private LoadoutDef CurrentSlot => _working.Slots[_selectedSlot];

    private void CommitRename()
    {
        _renaming = false;
        string sanitized = LoadoutCatalog.SanitizeName(_renameBuffer, $"Class {_selectedSlot + 1}");
        _working.Slots[_selectedSlot] = CurrentSlot with { Name = sanitized };
    }

    private LoadoutEvent StepRow(int row, int dir)
    {
        var s = CurrentSlot;
        LoadoutDef next = row switch
        {
            0 => s with { PrimaryWeaponId = CycleWeapon(_primaries, s.PrimaryWeaponId, dir) },
            1 => s with { SecondaryWeaponId = CycleWeapon(_secondaries, s.SecondaryWeaponId, dir) },
            2 => s with { PerkId = CyclePerk(s.PerkId, dir) },
            3 => s with { OutfitId = CycleOptional(_outfitOptions, s.OutfitId, dir) },
            4 => s with { HeadgearId = CycleOptional(_headgearOptions, s.HeadgearId, dir) },
            _ => s
        };

        if (next == s) return LoadoutEvent.None;
        _working.Slots[_selectedSlot] = next;
        if (row is 3 or 4)
            RefreshPreview();
        return LoadoutEvent.Changed;
    }

    private void RefreshPreview()
    {
        var effective = LoadoutCatalog.ApplyLookOverride(_baseLook, CurrentSlot, _looks);
        _composer.Apply(PreviewSpriteId, effective);
    }

    private static string CycleWeapon(IReadOnlyList<Weapon> list, string currentId, int dir)
    {
        if (list.Count == 0) return currentId;
        int idx = 0;
        for (int i = 0; i < list.Count; i++)
        {
            if (string.Equals(list[i].Id, currentId, StringComparison.OrdinalIgnoreCase))
            {
                idx = i;
                break;
            }
        }
        return list[(idx + dir + list.Count) % list.Count].Id;
    }

    private static string CyclePerk(string currentId, int dir)
    {
        var all = ArenaPerks.All;
        int idx = 0;
        for (int i = 0; i < all.Count; i++)
        {
            if (string.Equals(all[i].Id, currentId, StringComparison.OrdinalIgnoreCase))
            {
                idx = i;
                break;
            }
        }
        return all[(idx + dir + all.Count) % all.Count].Id;
    }

    private static string? CycleOptional(IReadOnlyList<string?> list, string? current, int dir)
    {
        if (list.Count == 0) return current;
        int idx = 0;
        for (int i = 0; i < list.Count; i++)
        {
            if (string.Equals(list[i], current, StringComparison.OrdinalIgnoreCase))
            {
                idx = i;
                break;
            }
        }
        return list[(idx + dir + list.Count) % list.Count];
    }

    // ------------------------------------------------------------------ layout geometry

    private static Rectangle SlotTab(int i) => new(34 + i * 83, 34, 79, 16);

    private static Rectangle RowPrev(int row) => row switch
    {
        0 => new Rectangle(166, 67, 15, 16),   // Primary
        1 => new Rectangle(166, 95, 15, 16),   // Secondary
        2 => new Rectangle(166, 194, 15, 16),  // Perk
        3 => new Rectangle(34, 181, 14, 16),   // Outfit
        _ => new Rectangle(34, 209, 14, 16)    // Headgear
    };

    private static Rectangle RowNext(int row) => row switch
    {
        0 => new Rectangle(431, 67, 15, 16),
        1 => new Rectangle(431, 95, 15, 16),
        2 => new Rectangle(431, 194, 15, 16),
        3 => new Rectangle(142, 181, 14, 16),
        _ => new Rectangle(142, 209, 14, 16)
    };

    private static Rectangle RowField(int row)
    {
        var p = RowPrev(row);
        var n = RowNext(row);
        return new Rectangle(p.Right + 2, p.Y, n.X - p.Right - 4, p.Height);
    }

    private string? HitTest(in UiInput ui)
    {
        if (!ui.Active) return null;
        for (int i = 0; i < LoadoutProfile.SlotCount; i++)
            if (ui.Over(SlotTab(i))) return $"slot:{i}";
        if (ui.Over(BtnSave)) return "save";
        if (ui.Over(BtnClose)) return "close";
        if (ui.Over(BtnRename)) return "rename";
        if (ui.Over(BtnReset)) return "reset";

        for (int row = 0; row < 5; row++)
        {
            if (ui.Over(RowPrev(row))) return $"prev:{row}";
            if (ui.Over(RowNext(row))) return $"next:{row}";
            if (ui.Over(RowField(row))) return $"next:{row}";
        }
        return null;
    }

    // ------------------------------------------------------------------ pixel pass

    public void DrawPixels(SpriteBatch sb)
    {
        if (!IsOpen) return;

        _paint.Rect(sb, 0, 0, HudLayout.W, HudLayout.H, Palette.Black * 0.62f);
        _paint.Panel(sb, Window);
        _paint.Header(sb, Window);

        // 5 Loadout class tabs
        for (int i = 0; i < LoadoutProfile.SlotCount; i++)
        {
            var r = SlotTab(i);
            var look = i == _selectedSlot ? SlotLook.Selected
                : _hover == $"slot:{i}" ? SlotLook.Hover
                : SlotLook.Normal;
            _paint.SlotBox(sb, r, look);
            if (i == _selectedSlot)
                _paint.Rect(sb, r.X + 2, r.Y + 1, r.Width - 4, 2, Palette.Gold);
        }

        // Left column: full 3x turning character preview stage
        DrawStagePixels(sb);

        // 5 selector rows (Primary, Secondary, Perk, Outfit, Headgear)
        for (int row = 0; row < 5; row++)
        {
            var prev = RowPrev(row);
            var next = RowNext(row);
            var field = RowField(row);
            _paint.ArrowButton(sb, prev, true, true, _hover == $"prev:{row}");
            _paint.ArrowButton(sb, next, false, true, _hover == $"next:{row}");
            bool isInspectedWeapon = (row == 0 && !_inspectSecondary) || (row == 1 && _inspectSecondary);
            var look = (row == _focusRow || isInspectedWeapon) ? SlotLook.Selected
                : _hover == $"next:{row}" ? SlotLook.Hover
                : SlotLook.Normal;
            _paint.SlotBox(sb, field, look);
        }

        // Spacious weapon showcase + 4 clean stat bars
        var s = CurrentSlot;
        DrawShowcasePixels(sb, _inspectSecondary ? s.SecondaryWeaponId : s.PrimaryWeaponId);

        // Subtle divider above bottom buttons
        _paint.Rect(sb, Window.X + 10, 228, Window.Width - 20, 1, Palette.Named("coal"));

        _paint.Button(sb, BtnRename, true, _hover == "rename" || _renaming);
        _paint.Button(sb, BtnReset, true, _hover == "reset");
        _paint.Button(sb, BtnClose, true, _hover == "close");
        _paint.Button(sb, BtnSave, true, _hover == "save");
    }

    private void DrawStagePixels(SpriteBatch sb)
    {
        _paint.Rect(sb, Stage, Palette.Named("night"));
        _paint.Rect(sb, Stage.X, Stage.Bottom - 20, Stage.Width, 20, Palette.Named("graphite"));
        _paint.Rect(sb, Stage.X, Stage.Bottom - 20, Stage.Width, 1, Palette.Named("gunmetal"));
        _paint.Outline(sb, Stage, Palette.Named("coal"));

        int cx = Stage.Center.X;
        int floor = Stage.Bottom - 10;
        _paint.Rect(sb, cx - 18, floor - 2, 36, 4, Palette.Black * 0.42f);
        _paint.Rect(sb, cx - 12, floor - 3, 24, 1, Palette.Black * 0.28f);

        if (_paint.Sprites.TryGetCharacter(PreviewSpriteId, out var def, out var tex))
        {
            const int scale = 3;
            int turn = (int)(_time / TurnEvery) % TurnOrder.Length;
            int frame = (int)(_time / FrameTime) % def.FrameCount;
            var src = def.SourceRect(TurnOrder[turn], frame);
            int w = def.FrameWidth * scale;
            int h = def.FrameHeight * scale;
            sb.Draw(tex, new Rectangle(cx - w / 2, floor + 2 - h, w, h), src, Color.White);
        }
    }

    private void DrawShowcasePixels(SpriteBatch sb, string weaponId)
    {
        _paint.Rect(sb, ShowcaseBox, Palette.Named("night"));
        _paint.Outline(sb, ShowcaseBox, Palette.Named("coal"));

        // Vertical divider separating weapon display bay (left) and stat bars (right)
        int splitX = ShowcaseBox.X + 114;
        _paint.Rect(sb, splitX, ShowcaseBox.Y + 4, 1, ShowcaseBox.Height - 8, Palette.Named("coal"));

        if (!_weapons.TryGetValue(weaponId, out var w))
            return;

        // Weapon sprite centered cleanly inside left bay (114x40 upper area)
        if (!string.IsNullOrEmpty(w.Sprite) && _paint.Sprites.TryGet(w.Sprite, out var tex))
        {
            int maxW = 98;
            int maxH = 34;
            int scale = (tex.Width * 2 <= maxW && tex.Height * 2 <= maxH) ? 2 : 1;
            int dw = tex.Width * scale;
            int dh = tex.Height * scale;
            int dx = ShowcaseBox.X + (114 - dw) / 2;
            int dy = ShowcaseBox.Y + 6 + (36 - dh) / 2;
            sb.Draw(tex, new Rectangle(dx, dy, dw, dh), Color.White);
        }

        // 4 clean, well-spaced stat bars on right
        float dmgNorm = Math.Clamp((w.IsExplosive ? w.BlastDamage : w.Damage * Math.Max(1, w.PelletCount)) / 130f, 0.08f, 1f);
        float rof = w.BurstCount > 1
            ? w.BurstCount / Math.Max(0.1f, w.FireInterval + w.BurstInterval * (w.BurstCount - 1))
            : 1f / Math.Max(0.06f, w.FireInterval);
        float rofNorm = Math.Clamp(rof / 11f, 0.08f, 1f);
        float accNorm = Math.Clamp(1f - (w.SpreadMin + w.PelletSpread * 0.45f) / 22f, 0.10f, 1f);
        float rngNorm = Math.Clamp(w.Range / 440f, 0.08f, 1f);

        float[] vals = { dmgNorm, rofNorm, accNorm, rngNorm };
        Color[] cols =
        {
            Palette.Named("coral"),
            Palette.Gold,
            Palette.Named("sky"),
            Palette.Named("olive")
        };

        int barX = splitX + 44;
        int barW = ShowcaseBox.Right - barX - 8;
        for (int i = 0; i < vals.Length; i++)
        {
            int by = ShowcaseBox.Y + 17 + i * 11;
            _paint.Rect(sb, barX, by, barW, 5, Palette.Named("graphite"));
            int fill = Math.Max(2, (int)MathF.Round(barW * vals[i]));
            _paint.Rect(sb, barX, by, fill, 5, cols[i]);
            _paint.Rect(sb, barX, by, fill, 1, Palette.White * 0.25f);
        }
    }

    // ------------------------------------------------------------------ text pass

    public void DrawText(in UiText t)
    {
        if (!IsOpen) return;

        var header = new Rectangle(Window.X + 3, Window.Y + 3, Window.Width - 6, 13);
        t.Draw("ARMORY LOADOUTS", header.X + 10, header.Y + 2.5f, 8f, Palette.Gold);

        var s = CurrentSlot;
        string titleName = _renaming ? _renameBuffer + "_" : s.Name;
        t.Draw(titleName, header.Right - 10, header.Y + 2.5f, 8f, _renaming ? Palette.Named("sky") : Palette.Paper, TextAlign.Right);

        // 5 class tabs
        for (int i = 0; i < LoadoutProfile.SlotCount; i++)
        {
            var r = SlotTab(i);
            var slot = _working.Slots[i];
            string label = slot.Name.Length > 12 ? slot.Name[..12] : slot.Name;
            t.Draw(label, r.Center.X, r.Y + 4f, HudLayout.Small,
                i == _selectedSlot ? Palette.Gold : Palette.Paper, TextAlign.Center);
        }

        var tan = Palette.Named("tan");
        var fog = Palette.Named("fog");

        // Left column: Outfit & Headgear selectors
        t.Draw("OUTFIT", 34, 173, HudLayout.Tiny, tan);
        var of = RowField(3);
        string outfitLabel = s.OutfitId is null ? "Keep Look"
            : _looks.Options(LookSlot.Outfit).FirstOrDefault(o => o.Id == s.OutfitId)?.NameEn ?? s.OutfitId;
        if (outfitLabel.Length > 14) outfitLabel = outfitLabel[..14];
        t.Draw(outfitLabel, of.Center.X, of.Y + 4f, HudLayout.Small, Palette.Paper, TextAlign.Center);

        t.Draw("HEADGEAR", 34, 201, HudLayout.Tiny, tan);
        var hf = RowField(4);
        string gearLabel = s.HeadgearId is null ? "Keep Look"
            : _looks.Options(LookSlot.Headgear).FirstOrDefault(o => o.Id == s.HeadgearId)?.NameEn ?? s.HeadgearId;
        if (gearLabel.Length > 14) gearLabel = gearLabel[..14];
        t.Draw(gearLabel, hf.Center.X, hf.Y + 4f, HudLayout.Small, Palette.Paper, TextAlign.Center);

        // Right column: Primary & Secondary selectors
        t.Draw("PRIMARY WEAPON", 166, 58, HudLayout.Tiny, !_inspectSecondary ? Palette.Gold : tan);
        if (_weapons.TryGetValue(s.PrimaryWeaponId, out var pw))
        {
            var f = RowField(0);
            t.Draw(pw.Name, f.Center.X, f.Y + 3.5f, HudLayout.Body, Palette.Paper, TextAlign.Center);
            t.Draw(LoadoutCatalog.FireModeTag(pw), 446, 58, HudLayout.Tiny, fog, TextAlign.Right);
        }

        t.Draw("SECONDARY WEAPON", 166, 86, HudLayout.Tiny, _inspectSecondary ? Palette.Gold : tan);
        if (_weapons.TryGetValue(s.SecondaryWeaponId, out var sw))
        {
            var f = RowField(1);
            t.Draw(sw.Name, f.Center.X, f.Y + 3.5f, HudLayout.Body, Palette.Paper, TextAlign.Center);
            t.Draw(LoadoutCatalog.FireModeTag(sw), 446, 86, HudLayout.Tiny, fog, TextAlign.Right);
        }

        // Weapon Showcase text
        var statId = _inspectSecondary ? s.SecondaryWeaponId : s.PrimaryWeaponId;
        if (_weapons.TryGetValue(statId, out var stw))
        {
            int splitX = ShowcaseBox.X + 114;
            t.Draw(LoadoutCatalog.FireModeTag(stw), ShowcaseBox.X + 57, ShowcaseBox.Bottom - 12, HudLayout.Tiny, Palette.Gold, TextAlign.Center);

            string summary = stw.IsMelee ? "UNLIMITED MELEE" : stw.IsExplosive ? $"MAG {stw.MagazineSize}  ·  BLAST {stw.BlastDamage}" : $"MAG {stw.MagazineSize}  ·  DMG {stw.Damage}";
            t.Draw(summary, splitX + 8, ShowcaseBox.Y + 5, HudLayout.Tiny, Palette.Gold);

            string[] names = { "DMG", "RATE", "ACC", "RNG" };
            for (int i = 0; i < names.Length; i++)
                t.Draw(names[i], splitX + 8, ShowcaseBox.Y + 15.5f + i * 11, HudLayout.Tiny, fog);
        }

        // Combat Perk row + full-width description
        var perk = ArenaPerks.Get(s.PerkId);
        t.Draw("COMBAT PERK", 166, 185, HudLayout.Tiny, tan);
        t.Draw(perk.ShortTag, 446, 185, HudLayout.Tiny, Palette.Gold, TextAlign.Right);
        var pf = RowField(2);
        t.Draw(perk.Name, pf.Center.X, pf.Y + 3.5f, HudLayout.Body, Palette.Gold, TextAlign.Center);
        t.Draw(perk.Description, 306, 214, HudLayout.Tiny, fog, TextAlign.Center);

        // Bottom buttons
        t.Draw(_renaming ? "Done" : "Rename", BtnRename.Center.X, BtnRename.Y + 4f, HudLayout.Small, Palette.Paper, TextAlign.Center);
        t.Draw("Reset", BtnReset.Center.X, BtnReset.Y + 4f, HudLayout.Small, Palette.Paper, TextAlign.Center);
        t.Draw("Cancel", BtnClose.Center.X, BtnClose.Y + 4f, HudLayout.Small, Palette.Paper, TextAlign.Center);
        t.Draw("Save & Equip", BtnSave.Center.X, BtnSave.Y + 4f, HudLayout.Small, Palette.Gold, TextAlign.Center);
    }
}
