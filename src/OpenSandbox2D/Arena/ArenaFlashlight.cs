using OpenSandbox2D.Combat;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Arena;

/// <summary>Result of one 2D visibility raycast against map walls and solid cover props.</summary>
public readonly record struct FlashlightRayHit(float Distance, bool Hit, int NormalX, int NormalY);

/// <summary>
/// Pure C# (no MonoGame) flashlight cone geometry, obstacle raycasting, line-of-sight queries,
/// and Bayer-dithered light/visibility mask rasterizer shared by players and NPC bots in
/// Flashlight Arena mode.
/// </summary>
public static class ArenaFlashlight
{
    /// <summary>Maximum reach of the flashlight beam in world pixels (~13.75 tiles on 480x270).</summary>
    public const float Range = 220f;
    /// <summary>Half-angle of the full flashlight cone in degrees (~56° total FOV).</summary>
    public const float HalfAngleDegrees = 28f;
    public const float HalfAngleRad = HalfAngleDegrees * MathF.PI / 180f;
    /// <summary>Bright inner core half-angle in degrees; outer rim feathers smoothly to <see cref="HalfAngleDegrees"/>.</summary>
    public const float InnerHalfAngleDegrees = 19f;
    public const float InnerHalfAngleRad = InnerHalfAngleDegrees * MathF.PI / 180f;
    /// <summary>Tight close-proximity radius around the fighter (melee/point-blank awareness).</summary>
    public const float CloseSpillRadius = 18f;
    /// <summary>Soft ambient halo radius around the local fighter's own sprite so they remain readable.</summary>
    public const float SelfLightRadius = 22f;
    /// <summary>Angular rays across the main cone (~0.29° spacing across 56°).</summary>
    public const int ConeRayCount = 192;
    /// <summary>360° mini-fan rays for wall-occluding the tight close-spill halo.</summary>
    public const int SpillRayCount = 64;
    /// <summary>Dithered brightness bands matching <c>LightTextureCache.BandCount</c>.</summary>
    public const int BandCount = 6;
    /// <summary>Ground-plane sight anchor offset north of feet (safely inside Player 12px &amp; NPC 16px body boxes).</summary>
    public const float SightOffsetAboveFeet = 5f;

    private static readonly int[,] Bayer4 =
    {
        { 0, 8, 2, 10 },
        { 12, 4, 14, 6 },
        { 3, 11, 1, 9 },
        { 15, 7, 13, 5 }
    };

    /// <summary>Wraps an angle in radians to [-PI, PI].</summary>
    public static float WrapAngle(float angle)
    {
        angle %= MathF.Tau;
        if (angle > MathF.PI) angle -= MathF.Tau;
        else if (angle < -MathF.PI) angle += MathF.Tau;
        return angle;
    }

    /// <summary>Smoothly turns <paramref name="current"/> toward <paramref name="target"/> by at most <paramref name="maxDelta"/> radians.</summary>
    public static float TurnToward(float current, float target, float maxDelta)
    {
        float diff = WrapAngle(target - current);
        if (MathF.Abs(diff) <= maxDelta)
            return WrapAngle(target);
        return WrapAngle(current + MathF.Sign(diff) * maxDelta);
    }

    /// <summary>Pure geometric test: is (tx, ty) within the flashlight cone or close-spill radius?</summary>
    public static bool IsInCone(
        float ox,
        float oy,
        float aimAngle,
        float tx,
        float ty,
        float range = Range,
        float halfAngleRad = HalfAngleRad,
        float closeSpill = CloseSpillRadius)
    {
        float dx = tx - ox;
        float dy = ty - oy;
        float distSq = dx * dx + dy * dy;
        if (distSq <= closeSpill * closeSpill)
            return true;
        if (distSq > range * range)
            return false;

        float angle = MathF.Atan2(dy, dx);
        return MathF.Abs(WrapAngle(angle - aimAngle)) <= halfAngleRad;
    }

