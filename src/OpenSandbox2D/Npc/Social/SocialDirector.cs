using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Story;

namespace OpenSandbox2D.NpcAi;

/// <summary>
/// Coordinates inter-NPC social behaviors:
/// - Scripted cast exchanges (walking closer when unobstructed, or chatting across counters)
/// - Nervous avoidance (hurrying AND actively steering away from the avoided NPC)
/// - Window/passerby watching (with facing override so Idle/Work doesn't clobber it)
/// - Lightweight emergent greetings between nearby calm townies on active maps.
/// Pure C#.
/// </summary>
public sealed class SocialDirector
{
    public const float LineBeatSeconds = 2.6f;
    public const float ApproachChatMaxPx = 46f;
    public const float EmergentChatRadiusPx = 48f;
    public const string EmergentLinkPrefix = "__emergent:";

    private readonly Dictionary<string, float> _linkCooldowns = new(StringComparer.OrdinalIgnoreCase);
    private float _emergentScanTimer;

    public void Update(
        IReadOnlyList<NpcAgent> agents,
        SocialCatalog catalog,
        IStoryState? story,
        float dt,
        HashSet<string> activePlayerMaps,
        IReadOnlyList<PlayerObservation>? players = null,
        BarkPacer? barkPacer = null,
        Random? rng = null)
    {
        // Tick link cooldowns
        if (_linkCooldowns.Count > 0)
        {
            var keys = _linkCooldowns.Keys.ToArray();
            for (var i = 0; i < keys.Length; i++)
            {
                var next = _linkCooldowns[keys[i]] - dt;
                if (next <= 0f)
                    _linkCooldowns.Remove(keys[i]);
                else
                    _linkCooldowns[keys[i]] = next;
            }
        }

        // Advance active 2-person chat exchanges & tick per-agent social timers
        for (var i = 0; i < agents.Count; i++)
        {
            var agent = agents[i];
            var brain = agent.Brain;
            brain.SocialCooldown = MathF.Max(0f, brain.SocialCooldown - dt);
            brain.WatchOverrideTimer = MathF.Max(0f, brain.WatchOverrideTimer - dt);
            brain.GreetingCooldown = MathF.Max(0f, brain.GreetingCooldown - dt);
            brain.DoorYieldCooldown = MathF.Max(0f, brain.DoorYieldCooldown - dt);
            if (brain.AvoidTimer > 0f)
            {
                brain.AvoidTimer = MathF.Max(0f, brain.AvoidTimer - dt);
                if (brain.AvoidTimer <= 0f)
                    brain.AvoidingNpcId = null;
            }

            if (brain.SocialPartnerId is null || brain.SocialLinkId is null)
                continue;

            var partner = FindAgent(agents, brain.SocialPartnerId);
            if (!CanContinueChat(agent, partner))
            {
                EndChat(agent, partner);
                continue;
            }

            // Emergent 2-line background townie greeting exchange
            if (brain.SocialLinkId.StartsWith(EmergentLinkPrefix, StringComparison.Ordinal))
            {
                var isInitiator = string.Equals(brain.SocialLinkId, $"{EmergentLinkPrefix}{agent.Entity.Id}", StringComparison.OrdinalIgnoreCase);
                if (!isInitiator)
                    continue;
                if (brain.SocialApproaching || partner!.Brain.SocialApproaching)
                    continue;

                brain.SocialLineTimer -= dt;
                if (brain.SocialLineTimer <= 0f)
                {
                    if (brain.SocialLineIndex == 0 && !string.IsNullOrWhiteSpace(brain.EmergentReplyText))
                    {
                        brain.SocialLineIndex = 1;
                        partner.Brain.SetBark(brain.EmergentReplyText, BarkKind.Social, 2.2f, force: true);
                        brain.SocialLineTimer = 2.4f;
                    }
                    else
                    {
                        EndChat(agent, partner, cooldown: 45f);
                    }
                }
                continue;
            }

            // Only the ActorA side drives the shared line index so both stay synchronized
            var link = catalog.FindLink(brain.SocialLinkId);
            if (link is null || link.Lines.Count == 0)
            {
                EndChat(agent, partner);
                continue;
            }

            if (!string.Equals(agent.Entity.Id, link.ActorA, StringComparison.OrdinalIgnoreCase))
                continue;

            // Wait briefly if a partner is walking closer (capped so counters/obstacles never stall the exchange)
            if (brain.SocialApproaching || partner!.Brain.SocialApproaching)
            {
                brain.SocialLineTimer -= dt;
                if (brain.SocialLineTimer > -2.0f)
                    continue;
                brain.SocialApproaching = false;
                partner!.Brain.SocialApproaching = false;
                brain.SocialLineTimer = 0.05f;
            }

            brain.SocialLineTimer -= dt;
            if (brain.SocialLineTimer <= 0f)
            {
                if (brain.SocialLineIndex >= link.Lines.Count)
                {
                    EndChat(agent, partner);
                    continue;
                }

                var line = link.Lines[brain.SocialLineIndex++];
                var speaker = string.Equals(line.SpeakerId, agent.Entity.Id, StringComparison.OrdinalIgnoreCase)
                    ? agent
                    : partner!;
                speaker.Brain.SetBark(line.TextEn, BarkKind.Social, LineBeatSeconds, force: true);
                brain.SocialLineTimer = LineBeatSeconds + 0.35f;
            }
        }

        // Trigger scripted cast links on active player maps (only where a player can witness them!)
        for (var i = 0; i < catalog.Links.Count; i++)
        {
            var link = catalog.Links[i];
            if (_linkCooldowns.ContainsKey(link.Id))
                continue;
            if (link.When is not null && (story is null || !link.When.Evaluate(story)))
                continue;

            var a = FindAgent(agents, link.ActorA);
            var b = FindAgent(agents, link.ActorB);
            if (a is null || b is null || a.Entity.IsDead || b.Entity.IsDead)
                continue;
            if (!string.Equals(a.Entity.MapId, b.Entity.MapId, StringComparison.OrdinalIgnoreCase))
                continue;
            if (!activePlayerMaps.Contains(a.Entity.MapId))
                continue;
            if (!string.IsNullOrWhiteSpace(link.MapId) &&
                !string.Equals(a.Entity.MapId, link.MapId, StringComparison.OrdinalIgnoreCase))
                continue;

            var ax = a.Entity.X + Entities.Npc.BodyWidth * 0.5f;
            var ay = a.Entity.Y + Entities.Npc.BodyHeight * 0.5f;
            var bx = b.Entity.X + Entities.Npc.BodyWidth * 0.5f;
            var by = b.Entity.Y + Entities.Npc.BodyHeight * 0.5f;
            var dx = ax - bx;
            var dy = ay - by;
            var distSq = dx * dx + dy * dy;
            var maxPx = link.RadiusTiles * 16f;
            if (distSq > maxPx * maxPx)
                continue;

            // Keep Avoid steering active even while bark is on cooldown
            if (link.Kind == SocialLinkKind.Avoid && a.Brain.Alert == AlertState.Unaware)
            {
                a.Brain.AvoidingNpcId = b.Entity.Id;
                a.Brain.AvoidTimer = 2.2f;
            }

            switch (link.Kind)
            {
                case SocialLinkKind.Chat:
                case SocialLinkKind.Rival:
                    if (link.Lines.Count == 0)
                        break;
                    if (!CanStartChat(a) || !CanStartChat(b))
                        break;
                    if (!IsNearAnyPlayer(a.Entity.MapId, ax, ay, players) && !IsNearAnyPlayer(b.Entity.MapId, bx, by, players))
                        break;
                    StartChat(a, b, link, distSq);
                    _linkCooldowns[link.Id] = link.CooldownSeconds;
                    break;

                case SocialLinkKind.Watch:
                    if (a.Brain.Alert == AlertState.Unaware && a.Brain.BusyWithPlayerId is null)
                    {
                        NpcPanic.FaceToward(a.Entity, bx, by);
                        a.Brain.WatchOverrideTimer = 2.8f;
                        if (link.Lines.Count > 0 &&
                            (barkPacer is null || barkPacer.CanSpeak(a.Entity.MapId, ax, ay, players)))
                        {
                            if (a.Brain.SetBark(link.Lines[0].TextEn, BarkKind.Ambient, 2.4f))
                            {
                                barkPacer?.RecordBark(a.Entity.MapId, ax, ay);
                                _linkCooldowns[link.Id] = link.CooldownSeconds;
                            }
                        }
                    }
                    break;

                case SocialLinkKind.Avoid:
                    if (a.Brain.Alert == AlertState.Unaware && link.Lines.Count > 0 &&
                        (barkPacer is null || barkPacer.CanSpeak(a.Entity.MapId, ax, ay, players)))
                    {
                        if (a.Brain.SetBark(link.Lines[0].TextEn, BarkKind.Ambient, 2.2f))
                        {
                            barkPacer?.RecordBark(a.Entity.MapId, ax, ay);
                            _linkCooldowns[link.Id] = link.CooldownSeconds;
                        }
                    }
                    break;
            }
        }

        // Emergent small-talk greetings between nearby calm townies on active player maps (paced at 2Hz)
        _emergentScanTimer -= dt;
        if (_emergentScanTimer <= 0f && rng is not null && players is { Count: > 0 } && catalog.HasBarkTag("greet"))
        {
            _emergentScanTimer = 0.5f;
            TryStartEmergentGreeting(agents, catalog, activePlayerMaps, players, barkPacer, rng);
        }
    }

