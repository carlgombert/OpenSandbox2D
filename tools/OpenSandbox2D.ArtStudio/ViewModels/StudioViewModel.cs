using System.Collections.ObjectModel;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenSandbox2D.Art;
using OpenSandbox2D.ArtStudio.Models;
using OpenSandbox2D.ArtStudio.Services;

namespace OpenSandbox2D.ArtStudio.ViewModels;

public partial class StudioViewModel : ViewModelBase
{
    public const int TabPixel = 0;
    public const int TabMap = 1;
    public const int TabAutotile = 2;
    public const int TabPngImport = 3;
    public const int TabProp = 4;

    private readonly string _contentRoot;
    private CharGrid? _editGrid;
    private CharGrid? _propEditGrid;
    private CharGrid? _undoSnapshot;
    private bool _strokeActive;
    private bool _mapStrokeStarted;
    private HitboxDragMode _hitboxDrag;
    private int _hitboxOriginX;
    private int _hitboxOriginY;
    private HitboxRect _hitboxDragStart;
    private int _lineOriginX;
    private int _lineOriginY;
    private int _selectOriginX;
    private int _selectOriginY;
    private PixelClipboard? _clipboard;
    private Rgba[]? _importPixels;
    private int _importWidth;
    private int _importHeight;
    private Bitmap? _importBitmap;
    private NpcDocument _npcs;
    private NpcEntry? _draggingNpc;
    private bool _npcsDirty;
    private CharacterSheetLayout? _characterLayout;
    private int _mapSelectOriginX;
    private int _mapSelectOriginY;
    private bool _mapSelectingRect;
    private bool _mapDraggingTiles;
    private bool _mapDraggingProp;
    private MapTileSelection? _tileDragStartSelection;
    private int _tileDragOriginX;
    private int _tileDragOriginY;
    private int _draggingPropIndex = -1;
    private float _propDragOffsetX;
    private float _propDragOffsetY;
    private AutotileDocument? _autotileDoc;
    private bool _syncingAutotileNeighbors;

    public StudioViewModel(string contentRoot)
    {
        _contentRoot = contentRoot;
        Palette = PaletteTable.Load(Path.Combine(contentRoot, "data", "palette.json"));
        TileCatalog = TilePreviewCatalog.Load(contentRoot);
        OverlayCatalog = OverlayPreviewCatalog.Load(contentRoot, Palette);
        PropCatalog = PropPreviewCatalog.Load(contentRoot, Palette);
        _npcs = NpcDocument.Load(Path.Combine(contentRoot, "data", "npcs.json"));
        TileKinds = new ObservableCollection<TileKindInfo>(
            TileKindInfo.Load(Path.Combine(contentRoot, "data", "tile_kinds.json")));
        Props = new ObservableCollection<PropPreviewDef>(
            PropCatalog.All.OrderBy(p => p.Id, StringComparer.OrdinalIgnoreCase));
        Windows = new ObservableCollection<string>(
            OverlayCatalog.WindowIds.OrderBy(id => id, StringComparer.OrdinalIgnoreCase));
        Assets = new ObservableCollection<AssetItem>();
        FilteredAssets = new ObservableCollection<AssetItem>();
        PropAssets = new ObservableCollection<AssetItem>();
        Maps = new ObservableCollection<AssetItem>();
        MapNpcs = new ObservableCollection<NpcEntry>();
        CharKeys = new ObservableCollection<CharKeyVm>();
        PaletteColors = new ObservableCollection<PaletteColorVm>();
        PaletteNames = new ObservableCollection<string>(Palette.Names);
        SheetDirs = new ObservableCollection<string>();
        AutotileSets = new ObservableCollection<AutotileListItem>();
        AutotileMaskSlots = new ObservableCollection<AutotileMaskSlotVm>();
        AutotileRules = new ObservableCollection<AutotileRuleVm>();
        TileDefIds = new ObservableCollection<string>();
        NeighborSideChoices = new ObservableCollection<string>(AutotileNeighborRule.BuiltinSideChoices);
        for (var mask = 0; mask < 16; mask++)
            AutotileMaskSlots.Add(new AutotileMaskSlotVm(mask));
        RebuildPaletteColors();
        RebuildNeighborSideChoices();

        SelectedTileKind = TileKinds.FirstOrDefault(t => t.Id == 1) ?? TileKinds.FirstOrDefault();
        SelectedProp = Props.FirstOrDefault();
        SelectedWindow = Windows.FirstOrDefault();
        RefreshAssetLists();
        StatusText = $"Content: {_contentRoot}";
    }

    public string ContentRoot => _contentRoot;
    public PaletteTable Palette { get; private set; }
    public TilePreviewCatalog TileCatalog { get; private set; }
    public OverlayPreviewCatalog OverlayCatalog { get; private set; }
    public PropPreviewCatalog PropCatalog { get; private set; }

    public ObservableCollection<AssetItem> Assets { get; }
    public ObservableCollection<AssetItem> FilteredAssets { get; }
    public ObservableCollection<AssetItem> PropAssets { get; }
    public ObservableCollection<AssetItem> Maps { get; }
    public ObservableCollection<NpcEntry> MapNpcs { get; }
    public ObservableCollection<TileKindInfo> TileKinds { get; }
    public ObservableCollection<PropPreviewDef> Props { get; }
    public ObservableCollection<string> Windows { get; }
    public ObservableCollection<CharKeyVm> CharKeys { get; }
    public ObservableCollection<PaletteColorVm> PaletteColors { get; }
    public ObservableCollection<string> PaletteNames { get; }
    public ObservableCollection<string> SheetDirs { get; }
    public ObservableCollection<AutotileListItem> AutotileSets { get; }
    public ObservableCollection<AutotileMaskSlotVm> AutotileMaskSlots { get; }
    public ObservableCollection<AutotileRuleVm> AutotileRules { get; }
    public ObservableCollection<string> TileDefIds { get; }
    public ObservableCollection<string> NeighborSideChoices { get; }

    [ObservableProperty] private int _modeTab;
    [ObservableProperty] private AssetItem? _selectedAsset;
    [ObservableProperty] private string _assetSearch = "";
    [ObservableProperty] private AssetItem? _selectedPropAsset;
    [ObservableProperty] private AssetItem? _selectedMapItem;
    [ObservableProperty] private AutotileListItem? _selectedAutotileSet;
    [ObservableProperty] private AutotileMaskSlotVm? _selectedAutotileMask;
    [ObservableProperty] private AutotileRuleVm? _selectedAutotileRule;
    [ObservableProperty] private string? _selectedTileDefId;
    [ObservableProperty] private string _autotileFallback = "";
    [ObservableProperty] private CharGrid? _grid;
    [ObservableProperty] private CharGrid? _propGrid;
    [ObservableProperty] private CharGrid? _autotilePreviewGrid;
    [ObservableProperty] private MapDocument? _map;
    [ObservableProperty] private DrawTool _drawTool = DrawTool.Pencil;
    [ObservableProperty] private MapTool _mapTool = MapTool.PaintTerrain;
    [ObservableProperty] private char _activeChar = 'a';
    [ObservableProperty] private CharKeyVm? _selectedCharKey;
    [ObservableProperty] private TileKindInfo? _selectedTileKind;
    [ObservableProperty] private PropPreviewDef? _selectedProp;
    [ObservableProperty] private string? _selectedWindow;
    [ObservableProperty] private bool _autotileNeighborN;
    [ObservableProperty] private bool _autotileNeighborE;
    [ObservableProperty] private bool _autotileNeighborS;
    [ObservableProperty] private bool _autotileNeighborW;
    [ObservableProperty] private int _autotileZoom = 10;
    [ObservableProperty] private bool _propSolid = true;
    [ObservableProperty] private bool _snapPropsToGrid = true;
    [ObservableProperty] private bool _propReadable;
    [ObservableProperty] private string _propTextRu = "";
    [ObservableProperty] private string _propTextEn = "";
    private bool _syncingPropReadFields;
    [ObservableProperty] private HitboxRect? _editHitbox;
    [ObservableProperty] private bool _showHitbox = true;
    [ObservableProperty] private PixelSelection? _selection;
    [ObservableProperty] private int _brushRadius = 1;
    [ObservableProperty] private int _zoom = 12;
    [ObservableProperty] private int _propZoom = 10;
    [ObservableProperty] private int _mapZoom = 2;
    [ObservableProperty] private bool _showGrid = true;
    [ObservableProperty] private bool _showCollision;
    [ObservableProperty] private bool _isDirty;
    [ObservableProperty] private string? _selectedNpcId;
    [ObservableProperty] private NpcEntry? _selectedMapNpc;
    [ObservableProperty] private string _statusText = "";
    [ObservableProperty] private string _documentTitle = "—";
    [ObservableProperty] private Bitmap? _importSource;
    [ObservableProperty] private int _importCropX;
    [ObservableProperty] private int _importCropY;
    [ObservableProperty] private int _importCropWidth = 16;
    [ObservableProperty] private int _importCropHeight = 16;
    [ObservableProperty] private int _importTargetSize = 16;
    [ObservableProperty] private double _importViewScale = 1;
    [ObservableProperty] private CharGrid? _importPreviewGrid;
    [ObservableProperty] private string _importFileName = "—";
    [ObservableProperty] private bool _isCharacterSheet;
    [ObservableProperty] private bool _showFrameGuides = true;
    [ObservableProperty] private bool _showOnionSkin = true;
    [ObservableProperty] private bool _animPlaying;
    [ObservableProperty] private int _sheetFrameWidth;
    [ObservableProperty] private int _sheetFrameHeight;
    [ObservableProperty] private int _sheetFrameCount;
    [ObservableProperty] private int _sheetDirCount;
    [ObservableProperty] private int _activeFrameIndex;
    [ObservableProperty] private int _activeDirIndex;
    [ObservableProperty] private string? _selectedSheetDir;
    [ObservableProperty] private CharGrid? _onionFrame;
    [ObservableProperty] private int _onionOffsetX;
    [ObservableProperty] private int _onionOffsetY;
    [ObservableProperty] private CharacterSheetLayout? _animLayout;
    [ObservableProperty] private MapTileSelection? _mapTileSelection;
    [ObservableProperty] private int _selectedMapPropIndex = -1;
    [ObservableProperty] private int _resizeMapWidth = 32;
    [ObservableProperty] private int _resizeMapHeight = 24;
    [ObservableProperty] private PaletteColorVm? _selectedPaletteColor;

