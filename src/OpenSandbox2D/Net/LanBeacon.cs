using System.Globalization;
using System.Text;

namespace OpenSandbox2D.Net;

/// <summary>What a host shouts on the LAN once a second. Plain text so it is easy to sniff while debugging. Pure.</summary>
public readonly record struct LanBeacon(int Version, int GamePort, int Players, int MaxPlayers, int Day, float Hour, bool PoliceEnabled = true)
{
    private const string Magic = "KAFKA-LAN";

    public byte[] Encode() => Encoding.ASCII.GetBytes(string.Join('|',
        Magic,
        Version.ToString(CultureInfo.InvariantCulture),
        GamePort.ToString(CultureInfo.InvariantCulture),
        Players.ToString(CultureInfo.InvariantCulture),
        MaxPlayers.ToString(CultureInfo.InvariantCulture),
        Day.ToString(CultureInfo.InvariantCulture),
        Hour.ToString("0.00", CultureInfo.InvariantCulture),
        PoliceEnabled ? "1" : "0"));

    /// <summary>False for anything that is not one of our beacons (other games share broadcast ports too).</summary>
    public static bool TryParse(ReadOnlySpan<byte> data, out LanBeacon beacon)
    {
        beacon = default;
        if (data.Length > 128)
            return false;
        var parts = Encoding.ASCII.GetString(data).Split('|');
        if (parts.Length != 8 || parts[0] != Magic)
            return false;
        var inv = CultureInfo.InvariantCulture;
        if (!int.TryParse(parts[1], NumberStyles.Integer, inv, out var version) ||
            !int.TryParse(parts[2], NumberStyles.Integer, inv, out var port) ||
            !int.TryParse(parts[3], NumberStyles.Integer, inv, out var players) ||
            !int.TryParse(parts[4], NumberStyles.Integer, inv, out var max) ||
            !int.TryParse(parts[5], NumberStyles.Integer, inv, out var day) ||
            !float.TryParse(parts[6], NumberStyles.Float, inv, out var hour) ||
            parts[7] is not ("0" or "1"))
            return false;
        if (port is <= 0 or > 65535)
            return false;
        beacon = new LanBeacon(version, port, players, max, day, hour, parts[7] == "1");
        return true;
    }
}