    private void TryStartEmergentGreeting(
        IReadOnlyList<NpcAgent> agents,
        SocialCatalog catalog,
        HashSet<string> activePlayerMaps,
        IReadOnlyList<PlayerObservation> players,
        BarkPacer? barkPacer,
        Random rng)
    {
        const float r2 = EmergentChatRadiusPx * EmergentChatRadiusPx;
        for (var i = 0; i < agents.Count; i++)
        {
            var a = agents[i];
            if (!CanStartEmergentChat(a) || !activePlayerMaps.Contains(a.Entity.MapId))
                continue;

            var ax = a.Entity.X + Entities.Npc.BodyWidth * 0.5f;
            var ay = a.Entity.Y + Entities.Npc.BodyHeight * 0.5f;
            if (!IsNearAnyPlayer(a.Entity.MapId, ax, ay, players))
                continue;
            if (barkPacer is not null && !barkPacer.CanSpeak(a.Entity.MapId, ax, ay, players))
                continue;

            for (var j = i + 1; j < agents.Count; j++)
            {
                var b = agents[j];
                if (!CanStartEmergentChat(b))
                    continue;
                if (!string.Equals(a.Entity.MapId, b.Entity.MapId, StringComparison.OrdinalIgnoreCase))
                    continue;

                var bx = b.Entity.X + Entities.Npc.BodyWidth * 0.5f;
                var by = b.Entity.Y + Entities.Npc.BodyHeight * 0.5f;
                var dx = ax - bx;
                var dy = ay - by;
                if (dx * dx + dy * dy > r2)
                    continue;

                // Small chance per check so greetings feel organic rather than robotic
                if (rng.NextDouble() > 0.04)
                    continue;

                var lineA = catalog.PickBark(a.Entity.Id, "greet", rng);
                var lineB = catalog.PickBark(b.Entity.Id, "greet_reply", rng);
                if (string.IsNullOrWhiteSpace(lineA))
                    return;

                var linkId = $"{EmergentLinkPrefix}{a.Entity.Id}";
                a.Brain.SocialPartnerId = b.Entity.Id;
                a.Brain.SocialLinkId = linkId;
                a.Brain.SocialLineIndex = 0;
                a.Brain.SocialLineTimer = 2.35f;
                a.Brain.SocialApproaching = false;
                a.Brain.EmergentReplyText = lineB;

                b.Brain.SocialPartnerId = a.Entity.Id;
                b.Brain.SocialLinkId = linkId;
                b.Brain.SocialLineIndex = 0;
                b.Brain.SocialLineTimer = 2.35f;
                b.Brain.SocialApproaching = false;
                b.Brain.EmergentReplyText = null;

                NpcMover.ClearPath(a.Entity);
                NpcMover.ClearPath(b.Entity);
                a.Brain.SetBark(lineA, BarkKind.Social, 2.2f, force: true);
                barkPacer?.RecordBark(a.Entity.MapId, ax, ay, cooldownSeconds: 3.5f);
                return;
            }
        }
    }

