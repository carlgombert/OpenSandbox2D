using System.Text;

namespace OpenSandbox2D.Net;

/// <summary>Binary encoding of <see cref="NetMessage"/>s: one tag byte, then the fields in order. Pure.</summary>
public static partial class NetCodec
{
    private enum Tag : byte
    {
        Hello = 1,
        Welcome = 2,
        Reject = 3,
        PlayerJoined = 4,
        PlayerLeft = 5,
        PlayerState = 6,
        Shot = 7,
        NpcHit = 8,
        NpcShot = 9,
        NpcSnapshot = 10,
        Clock = 11,
        Wanted = 12,
        PoliceEvent = 13,
        PoliceRequest = 14,
        DoorUsed = 15,
        SessionRules = 16,
        PlayerLook = 17,
        ArenaLobbyAction = 18,
        ArenaLobbySnapshot = 19,
        ArenaMatchStart = 20,
        ArenaMatchSnapshot = 21,
        ArenaPvpHit = 22,
        ArenaKillNotice = 23,
        ArenaRespawnNotice = 24,
        ArenaStreakCall = 25,
        ArenaMatchReturn = 26,
        ArenaMortarImpact = 27,
        RoyaleLanding = 28,
        RoyaleRequest = 29,
        RoyaleGrant = 30,
        RoyaleDrop = 31,
        RoyaleWorldOp = 32,
        RoyaleStorm = 33,
        WeatherSnapshot = 34,
        MeleePoseSnapshot = 35,
        MeleeAction = 36,
        MarketSnapshot = 37,
        MarketTradeRequest = 38,
        MarketTradeResult = 39,
        MarketDividend = 40,
        BusinessSnapshot = 41,
        BusinessActionRequest = 42,
        BusinessActionResult = 43,
        ArenaPvpWound = 44,
        ThrowHold = 59,
        ThrowLaunch = 60,
        ThrowSettle = 61,
        ThrowDenied = 62,
        ThrowHit = 63
    }

    private const int MaxListCount = 4096;

