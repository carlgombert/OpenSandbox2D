using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FreeTown.Art;
using FreeTown.ArtStudio.Models;

namespace FreeTown.ArtStudio.ViewModels;

public partial class NewAssetViewModel : ViewModelBase
{
    public NewAssetViewModel(
        IReadOnlyList<string> paletteNames,
        IReadOnlyList<TileKindInfo>? tileKinds = null,
        bool autotileTerrainOnly = false,
        IReadOnlyList<string>? existingTileIds = null,
        string? preferredFillTileId = null)
    {
        AutotileTerrainOnly = autotileTerrainOnly;
        PaletteNames = new ObservableCollection<string>(paletteNames);
        Draft.Palette = PaletteNames.Contains("moss") ? "moss" : PaletteNames.FirstOrDefault() ?? "moss";
        Palette = Draft.Palette;
        FillTileChoices = new ObservableCollection<TileKindInfo>(
            tileKinds ?? Array.Empty<TileKindInfo>());
        SelectedFillTile = FillTileChoices.FirstOrDefault(t => t.Id == 1) ?? FillTileChoices.FirstOrDefault();
        ExistingTileIds = new ObservableCollection<string>(
            (existingTileIds ?? Array.Empty<string>())
            .OrderBy(id => id, StringComparer.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(preferredFillTileId) &&
            ExistingTileIds.Contains(preferredFillTileId))
            SelectedExistingTileId = preferredFillTileId;
        else
            SelectedExistingTileId = ExistingTileIds.FirstOrDefault();
        SelectedType = NewAssetType.TerrainKind;
        if (autotileTerrainOnly)
            Wiring = TerrainWiring.AutotileFill;
        RefreshVisibility();
    }

    public static NewAssetViewModel ForAutotileTerrain(
        IReadOnlyList<string> paletteNames,
        IReadOnlyList<TileKindInfo>? tileKinds = null,
        IReadOnlyList<string>? existingTileIds = null,
        string? preferredFillTileId = null) =>
        new(paletteNames, tileKinds, autotileTerrainOnly: true, existingTileIds, preferredFillTileId);

    public NewAssetDraft Draft { get; } = new();
    public ObservableCollection<string> PaletteNames { get; }
    public ObservableCollection<TileKindInfo> FillTileChoices { get; }
    public ObservableCollection<string> ExistingTileIds { get; }
    public IReadOnlyList<NewAssetType> TypeChoices { get; } =
        Enum.GetValues<NewAssetType>().ToArray();
    public IReadOnlyList<TerrainWiring> WiringChoices { get; } =
        Enum.GetValues<TerrainWiring>().ToArray();

    /// <summary>When true, dialog wires existing pixel tiles into a map-brush autotile terrain.</summary>
    public bool AutotileTerrainOnly { get; }
    public bool ShowTypePicker => !AutotileTerrainOnly;
    public bool ShowWiringPicker => !AutotileTerrainOnly;
    public string WindowTitle => AutotileTerrainOnly ? "Wire tiles as autotile terrain" : "New asset";

    [ObservableProperty] private NewAssetType _selectedType;
    [ObservableProperty] private string _id = "";
    [ObservableProperty] private string _palette = "moss";
    [ObservableProperty] private string _nameEn = "";
    [ObservableProperty] private string _nameRu = "";
    [ObservableProperty] private TerrainWiring _wiring = TerrainWiring.AutotileFill;
    [ObservableProperty] private bool _solid;
    [ObservableProperty] private int _size = 16;
    [ObservableProperty] private int _width = 16;
    [ObservableProperty] private int _height = 24;
    [ObservableProperty] private int _frameWidth = 16;
    [ObservableProperty] private int _frameHeight = 24;
    [ObservableProperty] private int _frameCount = 4;
    [ObservableProperty] private int _mapWidth = 32;
    [ObservableProperty] private int _mapHeight = 24;
    [ObservableProperty] private int _widthTiles = 1;
    [ObservableProperty] private int _heightTiles = 1;
    [ObservableProperty] private TileKindInfo? _selectedFillTile;
    [ObservableProperty] private string? _selectedExistingTileId;
    [ObservableProperty] private string _errorText = "";
    [ObservableProperty] private bool _showTerrainFields;
    [ObservableProperty] private bool _showPalette;
    [ObservableProperty] private bool _showTileSize;
    [ObservableProperty] private bool _showPropSize;
    [ObservableProperty] private bool _showCharacterSize;
    [ObservableProperty] private bool _showWindowSize;
    [ObservableProperty] private bool _showMapFields;
    [ObservableProperty] private bool _showExistingFillPicker;
    [ObservableProperty] private string _helpText = "";

    public bool Confirmed { get; private set; }
    public NewAssetDraft? Result { get; private set; }

    partial void OnSelectedTypeChanged(NewAssetType value) => RefreshVisibility();

    private void RefreshVisibility()
    {
        ShowTerrainFields = SelectedType == NewAssetType.TerrainKind;
        ShowPalette = SelectedType is NewAssetType.TerrainKind or NewAssetType.PixelTile or NewAssetType.Prop;
        ShowTileSize = !AutotileTerrainOnly &&
                       SelectedType is NewAssetType.TerrainKind or NewAssetType.PixelTile or NewAssetType.Portrait;
        ShowExistingFillPicker = AutotileTerrainOnly;
        ShowPropSize = SelectedType == NewAssetType.Prop;
        ShowCharacterSize = SelectedType == NewAssetType.Character;
        ShowWindowSize = SelectedType == NewAssetType.Window;
        ShowMapFields = SelectedType == NewAssetType.Map;
        HelpText = AutotileTerrainOnly
            ? "Pick an existing .tile.json as the fill/fallback. Adds a Map builder Terrain brush and sets/{id}.autotile.json — no new pixel art. Assign your other tiles to neighbor masks next."
            : SelectedType switch
            {
                NewAssetType.TerrainKind =>
                    "Creates a tile, appends tile_kinds.json (id/key/palette/ru+en/solid), and wires singles.json or a minimal autotile set. Solid kinds stamp collision when painted. AutotileFill terrains appear under Map builder → Terrain.",
                NewAssetType.PixelTile =>
                    "Creates content/tiles/{id}.tile.json only — no map brush entry.",
                NewAssetType.Character =>
                    "Creates a 4-dir walk sheet under content/sprites/.",
                NewAssetType.Portrait =>
                    "Creates content/portraits/{id}.portrait.json.",
                NewAssetType.Prop =>
                    "Creates content/props/{id}.prop.json with a default foot hitbox.",
                NewAssetType.Window =>
                    "Creates content/tiles/windows/{id}.overlay.json. Size is in map tiles (1×1 single, 2×1 double, 1×2 tall, …).",
                NewAssetType.Map =>
                    "Creates content/maps/{id}.json filled with the chosen terrain.",
                _ => ""
            };
    }

    [RelayCommand]
    private void Confirm()
    {
        ErrorText = "";
        var id = AssetId.Normalize(Id);
        if (!AssetId.IsValid(id))
        {
            ErrorText = "Id must be lowercase snake_case (e.g. moss_bank).";
            return;
        }

        if (AutotileTerrainOnly)
        {
            SelectedType = NewAssetType.TerrainKind;
            Wiring = TerrainWiring.AutotileFill;
            if (string.IsNullOrWhiteSpace(SelectedExistingTileId))
            {
                ErrorText = "Pick an existing fill tile (.tile.json).";
                return;
            }
        }

        if (SelectedType == NewAssetType.TerrainKind)
        {
            if (string.IsNullOrWhiteSpace(NameEn) || string.IsNullOrWhiteSpace(NameRu))
            {
                ErrorText = "Terrain kinds need both English and Russian names.";
                return;
            }

            if (string.IsNullOrWhiteSpace(Palette))
            {
                ErrorText = "Pick a palette color.";
                return;
            }
        }

        if (SelectedType == NewAssetType.Map)
        {
            if (MapWidth < 4 || MapHeight < 4 || MapWidth > 256 || MapHeight > 256)
            {
                ErrorText = "Map size must be 4–256.";
                return;
            }
        }

        if (SelectedType == NewAssetType.Window)
        {
            if (WidthTiles < 1 || HeightTiles < 1 || WidthTiles > 4 || HeightTiles > 4)
            {
                ErrorText = "Window size must be 1–4 tiles on each side.";
                return;
            }
        }

        Result = new NewAssetDraft
        {
            Type = SelectedType,
            Id = id,
            Palette = string.IsNullOrWhiteSpace(Palette) ? "moss" : Palette.Trim().ToLowerInvariant(),
            NameEn = NameEn.Trim(),
            NameRu = NameRu.Trim(),
            Wiring = Wiring,
            Solid = Solid,
            Size = Math.Clamp(Size, 8, 64),
            Width = Math.Clamp(Width, 8, 128),
            Height = Math.Clamp(Height, 8, 128),
            FrameWidth = Math.Clamp(FrameWidth, 8, 64),
            FrameHeight = Math.Clamp(FrameHeight, 8, 64),
            FrameCount = Math.Clamp(FrameCount, 1, 8),
            MapWidth = Math.Clamp(MapWidth, 4, 256),
            MapHeight = Math.Clamp(MapHeight, 4, 256),
            FillTileId = SelectedFillTile?.Id ?? 1,
            ExistingFillTileId = AutotileTerrainOnly ? SelectedExistingTileId : null,
            WidthTiles = Math.Clamp(WidthTiles, 1, 4),
            HeightTiles = Math.Clamp(HeightTiles, 1, 4)
        };
        Confirmed = true;
        CloseRequested?.Invoke(this, true);
    }

    [RelayCommand]
    private void Cancel()
    {
        Confirmed = false;
        Result = null;
        CloseRequested?.Invoke(this, false);
    }

    public event EventHandler<bool>? CloseRequested;
}