    public bool ShouldHurryPast(NpcAgent agent, IReadOnlyList<NpcAgent> agents, SocialCatalog catalog)
    {
        if (agent.Brain.AvoidTimer > 0f && agent.Brain.AvoidingNpcId is not null)
            return true;

        for (var i = 0; i < catalog.Links.Count; i++)
        {
            var link = catalog.Links[i];
            if (link.Kind != SocialLinkKind.Avoid)
                continue;
            if (!string.Equals(link.ActorA, agent.Entity.Id, StringComparison.OrdinalIgnoreCase))
                continue;
            var other = FindAgent(agents, link.ActorB);
            if (other is null || other.Entity.IsDead ||
                !string.Equals(other.Entity.MapId, agent.Entity.MapId, StringComparison.OrdinalIgnoreCase))
                continue;
            var dx = agent.Entity.X - other.Entity.X;
            var dy = agent.Entity.Y - other.Entity.Y;
            var r = link.RadiusTiles * 16f;
            if (dx * dx + dy * dy <= r * r)
                return true;
        }

        return false;
    }

    private static bool CanStartChat(NpcAgent agent) =>
        !agent.Entity.IsDead &&
        !agent.Entity.IsDynamic &&
        agent.Brain.Alert == AlertState.Unaware &&
        agent.Brain.BusyWithPlayerId is null &&
        agent.Brain.SocialPartnerId is null &&
        agent.Brain.SocialCooldown <= 0f &&
        agent.Entity.Activity != NpcActivity.Sleep;

