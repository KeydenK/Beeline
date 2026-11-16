using System.Numerics;
using Lumina.Excel.Sheets;

namespace Beeline;

/// <summary>A walking exit from one zone to the next (the green exit arrows on the map), with its spot on the map.</summary>
internal sealed record ZoneExit(uint FromTerritory, Vector2 Pos, uint ToTerritory, string ToName);

/// <summary>
/// How zones connect on foot, from the map's own exit markers (read once). Only plain walking exits and city passages
/// are used; ferries, airships and other transports (their own icons) need an NPC and aren't.
/// </summary>
internal sealed class ZoneLinks
{
    // Map marker icons of exits you simply walk through: zone exits (60441) and passages between parts of a city
    // (60446, 60447, e.g. Limsa's Lower and Upper Decks).
    private static readonly HashSet<ushort> WalkingExits = [60441, 60446, 60447];

    private readonly Dictionary<uint, List<ZoneExit>> _from = new();

    public ZoneLinks()
    {
        var maps = Plugin.Data.GetExcelSheet<Map>();
        var markers = Plugin.Data.GetSubrowExcelSheet<MapMarker>();
        foreach (var map in maps)
        {
            var territory = map.TerritoryType.RowId;
            if (territory == 0 || map.SizeFactor == 0 || !markers.TryGetRow(map.MapMarkerRange, out var rows))
                continue;
            foreach (var mk in rows)
            {
                if (mk.DataType != 1 || !WalkingExits.Contains(mk.Icon) || !maps.TryGetRow(mk.DataKey.RowId, out var to))
                    continue;
                var toTerritory = to.TerritoryType.RowId;
                if (toTerritory == 0 || toTerritory == territory)
                    continue; // another floor/part of the same zone: not a zone change
                var pos = new Vector2(Places.PixelToWorld(mk.X, map.SizeFactor, map.OffsetX), Places.PixelToWorld(mk.Y, map.SizeFactor, map.OffsetY));
                if (!_from.TryGetValue(territory, out var list))
                    _from[territory] = list = [];
                if (list.Any(e => e.ToTerritory == toTerritory && Vector2.Distance(e.Pos, pos) < 5f))
                    continue; // the same exit listed on two maps of the zone
                list.Add(new ZoneExit(territory, pos, toTerritory, to.PlaceName.ValueNullable?.Name.ExtractText() ?? $"#{toTerritory}"));
            }
        }
    }

    public IReadOnlyList<ZoneExit> From(uint territory) => _from.TryGetValue(territory, out var l) ? l : [];

    /// <summary>Zones from which <paramref name="target"/> can be reached through at most <paramref name="hops"/> exits.</summary>
    public HashSet<uint> Reaching(uint target, int hops)
    {
        var set = new HashSet<uint> { target };
        for (var i = 0; i < hops; i++)
            foreach (var (t, exits) in _from)
                if (!set.Contains(t) && exits.Any(e => set.Contains(e.ToTerritory)))
                    set.Add(t);
        return set;
    }
}