    public string WindowTitle =>
        $"OpenSandbox2D Art Studio — {DocumentTitle}{(IsDirty || _npcsDirty ? " *" : "")}";
    public int MapObjectCount => Map?.Objects.Count ?? 0;
    public int MapWindowCount => Map?.FacadeDecor.Count ?? 0;
    public int MapNpcCount => MapNpcs.Count;
    public string MapSizeSummary => Map is null ? "—" : $"{Map.Width}×{Map.Height}";
    public bool IsPropEditor => ModeTab == TabProp;
    public bool HasClipboard => _clipboard is not null;
    public bool HasSelection => Selection is not null;
    public bool HasImportSource => ImportSource is not null;
    public string AssetFilterSummary =>
        string.IsNullOrWhiteSpace(AssetSearch)
            ? $"{FilteredAssets.Count} assets"
            : $"{FilteredAssets.Count} / {Assets.Count} match";
    public bool HasAutotileDoc => _autotileDoc is not null;
    public bool HasSelectedAutotileRule => SelectedAutotileRule is not null;
    public string AutotileSummary => _autotileDoc is null
        ? "No autotile set open"
        : $"{_autotileDoc.Key} · terrain id {_autotileDoc.TileId} · mask {CurrentAutotileMask} → {CurrentAutotileResolvedId}";
    public int CurrentAutotileMask
    {
        get
        {
            var mask = 0;
            if (AutotileNeighborN) mask |= AutotileMask.North;
            if (AutotileNeighborE) mask |= AutotileMask.East;
            if (AutotileNeighborS) mask |= AutotileMask.South;
            if (AutotileNeighborW) mask |= AutotileMask.West;
            return mask;
        }
    }
    public string CurrentAutotileResolvedId =>
        SelectedAutotileRule?.Tile
        ?? _autotileDoc?.Resolve(CurrentAutotileMask)
        ?? "—";
    public string CurrentAutotileMaskLabel => SelectedAutotileRule is { } rule
        ? $"Rule: {rule.Summary}"
        : AutotileDocument.DescribeMask(CurrentAutotileMask);
    public string SheetFrameSummary => IsCharacterSheet
        ? $"Sheet {SheetFrameCount}×{SheetDirCount} · frame {ActiveFrameIndex + 1}/{SheetFrameCount} · {SelectedSheetDir ?? "—"}"
        : "";
    public string HitboxSummary => EditHitbox is { } hb
        ? $"({hb.X},{hb.Y}) {hb.W}×{hb.H}"
        : "—";
    public string ClipboardSummary => _clipboard is null
        ? "Clipboard empty"
        : $"Clipboard {_clipboard.Width}×{_clipboard.Height}";
    public string ImportCropSummary => ImportSource is null
        ? "No PNG loaded"
        : $"Selection {ImportCropWidth}×{ImportCropHeight}  →  reduced to {ImportTargetSize}×{ImportTargetSize} px";

    public string ImportReduceLabel => $"Reduce to {ImportTargetSize}×{ImportTargetSize} px";

    public IReadOnlyList<int> ImportSizeChoices { get; } = new[] { 8, 12, 16, 24, 32, 48, 64 };

    public CharGrid? EditGrid => _editGrid;

    partial void OnIsDirtyChanged(bool value) => OnPropertyChanged(nameof(WindowTitle));
    partial void OnDocumentTitleChanged(string value) => OnPropertyChanged(nameof(WindowTitle));
    partial void OnModeTabChanged(int value) => OnPropertyChanged(nameof(IsPropEditor));
    partial void OnEditHitboxChanged(HitboxRect? value) => OnPropertyChanged(nameof(HitboxSummary));
    partial void OnSelectionChanged(PixelSelection? value) => OnPropertyChanged(nameof(HasSelection));
    partial void OnImportSourceChanged(Bitmap? value) => OnPropertyChanged(nameof(HasImportSource));
    partial void OnAssetSearchChanged(string value) => RebuildFilteredAssets();

    partial void OnSelectedAutotileSetChanged(AutotileListItem? value)
    {
        if (value is null)
            return;
        OpenAutotileSet(value);
    }

    partial void OnSelectedAutotileMaskChanged(AutotileMaskSlotVm? value)
    {
        if (value is null || _syncingAutotileNeighbors)
            return;
        ApplyMaskToNeighborToggles(value.Mask);
        RefreshAutotilePreview();
    }

    partial void OnAutotileNeighborNChanged(bool value) => OnAutotileNeighborToggled();
    partial void OnAutotileNeighborEChanged(bool value) => OnAutotileNeighborToggled();
    partial void OnAutotileNeighborSChanged(bool value) => OnAutotileNeighborToggled();
    partial void OnAutotileNeighborWChanged(bool value) => OnAutotileNeighborToggled();

    partial void OnAutotileFallbackChanged(string value)
    {
        if (_autotileDoc is null || _syncingAutotileNeighbors)
            return;
        var trimmed = (value ?? "").Trim();
        if (string.Equals(_autotileDoc.Fallback, trimmed, StringComparison.Ordinal))
            return;
        if (string.IsNullOrEmpty(trimmed))
            return;
        _autotileDoc.Fallback = trimmed;
        IsDirty = true;
        RefreshAutotileMaskSlots();
        RefreshAutotilePreview();
        StatusText = $"Fallback → {trimmed}";
    }

    partial void OnSelectedTileDefIdChanged(string? value)
    {
        // Selection alone does not assign; AssignAutotileTileCommand does.
    }
    partial void OnActiveFrameIndexChanged(int value)
    {
        OnPropertyChanged(nameof(SheetFrameSummary));
        RefreshOnionSkin();
        NotifyGrid();
    }

    partial void OnActiveDirIndexChanged(int value)
    {
        OnPropertyChanged(nameof(SheetFrameSummary));
        if (value >= 0 && value < SheetDirs.Count)
            SelectedSheetDir = SheetDirs[value];
        RefreshOnionSkin();
        NotifyGrid();
    }

    partial void OnSelectedSheetDirChanged(string? value)
    {
        if (value is null || _characterLayout is null)
            return;
        var idx = SheetDirs.IndexOf(value);
        if (idx >= 0 && idx != ActiveDirIndex)
            ActiveDirIndex = idx;
        OnPropertyChanged(nameof(SheetFrameSummary));
    }

    partial void OnShowOnionSkinChanged(bool value) => RefreshOnionSkin();
    partial void OnIsCharacterSheetChanged(bool value) => OnPropertyChanged(nameof(SheetFrameSummary));

    partial void OnImportTargetSizeChanged(int value)
    {
        OnPropertyChanged(nameof(ImportReduceLabel));
        OnPropertyChanged(nameof(ImportCropSummary));
        RefreshImportPreview();
    }

    partial void OnSelectedAssetChanged(AssetItem? value)
    {
        if (value is null)
            return;
        OpenAsset(value);
    }

    partial void OnSelectedPropAssetChanged(AssetItem? value)
    {
        if (value is null)
            return;
        OpenPropAsset(value);
    }

    partial void OnSelectedMapItemChanged(AssetItem? value)
    {
        if (value is null)
            return;
        OpenMap(value.FullPath);
    }

    partial void OnSelectedCharKeyChanged(CharKeyVm? value)
    {
        if (value is null)
            return;
        ActiveChar = value.Char;
        if (!string.IsNullOrEmpty(value.PaletteName))
            SelectedPaletteColor = PaletteColors.FirstOrDefault(p =>
                string.Equals(p.Name, value.PaletteName, StringComparison.OrdinalIgnoreCase));
    }

    partial void OnSelectedPaletteColorChanged(PaletteColorVm? value)
    {
        if (value is null || _editGrid is null)
            return;
        ActiveChar = _editGrid.EnsureCharForPalette(value.Name);
        RebuildCharKeys();
        SelectedCharKey = CharKeys.FirstOrDefault(c => c.Char == ActiveChar);
        StatusText = $"Paint with '{ActiveChar}' → {value.Name}";
    }

    partial void OnMapTileSelectionChanged(MapTileSelection? value) => NotifyMap();
    partial void OnSelectedMapPropIndexChanged(int value)
    {
        SyncPropReadFieldsFromSelection();
        NotifyMap();
    }

    partial void OnPropReadableChanged(bool value) => ApplyPropReadFieldsToSelection();

    partial void OnPropTextRuChanged(string value) => ApplyPropReadFieldsToSelection();

    partial void OnPropTextEnChanged(string value) => ApplyPropReadFieldsToSelection();

    partial void OnSelectedMapNpcChanged(NpcEntry? value)
    {
        SelectedNpcId = value?.Id;
        NotifyMap();
    }

