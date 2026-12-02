#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using UnityEditor;
using UnityEditor.U2D.Sprites;

using UnityEngine;
using UnityEngine.Tilemaps;

// Temporary tool of the agent. Lives outside the repository and is never committed.
// Imports the PixelLab art of the open world (STYLE.md section 6): Wang sheets sliced into 16 sprites, single tiles,
// the 32 px villager; then points the existing Tile assets of the legend at the full tiles of the sets.
public static partial class AgentSceneTool {
    private const string TileSpriteFolder = "Assets/Sprites/Tiles";
    private const string VillagerSpritePath = "Assets/Sprites/Characters/Villager.png";

    // Wang sets: raw folder under Art/PixelLab, sheet file, target name, tile asset for the all-lower and all-upper tile.
    private static readonly string[][] WangSets = {
        new[] { "Art/PixelLab/GrassPathGreen", "GrassPathGreen.png", "GrassPath", "Path", "Grass" },
        new[] { "Art/PixelLab/WaterGrass", "WaterGrass.png", "WaterGrass", "Water", null },
        new[] { "Art/PixelLab/CaveRock", "CaveRock.png", "CaveRock", "CaveFloor", "Rock" },
    };

    // Single images: raw file, target name, tile asset.
    private static readonly string[][] SingleTiles = {
        new[] { "Art/PixelLab/HouseWall/HouseWall.png", "HouseWall", "HouseWall" },
        new[] { "Art/PixelLab/Tree/Tree.png", "Tree", "Tree" },
    };

    public static void ImportOpenWorldArt() {
        if (!AssetDatabase.IsValidFolder(TileSpriteFolder)) AssetDatabase.CreateFolder("Assets/Sprites", "Tiles");

        foreach (string[] set in WangSets) {
            string raw = set[0] + "/" + set[1];
            if (!File.Exists(raw)) {
                Debug.Log("[TOOL] skipped, missing: " + raw);
                continue;
            }
            string target = TileSpriteFolder + "/" + set[2] + ".png";
            File.Copy(raw, target, true);
            AssetDatabase.ImportAsset(target, ImportAssetOptions.ForceSynchronousImport);
            ConfigureTexture(target, SpriteImportMode.Multiple);
            Dictionary<string, Rect> rects = ReadTiles(set[0] + "/tiles.txt");
            SliceSheet(target, rects);
            var sprites = AssetDatabase.LoadAllAssetsAtPath(target).OfType<Sprite>().ToDictionary(s => s.name);
            ToolCheck(set[2] + ": 16 Sprites geschnitten", sprites.Count == 16, "sprites=" + sprites.Count);
            string lowerName = FullTileName(set[0] + "/tiles.txt", "lower"), upperName = FullTileName(set[0] + "/tiles.txt", "upper");
            if (set[3] != null) PointTileAt(set[3], sprites[lowerName]);
            if (set[4] != null) PointTileAt(set[4], sprites[upperName]);
            Debug.Log("[TOOL] " + set[2] + " imported, full lower " + lowerName + " -> " + set[3] + ", full upper " + upperName + " -> " + set[4]);
        }

        foreach (string[] single in SingleTiles) {
            if (!File.Exists(single[0])) {
                Debug.Log("[TOOL] skipped, missing: " + single[0]);
                continue;
            }
            string target = TileSpriteFolder + "/" + single[1] + ".png";
            File.Copy(single[0], target, true);
            AssetDatabase.ImportAsset(target, ImportAssetOptions.ForceSynchronousImport);
            ConfigureTexture(target, SpriteImportMode.Single);
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(target);
            if (sprite == null) throw new Exception("Sprite missing after import: " + target);
            PointTileAt(single[2], sprite);
            Debug.Log("[TOOL] " + single[1] + " imported -> " + single[2]);
        }

        // The 32 px villager replaces the 64 px one in place: same path, same GUID, the scenes keep their reference.
        string villagerRaw = "Art/PixelLab/Villager32/rotations_reduced/south.png";
        if (File.Exists(villagerRaw)) {
            File.Copy(villagerRaw, VillagerSpritePath, true);
            AssetDatabase.ImportAsset(VillagerSpritePath, ImportAssetOptions.ForceSynchronousImport);
            ConfigureTexture(VillagerSpritePath, SpriteImportMode.Single);
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(VillagerSpritePath);
            ToolCheck("Bewohner 32x32 bei PPU 32", sprite != null && sprite.rect.width == 32 && sprite.pixelsPerUnit == 32, sprite == null ? "null" : sprite.rect + " ppu " + sprite.pixelsPerUnit);
        } else {
            Debug.Log("[TOOL] skipped, missing: " + villagerRaw);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("[TOOL] Open world art imported");
    }

    // STYLE.md section 6: Sprite, PPU 32, point filter, no compression, no mip maps, full rect, centre pivot.
    private static void ConfigureTexture(string path, SpriteImportMode mode) {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) throw new Exception("No texture at " + path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = mode;
        importer.spritePixelsPerUnit = 32;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.maxTextureSize = 2048;
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        settings.spriteAlignment = (int)SpriteAlignment.Center;
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();
    }

    // tiles.txt from the agent's download: "name col row NW NE SW SE", one line per tile of the 4x4 sheet.
    private static Dictionary<string, Rect> ReadTiles(string file) {
        var rects = new Dictionary<string, Rect>();
        foreach (string line in File.ReadAllLines(file)) {
            if (line.StartsWith("#") || line.Trim().Length == 0) continue;
            string[] parts = line.Split(' ');
            int col = int.Parse(parts[1]), row = int.Parse(parts[2]);
            // Texture rects count from the bottom, the sheet's rows from the top.
            rects[parts[0]] = new Rect(col * 32, (3 - row) * 32, 32, 32);
        }
        if (rects.Count != 16) throw new Exception(file + " lists " + rects.Count + " tiles, expected 16");
        return rects;
    }

    private static string FullTileName(string file, string kind) {
        foreach (string line in File.ReadAllLines(file)) {
            if (line.StartsWith("#") || line.Trim().Length == 0) continue;
            string[] parts = line.Split(' ');
            if (parts.Skip(3).All(p => p == kind)) return parts[0];
        }
        throw new Exception(file + " has no tile with all corners " + kind);
    }

    // Slices a Multiple sprite sheet. Existing rects keep their sprite IDs, so a rerun leaves Tile assets intact.
    private static void SliceSheet(string path, Dictionary<string, Rect> rects) {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        var factory = new SpriteDataProviderFactories();
        factory.Init();
        ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
        provider.InitSpriteEditorDataProvider();
        var existing = provider.GetSpriteRects().ToDictionary(r => r.name);
        var result = new List<SpriteRect>();
        foreach (var pair in rects) {
            SpriteRect sr;
            if (!existing.TryGetValue(pair.Key, out sr)) {
                sr = new SpriteRect { name = pair.Key, spriteID = GUID.Generate() };
            }
            sr.rect = pair.Value;
            sr.alignment = SpriteAlignment.Center;
            sr.pivot = new Vector2(0.5f, 0.5f);
            result.Add(sr);
        }
        provider.SetSpriteRects(result.ToArray());
        var ids = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
        if (ids != null) ids.SetNameFileIdPairs(result.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
        provider.Apply();
        importer.SaveAndReimport();
    }

    private static void PointTileAt(string tileName, Sprite sprite) {
        string path = TileAssetFolder + "/" + tileName + ".asset";
        var tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
        if (tile == null) throw new Exception("Tile asset missing: " + path);
        tile.sprite = sprite;
        EditorUtility.SetDirty(tile);
    }
}
#endif
