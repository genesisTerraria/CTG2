using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Xna.Framework;
using Terraria.ModLoader;

namespace CTG2.Content.Leveling;

/// <summary>A rectangle in world tile coordinates (x, y = top-left tile).</summary>
public class ZoneRect
{
    [JsonPropertyName("x")] public int X { get; set; }
    [JsonPropertyName("y")] public int Y { get; set; }
    [JsonPropertyName("width")] public int Width { get; set; }
    [JsonPropertyName("height")] public int Height { get; set; }

    public bool IsValid => Width > 0 && Height > 0;
    public Rectangle Tiles => new(X, Y, Width, Height);
    public Rectangle Pixels => new(X * 16, Y * 16, Width * 16, Height * 16);
}

/// <summary>The beta gamemode's places on one map. Any may be missing; what is missing is simply left out.</summary>
public class MapZones
{
    [JsonPropertyName("courtyard-blue")] public ZoneRect CourtyardBlue { get; set; }
    [JsonPropertyName("courtyard-red")] public ZoneRect CourtyardRed { get; set; }
    [JsonPropertyName("mid-blue")] public ZoneRect MidBlue { get; set; }
    [JsonPropertyName("mid-red")] public ZoneRect MidRed { get; set; }
    [JsonPropertyName("mid-altar")] public ZoneRect MidAltar { get; set; }

    /// <summary>True when the mid altar stands on the ground (its sprite rests on it); false means it hangs in the air and bobs.</summary>
    [JsonPropertyName("altar-grounded")] public bool AltarGrounded { get; set; }
}

/// <summary>
/// Reads the zones of a map from its own file, Content/MapSaves/Zones/&lt;mapname&gt;-b.json (see _template.json there). Coordinates in the
/// file are relative to the map's top-left corner and are converted to world tiles here using the map-paste point.
/// </summary>
public static class BetaZones
{
    static readonly Dictionary<string, MapZones> s_Cache = new();

    public static MapZones For(string mapName)
    {
        if (string.IsNullOrEmpty(mapName)) return null;

        string key = mapName.ToLowerInvariant();
        if (!s_Cache.TryGetValue(key, out MapZones zones))
        {
            zones = Load(key);
            s_Cache[key] = zones;
        }

        return zones;
    }

    static MapZones Load(string key)
    {
        var mod = ModContent.GetInstance<CTG2>();
        string path = $"Content/MapSaves/Zones/{key}-b.json";   // zones belong to the beta's -b map
        if (!mod.FileExists(path)) return null;

        try
        {
            using Stream stream = mod.GetFileStream(path);
            using var reader = new StreamReader(stream);
            MapZones zones = JsonSerializer.Deserialize<MapZones>(reader.ReadToEnd());

            int originX = CTG2.config.MapPaste[0];
            int originY = CTG2.config.MapPaste[1];
            foreach (ZoneRect rect in new[] { zones.CourtyardBlue, zones.CourtyardRed, zones.MidBlue, zones.MidRed, zones.MidAltar })
            {
                if (rect == null) continue;
                rect.X += originX;
                rect.Y += originY;
            }

            return zones;
        }
        catch (Exception exception)
        {
            mod.Logger.Warn($"[Beta] Could not read zones for {key}: {exception.Message}");
            return null;
        }
    }
}
