using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Terraria;
using Terraria.GameContent.Achievements;
using Terraria.ModLoader;
using Terraria.ID;
using Terraria.Localization;
using CTG2.Content.Functionality;

namespace CTG2.Content.ServerSide;

public enum MapTypes
{
    Kraken,
    Cranes,
    Stalactite,
    Triangles,
    Keep,
    Classic,
    Goblin,
    SteppingStones,
    Runes,
    Shapes,
    Drippler,
    Crown,
    Caliburn,
    Crypt,
    Cheese,
    Rings,
    Pipes,
    Croc,
    Ankh,
    Temple,
    TalDarim,
}

public class MapData
{
    public int? TileType { get; set; }
    public int? WallType  { get; set; }
    public int? TileColor  { get; set; }
    public int? WallColor  { get; set; }
    public short? TileFrameX { get; set; }
    public short? TileFrameY { get; set; }
    public bool HalfBlock {get; set;}
    public SlopeType Slope      {get; set;}
    public byte LiquidAmount {get; set;}
    public int LiquidType  {get; set;}
    public bool RedWire { get; set; }
    public bool BlueWire { get; set; }
    public bool GreenWire { get; set; }
    public bool YellowWire { get; set; }
    public bool HasActuator { get; set; }
    public bool IsActuated { get; set; }
    public bool MonsterEnergy { get; set; }
}
public class GameMap
{   
    public int PasteX { get; set; }
    public int PasteY { get; set; }

    public GameMap(int pasteX, int pasteY)
    {
        PasteX = pasteX;
        PasteY = pasteY;
    }
    

    public static Dictionary<MapTypes, List<List<MapData>>> PreloadedMaps = new();

    public static void PreloadAllMaps()
    {
        foreach (MapTypes mapType in Enum.GetValues(typeof(MapTypes)))
        {
            string fileName = mapType.ToString().ToLower();
            var mod = ModContent.GetInstance<CTG2>();
            using (var stream = mod.GetFileStream($"Content/MapSaves/{fileName}.json"))
            using (var fileReader = new StreamReader(stream))
            {
                var jsonData = fileReader.ReadToEnd();
                try
                {
                    var mapData = JsonSerializer.Deserialize<List<List<MapData>>>(jsonData);
                    PreloadedMaps[mapType] = mapData;
                }
                catch
                {
                    Main.NewText($"Failed to preload map {fileName}.", Microsoft.Xna.Framework.Color.Red);
                }
            }
        }
    }

    public List<List<MapData>> GetMap(MapTypes map)
    {
        if (PreloadedMaps.TryGetValue(map, out var cached))
        {
            return cached;
        }
            
        string fileName = map.ToString().ToLower();
        var mod = ModContent.GetInstance<CTG2>();

        using (var stream = mod.GetFileStream($"Content/MapSaves/{fileName}.json"))
        using (var fileReader = new StreamReader(stream))
        {
            var jsonData = fileReader.ReadToEnd();
            try
            {
                var mapData = JsonSerializer.Deserialize<List<List<MapData>>>(jsonData);
                return mapData;
            }
            catch
            {
                Main.NewText("Failed to load or parse map file.", Microsoft.Xna.Framework.Color.Red);
                return null;
            }
        }
    }

    public void LoadMap(MapTypes mapPick)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return; 

        var mapData = GetMap(mapPick);
        int startX = PasteX;
        int startY = PasteY;
        int mapWidth = mapData[0].Count;
        int mapHeight = mapData.Count;
        int monsterEnergyTileType = ModContent.TileType<TealCurrentTile>();

        WorldGen.noTileActions = true;
        WorldGen.gen = true;

        // PASS 1: TILES AND WALLS
        for (int y = 0; y < mapHeight; y++)
        {
            for (int x = 0; x < mapWidth; x++)
            {
                int wx = x + startX;
                int wy = y + startY;

                if (!WorldGen.InWorld(wx, wy))
                    continue;

                Tile tile = Main.tile[wx, wy];
                var mapTile = mapData[y][x];

                // Completely wipe existing state
                tile.ClearEverything();

                tile.WallType = (ushort) (mapTile.WallType ?? 0);
                tile.TileColor = (byte) (mapTile.TileColor ?? 0);
                tile.WallColor = (byte) (mapTile.WallColor ?? 0);

                tile.RedWire = mapTile.RedWire;
                tile.BlueWire = mapTile.BlueWire;
                tile.GreenWire = mapTile.GreenWire;
                tile.YellowWire = mapTile.YellowWire;
                tile.HasActuator = mapTile.HasActuator;
                tile.IsActuated = mapTile.IsActuated;

                if (mapTile.TileType.HasValue || mapTile.MonsterEnergy)
                {
                    tile.HasTile = true;
                    tile.TileType = (ushort) (mapTile.MonsterEnergy ? monsterEnergyTileType : mapTile.TileType ?? 0);
                    tile.IsHalfBlock = mapTile.HalfBlock;
                    tile.Slope = mapTile.Slope;

                    if (mapTile.TileFrameX.HasValue && mapTile.TileFrameY.HasValue && Main.tileFrameImportant[tile.TileType])
                    {
                        tile.TileFrameX = mapTile.TileFrameX.Value;
                        tile.TileFrameY = mapTile.TileFrameY.Value;
                    }
                }
            }
        }