    [RelayCommand]
    private void RefreshAssetLists()
    {
        Assets.Clear();
        foreach (var path in Directory.EnumerateFiles(Path.Combine(_contentRoot, "tiles"), "*.tile.json")
                     .OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
            Assets.Add(new AssetItem(Path.GetFileName(path), path, AssetKind.Tile));
        var windowsDir = Path.Combine(_contentRoot, "tiles", "windows");
        if (Directory.Exists(windowsDir))
        {
            foreach (var path in Directory.EnumerateFiles(windowsDir, "*.overlay.json")
                         .OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
                Assets.Add(new AssetItem(Path.GetFileName(path), path, AssetKind.Overlay));
        }

        foreach (var path in Directory.EnumerateFiles(Path.Combine(_contentRoot, "sprites"), "*.character.json")
                     .OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
            Assets.Add(new AssetItem(Path.GetFileName(path), path, AssetKind.Character));
        var portraits = Path.Combine(_contentRoot, "portraits");
        if (Directory.Exists(portraits))
        {
            foreach (var path in Directory.EnumerateFiles(portraits, "*.portrait.json")
                         .OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
                Assets.Add(new AssetItem(Path.GetFileName(path), path, AssetKind.Portrait));
        }

        PropAssets.Clear();
        var propsDir = Path.Combine(_contentRoot, "props");
        if (Directory.Exists(propsDir))
        {
            foreach (var path in Directory.EnumerateFiles(propsDir, "*.prop.json")
                         .OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
                PropAssets.Add(new AssetItem(Path.GetFileName(path), path, AssetKind.Prop));
        }

        Maps.Clear();
        foreach (var path in Directory.EnumerateFiles(Path.Combine(_contentRoot, "maps"), "*.json")
                     .OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
            Maps.Add(new AssetItem(Path.GetFileName(path), path, AssetKind.Tile));

        RefreshTileDefIds();
        RefreshAutotileSetList(keepSelection: true);
        RebuildFilteredAssets();

        if (SelectedPropAsset is null)
            SelectedPropAsset = PropAssets.FirstOrDefault();

        StatusText =
            $"{Assets.Count} art files, {AutotileSets.Count} autotiles, {PropAssets.Count} props, {Maps.Count} maps";
    }

    private void RebuildFilteredAssets()
    {
        var keep = SelectedAsset;
        FilteredAssets.Clear();
        var q = (AssetSearch ?? "").Trim();
        foreach (var asset in Assets)
        {
            if (q.Length == 0 ||
                asset.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                asset.Kind.ToString().Contains(q, StringComparison.OrdinalIgnoreCase))
                FilteredAssets.Add(asset);
        }

        if (keep is not null && FilteredAssets.Contains(keep))
            SelectedAsset = keep;
        else if (SelectedAsset is not null && !FilteredAssets.Contains(SelectedAsset))
        {
            // Keep selection even if filtered out so Save still targets the open file.
        }

        OnPropertyChanged(nameof(AssetFilterSummary));
    }

    [RelayCommand]
    private void ClearAssetSearch()
    {
        AssetSearch = "";
    }

    [RelayCommand]
    private void ReloadCatalog()
    {
        Palette = PaletteTable.Load(Path.Combine(_contentRoot, "data", "palette.json"));
        TileCatalog = TilePreviewCatalog.Load(_contentRoot);
        OverlayCatalog = OverlayPreviewCatalog.Load(_contentRoot, Palette);
        PropCatalog = PropPreviewCatalog.Load(_contentRoot, Palette);
        var selectedId = SelectedProp?.Id;
        var selectedWindow = SelectedWindow;
        var selectedKindId = SelectedTileKind?.Id;
        Props.Clear();
        foreach (var p in PropCatalog.All.OrderBy(d => d.Id, StringComparer.OrdinalIgnoreCase))
            Props.Add(p);
        SelectedProp = Props.FirstOrDefault(p => p.Id == selectedId) ?? Props.FirstOrDefault();
        Windows.Clear();
        foreach (var id in OverlayCatalog.WindowIds.OrderBy(w => w, StringComparer.OrdinalIgnoreCase))
            Windows.Add(id);
        SelectedWindow = Windows.FirstOrDefault(w => w == selectedWindow) ?? Windows.FirstOrDefault();
        TileKinds.Clear();
        foreach (var k in TileKindInfo.Load(Path.Combine(_contentRoot, "data", "tile_kinds.json")))
            TileKinds.Add(k);
        SelectedTileKind = TileKinds.FirstOrDefault(t => t.Id == selectedKindId)
                           ?? TileKinds.FirstOrDefault(t => t.Id == 1)
                           ?? TileKinds.FirstOrDefault();
        PaletteNames.Clear();
        foreach (var n in Palette.Names)
            PaletteNames.Add(n);
        RebuildPaletteColors();
        RebuildNeighborSideChoices();
        OnPropertyChanged(nameof(Palette));
        OnPropertyChanged(nameof(TileCatalog));
        OnPropertyChanged(nameof(OverlayCatalog));
        OnPropertyChanged(nameof(PropCatalog));
        NotifyGrid();
        NotifyMap();
        StatusText = $"Reloaded palette + tiles + overlays + {Props.Count} props + {Windows.Count} windows + {TileKinds.Count} kinds";
    }

    private void RebuildNeighborSideChoices()
    {
        NeighborSideChoices.Clear();
        foreach (var c in AutotileNeighborRule.BuiltinSideChoices)
            NeighborSideChoices.Add(c);
        foreach (var kind in TileKinds.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
        {
            if (!NeighborSideChoices.Contains(kind.Key))
                NeighborSideChoices.Add(kind.Key);
        }
    }

    public NewAssetViewModel CreateNewAssetViewModel() => new(Palette.Names, TileKinds.ToList());

    public NewAssetViewModel CreateNewAutotileTerrainViewModel() =>
        NewAssetViewModel.ForAutotileTerrain(
            Palette.Names,
            TileKinds.ToList(),
            TileDefIds.ToList(),
            SelectedTileDefId ?? CurrentAutotileResolvedId);

    public string? ApplyNewAsset(NewAssetDraft draft)
    {
        try
        {
            var assets = new NewAssetService(_contentRoot, Palette);
            return draft.Type switch
            {
                NewAssetType.TerrainKind => ApplyTerrain(assets, draft),
                NewAssetType.PixelTile => SelectAfterCreate(
                    assets.CreatePixelTile(draft.Id, draft.Palette, draft.Size), AssetKind.Tile),
                NewAssetType.Character => SelectAfterCreate(
                    assets.CreateCharacter(draft.Id, draft.FrameWidth, draft.FrameHeight, draft.FrameCount),
                    AssetKind.Character),
                NewAssetType.Portrait => SelectAfterCreate(
                    assets.CreatePortrait(draft.Id, draft.Size), AssetKind.Portrait),
                NewAssetType.Prop => SelectAfterCreate(
                    assets.CreateProp(draft.Id, draft.Width, draft.Height, draft.Palette), AssetKind.Prop),
                NewAssetType.Window => ApplyNewWindow(assets, draft),
                NewAssetType.Map => ApplyNewMap(assets, draft),
                _ => null
            };
        }
        catch (Exception ex)
        {
            StatusText = $"New asset failed: {ex.Message}";
            return null;
        }
    }

    private string ApplyTerrain(NewAssetService assets, NewAssetDraft draft)
    {
        var result = !string.IsNullOrWhiteSpace(draft.ExistingFillTileId) &&
                     draft.Wiring == TerrainWiring.AutotileFill
            ? assets.WireAutotileTerrain(
                draft.Id, draft.Palette, draft.NameEn, draft.NameRu, draft.ExistingFillTileId!, draft.Solid)
            : assets.CreateTerrain(
                draft.Id, draft.Palette, draft.NameEn, draft.NameRu, draft.Wiring, draft.Size, draft.Solid);
        RefreshAssetLists();
        ReloadCatalog();
        var item = Assets.FirstOrDefault(a =>
            string.Equals(a.FullPath, result.TilePath, StringComparison.OrdinalIgnoreCase));
        if (result.AutotilePath is not null)
        {
            RefreshAutotileSetList(keepSelection: false);
            ModeTab = TabAutotile;
            SelectedAutotileSet = AutotileSets.FirstOrDefault(a =>
                string.Equals(a.FullPath, result.AutotilePath, StringComparison.OrdinalIgnoreCase));
        }
        else if (item is not null)
        {
            ModeTab = TabPixel;
            SelectedAsset = item;
        }

        SelectedTileKind = TileKinds.FirstOrDefault(t => t.Id == result.Kind.Id) ?? SelectedTileKind;
        StatusText = result.WiredAsSingle
            ? $"Created terrain {result.Kind.Display} — now in Map builder → Terrain; singles + {Path.GetFileName(result.TilePath)}"
            : string.IsNullOrWhiteSpace(draft.ExistingFillTileId)
                ? $"Created terrain {result.Kind.Display} — now in Map builder → Terrain; {Path.GetFileName(result.AutotilePath)} open for neighbor masks"
                : $"Wired {draft.ExistingFillTileId} as terrain {result.Kind.Display} — Map builder → Terrain; assign other tiles to masks";
        return result.AutotilePath ?? result.TilePath;
    }

    private string ApplyNewMap(NewAssetService assets, NewAssetDraft draft)
    {
        var path = assets.CreateMap(draft.Id, draft.MapWidth, draft.MapHeight, draft.FillTileId, draft.Solid);
        RefreshAssetLists();
        ModeTab = TabMap;
        SelectedMapItem = Maps.FirstOrDefault(m =>
            string.Equals(m.FullPath, path, StringComparison.OrdinalIgnoreCase));
        StatusText = $"Created map {Path.GetFileName(path)} ({draft.MapWidth}×{draft.MapHeight})";
        return path;
    }

    private string ApplyNewWindow(NewAssetService assets, NewAssetDraft draft)
    {
        var path = assets.CreateWindow(draft.Id, draft.WidthTiles, draft.HeightTiles);
        RefreshAssetLists();
        ReloadCatalog();
        ModeTab = TabPixel;
        SelectedAsset = Assets.FirstOrDefault(a =>
            string.Equals(a.FullPath, path, StringComparison.OrdinalIgnoreCase));
        SelectedWindow = draft.Id;
        StatusText =
            $"Created window {draft.Id} ({draft.WidthTiles}×{draft.HeightTiles} tiles) — paint in Pixel editor, place from Map → Windows";
        return path;
    }

    [RelayCommand]
    private void ResizeCurrentMap()
    {
        if (Map is null)
        {
            StatusText = "Open a map first";
            return;
        }

        try
        {
            var fillId = SelectedTileKind?.Id ?? 1;
            var fillSolid = SelectedTileKind?.Solid ?? false;
            Map.Resize(ResizeMapWidth, ResizeMapHeight, fillId, fillSolid);
            MapTileSelection = null;
            SelectedMapPropIndex = -1;
            IsDirty = true;
            OnPropertyChanged(nameof(MapSizeSummary));
            NotifyMap();
            StatusText = $"Resized map to {Map.Width}×{Map.Height} (new cells = {SelectedTileKind?.Display ?? fillId.ToString()})";
        }
        catch (Exception ex)
        {
            StatusText = $"Resize failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private void ClearMapSelection()
    {
        MapTileSelection = null;
        SelectedMapPropIndex = -1;
        StatusText = "Map selection cleared";
        NotifyMap();
    }

    private string SelectAfterCreate(string path, AssetKind kind)
    {
        RefreshAssetLists();
        if (kind == AssetKind.Prop)
        {
            ReloadCatalog();
            ModeTab = TabProp;
            SelectedPropAsset = PropAssets.FirstOrDefault(a =>
                string.Equals(a.FullPath, path, StringComparison.OrdinalIgnoreCase));
        }
        else
        {
            ModeTab = TabPixel;
            SelectedAsset = Assets.FirstOrDefault(a =>
                string.Equals(a.FullPath, path, StringComparison.OrdinalIgnoreCase));
        }

        StatusText = $"Created {Path.GetFileName(path)}";
        return path;
    }

    [RelayCommand]
    private void PrevSheetFrame()
    {
        if (_characterLayout is null)
            return;
        ActiveFrameIndex = _characterLayout.PreviousFrame(ActiveFrameIndex);
    }

    [RelayCommand]
    private void NextSheetFrame()
    {
        if (_characterLayout is null)
            return;
        ActiveFrameIndex = _characterLayout.NextFrame(ActiveFrameIndex);
    }

    [RelayCommand]
    private void SelectActiveFrame()
    {
        if (_characterLayout is null || _editGrid is null)
            return;
        var (ox, oy) = _characterLayout.FrameOrigin(ActiveDirIndex, ActiveFrameIndex);
        Selection = new PixelSelection(ox, oy, _characterLayout.FrameWidth, _characterLayout.FrameHeight)
            .ClampTo(_editGrid.Width, _editGrid.Height);
        NotifyGrid();
        StatusText = $"Selected frame {SelectedSheetDir} #{ActiveFrameIndex + 1}";
    }

    [RelayCommand]
    private void ToggleAnimPreview()
    {
        if (!IsCharacterSheet)
            return;
        AnimPlaying = !AnimPlaying;
        StatusText = AnimPlaying ? "Walk-cycle preview playing" : "Walk-cycle preview stopped";
    }

    [RelayCommand]
    private void Save()
    {
        if (ModeTab == TabPixel)
            SaveAsset();
        else if (ModeTab == TabMap)
            SaveMap();
        else if (ModeTab == TabAutotile)
            SaveAutotile();
        else if (ModeTab == TabProp)
            SaveProp();
        else
            StatusText = "Nothing to save on this tab";
    }

    [RelayCommand]
    private void DeleteSelectedNpc()
    {
        if (SelectedMapNpc is null)
            return;
        var id = SelectedMapNpc.Id;
        if (!_npcs.TryRemove(SelectedMapNpc))
            return;
        SelectedMapNpc = null;
        _draggingNpc = null;
        _npcsDirty = true;
        RefreshMapNpcs();
        IsDirty = true;
        StatusText = $"Deleted NPC {id} (Save writes npcs.json)";
        OnPropertyChanged(nameof(WindowTitle));
    }

    [RelayCommand]
    private void UndoStroke()
    {
        if (_undoSnapshot is null)
            return;

        if (ModeTab == TabProp && _propEditGrid is not null &&
            _propEditGrid.Width == _undoSnapshot.Width &&
            _propEditGrid.Height == _undoSnapshot.Height)
        {
            _propEditGrid.CopyFrom(_undoSnapshot);
            IsDirty = true;
            NotifyPropGrid();
            StatusText = "Undo";
            return;
        }

        if (_editGrid is null ||
            _editGrid.Width != _undoSnapshot.Width ||
            _editGrid.Height != _undoSnapshot.Height)
            return;

        _editGrid.CopyFrom(_undoSnapshot);
        IsDirty = true;
        if (IsCharacterSheet)
            RefreshOnionSkin();
        NotifyGrid();
        StatusText = "Undo";
    }

    [RelayCommand]
    private void CopySelection()
    {
        if (_editGrid is null || Selection is not { } sel)
        {
            StatusText = "Nothing selected to copy";
            return;
        }

        _clipboard = _editGrid.ExtractClipboard(sel.X, sel.Y, sel.W, sel.H);
        OnPropertyChanged(nameof(HasClipboard));
        OnPropertyChanged(nameof(ClipboardSummary));
        StatusText = $"Copied {sel.W}×{sel.H} ({_clipboard.PixelCount} px) — paste into any tile";
    }

    [RelayCommand]
    private void PasteClipboard()
    {
        if (_editGrid is null || _clipboard is null)
        {
            StatusText = "Clipboard empty";
            return;
        }

        var destX = Selection?.X ?? 0;
        var destY = Selection?.Y ?? 0;
        _undoSnapshot = _editGrid.Clone();
        _editGrid.PasteClipboard(_clipboard, destX, destY);
        Selection = new PixelSelection(destX, destY, _clipboard.Width, _clipboard.Height)
            .ClampTo(_editGrid.Width, _editGrid.Height);
        RebuildCharKeys();
        IsDirty = true;
        NotifyGrid();
        StatusText = $"Pasted {_clipboard.Width}×{_clipboard.Height} at ({destX},{destY})";
    }

    [RelayCommand]
    private void ClearSelection()
    {
        Selection = null;
        StatusText = "Selection cleared";
        NotifyGrid();
    }

    [RelayCommand]
    private void FlipHorizontal() => ApplyGridTransform("Flip H", (g, x, y, w, h) =>
    {
        g.FlipHorizontal(x, y, w, h);
        return true;
    });

    [RelayCommand]
    private void FlipVertical() => ApplyGridTransform("Flip V", (g, x, y, w, h) =>
    {
        g.FlipVertical(x, y, w, h);
        return true;
    });

    [RelayCommand]
    private void RotateClockwise() => ApplyGridTransform("Rotate CW", (g, x, y, w, h) =>
        g.RotateClockwise(x, y, w, h));

    [RelayCommand]
    private void RotateCounterClockwise() => ApplyGridTransform("Rotate CCW", (g, x, y, w, h) =>
        g.RotateCounterClockwise(x, y, w, h));

    private void ApplyGridTransform(string label, Func<CharGrid, int, int, int, int, bool> apply)
    {
        CharGrid? grid = null;
        Action? notify = null;
        if (ModeTab == TabProp && _propEditGrid is not null)
        {
            grid = _propEditGrid;
            notify = NotifyPropGrid;
        }
        else if (_editGrid is not null)
        {
            grid = _editGrid;
            notify = () =>
            {
                if (IsCharacterSheet)
                    RefreshOnionSkin();
                NotifyGrid();
            };
        }

        if (grid is null || notify is null)
        {
            StatusText = "Open a tile, character, portrait, or prop first";
            return;
        }

        int x = 0, y = 0, w = grid.Width, h = grid.Height;
        var scoped = false;
        if (ModeTab != TabProp && Selection is { } sel)
        {
            x = sel.X;
            y = sel.Y;
            w = sel.W;
            h = sel.H;
            scoped = true;
        }

        _undoSnapshot = grid.Clone();
        if (!apply(grid, x, y, w, h))
        {
            StatusText = $"{label} needs a square region (select a square, or use a square tile)";
            return;
        }

        IsDirty = true;
        notify();
        StatusText = scoped
            ? $"{label} selection {w}×{h} at ({x},{y})"
            : $"{label} entire {grid.Width}×{grid.Height}";
    }

    public void LoadImportPng(string path)
    {
        try
        {
            var (bitmap, pixels, w, h) = PngPixelLoader.Load(path);
            _importBitmap?.Dispose();
            _importBitmap = bitmap;
            _importPixels = pixels;
            _importWidth = w;
            _importHeight = h;
            ImportSource = bitmap;
            ImportFileName = Path.GetFileName(path);
            ImportViewScale = Math.Clamp(480.0 / Math.Max(w, h), 0.1, 8.0);
            if (!ImportSizeChoices.Contains(ImportTargetSize))
                ImportTargetSize = 16;
            UseEntireImportImage();
            StatusText =
                $"Loaded {w}×{h}. Entire image selected — pick Reduce to size, then Copy to clipboard";
        }
        catch (Exception ex)
        {
            StatusText = $"PNG load failed: {ex.Message}";
        }
    }

    public void NotifyImportCropChanged()
    {
        OnPropertyChanged(nameof(ImportCropSummary));
        RefreshImportPreview();
    }

    [RelayCommand]
    private void UseEntireImportImage()
    {
        if (ImportSource is null || _importWidth <= 0 || _importHeight <= 0)
        {
            StatusText = "Load a PNG first";
            return;
        }

        ImportCropX = 0;
        ImportCropY = 0;
        ImportCropWidth = _importWidth;
        ImportCropHeight = _importHeight;
        OnPropertyChanged(nameof(ImportCropSummary));
        RefreshImportPreview();
        StatusText =
            $"Using entire {_importWidth}×{_importHeight} image → reduce to {ImportTargetSize}×{ImportTargetSize}";
    }

    [RelayCommand]
    private void CopyImportToClipboard()
    {
        if (_importPixels is null || ImportSource is null)
        {
            StatusText = "Load a PNG first";
            return;
        }

        try
        {
            var clip = ImagePixelImport.ToClipboard(
                _importPixels,
                _importWidth,
                _importHeight,
                ImportCropX,
                ImportCropY,
                ImportCropWidth,
                ImportCropHeight,
                ImportTargetSize,
                Palette);
            _clipboard = clip;
            OnPropertyChanged(nameof(HasClipboard));
            OnPropertyChanged(nameof(ClipboardSummary));
            StatusText =
                $"Copied reduced {clip.Width}×{clip.Height} ({clip.Palette.Count} colors) — open a tile and Paste (Ctrl+V)";
        }
        catch (Exception ex)
        {
            StatusText = $"Import failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private void SelectDrawTool(string name)
    {
        if (!Enum.TryParse<DrawTool>(name, true, out var tool))
            return;
        DrawTool = tool;
        if (tool == DrawTool.Hitbox)
            ShowHitbox = true;
    }

    [RelayCommand]
    private void SelectMapTool(string name)
    {
        if (Enum.TryParse<MapTool>(name, true, out var tool))
            MapTool = tool;
    }

    public void BeginPixel(int x, int y)
    {
        if (_editGrid is null)
            return;
        _strokeActive = true;
        if (DrawTool == DrawTool.Eraser)
        {
            // Rebind any color wrongly stored on '.' so erase → transparent works.
            _editGrid.NormalizeTransparentDot();
            RebuildCharKeys();
        }

        _undoSnapshot = _editGrid.Clone();

        switch (DrawTool)
        {
            case DrawTool.Select:
                _selectOriginX = x;
                _selectOriginY = y;
                Selection = new PixelSelection(x, y, 1, 1).ClampTo(_editGrid.Width, _editGrid.Height);
                StatusText = $"Select ({x},{y})";
                NotifyGrid();
                break;
            case DrawTool.Line:
                _lineOriginX = x;
                _lineOriginY = y;
                ApplyLinePreview(x, y);
                break;
            case DrawTool.Fill:
            case DrawTool.Eyedropper:
                ApplyPixel(x, y, true);
                break;
            default:
                ApplyPixel(x, y, true);
                break;
        }
    }

    public void ContinuePixel(int x, int y)
    {
        if (!_strokeActive || _editGrid is null)
            return;

        switch (DrawTool)
        {
            case DrawTool.Select:
                Selection = PixelSelection.FromCorners(_selectOriginX, _selectOriginY, x, y)
                    .ClampTo(_editGrid.Width, _editGrid.Height);
                NotifyGrid();
                break;
            case DrawTool.Line:
                ApplyLinePreview(x, y);
                break;
            case DrawTool.Fill:
            case DrawTool.Eyedropper:
                break;
            default:
                ApplyPixel(x, y, false);
                break;
        }
    }

    public void EndPixel()
    {
        if (!_strokeActive)
            return;
        _strokeActive = false;
        if (IsCharacterSheet)
            RefreshOnionSkin();

        if (DrawTool == DrawTool.Select && Selection is { } sel)
            StatusText = $"Selected {sel.W}×{sel.H} at ({sel.X},{sel.Y}) — Ctrl+C copy, Ctrl+V paste";
        else if (DrawTool == DrawTool.Line)
            StatusText = $"Line done (brush {BrushRadius})";

        if (IsDirty || DrawTool is DrawTool.Select or DrawTool.Line)
            NotifyGrid();
    }

    public void BeginPropPointer(int x, int y)
    {
        if (_propEditGrid is null)
            return;
        BeginHitbox(x, y);
    }

    public void ContinuePropPointer(int x, int y) => ContinueHitbox(x, y);

    public void EndPropPointer()
    {
        if (_hitboxDrag == HitboxDragMode.None)
            return;
        _hitboxDrag = HitboxDragMode.None;
        StatusText = EditHitbox is { } hb
            ? $"Hitbox ({hb.X},{hb.Y}) {hb.W}×{hb.H}"
            : "Hitbox cleared";
        NotifyPropGrid();
    }

    public void BeginMapTile(int x, int y, float worldX = 0, float worldY = 0)
    {
        _mapStrokeStarted = true;
        ApplyMap(x, y, worldX, worldY, first: true);
    }

    public void ContinueMapTile(int x, int y, float worldX = 0, float worldY = 0)
    {
        if (!_mapStrokeStarted)
            return;
        ApplyMap(x, y, worldX, worldY, first: false);
    }

    public void EndMapTile()
    {
        if (_mapSelectingRect && Map is not null && MapTileSelection is { } sel)
        {
            MapTileSelection = sel.ClampTo(Map.Width, Map.Height);
            StatusText = $"Selected tiles {MapTileSelection.Value.W}×{MapTileSelection.Value.H} at ({MapTileSelection.Value.X},{MapTileSelection.Value.Y}) — drag inside to move";
        }

        _mapStrokeStarted = false;
        _mapSelectingRect = false;
        _mapDraggingTiles = false;
        _mapDraggingProp = false;
        _draggingPropIndex = -1;
        _draggingNpc = null;
        _tileDragStartSelection = null;
    }

    public event Action? GridChanged;
    public event Action? PropGridChanged;
    public event Action? MapChanged;

    private void ApplyPixel(int x, int y, bool first)
    {
        if (_editGrid is null || !_editGrid.InBounds(x, y))
            return;

        switch (DrawTool)
        {
            case DrawTool.Eyedropper:
                ActiveChar = _editGrid[x, y];
                SelectedCharKey = CharKeys.FirstOrDefault(c => c.Char == ActiveChar);
                StatusText = $"Eyedropper '{ActiveChar}'";
                break;
            case DrawTool.Fill:
                if (!first) break;
                _editGrid.FloodFill(x, y, ActiveChar);
                IsDirty = true;
                NotifyGrid();
                break;
            case DrawTool.Eraser:
                _editGrid.StampBrush(x, y, BrushRadius, '.');
                IsDirty = true;
                NotifyGrid();
                break;
            case DrawTool.Pencil:
                _editGrid.StampBrush(x, y, BrushRadius, ActiveChar);
                IsDirty = true;
                NotifyGrid();
                break;
            default:
                _editGrid.StampBrush(x, y, BrushRadius, ActiveChar);
                IsDirty = true;
                NotifyGrid();
                break;
        }
    }

    private void ApplyLinePreview(int x, int y)
    {
        if (_editGrid is null || _undoSnapshot is null)
            return;
        _editGrid.CopyFrom(_undoSnapshot);
        _editGrid.DrawLine(_lineOriginX, _lineOriginY, x, y, BrushRadius, ActiveChar);
        IsDirty = true;
        NotifyGrid();
        StatusText = $"Line ({_lineOriginX},{_lineOriginY})→({x},{y}) r={BrushRadius}";
    }

    private void BeginHitbox(int x, int y)
    {
        if (_propEditGrid is null)
            return;

        _hitboxOriginX = x;
        _hitboxOriginY = y;
        var current = EditHitbox ?? HitboxRect.DefaultFor(
            _propEditGrid.Width, _propEditGrid.Height, _propEditGrid.Width / 2, _propEditGrid.Height);
        _hitboxDragStart = current;
        _hitboxDrag = ClassifyHitboxDrag(x, y, current);
        if (_hitboxDrag == HitboxDragMode.Create)
            EditHitbox = new HitboxRect(x, y, 1, 1).ClampTo(_propEditGrid.Width, _propEditGrid.Height);
        IsDirty = true;
        NotifyPropGrid();
    }

    private void ContinueHitbox(int x, int y)
    {
        if (_propEditGrid is null || _hitboxDrag == HitboxDragMode.None)
            return;

        var gw = _propEditGrid.Width;
        var gh = _propEditGrid.Height;
        x = Math.Clamp(x, 0, gw - 1);
        y = Math.Clamp(y, 0, gh - 1);
        var start = _hitboxDragStart;

        HitboxRect next = _hitboxDrag switch
        {
            HitboxDragMode.Create => NormalizeRect(_hitboxOriginX, _hitboxOriginY, x, y),
            HitboxDragMode.Move => new HitboxRect(
                start.X + (x - _hitboxOriginX),
                start.Y + (y - _hitboxOriginY),
                start.W,
                start.H),
            HitboxDragMode.ResizeL => new HitboxRect(
                Math.Min(x, start.X + start.W - 1),
                start.Y,
                Math.Abs(start.X + start.W - x),
                start.H),
            HitboxDragMode.ResizeR => new HitboxRect(
                start.X,
                start.Y,
                Math.Max(1, x - start.X + 1),
                start.H),
            HitboxDragMode.ResizeT => new HitboxRect(
                start.X,
                Math.Min(y, start.Y + start.H - 1),
                start.W,
                Math.Abs(start.Y + start.H - y)),
            HitboxDragMode.ResizeB => new HitboxRect(
                start.X,
                start.Y,
                start.W,
                Math.Max(1, y - start.Y + 1)),
            _ => start
        };

        EditHitbox = next.ClampTo(gw, gh);
        IsDirty = true;
        NotifyPropGrid();
    }

    private static HitboxDragMode ClassifyHitboxDrag(int x, int y, HitboxRect box)
    {
        const int edge = 1;
        var inside = x >= box.X && x < box.X + box.W && y >= box.Y && y < box.Y + box.H;
        var nearL = Math.Abs(x - box.X) <= edge && y >= box.Y - edge && y <= box.Y + box.H + edge;
        var nearR = Math.Abs(x - (box.X + box.W - 1)) <= edge && y >= box.Y - edge && y <= box.Y + box.H + edge;
        var nearT = Math.Abs(y - box.Y) <= edge && x >= box.X - edge && x <= box.X + box.W + edge;
        var nearB = Math.Abs(y - (box.Y + box.H - 1)) <= edge && x >= box.X - edge && x <= box.X + box.W + edge;

        if (nearL && inside) return HitboxDragMode.ResizeL;
        if (nearR && inside) return HitboxDragMode.ResizeR;
        if (nearT && inside) return HitboxDragMode.ResizeT;
        if (nearB && inside) return HitboxDragMode.ResizeB;
        if (inside) return HitboxDragMode.Move;
        return HitboxDragMode.Create;
    }

    private static HitboxRect NormalizeRect(int x0, int y0, int x1, int y1)
    {
        var left = Math.Min(x0, x1);
        var top = Math.Min(y0, y1);
        var w = Math.Abs(x1 - x0) + 1;
        var h = Math.Abs(y1 - y0) + 1;
        return new HitboxRect(left, top, w, h);
    }

    private void ApplyMap(int x, int y, float worldX, float worldY, bool first)
    {
        if (Map is null)
            return;
        switch (MapTool)
        {
            case MapTool.SelectTiles:
                ApplySelectTiles(x, y, first);
                return;
            case MapTool.SelectProp:
                ApplySelectProp(worldX, worldY, first);
                return;
            case MapTool.Collision:
                // Paint solid on drag; toggle only on click-down.
                if (first)
                    Map.SetSolid(x, y, !Map.GetSolid(x, y));
                else
                    Map.SetSolid(x, y, true);
                break;
            case MapTool.Spawn:
                if (!first)
                    break;
                Map.SpawnX = x;
                Map.SpawnY = y;
                break;
            case MapTool.PlaceProp:
                if (!first || SelectedProp is null)
                    break;
                var (px, py) = SnapPropPosition(worldX, worldY);
                Map.AddObject(
                    SelectedProp.Id,
                    px,
                    py,
                    PropSolid,
                    PropReadable,
                    PropTextRu,
                    PropTextEn);
                StatusText =
                    $"Placed {SelectedProp.Id} @ ({px},{py}) solid={PropSolid}" +
                    (SnapPropsToGrid ? " snapped" : "") +
                    (PropReadable ? " readable" : "");
                IsDirty = true;
                NotifyMap();
                return;
            case MapTool.EraseProp:
                if (!Map.TryEraseObjectAt(worldX, worldY, id =>
                        PropCatalog.TryGet(id, out var def) ? def : null))
                    return;
                StatusText = $"Erased prop near ({MathF.Round(worldX)},{MathF.Round(worldY)})";
                IsDirty = true;
                NotifyMap();
                return;
            case MapTool.PlaceWindow:
                if (!first || string.IsNullOrWhiteSpace(SelectedWindow))
                    break;
                Map.AddFacadeDecor(x, y, SelectedWindow);
                StatusText = $"Window {SelectedWindow} @ ({x},{y})";
                IsDirty = true;
                NotifyMap();
                return;
            case MapTool.EraseWindow:
                if (!Map.TryEraseFacadeDecorAt(x, y))
                    return;
                StatusText = $"Erased window @ ({x},{y})";
                IsDirty = true;
                NotifyMap();
                return;
            case MapTool.MoveNpc:
                if (first)
                {
                    _draggingNpc = _npcs.FindNearest(Map.Id, x, y, maxDist: 0)
                                     ?? _npcs.FindNearest(Map.Id, x, y, maxDist: 1);
                    SelectedMapNpc = _draggingNpc;
                    if (_draggingNpc is null)
                    {
                        StatusText = "No NPC on that tile — click an NPC marker to move";
                        return;
                    }
                }

                if (_draggingNpc is null)
                    return;
                if (_draggingNpc.X == x && _draggingNpc.Y == y && !first)
                    return;
                _draggingNpc.X = x;
                _draggingNpc.Y = y;
                _npcsDirty = true;
                IsDirty = true;
                RefreshMapNpcs(keepSelectionId: _draggingNpc.Id);
                StatusText = $"Moved {_draggingNpc.Display} → ({x},{y})";
                OnPropertyChanged(nameof(WindowTitle));
                return;
            case MapTool.DeleteNpc:
                if (!first)
                    return;
                var victim = _npcs.FindNearest(Map.Id, x, y, maxDist: 0)
                             ?? _npcs.FindNearest(Map.Id, x, y, maxDist: 1);
                if (victim is null)
                {
                    StatusText = "No NPC on that tile";
                    return;
                }

                _npcs.TryRemove(victim);
                if (SelectedMapNpc?.Id == victim.Id)
                    SelectedMapNpc = null;
                if (_draggingNpc?.Id == victim.Id)
                    _draggingNpc = null;
                _npcsDirty = true;
                IsDirty = true;
                RefreshMapNpcs();
                StatusText =
                    $"Deleted {victim.Display}" +
                    (victim.IsInteractable ? "" : " (non-interactable)") +
                    " — Save writes npcs.json";
                OnPropertyChanged(nameof(WindowTitle));
                return;
            default:
                if (SelectedTileKind is not null)
                {
                    Map.SetTile(x, y, SelectedTileKind.Id);
                    Map.SetSolid(x, y, SelectedTileKind.Solid);
                }
                break;
        }

        IsDirty = true;
        NotifyMap();
        StatusText = $"Map ({x},{y}) tool={MapTool}";
    }

    private void ApplySelectTiles(int x, int y, bool first)
    {
        if (Map is null)
            return;

        if (first)
        {
            if (MapTileSelection is { } existing && existing.Contains(x, y))
            {
                _mapDraggingTiles = true;
                _mapSelectingRect = false;
                _tileDragStartSelection = existing;
                _tileDragOriginX = x;
                _tileDragOriginY = y;
                StatusText = $"Dragging tiles {existing.W}×{existing.H}";
                return;
            }

            _mapDraggingTiles = false;
            _mapSelectingRect = true;
            _mapSelectOriginX = x;
            _mapSelectOriginY = y;
            MapTileSelection = new MapTileSelection(x, y, 1, 1).ClampTo(Map.Width, Map.Height);
            SelectedMapPropIndex = -1;
            NotifyMap();
            StatusText = $"Selecting tiles ({x},{y})";
            return;
        }

        if (_mapSelectingRect)
        {
            MapTileSelection = OpenSandbox2D.Art.MapTileSelection.FromCorners(_mapSelectOriginX, _mapSelectOriginY, x, y)
                .ClampTo(Map.Width, Map.Height);
            NotifyMap();
            return;
        }

        if (_mapDraggingTiles && _tileDragStartSelection is { } start)
        {
            var dx = x - _tileDragOriginX;
            var dy = y - _tileDragOriginY;
            if (dx == 0 && dy == 0)
                return;

            var vacateId = SelectedTileKind?.Id ?? 1;
            var vacateSolid = SelectedTileKind?.Solid ?? false;
            Map.MoveTileBlock(start.X, start.Y, start.W, start.H, start.X + dx, start.Y + dy, vacateId, vacateSolid);
            var moved = new MapTileSelection(start.X + dx, start.Y + dy, start.W, start.H)
                .ClampTo(Map.Width, Map.Height);
            MapTileSelection = moved;
            _tileDragStartSelection = moved;
            _tileDragOriginX = x;
            _tileDragOriginY = y;
            IsDirty = true;
            NotifyMap();
            StatusText = $"Moved tiles to ({moved.X},{moved.Y})";
        }
    }

    private void ApplySelectProp(float worldX, float worldY, bool first)
    {
        if (Map is null)
            return;

        if (first)
        {
            var index = Map.FindObjectIndexAt(worldX, worldY, id =>
                PropCatalog.TryGet(id, out var def) ? def : null);
            if (index < 0)
            {
                SelectedMapPropIndex = -1;
                StatusText = "No prop under cursor";
                NotifyMap();
                return;
            }

            SelectedMapPropIndex = index;
            MapTileSelection = null;
            var obj = Map.Objects[index];
            _draggingPropIndex = index;
            _mapDraggingProp = true;
            _propDragOffsetX = worldX - obj.X;
            _propDragOffsetY = worldY - obj.Y;
            StatusText = obj.Readable
                ? $"Selected prop {obj.PropId} (readable) — drag to move"
                : $"Selected prop {obj.PropId} — drag to move";
            NotifyMap();
            return;
        }

        if (!_mapDraggingProp || _draggingPropIndex < 0 || _draggingPropIndex >= Map.Objects.Count)
            return;

        var prop = Map.Objects[_draggingPropIndex];
        var (nx, ny) = SnapPropPosition(worldX - _propDragOffsetX, worldY - _propDragOffsetY);
        if (MathF.Abs(prop.X - nx) < 0.01f && MathF.Abs(prop.Y - ny) < 0.01f)
            return;
        prop.X = nx;
        prop.Y = ny;
        IsDirty = true;
        NotifyMap();
        StatusText = $"Moved {prop.PropId} → ({nx},{ny})" + (SnapPropsToGrid ? " (snapped)" : "");
    }

    private (float X, float Y) SnapPropPosition(float worldX, float worldY)
    {
        if (Map is null || !SnapPropsToGrid)
            return (MathF.Round(worldX), MathF.Round(worldY));

        // Floor into the tile under the cursor (not Round to nearest edge — that sat on seams).
        var ts = Math.Max(1, Map.TileSize);
        var maxTx = Math.Max(0, Map.Width - 1);
        var maxTy = Math.Max(0, Map.Height - 1);
        var tx = Math.Clamp((int)MathF.Floor(worldX / ts), 0, maxTx);
        var ty = Math.Clamp((int)MathF.Floor(worldY / ts), 0, maxTy);
        return (tx * ts, ty * ts);
    }

    private void RefreshTileDefIds()
    {
        var keep = SelectedTileDefId;
        TileDefIds.Clear();
        foreach (var path in Directory.EnumerateFiles(Path.Combine(_contentRoot, "tiles"), "*.tile.json")
                     .OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
        {
            var id = Path.GetFileName(path);
            if (id.EndsWith(".tile.json", StringComparison.OrdinalIgnoreCase))
                id = id[..^".tile.json".Length];
            TileDefIds.Add(id);
        }

        SelectedTileDefId = keep is not null && TileDefIds.Contains(keep)
            ? keep
            : TileDefIds.FirstOrDefault();
    }

    private void RefreshAutotileSetList(bool keepSelection)
    {
        var keepPath = keepSelection ? SelectedAutotileSet?.FullPath : null;
        AutotileSets.Clear();
        foreach (var item in AutotileDocument.ListSets(_contentRoot))
            AutotileSets.Add(item);

        if (keepPath is not null)
        {
            SelectedAutotileSet = AutotileSets.FirstOrDefault(a =>
                string.Equals(a.FullPath, keepPath, StringComparison.OrdinalIgnoreCase));
        }
        else if (SelectedAutotileSet is null)
        {
            SelectedAutotileSet = AutotileSets.FirstOrDefault();
        }
    }

    private void OpenAutotileSet(AutotileListItem item)
    {
        try
        {
            _autotileDoc = AutotileDocument.Load(item.FullPath);
            _syncingAutotileNeighbors = true;
            AutotileFallback = _autotileDoc.Fallback;
            _syncingAutotileNeighbors = false;
            DocumentTitle = Path.GetFileName(item.FullPath);
            IsDirty = false;
            RefreshAutotileMaskSlots();
            RefreshAutotileRules();
            SelectedAutotileMask = AutotileMaskSlots.FirstOrDefault(s => s.Mask == 15)
                                   ?? AutotileMaskSlots.FirstOrDefault();
            ApplyMaskToNeighborToggles(SelectedAutotileMask?.Mask ?? 15);
            SelectedTileDefId = _autotileDoc.Resolve(CurrentAutotileMask);
            RefreshAutotilePreview();
            OnPropertyChanged(nameof(HasAutotileDoc));
            OnPropertyChanged(nameof(AutotileSummary));
            StatusText =
                $"Opened {_autotileDoc.Key} — masks for same-terrain, or add custom rules (e.g. E=water)";
        }
        catch (Exception ex)
        {
            _autotileDoc = null;
            AutotilePreviewGrid = null;
            AutotileRules.Clear();
            StatusText = $"Open autotile failed: {ex.Message}";
            OnPropertyChanged(nameof(HasAutotileDoc));
            OnPropertyChanged(nameof(AutotileSummary));
        }
    }

    private void RefreshAutotileRules()
    {
        AutotileRules.Clear();
        if (_autotileDoc is null)
            return;
        for (var i = 0; i < _autotileDoc.Rules.Count; i++)
            AutotileRules.Add(new AutotileRuleVm(i, _autotileDoc.Rules[i], OnAutotileRuleEdited));
        SelectedAutotileRule = AutotileRules.FirstOrDefault();
    }

    private void OnAutotileRuleEdited(AutotileRuleVm vm)
    {
        if (_autotileDoc is null)
            return;
        try
        {
            _autotileDoc.ReplaceRuleAt(vm.Index, vm.ToRule());
            IsDirty = true;
            vm.RefreshSummary();
            if (ReferenceEquals(SelectedAutotileRule, vm))
            {
                SelectedTileDefId = vm.Tile;
                RefreshAutotilePreviewForRule(vm);
            }

            StatusText = $"Rule updated: {vm.Summary}";
        }
        catch (Exception ex)
        {
            StatusText = $"Rule edit failed: {ex.Message}";
        }
    }

    private void RefreshAutotileMaskSlots()
    {
        if (_autotileDoc is null)
            return;
        foreach (var slot in AutotileMaskSlots)
        {
            var resolved = _autotileDoc.Resolve(slot.Mask);
            var explicitId = _autotileDoc.HasExplicitMask(slot.Mask)
                ? _autotileDoc.Masks[slot.Mask]
                : null;
            slot.Update(resolved, explicitId);
        }
    }

    private void OnAutotileNeighborToggled()
    {
        if (_syncingAutotileNeighbors)
            return;
        var mask = CurrentAutotileMask;
        _syncingAutotileNeighbors = true;
        SelectedAutotileMask = AutotileMaskSlots.FirstOrDefault(s => s.Mask == mask);
        _syncingAutotileNeighbors = false;
        if (_autotileDoc is not null)
            SelectedTileDefId = _autotileDoc.Resolve(mask);
        RefreshAutotilePreview();
        OnPropertyChanged(nameof(AutotileSummary));
        OnPropertyChanged(nameof(CurrentAutotileMask));
        OnPropertyChanged(nameof(CurrentAutotileMaskLabel));
        OnPropertyChanged(nameof(CurrentAutotileResolvedId));
    }

    private void ApplyMaskToNeighborToggles(int mask)
    {
        _syncingAutotileNeighbors = true;
        AutotileNeighborN = (mask & AutotileMask.North) != 0;
        AutotileNeighborE = (mask & AutotileMask.East) != 0;
        AutotileNeighborS = (mask & AutotileMask.South) != 0;
        AutotileNeighborW = (mask & AutotileMask.West) != 0;
        _syncingAutotileNeighbors = false;
        if (_autotileDoc is not null)
            SelectedTileDefId = _autotileDoc.Resolve(mask);
        OnPropertyChanged(nameof(AutotileSummary));
        OnPropertyChanged(nameof(CurrentAutotileMask));
        OnPropertyChanged(nameof(CurrentAutotileMaskLabel));
        OnPropertyChanged(nameof(CurrentAutotileResolvedId));
    }

    private void RefreshAutotilePreview()
    {
        if (_autotileDoc is null)
        {
            AutotilePreviewGrid = null;
            return;
        }

        if (SelectedAutotileRule is { } rule)
        {
            RefreshAutotilePreviewForRule(rule);
            return;
        }

        ShowAutotilePreviewTile(_autotileDoc.Resolve(CurrentAutotileMask));
    }

    private void RefreshAutotilePreviewForRule(AutotileRuleVm rule)
    {
        ShowAutotilePreviewTile(rule.Tile);
        OnPropertyChanged(nameof(AutotileSummary));
        OnPropertyChanged(nameof(CurrentAutotileResolvedId));
    }

    private void ShowAutotilePreviewTile(string defId)
    {
        var path = Path.Combine(_contentRoot, "tiles", $"{defId}.tile.json");
        if (!File.Exists(path))
        {
            AutotilePreviewGrid = null;
            StatusText = $"Missing tile art '{defId}.tile.json'";
            OnPropertyChanged(nameof(AutotileSummary));
            OnPropertyChanged(nameof(CurrentAutotileResolvedId));
            return;
        }

        try
        {
            var doc = TileArtDocument.Load(path);
            AutotilePreviewGrid = null;
            AutotilePreviewGrid = doc.Grid;
            OnPropertyChanged(nameof(AutotileSummary));
            OnPropertyChanged(nameof(CurrentAutotileResolvedId));
            OnPropertyChanged(nameof(CurrentAutotileMaskLabel));
        }
        catch (Exception ex)
        {
            AutotilePreviewGrid = null;
            StatusText = $"Preview failed: {ex.Message}";
        }
    }

    partial void OnSelectedAutotileRuleChanged(AutotileRuleVm? value)
    {
        OnPropertyChanged(nameof(HasSelectedAutotileRule));
        OnPropertyChanged(nameof(CurrentAutotileMaskLabel));
        OnPropertyChanged(nameof(CurrentAutotileResolvedId));
        if (value is null)
        {
            RefreshAutotilePreview();
            return;
        }

        SelectedTileDefId = value.Tile;
        RefreshAutotilePreviewForRule(value);
        StatusText = $"Rule: {value.Summary}";
    }

    [RelayCommand]
    private void AddAutotileRule()
    {
        if (_autotileDoc is null)
            return;
        var tile = SelectedTileDefId ?? _autotileDoc.Fallback;
        var rule = new AutotileNeighborRule("same", "any", "same", "same", tile);
        _autotileDoc.AddRule(rule);
        IsDirty = true;
        RefreshAutotileRules();
        SelectedAutotileRule = AutotileRules.LastOrDefault();
        StatusText = "Added rule — set N/E/S/W (same / other / any / terrain) and tile";
    }

    [RelayCommand]
    private void RemoveAutotileRule()
    {
        if (_autotileDoc is null || SelectedAutotileRule is null)
            return;
        _autotileDoc.RemoveRuleAt(SelectedAutotileRule.Index);
        IsDirty = true;
        RefreshAutotileRules();
        StatusText = "Removed neighbor rule";
    }

    [RelayCommand]
    private void MoveAutotileRuleUp()
    {
        if (_autotileDoc is null || SelectedAutotileRule is null)
            return;
        var idx = SelectedAutotileRule.Index;
        _autotileDoc.MoveRule(idx, -1);
        IsDirty = true;
        RefreshAutotileRules();
        SelectedAutotileRule = AutotileRules.FirstOrDefault(r => r.Index == Math.Max(0, idx - 1));
    }

    [RelayCommand]
    private void MoveAutotileRuleDown()
    {
        if (_autotileDoc is null || SelectedAutotileRule is null)
            return;
        var idx = SelectedAutotileRule.Index;
        _autotileDoc.MoveRule(idx, 1);
        IsDirty = true;
        RefreshAutotileRules();
        SelectedAutotileRule = AutotileRules.FirstOrDefault(r => r.Index == Math.Min(AutotileRules.Count - 1, idx + 1));
    }

    [RelayCommand]
    private void AssignAutotileTile()
    {
        if (_autotileDoc is null)
        {
            StatusText = "Open an autotile set first";
            return;
        }

        if (string.IsNullOrWhiteSpace(SelectedTileDefId))
        {
            StatusText = "Pick a tile art id first";
            return;
        }

        var mask = CurrentAutotileMask;
        _autotileDoc.SetMask(mask, SelectedTileDefId);
        IsDirty = true;
        RefreshAutotileMaskSlots();
        RefreshAutotilePreview();
        StatusText = $"Mask {mask} → {SelectedTileDefId}";
    }

    [RelayCommand]
    private void ClearAutotileMaskOverride()
    {
        if (_autotileDoc is null)
            return;
        var mask = CurrentAutotileMask;
        _autotileDoc.ClearMask(mask);
        IsDirty = true;
        SelectedTileDefId = _autotileDoc.Resolve(mask);
        RefreshAutotileMaskSlots();
        RefreshAutotilePreview();
        StatusText = $"Mask {mask} uses fallback ({_autotileDoc.Fallback})";
    }

    [RelayCommand]
    private void FillUnsetAutotileMasks()
    {
        if (_autotileDoc is null)
            return;
        var id = SelectedTileDefId ?? _autotileDoc.Fallback;
        if (string.IsNullOrWhiteSpace(id))
        {
            StatusText = "Pick a tile art id first";
            return;
        }

        _autotileDoc.FillUnsetMasks(id);
        IsDirty = true;
        RefreshAutotileMaskSlots();
        RefreshAutotilePreview();
        StatusText = $"Filled unset masks with {id}";
    }

    [RelayCommand]
    private void OpenAutotileArtInPixelEditor()
    {
        var id = CurrentAutotileResolvedId;
        if (string.IsNullOrWhiteSpace(id) || id == "—")
        {
            StatusText = "No tile art to open";
            return;
        }

        var match = Assets.FirstOrDefault(a =>
            a.Kind == AssetKind.Tile &&
            string.Equals(
                Path.GetFileName(a.FullPath),
                $"{id}.tile.json",
                StringComparison.OrdinalIgnoreCase));
        if (match is null)
        {
            StatusText = $"Tile art '{id}.tile.json' not in asset list";
            return;
        }

        ModeTab = TabPixel;
        SelectedAsset = match;
        StatusText = $"Opened {id}.tile.json in Pixel editor";
    }

    private void SaveAutotile()
    {
        if (_autotileDoc is null)
        {
            StatusText = "No autotile set open";
            return;
        }

        try
        {
            if (!string.IsNullOrWhiteSpace(AutotileFallback))
                _autotileDoc.Fallback = AutotileFallback.Trim();
            _autotileDoc.Save();
            IsDirty = false;
            ReloadCatalog();
            RefreshAutotileSetList(keepSelection: true);
            StatusText = $"Saved {_autotileDoc.Key}.autotile.json — catalog reloaded";
            OnPropertyChanged(nameof(WindowTitle));
        }
        catch (Exception ex)
        {
            StatusText = $"Save autotile failed: {ex.Message}";
        }
    }

    private void OpenAsset(AssetItem item)
    {
        ClearCharacterSheet();
        switch (item.Kind)
        {
            case AssetKind.Tile:
            {
                var doc = TileArtDocument.Load(item.FullPath);
                _editGrid = doc.Grid;
                DocumentTitle = item.Name;
                break;
            }
            case AssetKind.Character:
            {
                var doc = CharacterArtDocument.Load(item.FullPath);
                _editGrid = doc.Grid;
                DocumentTitle = item.Name;
                Zoom = Math.Clamp(Zoom, 4, 16);
                ApplyCharacterSheet(doc);
                break;
            }
            case AssetKind.Portrait:
            {
                var doc = PortraitArtDocument.Load(item.FullPath);
                _editGrid = doc.Grid;
                DocumentTitle = item.Name;
                break;
            }
            case AssetKind.Overlay:
            {
                var doc = OverlayArtDocument.Load(item.FullPath);
                _editGrid = doc.Grid;
                DocumentTitle = item.Name;
                break;
            }
            default:
                return;
        }

        Selection = null;
        Grid = _editGrid;
        RebuildCharKeys();
        IsDirty = false;
        StatusText = _clipboard is null
            ? $"Opened {item.Name}"
            : $"Opened {item.Name} — clipboard {_clipboard.Width}×{_clipboard.Height} ready to paste";
        NotifyGrid();
        OnPropertyChanged(nameof(WindowTitle));
    }

    private void ApplyCharacterSheet(CharacterArtDocument doc)
    {
        _characterLayout = CharacterSheetLayout.From(doc);
        AnimLayout = _characterLayout;
        IsCharacterSheet = true;
        SheetFrameWidth = _characterLayout.FrameWidth;
        SheetFrameHeight = _characterLayout.FrameHeight;
        SheetFrameCount = _characterLayout.FrameCount;
        SheetDirCount = _characterLayout.DirCount;
        SheetDirs.Clear();
        foreach (var d in _characterLayout.Dirs)
            SheetDirs.Add(d);
        ActiveDirIndex = 0;
        ActiveFrameIndex = 0;
        SelectedSheetDir = SheetDirs.FirstOrDefault();
        ShowFrameGuides = true;
        RefreshOnionSkin();
    }

    private void ClearCharacterSheet()
    {
        AnimPlaying = false;
        IsCharacterSheet = false;
        _characterLayout = null;
        AnimLayout = null;
        SheetFrameWidth = 0;
        SheetFrameHeight = 0;
        SheetFrameCount = 0;
        SheetDirCount = 0;
        ActiveFrameIndex = 0;
        ActiveDirIndex = 0;
        SelectedSheetDir = null;
        OnionFrame = null;
        SheetDirs.Clear();
        OnPropertyChanged(nameof(SheetFrameSummary));
    }

    private void RefreshOnionSkin()
    {
        if (!IsCharacterSheet || !ShowOnionSkin || _characterLayout is null || _editGrid is null)
        {
            OnionFrame = null;
            return;
        }

        var prev = _characterLayout.PreviousFrame(ActiveFrameIndex);
        OnionFrame = _characterLayout.ExtractFrame(_editGrid, ActiveDirIndex, prev);
        var (ox, oy) = _characterLayout.FrameOrigin(ActiveDirIndex, ActiveFrameIndex);
        OnionOffsetX = ox;
        OnionOffsetY = oy;
        NotifyGrid();
    }

    private void OpenPropAsset(AssetItem item)
    {
        var doc = PropArtDocument.Load(item.FullPath);
        _propEditGrid = doc.Grid;
        EditHitbox = doc.Hitbox;
        ShowHitbox = true;
        DocumentTitle = item.Name;
        PropZoom = Math.Clamp(PropZoom, 4, 24);
        IsDirty = false;
        StatusText = $"Prop {item.Name} — drag the red hitbox";
        NotifyPropGrid();
        OnPropertyChanged(nameof(WindowTitle));
        OnPropertyChanged(nameof(HitboxSummary));
    }

    private void OpenMap(string path)
    {
        Map = MapDocument.Load(path);
        DocumentTitle = Path.GetFileName(path);
        IsDirty = false;
        _draggingNpc = null;
        SelectedMapNpc = null;
        MapTileSelection = null;
        SelectedMapPropIndex = -1;
        ResizeMapWidth = Map.Width;
        ResizeMapHeight = Map.Height;
        RefreshMapNpcs();
        StatusText =
            $"Opened map {DocumentTitle} ({Map.Width}×{Map.Height}, {Map.Objects.Count} props, {Map.FacadeDecor.Count} windows, {MapNpcs.Count} NPCs)";
        OnPropertyChanged(nameof(MapSizeSummary));
        NotifyMap();
        OnPropertyChanged(nameof(WindowTitle));
    }

    private void RebuildPaletteColors()
    {
        PaletteColors.Clear();
        foreach (var name in Palette.Names)
        {
            var c = Palette.Named(name);
            PaletteColors.Add(new PaletteColorVm(name, new SolidColorBrush(Color.FromArgb(c.A, c.R, c.G, c.B))));
        }
    }

    private void SaveAsset()
    {
        if (SelectedAsset is null || _editGrid is null)
            return;

        switch (SelectedAsset.Kind)
        {
            case AssetKind.Tile:
            {
                var doc = TileArtDocument.Load(SelectedAsset.FullPath);
                doc.Grid.CopyFrom(_editGrid);
                doc.Save(SelectedAsset.FullPath);
                break;
            }
            case AssetKind.Character:
            {
                var doc = CharacterArtDocument.Load(SelectedAsset.FullPath);
                doc.Grid.CopyFrom(_editGrid);
                doc.Save(SelectedAsset.FullPath);
                break;
            }
            case AssetKind.Portrait:
            {
                var doc = PortraitArtDocument.Load(SelectedAsset.FullPath);
                doc.Grid.CopyFrom(_editGrid);
                doc.Save(SelectedAsset.FullPath);
                break;
            }
            case AssetKind.Overlay:
            {
                var doc = OverlayArtDocument.Load(SelectedAsset.FullPath);
                doc.Grid.CopyFrom(_editGrid);
                doc.Save(SelectedAsset.FullPath);
                break;
            }
        }

        ReloadCatalog();
        IsDirty = false;
        StatusText = $"Saved {SelectedAsset.Name}";
    }

    private void SaveProp()
    {
        if (SelectedPropAsset is null || _propEditGrid is null)
            return;

        var doc = PropArtDocument.Load(SelectedPropAsset.FullPath);
        doc.Grid.CopyFrom(_propEditGrid);
        if (EditHitbox is { } hb)
            doc.Hitbox = hb.ClampTo(doc.Width, doc.Height);
        doc.Save(SelectedPropAsset.FullPath);

        ReloadCatalog();
        IsDirty = false;
        StatusText = $"Saved prop {SelectedPropAsset.Name} hitbox {HitboxSummary}";
    }

    private void SaveMap()
    {
        if (Map is null || string.IsNullOrEmpty(Map.SourcePath))
            return;
        Map.Save(Map.SourcePath);
        var npcNote = "";
        if (_npcsDirty)
        {
            _npcs.Save();
            _npcsDirty = false;
            npcNote = $" + npcs.json ({_npcs.Entries.Count})";
        }

        IsDirty = false;
        StatusText = $"Saved map {Path.GetFileName(Map.SourcePath)}{npcNote}";
        OnPropertyChanged(nameof(WindowTitle));
    }

    private void RefreshMapNpcs(string? keepSelectionId = null)
    {
        var keep = keepSelectionId ?? SelectedMapNpc?.Id;
        MapNpcs.Clear();
        if (Map is null)
        {
            SelectedMapNpc = null;
            NotifyMap();
            return;
        }

        foreach (var npc in _npcs.ForMap(Map.Id).OrderBy(n => n.Id, StringComparer.OrdinalIgnoreCase))
            MapNpcs.Add(npc);

        SelectedMapNpc = keep is null
            ? null
            : MapNpcs.FirstOrDefault(n => n.Id == keep);
        NotifyMap();
    }

    private void RebuildCharKeys()
    {
        CharKeys.Clear();
        if (_editGrid is null)
            return;
        foreach (var (ch, name) in _editGrid.Chars.OrderBy(kv => kv.Key))
        {
            IBrush brush = string.IsNullOrWhiteSpace(name)
                ? Brushes.Transparent
                : new SolidColorBrush(ToAvalonia(Palette.Named(name)));
            CharKeys.Add(new CharKeyVm(ch, name, brush));
        }

        SelectedCharKey = CharKeys.FirstOrDefault(c => c.Char == ActiveChar)
                          ?? CharKeys.FirstOrDefault(c => c.Char != '.');
        if (SelectedCharKey is not null)
            ActiveChar = SelectedCharKey.Char;
    }

    private void NotifyGrid()
    {
        Grid = null;
        Grid = _editGrid;
        GridChanged?.Invoke();
    }

    private void NotifyPropGrid()
    {
        PropGrid = null;
        PropGrid = _propEditGrid;
        OnPropertyChanged(nameof(HitboxSummary));
        PropGridChanged?.Invoke();
    }

    private void SyncPropReadFieldsFromSelection()
    {
        _syncingPropReadFields = true;
        try
        {
            if (Map is null || SelectedMapPropIndex < 0 || SelectedMapPropIndex >= Map.Objects.Count)
            {
                PropReadable = false;
                PropTextRu = "";
                PropTextEn = "";
                return;
            }

            var obj = Map.Objects[SelectedMapPropIndex];
            PropReadable = obj.Readable;
            PropTextRu = obj.TextRu ?? "";
            PropTextEn = obj.TextEn ?? "";
        }
        finally
        {
            _syncingPropReadFields = false;
        }
    }

    private void ApplyPropReadFieldsToSelection()
    {
        if (_syncingPropReadFields || Map is null)
            return;
        if (SelectedMapPropIndex < 0 || SelectedMapPropIndex >= Map.Objects.Count)
            return;

        var obj = Map.Objects[SelectedMapPropIndex];
        var ru = PropTextRu ?? "";
        var en = PropTextEn ?? "";
        if (obj.Readable == PropReadable &&
            string.Equals(obj.TextRu, ru, StringComparison.Ordinal) &&
            string.Equals(obj.TextEn, en, StringComparison.Ordinal))
            return;

        obj.Readable = PropReadable;
        obj.TextRu = ru;
        obj.TextEn = en;
        IsDirty = true;
        NotifyMap();
    }

    private void NotifyMap()
    {
        OnPropertyChanged(nameof(MapObjectCount));
        OnPropertyChanged(nameof(MapWindowCount));
        OnPropertyChanged(nameof(MapNpcCount));
        MapChanged?.Invoke();
    }

    private void RefreshImportPreview()
    {
        OnPropertyChanged(nameof(ImportCropSummary));
        if (_importPixels is null || ImportSource is null)
        {
            ImportPreviewGrid = null;
            return;
        }

        try
        {
            var clip = ImagePixelImport.ToClipboard(
                _importPixels,
                _importWidth,
                _importHeight,
                ImportCropX,
                ImportCropY,
                ImportCropWidth,
                ImportCropHeight,
                ImportTargetSize,
                Palette);
            var grid = new CharGrid(clip.Width, clip.Height);
            grid.Chars.Clear();
            foreach (var (ch, name) in clip.Palette)
                grid.Chars[ch] = name;
            for (var y = 0; y < clip.Height; y++)
            for (var x = 0; x < clip.Width; x++)
                grid[x, y] = clip.Cells[y * clip.Width + x];
            ImportPreviewGrid = grid;
        }
        catch
        {
            ImportPreviewGrid = null;
        }
    }

    private static Color ToAvalonia(Rgba c) => Color.FromArgb(c.A, c.R, c.G, c.B);

    private enum HitboxDragMode
    {
        None,
        Create,
        Move,
        ResizeL,
        ResizeR,
        ResizeT,
        ResizeB
    }
}

public sealed record AssetItem(string Name, string FullPath, AssetKind Kind);

public sealed class AutotileMaskSlotVm : ObservableObject
{
    public AutotileMaskSlotVm(int mask)
    {
        Mask = mask;
        Label = AutotileDocument.DescribeMask(mask);
        ResolvedId = "—";
        AssignmentLabel = "—";
    }

    public int Mask { get; }
    public string Label { get; }

    private string _resolvedId = "—";
    public string ResolvedId
    {
        get => _resolvedId;
        private set => SetProperty(ref _resolvedId, value);
    }

    private string _assignmentLabel = "—";
    public string AssignmentLabel
    {
        get => _assignmentLabel;
        private set => SetProperty(ref _assignmentLabel, value);
    }

    private bool _isExplicit;
    public bool IsExplicit
    {
        get => _isExplicit;
        private set => SetProperty(ref _isExplicit, value);
    }

    public void Update(string resolvedId, string? explicitId)
    {
        ResolvedId = resolvedId;
        IsExplicit = explicitId is not null;
        AssignmentLabel = explicitId is null
            ? $"{resolvedId} (fallback)"
            : explicitId;
    }
}

public sealed class AutotileRuleVm : ObservableObject
{
    private readonly Action<AutotileRuleVm> _onEdited;

    public AutotileRuleVm(int index, AutotileNeighborRule rule, Action<AutotileRuleVm> onEdited)
    {
        Index = index;
        _onEdited = onEdited;
        _n = rule.N;
        _e = rule.E;
        _s = rule.S;
        _w = rule.W;
        _tile = rule.Tile;
        Summary = rule.Summary;
    }

    public int Index { get; set; }

    private string _n;
    public string N
    {
        get => _n;
        set
        {
            if (!SetProperty(ref _n, AutotileNeighborRule.NormalizeSide(value)))
                return;
            NotifyEdited();
        }
    }

    private string _e;
    public string E
    {
        get => _e;
        set
        {
            if (!SetProperty(ref _e, AutotileNeighborRule.NormalizeSide(value)))
                return;
            NotifyEdited();
        }
    }

    private string _s;
    public string S
    {
        get => _s;
        set
        {
            if (!SetProperty(ref _s, AutotileNeighborRule.NormalizeSide(value)))
                return;
            NotifyEdited();
        }
    }

    private string _w;
    public string W
    {
        get => _w;
        set
        {
            if (!SetProperty(ref _w, AutotileNeighborRule.NormalizeSide(value)))
                return;
            NotifyEdited();
        }
    }

    private string _tile;
    public string Tile
    {
        get => _tile;
        set
        {
            if (!SetProperty(ref _tile, (value ?? "").Trim()))
                return;
            NotifyEdited();
        }
    }

    private string _summary = "";
    public string Summary
    {
        get => _summary;
        private set => SetProperty(ref _summary, value);
    }

    public AutotileNeighborRule ToRule() => new(N, E, S, W, Tile);

    public void RefreshSummary() => Summary = ToRule().Summary;

    private void NotifyEdited()
    {
        RefreshSummary();
        _onEdited(this);
    }
}

public sealed class CharKeyVm
{
    public CharKeyVm(char ch, string paletteName, IBrush brush)
    {
        Char = ch;
        PaletteName = paletteName;
        Brush = brush;
        Label = string.IsNullOrEmpty(paletteName) ? $"{ch} · transparent" : $"{ch} · {paletteName}";
    }

    public char Char { get; }
    public string PaletteName { get; }
    public IBrush Brush { get; }
    public string Label { get; }
}

public sealed class PaletteColorVm
{
    public PaletteColorVm(string name, IBrush brush)
    {
        Name = name;
        Brush = brush;
    }

    public string Name { get; }
    public IBrush Brush { get; }
}