    /// <summary>
    /// Exact visibility test shared by NPC bots and players: target must be inside the cone (or close-spill)
    /// AND have unobstructed line of sight across walls and solid props.
    /// </summary>
    public static bool CanSee(
        NavGrid nav,
        float ox,
        float oy,
        float aimAngle,
        float tx,
        float ty,
        float range = Range,
        float halfAngleRad = HalfAngleRad,
        float closeSpill = CloseSpillRadius)
    {
        if (!IsInCone(ox, oy, aimAngle, tx, ty, range, halfAngleRad, closeSpill))
            return false;
        return nav.HasClearSight(ox, oy, tx, ty);
    }

    /// <summary>
    /// Renderer culling check for a standing/fallen character footprint: tests center and shoulder edges
    /// with a generous angular margin so characters peeking around corners or entering the cone rim
    /// are included for pixel-exact mask clipping, while anyone behind a wall is strictly excluded.
    /// </summary>
    public static bool CanSeeEntity(
        NavGrid nav,
        float ox,
        float oy,
        float aimAngle,
        float footX,
        float footY,
        float halfWidth = 6f,
        float range = Range,
        float halfAngleRad = HalfAngleRad,
        float angularMarginRad = 0.20f,
        float closeSpill = CloseSpillRadius)
    {
        float cy = footY - SightOffsetAboveFeet;
        float r = range + 18f;
        float ha = halfAngleRad + angularMarginRad;
        float sp = closeSpill + 8f;

        if (CanSee(nav, ox, oy, aimAngle, footX, cy, r, ha, sp))
            return true;
        if (CanSee(nav, ox, oy, aimAngle, footX - halfWidth, cy, r, ha, sp))
            return true;
        if (CanSee(nav, ox, oy, aimAngle, footX + halfWidth, cy, r, ha, sp))
            return true;
        return false;
    }

    /// <summary>
    /// Renderer culling check for a gunfire/FX point on the ground plane: excludes gunfire behind walls
    /// before pixel-exact cone masking runs.
    /// </summary>
    public static bool CanSeePointCandidate(
        NavGrid nav,
        float ox,
        float oy,
        float aimAngle,
        float px,
        float py,
        float range = Range,
        float halfAngleRad = HalfAngleRad,
        float angularMarginRad = 0.24f,
        float closeSpill = CloseSpillRadius)
    {
        return CanSee(nav, ox, oy, aimAngle, px, py, range + 24f, halfAngleRad + angularMarginRad, closeSpill + 10f);
    }

    /// <summary>Casts one ray against bullet-blocking tiles and solid cover prop boxes.</summary>
    public static FlashlightRayHit CastRay(
        TileMap map,
        Func<int, int, bool> blocksTile,
        float ox,
        float oy,
        float dirX,
        float dirY,
        float maxRange,
        IReadOnlyList<WorldSolidBox>? boxes = null)
    {
        float x1 = ox + dirX * maxRange;
        float y1 = oy + dirY * maxRange;
        float bestT = 1f;
        bool hit = false;
        int nx = 0, ny = 0;

        if (BulletSweep.SegmentTiles(map, blocksTile, ox, oy, x1, y1, out float tileT, out int tnx, out int tny, out _, out _))
        {
            bestT = tileT;
            hit = true;
            nx = tnx;
            ny = tny;
        }

        var solidBoxes = boxes ?? map.SolidBoxes;
        for (int i = 0; i < solidBoxes.Count; i++)
        {
            var b = solidBoxes[i];
            if (BulletSweep.SegmentAabb(ox, oy, x1, y1, b.X, b.Y, b.W, b.H, out float boxT, out int bnx, out int bny) &&
                boxT < bestT)
            {
                bestT = boxT;
                hit = true;
                nx = bnx;
                ny = bny;
            }
        }

        return new FlashlightRayHit(bestT * maxRange, hit, nx, ny);
    }

