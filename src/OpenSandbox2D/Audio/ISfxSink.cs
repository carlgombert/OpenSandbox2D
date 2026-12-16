namespace OpenSandbox2D.Audio;

/// <summary>Fire-and-forget sound playback. Simulation never depends on it; may be absent (harness, no device).</summary>
public interface ISfxSink
{
    /// <param name="volume">0..1 before master volume.</param>
    /// <param name="pan">-1 left .. 1 right.</param>
    /// <param name="pitch">Octaves, -1..1. A little random variation is added on top.</param>
    void Play(string id, float volume = 1f, float pan = 0f, float pitch = 0f);
}