    private static bool CanStartEmergentChat(NpcAgent agent) =>
        CanStartChat(agent) &&
        agent.Entity.Activity is NpcActivity.Wander or NpcActivity.Socialize or NpcActivity.Idle or NpcActivity.Patrol &&
        !agent.Entity.InBed &&
        agent.Brain.ActiveBark is null &&
        agent.Brain.BarkCooldown <= 0f;

    private static bool CanContinueChat(NpcAgent a, NpcAgent? b) =>
        b is not null &&
        !a.Entity.IsDead &&
        !b.Entity.IsDead &&
        a.Brain.Alert == AlertState.Unaware &&
        b.Brain.Alert == AlertState.Unaware &&
        a.Brain.BusyWithPlayerId is null &&
        b.Brain.BusyWithPlayerId is null &&
        string.Equals(a.Entity.MapId, b.Entity.MapId, StringComparison.OrdinalIgnoreCase);

    private static void StartChat(NpcAgent a, NpcAgent b, SocialLinkDef link, float distSq)
    {
        var needApproach = distSq > ApproachChatMaxPx * ApproachChatMaxPx;
        var aCanMove = needApproach && a.Entity.Activity != NpcActivity.Work && !a.Entity.InBed;
        var bCanMove = needApproach && !aCanMove && b.Entity.Activity != NpcActivity.Work && !b.Entity.InBed;

        a.Brain.SocialPartnerId = b.Entity.Id;
        a.Brain.SocialLinkId = link.Id;
        a.Brain.SocialLineIndex = 0;
        a.Brain.SocialLineTimer = 0.15f;
        a.Brain.SocialApproaching = aCanMove;
        a.Brain.EmergentReplyText = null;

        b.Brain.SocialPartnerId = a.Entity.Id;
        b.Brain.SocialLinkId = link.Id;
        b.Brain.SocialLineIndex = 0;
        b.Brain.SocialLineTimer = 0.15f;
        b.Brain.SocialApproaching = bCanMove;
        b.Brain.EmergentReplyText = null;

        NpcMover.ClearPath(a.Entity);
        NpcMover.ClearPath(b.Entity);
    }

    private static void EndChat(NpcAgent a, NpcAgent? b, float cooldown = 25f)
    {
        a.Brain.SocialPartnerId = null;
        a.Brain.SocialLinkId = null;
        a.Brain.SocialApproaching = false;
        a.Brain.EmergentReplyText = null;
        a.Brain.SocialCooldown = cooldown;
        if (b is not null)
        {
            b.Brain.SocialPartnerId = null;
            b.Brain.SocialLinkId = null;
            b.Brain.SocialApproaching = false;
            b.Brain.EmergentReplyText = null;
            b.Brain.SocialCooldown = cooldown;
        }
    }

    private static bool IsNearAnyPlayer(string mapId, float x, float y, IReadOnlyList<PlayerObservation>? players)
    {
        if (players is null || players.Count == 0)
            return true;

        for (var i = 0; i < players.Count; i++)
        {
            var p = players[i];
            if (!string.Equals(p.MapId, mapId, StringComparison.OrdinalIgnoreCase))
                continue;
            if (MathF.Abs(p.X - x) <= BarkPacer.ViewportHalfWidth &&
                MathF.Abs(p.Y - y) <= BarkPacer.ViewportHalfHeight)
                return true;
        }

        return false;
    }

    private static NpcAgent? FindAgent(IReadOnlyList<NpcAgent> agents, string id)
    {
        for (var i = 0; i < agents.Count; i++)
        {
            if (string.Equals(agents[i].Entity.Id, id, StringComparison.OrdinalIgnoreCase))
                return agents[i];
        }

        return null;
    }
}