    /// <summary>
    /// Pre-filters solid prop boxes within <paramref name="maxRange"/> and traces both the main
    /// flashlight cone fan and the 360° tight close-spill fan.
    /// </summary>
    public static void TraceFans(
        TileMap map,
        Func<int, int, bool> blocksTile,
        float ox,
        float oy,
        float aimAngle,
        Span<FlashlightRayHit> coneHits,
        Span<FlashlightRayHit> spillHits,
        List<WorldSolidBox> nearbyScratch,
        float range = Range,
        float halfAngleRad = HalfAngleRad,
        float spillRange = SelfLightRadius)
    {
        nearbyScratch.Clear();
        float minX = ox - range;
        float maxX = ox + range;
        float minY = oy - range;
        float maxY = oy + range;
        var allBoxes = map.SolidBoxes;
        for (int i = 0; i < allBoxes.Count; i++)
        {
            var b = allBoxes[i];
            if (b.X + b.W >= minX && b.X <= maxX && b.Y + b.H >= minY && b.Y <= maxY)
                nearbyScratch.Add(b);
        }

        int nCone = coneHits.Length;
        float startAngle = aimAngle - halfAngleRad;
        float span = halfAngleRad * 2f;
        float denom = MathF.Max(1f, nCone - 1);
        for (int i = 0; i < nCone; i++)
        {
            float a = startAngle + span * (i / denom);
            coneHits[i] = CastRay(map, blocksTile, ox, oy, MathF.Cos(a), MathF.Sin(a), range, nearbyScratch);
        }

        int nSpill = spillHits.Length;
        for (int i = 0; i < nSpill; i++)
        {
            float a = i * (MathF.Tau / nSpill);
            spillHits[i] = CastRay(map, blocksTile, ox, oy, MathF.Cos(a), MathF.Sin(a), spillRange, nearbyScratch);
        }
    }