        // PASS 2: LIQUIDS
        for (int y = 0; y < mapHeight; y++)
        {
            for (int x = 0; x < mapWidth; x++)
            {
                int wx = x + startX;
                int wy = y + startY;

                if (!WorldGen.InWorld(wx, wy))
                    continue;

                Tile tile = Main.tile[wx, wy];
                var mapTile = mapData[y][x];

                tile.LiquidType = mapTile.LiquidType;
                tile.LiquidAmount = mapTile.LiquidAmount;
            }
        }

        // PASS 3: EXPLICIT FRAMING
        // We do this before syncing so the server knows exactly what the tiles look like
        WorldGen.RangeFrame(startX - 1, startY - 1, startX + mapWidth, startY + mapHeight);

        // PASS 3B: RESTORE SAVED FRAMES
        // RangeFrame fixes block joins, but frame-important objects like pumps need their saved frame coordinates.
        for (int y = 0; y < mapHeight; y++)
        {
            for (int x = 0; x < mapWidth; x++)
            {
                int wx = x + startX;
                int wy = y + startY;

                if (!WorldGen.InWorld(wx, wy))
                    continue;

                var mapTile = mapData[y][x];

                if (!mapTile.TileFrameX.HasValue || !mapTile.TileFrameY.HasValue)
                    continue;

                Tile tile = Main.tile[wx, wy];

                if (!tile.HasTile)
                    continue;

                if (!Main.tileFrameImportant[tile.TileType])
                    continue;

                tile.TileFrameX = mapTile.TileFrameX.Value;
                tile.TileFrameY = mapTile.TileFrameY.Value;
            }
        }

        // PASS 4: Network Force-Sync
        if (Main.netMode == NetmodeID.Server)
        {
            // Calculate the 200x150 sections affected by this map load
            int sectionX1 = startX / 200;
            // The last tile is startX + mapWidth - 1: without the - 1 a map ending exactly on a section line reached one section too far.
            int sectionX2 = Math.Min((startX + mapWidth - 1) / 200, Main.maxSectionsX - 1);
            int sectionY1 = startY / 150;
            int sectionY2 = Math.Min((startY + mapHeight - 1) / 150, Main.maxSectionsY - 1);

        for (int sx = sectionX1; sx <= sectionX2; sx++)
        {
            for (int sy = sectionY1; sy <= sectionY2; sy++)
            {
                for (int i = 0; i < 255; i++)
                {
                    if (Netplay.Clients[i].IsActive)
                        Netplay.Clients[i].TileSections[sx, sy] = false;
                }

                // Existing sync to real clients
                NetMessage.SendSection(-1, sx, sy);

                // Extra direct sync to Reese recorder
                TrySendSectionToReeseRecorder(sx, sy);
            }
}
        }

        WorldGen.noTileActions = false;
        WorldGen.gen = false;
    }

private const int ReeseRecordClientIndex = 254;

private static void TrySendSectionToReeseRecorder(int sx, int sy)
{
    if (Main.netMode != NetmodeID.Server)
        return;

    if (sx < 0 || sx >= Main.maxSectionsX || sy < 0 || sy >= Main.maxSectionsY)
        return;

    if (Netplay.Clients == null || ReeseRecordClientIndex >= Netplay.Clients.Length)
        return;

    var recordClient = Netplay.Clients[ReeseRecordClientIndex];

    if (recordClient == null || !recordClient.IsActive)
        return;

    // Force this section to be considered unsent for the recorder.
    recordClient.TileSections[sx, sy] = false;

    // Send directly to the fake recording client, not as a broadcast.
    NetMessage.SendSection(ReeseRecordClientIndex, sx, sy);
}
}