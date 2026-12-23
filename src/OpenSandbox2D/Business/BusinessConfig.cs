namespace OpenSandbox2D.Business;

/// <summary>
/// Loaded business ownership configuration from content/data/business/*.json. Pure C#.
/// </summary>
public sealed class BusinessConfig
{
    public IReadOnlyList<BusinessCompanyDef> Companies { get; init; } = Array.Empty<BusinessCompanyDef>();
    public IReadOnlyList<BusinessUpgradeDef> Upgrades { get; init; } = Array.Empty<BusinessUpgradeDef>();
    public IReadOnlyList<BusinessMemoDef> Memos { get; init; } = Array.Empty<BusinessMemoDef>();
    public IReadOnlyList<BusinessJobDef> Jobs { get; init; } = Array.Empty<BusinessJobDef>();
    public IReadOnlyList<BusinessMomentDef> Moments { get; init; } = Array.Empty<BusinessMomentDef>();

    public BusinessCompanyDef? Company(string ticker) =>
        Companies.FirstOrDefault(c => string.Equals(c.Ticker, ticker, StringComparison.OrdinalIgnoreCase));

    public BusinessCompanyDef? CompanyByOfficeMap(string mapId) =>
        Companies.FirstOrDefault(c => !c.IsRegional && string.Equals(c.OfficeMapId, mapId, StringComparison.OrdinalIgnoreCase));

    public IReadOnlyList<BusinessUpgradeDef> UpgradesFor(string ticker) =>
        Upgrades.Where(u => string.Equals(u.Ticker, ticker, StringComparison.OrdinalIgnoreCase)).ToList();

    public BusinessUpgradeDef? Upgrade(string id) =>
        Upgrades.FirstOrDefault(u => string.Equals(u.Id, id, StringComparison.OrdinalIgnoreCase));

    public BusinessMemoDef? Memo(string id) =>
        Memos.FirstOrDefault(m => string.Equals(m.Id, id, StringComparison.OrdinalIgnoreCase));

    public IReadOnlyList<BusinessJobDef> JobsFor(string ticker) =>
        Jobs.Where(j => string.Equals(j.Ticker, ticker, StringComparison.OrdinalIgnoreCase)).ToList();

    public BusinessJobDef? Job(string id) =>
        Jobs.FirstOrDefault(j => string.Equals(j.Id, id, StringComparison.OrdinalIgnoreCase));

    public BusinessJobDef? JobByMission(string missionId) =>
        Jobs.FirstOrDefault(j => string.Equals(j.MissionId, missionId, StringComparison.OrdinalIgnoreCase));

    public BusinessMomentDef? Moment(string id) =>
        Moments.FirstOrDefault(m => string.Equals(m.Id, id, StringComparison.OrdinalIgnoreCase));

    public IReadOnlyList<BusinessMomentDef> MomentsForSector(string? sectorId) =>
        Moments.Where(m => m.Sectors.Count == 0 ||
                           (sectorId is not null && m.Sectors.Contains(sectorId, StringComparer.OrdinalIgnoreCase)))
            .ToList();
}