    /// <summary>
    /// Rasterizes the per-pixel flashlight illumination level (0..255) and strict character/gunfire
    /// visibility mask (0..255) across a virtual viewport (<paramref name="width"/>x<paramref name="height"/>).
    /// </summary>
    public static void RasterizeMasks(
        int width,
        int height,
        float camX,
        float camY,
        float originX,
        float originY,
        float aimAngle,
        bool beamActive,
        ReadOnlySpan<FlashlightRayHit> coneHits,
        ReadOnlySpan<FlashlightRayHit> spillHits,
        Span<byte> beamLevels,
        Span<byte> visLevels,
        float range = Range,
        float halfAngleRad = HalfAngleRad,
        float innerHalfAngleRad = InnerHalfAngleRad,
        float closeSpillRadius = CloseSpillRadius,
        float selfLightRadius = SelfLightRadius)
    {
        beamLevels.Clear();
        visLevels.Clear();

        if (!beamActive || coneHits.Length < 2 || spillHits.Length < 4)
            return;

        float aimCos = MathF.Cos(aimAngle);
        float aimSin = MathF.Sin(aimAngle);
        float minCos = MathF.Cos(halfAngleRad);
        float minCosSq = minCos * minCos;
        float rangeSq = range * range;
        float selfLightSq = selfLightRadius * selfLightRadius;
        float invTwoHalf = 1f / (2f * halfAngleRad);
        float coneMaxIdx = coneHits.Length - 1;
        float spillScale = spillHits.Length / MathF.Tau;
        float angFadeSpan = MathF.Max(0.001f, halfAngleRad - innerHalfAngleRad);

        // Tight viewport bounding box covering both the cone and the self-spill halo.
        float maxReach = MathF.Max(range, selfLightRadius) + 2f;
        int minSx = Math.Clamp((int)MathF.Floor(originX - maxReach - camX), 0, width - 1);
        int maxSx = Math.Clamp((int)MathF.Ceiling(originX + maxReach - camX), 0, width - 1);
        int minSy = Math.Clamp((int)MathF.Floor(originY - maxReach - camY), 0, height - 1);
        int maxSy = Math.Clamp((int)MathF.Ceiling(originY + maxReach - camY), 0, height - 1);

        if (minSx > maxSx || minSy > maxSy)
            return;

        for (int sy = minSy; sy <= maxSy; sy++)
        {
            float wy = camY + sy + 0.5f;
            float dy = wy - originY;
            float dySq = dy * dy;
            // Self-light halo centers mid-body (5px above ground sight anchor) so the local fighter's head & torso stay evenly lit.
            float selfDy = wy - (originY - 5f);
            float selfDySq = selfDy * selfDy;
            int rowOffset = sy * width;

            for (int sx = minSx; sx <= maxSx; sx++)
            {
                float wx = camX + sx + 0.5f;
                float dx = wx - originX;
                float distSq = dx * dx + dySq;
                float selfDistSq = dx * dx + selfDySq;
                if (distSq > rangeSq && selfDistSq > selfLightSq)
                    continue;

                float dot = dx * aimCos + dy * aimSin;
                bool inSelfCircle = selfDistSq <= selfLightSq;
                bool inConeWedge = distSq <= rangeSq && dot > 0f && (dot * dot) >= distSq * minCosSq;
                if (!inSelfCircle && !inConeWedge)
                    continue;

                float dist = MathF.Sqrt(distSq);
                float angle = dist > 0.0001f ? MathF.Atan2(dy, dx) : aimAngle;
                float dirY = dist > 0.0001f ? dy / dist : aimSin;
                float northCatch = MathF.Max(0f, -dirY);

                float finalLight = 0f;
                float finalVis = 0f;

                if (inSelfCircle)
                {
                    float selfDist = MathF.Sqrt(selfDistSq);
                    float normA = angle < 0f ? angle + MathF.Tau : angle;
                    int sIdx = (int)(normA * spillScale) % spillHits.Length;
                    var sHit = spillHits[sIdx];

                    float sEnvMax = sHit.Hit
                        ? MathF.Min(selfLightRadius, sHit.Distance + (sHit.NormalY > 0 ? 18f * northCatch + 4f : 4f))
                        : selfLightRadius;
                    if (dist <= sEnvMax)
                    {
                        float t = Math.Clamp(1f - selfDist / selfLightRadius, 0f, 1f);
                        finalLight = DitherBand(0.74f * t * (2f - t), sx, sy);
                    }

                    if (dist <= closeSpillRadius)
                    {
                        float sVisMax = sHit.Hit
                            ? MathF.Min(closeSpillRadius, sHit.Distance + (sHit.NormalY > 0 ? 18f * northCatch + 3f : 3f))
                            : closeSpillRadius;
                        if (dist <= sVisMax)
                        {
                            float vt = dist <= closeSpillRadius * 0.65f
                                ? 1f
                                : Math.Clamp(1f - (dist - closeSpillRadius * 0.65f) / (closeSpillRadius * 0.35f), 0f, 1f);
                            finalVis = DitherBand(vt, sx, sy);
                        }
                    }
                }

                if (inConeWedge)
                {
                    float relAngle = WrapAngle(angle - aimAngle);
                    float absAngle = MathF.Abs(relAngle);
                    if (absAngle <= halfAngleRad)
                    {
                        float u = (relAngle + halfAngleRad) * invTwoHalf * coneMaxIdx;
                        int cIdx = Math.Clamp((int)MathF.Round(u), 0, coneHits.Length - 1);
                        var cHit = coneHits[cIdx];

                        float envMax = cHit.Hit
                            ? MathF.Min(range, cHit.Distance + (cHit.NormalY > 0 ? 16f * northCatch + 4f : 4f))
                            : range;
                        float visMax = cHit.Hit
                            ? MathF.Min(range, cHit.Distance + (cHit.NormalY > 0 ? 20f * northCatch + 4f : 4f))
                            : range;

                        if (dist <= envMax || dist <= visMax)
                        {
                            float radial = dist <= range * 0.48f
                                ? 1f
                                : Math.Clamp(1f - (dist - range * 0.48f) / (range * 0.52f), 0f, 1f);
                            radial = radial * (2f - radial);

                            float angular = absAngle <= innerHalfAngleRad
                                ? 1f
                                : Math.Clamp(1f - (absAngle - innerHalfAngleRad) / angFadeSpan, 0f, 1f);

                            float raw = radial * angular;
                            if (dist <= envMax)
                            {
                                float cl = DitherBand(raw, sx, sy);
                                if (cl > finalLight) finalLight = cl;
                            }
                            if (dist <= visMax)
                            {
                                float cv = DitherBand(Math.Clamp(raw * 1.65f, 0f, 1f), sx, sy);
                                if (cv > finalVis) finalVis = cv;
                            }
                        }
                    }
                }

                if (finalLight > 0f)
                    beamLevels[rowOffset + sx] = (byte)Math.Clamp((int)MathF.Round(finalLight * 255f), 0, 255);
                if (finalVis > 0f)
                    visLevels[rowOffset + sx] = (byte)Math.Clamp((int)MathF.Round(finalVis * 255f), 0, 255);
            }
        }
    }

