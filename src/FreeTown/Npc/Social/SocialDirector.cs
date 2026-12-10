using FreeTown.Combat;
using FreeTown.Entities;
using FreeTown.Story;

namespace FreeTown.NpcAi;

/// <summary>
/// Coordinates inter-NPC social behaviors (ambient cast exchanges, nervous avoidance,
/// window watching) from <see cref="SocialCatalog"/>. Pure C#.
/// </summary>
public sealed class SocialDirector
{
    public const float LineBeatSeconds = 2.6f;

    private readonly Dictionary<string, float> _linkCooldowns = new(StringComparer.OrdinalIgnoreCase);

    public void Update(
        IReadOnlyList<NpcAgent> agents,
        SocialCatalog catalog,
        IStoryState? story,
        float dt,
        HashSet<string> activePlayerMaps)
    {
        if (catalog.Links.Count == 0)
            return;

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

        // Advance any active 2-person chat exchanges
        for (var i = 0; i < agents.Count; i++)
        {
            var agent = agents[i];
            var brain = agent.Brain;
            brain.SocialCooldown = MathF.Max(0f, brain.SocialCooldown - dt);

            if (brain.SocialPartnerId is null || brain.SocialLinkId is null)
                continue;

            var partner = FindAgent(agents, brain.SocialPartnerId);
            if (!CanContinueChat(agent, partner))
            {
                EndChat(agent, partner);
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

        // Trigger new social links on active player maps (only where the player can witness them!)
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

            var dx = a.Entity.X - b.Entity.X;
            var dy = a.Entity.Y - b.Entity.Y;
            var maxPx = link.RadiusTiles * 16f;
            if (dx * dx + dy * dy > maxPx * maxPx)
                continue;

            switch (link.Kind)
            {
                case SocialLinkKind.Chat:
                case SocialLinkKind.Rival:
                    if (link.Lines.Count == 0)
                        break;
                    if (!CanStartChat(a) || !CanStartChat(b))
                        break;
                    StartChat(a, b, link);
                    _linkCooldowns[link.Id] = link.CooldownSeconds;
                    break;

                case SocialLinkKind.Watch:
                    if (a.Brain.Alert == AlertState.Unaware && a.Brain.BusyWithPlayerId is null)
                    {
                        NpcPanic.FaceToward(a.Entity, b.Entity.X + Entities.Npc.BodyWidth * 0.5f,
                            b.Entity.Y + Entities.Npc.BodyHeight * 0.5f);
                        if (link.Lines.Count > 0)
                        {
                            a.Brain.SetBark(link.Lines[0].TextEn, BarkKind.Ambient, 2.4f);
                            _linkCooldowns[link.Id] = link.CooldownSeconds;
                        }
                    }
                    break;

                case SocialLinkKind.Avoid:
                    if (a.Brain.Alert == AlertState.Unaware && link.Lines.Count > 0)
                    {
                        a.Brain.SetBark(link.Lines[0].TextEn, BarkKind.Ambient, 2.2f);
                        _linkCooldowns[link.Id] = link.CooldownSeconds;
                    }
                    break;
            }
        }
    }

    public bool ShouldHurryPast(NpcAgent agent, IReadOnlyList<NpcAgent> agents, SocialCatalog catalog)
    {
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
        agent.Brain.Alert == AlertState.Unaware &&
        agent.Brain.BusyWithPlayerId is null &&
        agent.Brain.SocialPartnerId is null &&
        agent.Brain.SocialCooldown <= 0f &&
        agent.Entity.Activity != NpcActivity.Sleep;

    private static bool CanContinueChat(NpcAgent a, NpcAgent? b) =>
        b is not null &&
        !a.Entity.IsDead &&
        !b.Entity.IsDead &&
        a.Brain.Alert == AlertState.Unaware &&
        b.Brain.Alert == AlertState.Unaware &&
        a.Brain.BusyWithPlayerId is null &&
        b.Brain.BusyWithPlayerId is null &&
        string.Equals(a.Entity.MapId, b.Entity.MapId, StringComparison.OrdinalIgnoreCase);

    private static void StartChat(NpcAgent a, NpcAgent b, SocialLinkDef link)
    {
        a.Brain.SocialPartnerId = b.Entity.Id;
        a.Brain.SocialLinkId = link.Id;
        a.Brain.SocialLineIndex = 0;
        a.Brain.SocialLineTimer = 0.15f;

        b.Brain.SocialPartnerId = a.Entity.Id;
        b.Brain.SocialLinkId = link.Id;
        b.Brain.SocialLineIndex = 0;
        b.Brain.SocialLineTimer = 0.15f;

        NpcMover.ClearPath(a.Entity);
        NpcMover.ClearPath(b.Entity);
    }

    private static void EndChat(NpcAgent a, NpcAgent? b)
    {
        a.Brain.SocialPartnerId = null;
        a.Brain.SocialLinkId = null;
        a.Brain.SocialCooldown = 25f;
        if (b is not null)
        {
            b.Brain.SocialPartnerId = null;
            b.Brain.SocialLinkId = null;
            b.Brain.SocialCooldown = 25f;
        }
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
