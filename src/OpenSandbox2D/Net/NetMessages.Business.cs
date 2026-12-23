namespace OpenSandbox2D.Net;

/// <summary>Compact business operational snapshot for one company sent host -> guest.</summary>
public sealed record BusinessCompanyNet(
    string Ticker,
    int OwnerPlayerId,
    int ControlSinceDay,
    int Buzz,
    int QuarterBuzz,
    int Treasury,
    int LastProfit,
    int OfficePrestige,
    IReadOnlyList<string> BoughtUpgrades,
    string ActiveMemoId,
    string ActiveJobId,
    int JobsDay,
    IReadOnlyList<string> JobsDone,
    int MomentsDay,
    int MomentsClaimed,
    bool AllowCoopVisitors,
    int ConsecutiveBeats,
    string LastQuarterVerdict);

/// <summary>Host -> guest: authoritative snapshot of all owned or modified companies.</summary>
public sealed record BusinessSnapshotMessage(
    IReadOnlyList<BusinessCompanyNet> Companies) : NetMessage;

/// <summary>Guest -> host: execute a majority-owner management action.</summary>
public sealed record BusinessActionRequestMessage(
    int NetId,
    string Ticker,
    byte ActionKind,
    string Arg,
    int IntArg,
    int WalletBalance) : NetMessage;

/// <summary>Host -> guest: outcome of a management action (guest applies CashDelta).</summary>
public sealed record BusinessActionResultMessage(
    bool Ok,
    string MessageEn,
    int CashDelta) : NetMessage;