    /// <summary>
    /// Pre-filters solid prop boxes within <paramref name="range"/> and traces only the directional
    /// flashlight cone fan (used for rendering Hunted flashlight beams in Manhunt Hunter view).
    /// </summary>
    public static void TraceConeOnly(
        TileMap map,
        Func<int, int, bool> blocksTile,
        float ox,
        float oy,
        float aimAngle,
        Span<FlashlightRayHit> coneHits,
        List<WorldSolidBox> nearbyScratch,
        float range = Range,
        float halfAngleRad = HalfAngleRad)
    {
        nearbyScratch.Clear();
        float minX = ox - range;
        float maxX = ox + range;
        float minY = oy - range;
        float maxY = oy + range;
        var allBoxes = map.SolidBoxes;
        for (int i = 0; i < allBoxes.Count; i++)
        {
            var b = allBoxes[i];
            if (b.X + b.W >= minX && b.X <= maxX && b.Y + b.H >= minY && b.Y <= maxY)
                nearbyScratch.Add(b);
        }

        int nCone = coneHits.Length;
        float startAngle = aimAngle - halfAngleRad;
        float span = halfAngleRad * 2f;
        float denom = MathF.Max(1f, nCone - 1);
        for (int i = 0; i < nCone; i++)
        {
            float a = startAngle + span * (i / denom);
            coneHits[i] = CastRay(map, blocksTile, ox, oy, MathF.Cos(a), MathF.Sin(a), range, nearbyScratch);
        }
    }

    /// <summary>
    /// Max-blends a single raycasted flashlight cone onto <paramref name="beamLevels"/> with Bayer dithering.
    /// </summary>
    public static void AddConeLightMax(
        int width,
        int height,
        float camX,
        float camY,
        float originX,
        float originY,
        float aimAngle,
        ReadOnlySpan<FlashlightRayHit> coneHits,
        Span<byte> beamLevels,
        float intensityScale = 0.85f,
        float range = Range,
        float halfAngleRad = HalfAngleRad,
        float innerHalfAngleRad = InnerHalfAngleRad)
    {
        if (coneHits.Length < 2 || intensityScale <= 0f)
            return;

        float aimCos = MathF.Cos(aimAngle);
        float aimSin = MathF.Sin(aimAngle);
        float minCos = MathF.Cos(halfAngleRad);
        float minCosSq = minCos * minCos;
        float rangeSq = range * range;
        float invTwoHalf = 1f / (2f * halfAngleRad);
        float coneMaxIdx = coneHits.Length - 1;
        float angFadeSpan = MathF.Max(0.001f, halfAngleRad - innerHalfAngleRad);

        float maxReach = range + 2f;
        int minSx = Math.Clamp((int)MathF.Floor(originX - maxReach - camX), 0, width - 1);
        int maxSx = Math.Clamp((int)MathF.Ceiling(originX + maxReach - camX), 0, width - 1);
        int minSy = Math.Clamp((int)MathF.Floor(originY - maxReach - camY), 0, height - 1);
        int maxSy = Math.Clamp((int)MathF.Ceiling(originY + maxReach - camY), 0, height - 1);
        if (minSx > maxSx || minSy > maxSy)
            return;

        for (int sy = minSy; sy <= maxSy; sy++)
        {
            float wy = camY + sy + 0.5f;
            float dy = wy - originY;
            float dySq = dy * dy;
            int rowOffset = sy * width;

            for (int sx = minSx; sx <= maxSx; sx++)
            {
                float wx = camX + sx + 0.5f;
                float dx = wx - originX;
                float distSq = dx * dx + dySq;
                if (distSq > rangeSq)
                    continue;

                float dot = dx * aimCos + dy * aimSin;
                if (dot <= 0f || (dot * dot) < distSq * minCosSq)
                    continue;

                float dist = MathF.Sqrt(distSq);
                float angle = dist > 0.0001f ? MathF.Atan2(dy, dx) : aimAngle;
                float relAngle = WrapAngle(angle - aimAngle);
                float absAngle = MathF.Abs(relAngle);
                if (absAngle > halfAngleRad)
                    continue;

                float u = (relAngle + halfAngleRad) * invTwoHalf * coneMaxIdx;
                int cIdx = Math.Clamp((int)MathF.Round(u), 0, coneHits.Length - 1);
                var cHit = coneHits[cIdx];

                float dirY = dist > 0.0001f ? dy / dist : aimSin;
                float northCatch = MathF.Max(0f, -dirY);
                float envMax = cHit.Hit
                    ? MathF.Min(range, cHit.Distance + (cHit.NormalY > 0 ? 16f * northCatch + 4f : 4f))
                    : range;
                if (dist > envMax)
                    continue;

                float radial = dist <= range * 0.48f
                    ? 1f
                    : Math.Clamp(1f - (dist - range * 0.48f) / (range * 0.52f), 0f, 1f);
                radial = radial * (2f - radial);

                float angular = absAngle <= innerHalfAngleRad
                    ? 1f
                    : Math.Clamp(1f - (absAngle - innerHalfAngleRad) / angFadeSpan, 0f, 1f);

                float level = DitherBand(Math.Clamp(radial * angular * intensityScale, 0f, 1f), sx, sy);
                byte b = (byte)Math.Clamp((int)MathF.Round(level * 255f), 0, 255);
                int idx = rowOffset + sx;
                if (b > beamLevels[idx])
                    beamLevels[idx] = b;
            }
        }
    }

