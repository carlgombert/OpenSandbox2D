namespace OpenSandbox2D.Arena;

/// <summary>
/// Keeps a combatant's match vitals and its world body (player or bot NPC) in step. Bullets and blasts lower
/// the world body; regen and streaks raise the combatant. Only the world's losses since the last sync are
/// carried into the match, so neither side undoes the other.
/// </summary>
public static class ArenaVitalsSync
{
    /// <summary>Before the match steps: apply what the world body lost since the last sync.</summary>
    /// <param name="worldArmor">Null when armor already lives on the combatant (the local player).</param>
    public static void PullDamage(ArenaCombatant c, int worldHealth, int? worldArmor)
    {
        int hpLoss = c.SyncedHealth - worldHealth;
        if (hpLoss > 0)
            c.Health = Math.Max(0, c.Health - hpLoss);
        c.SyncedHealth = worldHealth;

        if (worldArmor is { } armor)
        {
            int armorLoss = c.SyncedArmor - armor;
            if (armorLoss > 0)
                c.ArmorHp = Math.Max(0, c.ArmorHp - armorLoss);
            c.SyncedArmor = armor;
        }
    }

    /// <summary>Health the world body is owed from match regen (never negative).</summary>
    public static int RegenOwed(ArenaCombatant c, int worldHealth) => Math.Max(0, c.Health - worldHealth);

    /// <summary>After pushing regen and armor out: remember what the world body now holds.</summary>
    public static void MarkSynced(ArenaCombatant c, int worldHealth, int? worldArmor)
    {
        c.SyncedHealth = worldHealth;
        if (worldArmor is { } armor)
            c.SyncedArmor = armor;
    }
}
