using OpenSandbox2D.Seasons;

namespace OpenSandbox2D.Fishing;

/// <summary>Weighted roll of what bites. A strong cast reaches deeper water, where harder fish live. Pure.</summary>
public static class FishPicker
{
    public static FishDef? Pick(
        IReadOnlyList<FishDef> fish,
        float hour,
        float power,
        float depthBias,
        Random rng,
        Season? season = null)
    {
        var total = 0f;
        Span<float> weights = fish.Count <= 64 ? stackalloc float[fish.Count] : new float[fish.Count];
        for (var i = 0; i < fish.Count; i++)
        {
            var f = fish[i];
            var available = f.BitesAt(hour) && (season is null || f.BitesIn(season.Value));
            var w = available ? WeightOf(f, power, depthBias, season) : 0f;
            weights[i] = w;
            total += w;
        }

        if (total <= 0f)
            return null;
        var roll = (float)rng.NextDouble() * total;
        for (var i = 0; i < fish.Count; i++)
        {
            roll -= weights[i];
            if (roll < 0f && weights[i] > 0f)
                return fish[i];
        }

        for (var i = fish.Count - 1; i >= 0; i--)
        {
            if (weights[i] > 0f)
                return fish[i];
        }

        return null;
    }

    public static float WeightOf(FishDef f, float power, float depthBias, Season? season = null)
    {
        var depth = Math.Clamp(power, 0f, 1f) * depthBias * (f.Difficulty / 100f);
        var mult = season is { } s ? f.SeasonMultiplier(s) : 1f;
        // junk washes in near the dock, so a weak cast snags more of it
        return (f.Junk ? f.Weight * (1.6f - Math.Clamp(power, 0f, 1f)) : f.Weight * (1f + depth)) * mult;
    }
}