    /// <summary>
    /// Max-blends a Bayer-dithered circular light halo onto <paramref name="levels"/>.
    /// Used in Manhunt Hunter view for Piggy's self-light and predatory dark-sight halos on living Hunted.
    /// </summary>
    public static void AddSoftHaloMax(
        int width,
        int height,
        float camX,
        float camY,
        float centerX,
        float centerY,
        float radius,
        float peakIntensity,
        Span<byte> levels)
    {
        if (radius <= 0.5f || peakIntensity <= 0f)
            return;

        int minSx = Math.Clamp((int)MathF.Floor(centerX - radius - camX), 0, width - 1);
        int maxSx = Math.Clamp((int)MathF.Ceiling(centerX + radius - camX), 0, width - 1);
        int minSy = Math.Clamp((int)MathF.Floor(centerY - radius - camY), 0, height - 1);
        int maxSy = Math.Clamp((int)MathF.Ceiling(centerY + radius - camY), 0, height - 1);
        if (minSx > maxSx || minSy > maxSy)
            return;

        float radiusSq = radius * radius;
        float invRadius = 1f / radius;

        for (int sy = minSy; sy <= maxSy; sy++)
        {
            float dy = (camY + sy + 0.5f) - centerY;
            float dySq = dy * dy;
            int rowOffset = sy * width;

            for (int sx = minSx; sx <= maxSx; sx++)
            {
                float dx = (camX + sx + 0.5f) - centerX;
                float distSq = dx * dx + dySq;
                if (distSq > radiusSq)
                    continue;

                float t = 1f - MathF.Sqrt(distSq) * invRadius;
                float level = DitherBand(Math.Clamp(peakIntensity * t * (2f - t), 0f, 1f), sx, sy);
                byte b = (byte)Math.Clamp((int)MathF.Round(level * 255f), 0, 255);
                int idx = rowOffset + sx;
                if (b > levels[idx])
                    levels[idx] = b;
            }
        }
    }

    private static float DitherBand(float value, int x, int y)
    {
        if (value <= 0.001f)
            return 0f;
        if (value >= 0.999f)
            return 1f;

        float bandF = value * (BandCount - 1);
        int band = (int)MathF.Floor(bandF);
        float frac = bandF - band;
        float threshold = (Bayer4[y & 3, x & 3] + 0.5f) / 16f;
        if (frac > threshold && band < BandCount - 1)
            band++;
        return band / (float)(BandCount - 1);
    }
}