    public static byte[] Encode(NetMessage message)
    {
        using var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms, Encoding.UTF8, leaveOpen: true))
            Write(w, message);
        return ms.ToArray();
    }

    /// <summary>Decodes one message; throws <see cref="InvalidDataException"/> on anything malformed.</summary>
    public static NetMessage Decode(byte[] payload)
    {
        try
        {
            using var ms = new MemoryStream(payload, writable: false);
            using var r = new BinaryReader(ms, Encoding.UTF8);
            var msg = Read(r);
            if (ms.Position != ms.Length)
                throw new InvalidDataException("Trailing bytes after message");
            return msg;
        }
        catch (EndOfStreamException ex)
        {
            throw new InvalidDataException("Message cut short", ex);
        }
    }

    private static void Write(BinaryWriter w, NetMessage message)
    {
        switch (message)
        {
            case HelloMessage m:
                w.Write((byte)Tag.Hello);
                w.Write(m.Version);
                WriteLook(w, m.Look);
                break;
            case WelcomeMessage m:
                w.Write((byte)Tag.Welcome);
                w.Write(m.NetId);
                w.Write(m.Day);
                w.Write(m.Hour);
                w.Write(m.MapId);
                w.Write(m.SpawnTileX);
                w.Write(m.SpawnTileY);
                w.Write(m.DeadNpcs.Count);
                foreach (var id in m.DeadNpcs)
                    w.Write(id);
                w.Write(m.Roster.Count);
                foreach (var e in m.Roster)
                {
                    w.Write(e.NetId);
                    WriteLook(w, e.Look);
                }
                w.Write(m.PoliceEnabled);
                w.Write(m.CalendarOffset);
                break;
            case RejectMessage m:
                w.Write((byte)Tag.Reject);
                w.Write(m.Reason);
                break;
            case PlayerJoinedMessage m:
                w.Write((byte)Tag.PlayerJoined);
                w.Write(m.NetId);
                WriteLook(w, m.Look);
                break;
            case PlayerLeftMessage m:
                w.Write((byte)Tag.PlayerLeft);
                w.Write(m.NetId);
                break;
            case PlayerStateMessage m:
                w.Write((byte)Tag.PlayerState);
                w.Write(m.NetId);
                w.Write(m.MapId);
                w.Write(m.X);
                w.Write(m.Y);
                w.Write(m.Facing);
                w.Write(m.AnimFrame);
                w.Write(m.Moving);
                w.Write(m.GunDrawn);
                w.Write(m.WeaponId);
                w.Write(m.AimX);
                w.Write(m.AimY);
                w.Write(m.Health);
                w.Write(m.TalkingToNpcId);
                w.Write(m.Severed);
                break;
            case ShotMessage m:
                w.Write((byte)Tag.Shot);
                w.Write(m.NetId);
                w.Write(m.MapId);
                w.Write(m.FootX);
                w.Write(m.FootY);
                w.Write(m.DirX);
                w.Write(m.DirY);
                w.Write(m.WeaponId);
                break;
            case NpcHitMessage m:
                w.Write((byte)Tag.NpcHit);
                w.Write(m.NetId);
                w.Write(m.NpcId);
                w.Write(m.Damage);
                w.Write(m.Knockback);
                w.Write(m.DirX);
                w.Write(m.DirY);
                w.Write(m.WeaponId);
                w.Write(m.Headshot);
                w.Write(m.Zone);
                w.Write(m.SpriteX);
                w.Write(m.SpriteY);
                w.Write(m.Traveled);
                break;
            case NpcShotMessage m:
                w.Write((byte)Tag.NpcShot);
                w.Write(m.NpcId);
                w.Write(m.TargetX);
                w.Write(m.TargetY);
                w.Write(m.WeaponId);
                break;
            case NpcSnapshotMessage m:
                w.Write((byte)Tag.NpcSnapshot);
                w.Write(m.Npcs.Count);
                foreach (var n in m.Npcs)
                {
                    w.Write(n.Id);
                    w.Write(n.MapId);
                    w.Write(n.X);
                    w.Write(n.Y);
                    w.Write(n.Facing);
                    w.Write(n.AnimFrame);
                    w.Write(n.Moving);
                    w.Write(n.Alerted);
                    w.Write(n.Health);
                    w.Write(n.Siren);
                    w.Write(n.InBed);
                    w.Write(n.Severed);
                    w.Write(n.Spawn is not null);
                    if (n.Spawn is { } sp)
                    {
                        w.Write(sp.NameEn);
                        w.Write(sp.SpriteId);
                        w.Write(sp.ColorKey);
                        w.Write(sp.MaxHealth);
                        w.Write(sp.IsPolice);
                        w.Write(sp.WeaponId);
                    }
                }
                break;
            case ClockMessage m:
                w.Write((byte)Tag.Clock);
                w.Write(m.Day);
                w.Write(m.Hour);
                w.Write(m.CalendarOffset);
                break;
            case WantedMessage m:
                w.Write((byte)Tag.Wanted);
                w.Write(m.Stars);
                w.Write(m.Phase);
                w.Write(m.TitleEn);
                w.Write(m.Lethal);
                w.Write(m.StarFlash);
                w.Write(m.EvadeRemaining);
                w.Write(m.EvadeDuration);
                w.Write(m.WitnessCount);
                w.Write(m.WitnessProgress);
                w.Write(m.ArrestProgress);
                w.Write(m.CanSurrender);
                w.Write(m.Fine);
                w.Write(m.AnyOfficerHasLos);
                w.Write(m.LastKnownMapId);
                w.Write(m.LastKnownX);
                w.Write(m.LastKnownY);
                break;
            case PoliceEventMessage m:
                w.Write((byte)Tag.PoliceEvent);
                w.Write(m.Kind);
                w.Write(m.Stars);
                w.Write(m.MapId);
                w.Write(m.X);
                w.Write(m.Y);
                w.Write(m.Fine);
                w.Write(m.NpcId);
                w.Write(m.TextEn);
                break;
            case PoliceRequestMessage m:
                w.Write((byte)Tag.PoliceRequest);
                w.Write(m.NetId);
                w.Write((byte)m.Kind);
                break;
            case DoorUsedMessage m:
                w.Write((byte)Tag.DoorUsed);
                w.Write(m.NetId);
                w.Write(m.FromMapId);
                w.Write(m.DoorX);
                w.Write(m.DoorY);
                w.Write(m.ToMapId);
                w.Write(m.ArriveX);
                w.Write(m.ArriveY);
                break;
            case SessionRulesMessage m:
                w.Write((byte)Tag.SessionRules);
                w.Write(m.PoliceEnabled);
                break;
            case PlayerLookMessage m:
                w.Write((byte)Tag.PlayerLook);
                w.Write(m.NetId);
                WriteLook(w, m.Look);
                break;
            case ArenaLobbyActionMessage m:
                w.Write((byte)Tag.ArenaLobbyAction);
                w.Write(m.NetId);
                w.Write((byte)m.Kind);
                w.Write(m.Value);
                w.Write(m.Name);
                w.Write(m.LoadoutName);
                w.Write(m.PrimaryId);
                w.Write(m.SecondaryId);
                w.Write(m.PerkId);
                w.Write(m.OutfitId);
                w.Write(m.HeadgearId);
                break;
            case ArenaLobbySnapshotMessage m:
                w.Write((byte)Tag.ArenaLobbySnapshot);
                w.Write(m.Mode);
                w.Write(m.MapId);
                w.Write(m.ScoreLimit);
                w.Write(m.TimeLimitSeconds);
                w.Write(m.BotCount);
                w.Write(m.BotDifficulty);
                w.Write(m.Lighting);
                w.Write(m.WeaponRule);
                w.Write(m.Flags);
                w.Write(m.Members.Count);
                foreach (var mem in m.Members)
                {
                    w.Write(mem.NetId);
                    w.Write(mem.Name);
                    w.Write(mem.Team);
                    w.Write(mem.Ready);
                    w.Write(mem.LoadoutName);
                    w.Write(mem.PrimaryId);
                    w.Write(mem.SecondaryId);
                    w.Write(mem.PerkId);
                    w.Write(mem.OutfitId);
                    w.Write(mem.HeadgearId);
                }
                w.Write(m.ManhuntHunterKey);
                break;
            case ArenaMatchStartMessage m:
                w.Write((byte)Tag.ArenaMatchStart);
                w.Write(m.Mode);
                w.Write(m.MapId);
                w.Write(m.ScoreLimit);
                w.Write(m.TimeLimitSeconds);
                w.Write(m.BotCount);
                w.Write(m.BotDifficulty);
                w.Write(m.Lighting);
                w.Write(m.WeaponRule);
                w.Write(m.Flags);
                w.Write(m.Seed);
                w.Write(m.Combatants.Count);
                foreach (var c in m.Combatants)
                {
                    w.Write(c.Key);
                    w.Write(c.NetId);
                    w.Write(c.BotId);
                    w.Write(c.Name);
                    w.Write(c.Team);
                    w.Write(c.PrimaryId);
                    w.Write(c.SecondaryId);
                    w.Write(c.PerkId);
                    w.Write(c.OutfitId);
                    w.Write(c.HeadgearId);
                    w.Write(c.SpawnX);
                    w.Write(c.SpawnY);
                }
                w.Write(m.ManhuntHunterKey);
                break;
            case ArenaMatchSnapshotMessage m:
                w.Write((byte)Tag.ArenaMatchSnapshot);
                w.Write(m.Phase);
                w.Write(m.PhaseTimer);
                w.Write(m.TimeRemaining);
                w.Write(m.AlphaScore);
                w.Write(m.BravoScore);
                w.Write(m.WinnerHeadline);
                w.Write(m.Rows.Count);
                foreach (var row in m.Rows)
                {
                    w.Write(row.Key);
                    w.Write(row.Kills);
                    w.Write(row.Deaths);
                    w.Write(row.Assists);
                    w.Write(row.Headshots);
                    w.Write(row.BestStreak);
                    w.Write(row.GunGameTier);
                    w.Write(row.Alive);
                    w.Write(row.Health);
                    w.Write(row.ArmorHp);
                    w.Write(row.CurrentStreak);
                    w.Write(row.StreakFlags);
                }
                w.Write(m.RoundNumber);
                w.Write(m.RoundHeadline);
                break;
            case ArenaPvpHitMessage m:
                w.Write((byte)Tag.ArenaPvpHit);
                w.Write(m.AttackerNetId);
                w.Write(m.TargetNetId);
                w.Write(m.Damage);
                w.Write(m.WeaponId);
                w.Write(m.Headshot);
                w.Write(m.DirectImpact);
                w.Write(m.Wound);
                w.Write(m.Zone);
                w.Write(m.SpriteX);
                w.Write(m.SpriteY);
                w.Write(m.DirX);
                w.Write(m.DirY);
                w.Write(m.Traveled);
                w.Write(m.BlastT);
                break;
            case ArenaKillNoticeMessage m:
                w.Write((byte)Tag.ArenaKillNotice);
                w.Write(m.KillerKey);
                w.Write(m.VictimKey);
                w.Write(m.WeaponId);
                w.Write(m.Headshot);
                w.Write(m.DirectImpact);
                w.Write(m.KillerHealth);
                w.Write(m.KillerArmor);
                w.Write(m.KillerMaxHealth);
                w.Write(m.Placement);
                break;
            case ArenaRespawnNoticeMessage m:
                w.Write((byte)Tag.ArenaRespawnNotice);
                w.Write(m.TargetNetId);
                w.Write(m.X);
                w.Write(m.Y);
                w.Write(m.Health);
                w.Write(m.ArmorHp);
                w.Write(m.GunGameTier);
                break;
            case ArenaStreakCallMessage m:
                w.Write((byte)Tag.ArenaStreakCall);
                w.Write(m.NetId);
                w.Write(m.StreakKind);
                w.Write(m.TargetX);
                w.Write(m.TargetY);
                w.Write(m.CombatantKey);
                break;
            case ArenaMatchReturnMessage:
                w.Write((byte)Tag.ArenaMatchReturn);
                break;
            case ArenaMortarImpactMessage m:
                w.Write((byte)Tag.ArenaMortarImpact);
                w.Write(m.X);
                w.Write(m.Y);
                w.Write(m.Radius);
                break;
            case WeatherSnapshotMessage m:
                w.Write((byte)Tag.WeatherSnapshot);
                w.Write(m.Kind);
                w.Write(m.Target);
                w.Write(m.Blend);
                w.Write(m.Cloud);
                w.Write(m.Rain);
                w.Write(m.Snow);
                w.Write(m.Fog);
                w.Write(m.WindX);
                w.Write(m.WindY);
                w.Write(m.Gust);
                w.Write(m.Wetness);
                w.Write(m.Puddles);
                w.Write(m.SnowCover);
                w.Write(m.TemperatureC);
                w.Write(m.StrikeSerial);
                w.Write(m.StrikeDistance);
                w.Write(m.StrikeSeed);
                break;
            case ArenaPvpWoundMessage m:
                w.Write((byte)Tag.ArenaPvpWound);
                w.Write(m.TargetNetId);
                w.Write(m.Damage);
                w.Write(m.HealthAfter);
                w.Write(m.Wound);
                w.Write(m.Zone);
                w.Write(m.SpriteX);
                w.Write(m.SpriteY);
                w.Write(m.DirX);
                w.Write(m.DirY);
                w.Write(m.WeaponId);
                w.Write(m.Traveled);
                w.Write(m.BlastT);
                w.Write(m.Direct);
                break;
            default:
                if (!TryWriteRoyale(w, message) && !TryWriteMelee(w, message) && !TryWriteMarket(w, message) && !TryWriteBusiness(w, message) && !TryWriteThrow(w, message))
                    throw new ArgumentException($"Unknown message {message.GetType().Name}", nameof(message));
                break;
        }
    }

    private static NetMessage Read(BinaryReader r)
    {
        var tag = (Tag)r.ReadByte();
        switch (tag)
        {
            case Tag.Hello:
                return new HelloMessage(r.ReadInt32(), ReadLook(r));
            case Tag.Welcome:
            {
                var netId = r.ReadInt32();
                var day = r.ReadInt32();
                var hour = r.ReadSingle();
                var map = r.ReadString();
                var sx = r.ReadInt32();
                var sy = r.ReadInt32();
                var dead = new List<string>();
                var deadCount = ReadCount(r);
                for (var i = 0; i < deadCount; i++)
                    dead.Add(r.ReadString());
                var roster = new List<RosterEntry>();
                var rosterCount = ReadCount(r);
                for (var i = 0; i < rosterCount; i++)
                    roster.Add(new RosterEntry(r.ReadInt32(), ReadLook(r)));
                var policeEnabled = r.ReadBoolean();
                var calendarOffset = r.ReadInt32();
                return new WelcomeMessage(netId, day, hour, map, sx, sy, dead, roster, policeEnabled, calendarOffset);
            }
            case Tag.Reject:
                return new RejectMessage(r.ReadString());
            case Tag.PlayerJoined:
                return new PlayerJoinedMessage(r.ReadInt32(), ReadLook(r));
            case Tag.PlayerLeft:
                return new PlayerLeftMessage(r.ReadInt32());
            case Tag.PlayerState:
                return new PlayerStateMessage(
                    r.ReadInt32(), r.ReadString(), r.ReadSingle(), r.ReadSingle(), r.ReadByte(), r.ReadByte(),
                    r.ReadBoolean(), r.ReadBoolean(), r.ReadString(), r.ReadSingle(), r.ReadSingle(), r.ReadInt32(),
                    r.ReadString(), r.ReadByte());
            case Tag.Shot:
                return new ShotMessage(
                    r.ReadInt32(), r.ReadString(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(),
                    r.ReadString());
            case Tag.NpcHit:
                return new NpcHitMessage(
                    r.ReadInt32(), r.ReadString(), r.ReadInt32(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(),
                    r.ReadString(), r.ReadBoolean(), r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadSingle());
            case Tag.NpcShot:
                return new NpcShotMessage(r.ReadString(), r.ReadSingle(), r.ReadSingle(), r.ReadString());
            case Tag.NpcSnapshot:
            {
                var count = ReadCount(r);
                var npcs = new List<NpcState>(count);
                for (var i = 0; i < count; i++)
                {
                    var state = new NpcState(
                        r.ReadString(), r.ReadString(), r.ReadSingle(), r.ReadSingle(), r.ReadByte(), r.ReadByte(),
                        r.ReadBoolean(), r.ReadBoolean(), r.ReadInt32()) { Siren = r.ReadBoolean(), InBed = r.ReadBoolean(), Severed = r.ReadByte() };
                    if (r.ReadBoolean())
                    {
                        state = state with
                        {
                            Spawn = new NpcSpawn(r.ReadString(), r.ReadString(), r.ReadString(), r.ReadInt32(),
                                r.ReadBoolean(), r.ReadString())
                        };
                    }

                    npcs.Add(state);
                }

                return new NpcSnapshotMessage(npcs);
            }
            case Tag.Clock:
                return new ClockMessage(r.ReadInt32(), r.ReadSingle(), r.ReadInt32());
            case Tag.Wanted:
                return new WantedMessage(
                    r.ReadInt32(), r.ReadByte(), r.ReadString(), r.ReadBoolean(), r.ReadSingle(), r.ReadSingle(),
                    r.ReadSingle(), r.ReadInt32(), r.ReadSingle(), r.ReadSingle(), r.ReadBoolean(), r.ReadInt32(),
                    r.ReadBoolean(), r.ReadString(), r.ReadSingle(), r.ReadSingle());
            case Tag.PoliceEvent:
                return new PoliceEventMessage(
                    r.ReadByte(), r.ReadInt32(), r.ReadString(), r.ReadSingle(), r.ReadSingle(), r.ReadInt32(),
                    r.ReadString(), r.ReadString());
            case Tag.PoliceRequest:
            {
                var netId = r.ReadInt32();
                var kind = r.ReadByte();
                if (!Enum.IsDefined(typeof(PoliceRequestKind), kind))
                    throw new InvalidDataException($"Unknown police request {kind}");
                return new PoliceRequestMessage(netId, (PoliceRequestKind)kind);
            }
            case Tag.DoorUsed:
                return new DoorUsedMessage(
                    r.ReadInt32(), r.ReadString(), r.ReadInt32(), r.ReadInt32(), r.ReadString(), r.ReadInt32(),
                    r.ReadInt32());
            case Tag.SessionRules:
                return new SessionRulesMessage(r.ReadBoolean());
            case Tag.PlayerLook:
                return new PlayerLookMessage(r.ReadInt32(), ReadLook(r));
            case Tag.ArenaLobbyAction:
            {
                var netId = r.ReadInt32();
                var kind = r.ReadByte();
                if (!Enum.IsDefined(typeof(ArenaLobbyActionKind), kind))
                    throw new InvalidDataException($"Unknown arena lobby action {kind}");
                return new ArenaLobbyActionMessage(
                    netId, (ArenaLobbyActionKind)kind, r.ReadByte(), r.ReadString(), r.ReadString(),
                    r.ReadString(), r.ReadString(), r.ReadString(), r.ReadString(), r.ReadString());
            }
            case Tag.ArenaLobbySnapshot:
            {
                byte mode = r.ReadByte();
                string mapId = r.ReadString();
                int score = r.ReadInt32();
                int time = r.ReadInt32();
                int bots = r.ReadInt32();
                byte diff = r.ReadByte();
                byte light = r.ReadByte();
                byte rule = r.ReadByte();
                byte flags = r.ReadByte();
                int count = ReadCount(r);
                var members = new List<ArenaLobbyMemberNet>(count);
                for (int i = 0; i < count; i++)
                {
                    members.Add(new ArenaLobbyMemberNet(
                        r.ReadInt32(), r.ReadString(), r.ReadByte(), r.ReadBoolean(), r.ReadString(),
                        r.ReadString(), r.ReadString(), r.ReadString(), r.ReadString(), r.ReadString()));
                }
                string hunterKey = r.ReadString();
                return new ArenaLobbySnapshotMessage(mode, mapId, score, time, bots, diff, light, rule, flags, members, hunterKey);
            }
            case Tag.ArenaMatchStart:
            {
                byte mode = r.ReadByte();
                string mapId = r.ReadString();
                int score = r.ReadInt32();
                int time = r.ReadInt32();
                int bots = r.ReadInt32();
                byte diff = r.ReadByte();
                byte light = r.ReadByte();
                byte rule = r.ReadByte();
                byte flags = r.ReadByte();
                int seed = r.ReadInt32();
                int count = ReadCount(r);
                var list = new List<ArenaCombatantNet>(count);
                for (int i = 0; i < count; i++)
                {
                    list.Add(new ArenaCombatantNet(
                        r.ReadString(), r.ReadInt32(), r.ReadString(), r.ReadString(), r.ReadByte(),
                        r.ReadString(), r.ReadString(), r.ReadString(), r.ReadString(), r.ReadString(),
                        r.ReadSingle(), r.ReadSingle()));
                }
                string startHunterKey = r.ReadString();
                return new ArenaMatchStartMessage(mode, mapId, score, time, bots, diff, light, rule, flags, seed, list, startHunterKey);
            }
            case Tag.ArenaMatchSnapshot:
            {
                byte phase = r.ReadByte();
                float phaseTimer = r.ReadSingle();
                float timeRem = r.ReadSingle();
                int alpha = r.ReadInt32();
                int bravo = r.ReadInt32();
                string headline = r.ReadString();
                int count = ReadCount(r);
                var rows = new List<ArenaScoreRowNet>(count);
                for (int i = 0; i < count; i++)
                {
                    rows.Add(new ArenaScoreRowNet(
                        r.ReadString(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(),
                        r.ReadInt32(), r.ReadInt32(), r.ReadBoolean(), r.ReadInt32(), r.ReadInt32(),
                        r.ReadInt32(), r.ReadByte()));
                }
                int roundNum = r.ReadInt32();
                string roundHeadline = r.ReadString();
                return new ArenaMatchSnapshotMessage(phase, phaseTimer, timeRem, alpha, bravo, headline, rows, roundNum, roundHeadline);
            }
            case Tag.ArenaPvpHit:
                return new ArenaPvpHitMessage(r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadString(), r.ReadBoolean(), r.ReadBoolean(),
                    r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            case Tag.ArenaKillNotice:
                return new ArenaKillNoticeMessage(r.ReadString(), r.ReadString(), r.ReadString(), r.ReadBoolean(), r.ReadBoolean(),
                    r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
            case Tag.ArenaRespawnNotice:
                return new ArenaRespawnNoticeMessage(r.ReadInt32(), r.ReadSingle(), r.ReadSingle(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
            case Tag.ArenaStreakCall:
                return new ArenaStreakCallMessage(r.ReadInt32(), r.ReadByte(), r.ReadSingle(), r.ReadSingle(), r.ReadString());
            case Tag.ArenaMatchReturn:
                return new ArenaMatchReturnMessage();
            case Tag.ArenaMortarImpact:
                return new ArenaMortarImpactMessage(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            case Tag.WeatherSnapshot:
                return new WeatherSnapshotMessage(
                    r.ReadByte(), r.ReadByte(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(),
                    r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(),
                    r.ReadSingle(), r.ReadSingle(), r.ReadInt32(), r.ReadSingle(), r.ReadInt32());
            case Tag.ArenaPvpWound:
                return new ArenaPvpWoundMessage(r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadByte(), r.ReadByte(), r.ReadByte(),
                    r.ReadByte(), r.ReadSingle(), r.ReadSingle(), r.ReadString(), r.ReadSingle(), r.ReadSingle(), r.ReadBoolean());
            default:
                return TryReadRoyale(tag, r) ?? TryReadMelee(tag, r) ?? TryReadMarket(tag, r) ?? TryReadBusiness(tag, r) ?? TryReadThrow(tag, r) ?? throw new InvalidDataException($"Unknown message tag {(byte)tag}");
        }
    }

    private static int ReadCount(BinaryReader r)
    {
        var n = r.ReadInt32();
        if (n < 0 || n > MaxListCount)
            throw new InvalidDataException($"List length {n} out of range");
        return n;
    }

    private static void WriteLook(BinaryWriter w, NetLook look)
    {
        w.Write(look.Haircut);
        w.Write(look.HairColor);
        w.Write(look.Outfit);
        w.Write(look.Skin);
        w.Write(string.IsNullOrWhiteSpace(look.Headgear) ? "none" : look.Headgear);
    }

    private static NetLook ReadLook(BinaryReader r) =>
        new(r.ReadString(), r.ReadString(), r.ReadString(), r.ReadString(), r.ReadString());
}
