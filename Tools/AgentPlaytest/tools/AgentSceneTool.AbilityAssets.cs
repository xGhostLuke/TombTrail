#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;

using UnityEditor;

using UnityEngine;

// Temporary tool of the agent. Lives outside the repository and is never committed.
// Plan "TombTrail Faehigkeiten", step 5 (content and texts): eight AbilityDefinition assets, SkillTree.asset, placeholder icons.
public static partial class AgentSceneTool {
    private const string AbilityFolder = "Assets/Abilities";
    private const string AbilityIconFolder = "Assets/Sprites/Abilities";
    private const string SkillTreePath = AbilityFolder + "/SkillTree.asset";

    private class AbilitySpec {
        public string file, id, name, text, letter;
        public int branch; // 0 = Office Drill, 1 = Ash and Lint
        public AbilityKind kind;
        public AbilityTarget target = AbilityTarget.Self;
        public int cooldown;
        public bool onlyInCombat;
        public AbilityEffectKind effect;
        public int amount;
        public string effectTarget; // file of the ability a CooldownDelta changes
        public bool hasSecond;          // a second effect (Hilt Strike: Damage 5 and Stun 2)
        public AbilityEffectKind effect2;
        public int amount2;
        public string[] requires = new string[0];
        public int row, column;
    }

    // The values of the plan (texts approved by Luke, word for word).
    private static readonly AbilitySpec[] AbilitySpecs = {
        new AbilitySpec { file = "Brace", id = "brace", name = "Brace", letter = "B", branch = 0, kind = AbilityKind.Active, target = AbilityTarget.Self, cooldown = 5,
            text = "Raise the guard before they reach you. The next blow finds only steel.",
            effect = AbilityEffectKind.GuardNextHit, amount = 0, row = 0, column = 1 },
        new AbilitySpec { file = "HiltStrike", id = "hilt_strike", name = "Hilt Strike", letter = "H", branch = 0, kind = AbilityKind.Active, target = AbilityTarget.AdjacentEnemy, cooldown = 6,
            text = "Hilt to the skull. Even the dead need a moment to recount.",
            effect = AbilityEffectKind.Damage, amount = 5, hasSecond = true, effect2 = AbilityEffectKind.Stun, amount2 = 2, requires = new[] { "Brace" }, row = 1, column = 0 },
        new AbilitySpec { file = "DrilledGuard", id = "drilled_guard", name = "Drilled Guard", letter = "D", branch = 0, kind = AbilityKind.Passive,
            text = "The Office drilled you in a muddy yard. Your guard comes back faster.",
            effect = AbilityEffectKind.CooldownDelta, amount = -2, effectTarget = "Brace", requires = new[] { "Brace" }, row = 1, column = 2 },
        new AbilitySpec { file = "PromptCollection", id = "prompt_collection", name = "Prompt Collection", letter = "P", branch = 0, kind = AbilityKind.Passive,
            text = "A blow that misses you is a debt. Collect it at once.",
            effect = AbilityEffectKind.RiposteOnGuard, amount = 0, requires = new[] { "HiltStrike", "DrilledGuard" }, row = 2, column = 1 },
        new AbilitySpec { file = "FieldDressing", id = "field_dressing", name = "Field Dressing", letter = "F", branch = 1, kind = AbilityKind.Active, target = AbilityTarget.Self, cooldown = 30, onlyInCombat = true,
            text = "Lint, spirit and a hard knot. The bleeding stops. The debt does not.",
            effect = AbilityEffectKind.Heal, amount = 20, row = 0, column = 4 },
        new AbilitySpec { file = "BitterMeasure", id = "bitter_measure", name = "Bitter Measure", letter = "M", branch = 1, kind = AbilityKind.Passive,
            text = "Half in the wound, half down the throat. Nothing goes to waste.",
            effect = AbilityEffectKind.PotionBonus, amount = 10, requires = new[] { "FieldDressing" }, row = 1, column = 3 },
        new AbilitySpec { file = "SteadyHands", id = "steady_hands", name = "Steady Hands", letter = "S", branch = 1, kind = AbilityKind.Passive,
            text = "Your knots get quicker. Wenna would still charge you for the lint.",
            effect = AbilityEffectKind.CooldownDelta, amount = -10, effectTarget = "FieldDressing", requires = new[] { "FieldDressing" }, row = 1, column = 5 },
        new AbilitySpec { file = "NotYetWrittenOff", id = "not_yet_written_off", name = "Not Yet Written Off", letter = "N", branch = 1, kind = AbilityKind.Passive, cooldown = 100,
            text = "The Office has not written you off. Not yet, not today.",
            effect = AbilityEffectKind.CheatDeath, amount = 1, requires = new[] { "BitterMeasure", "SteadyHands" }, row = 2, column = 4 },
    };

    private static readonly string[] BranchNames = { "Office Drill", "Ash and Lint" };

    /// <summary>
    /// Builds the eight ability assets, Assets/Abilities/SkillTree.asset and the placeholder icons
    /// (Assets/Sprites/Abilities/&lt;File&gt;.png, 32x32). Repeatable: existing assets and icons are updated in place, GUIDs stay.
    /// Since 2026-12-02 the PNGs in Assets/Sprites/Abilities are the PixelLab icons (palette-reduced, Art/PixelLab/Icon_*): an existing PNG is always kept,
    /// the letter placeholder is only the fallback if a file is missing. AGENT_ICONS_FORCE=1 redraws all placeholders over the real icons: do not use it.
    /// Touches no scene.
    /// </summary>
    public static void BuildAbilityAssets() {
        EnsureFolder("Assets", "Abilities");
        EnsureFolder("Assets/Sprites", "Abilities");

        bool force = Environment.GetEnvironmentVariable("AGENT_ICONS_FORCE") == "1";
        foreach (var spec in AbilitySpecs) {
            string png = AbilityIconFolder + "/" + spec.file + ".png";
            if (force || !File.Exists(png)) {
                File.WriteAllBytes(png, DrawAbilityIcon(spec).EncodeToPNG());
                AssetDatabase.ImportAsset(png, ImportAssetOptions.ForceSynchronousImport);
            }
            ConfigureAbilityIcon(png);
        }

        // Pass 1: every asset exists (CooldownDelta and requirements point at each other).
        var assets = new Dictionary<string, AbilityDefinition>();
        foreach (var spec in AbilitySpecs) {
            string path = AbilityFolder + "/" + spec.file + ".asset";
            var asset = AssetDatabase.LoadAssetAtPath<AbilityDefinition>(path);
            if (asset == null) {
                asset = ScriptableObject.CreateInstance<AbilityDefinition>();
                AssetDatabase.CreateAsset(asset, path);
            }
            assets[spec.file] = asset;
        }

        // Pass 2: values.
        foreach (var spec in AbilitySpecs) {
            var asset = assets[spec.file];
            var so = new SerializedObject(asset);
            so.FindProperty("id").stringValue = spec.id;
            so.FindProperty("displayName").stringValue = spec.name;
            so.FindProperty("description").stringValue = spec.text;
            so.FindProperty("icon").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(AbilityIconFolder + "/" + spec.file + ".png");
            so.FindProperty("kind").enumValueIndex = (int)spec.kind;
            so.FindProperty("target").enumValueIndex = (int)spec.target;
            so.FindProperty("cooldownTurns").intValue = spec.cooldown;
            so.FindProperty("cooldownOnlyInCombat").boolValue = spec.onlyInCombat;
            var effects = so.FindProperty("effects");
            effects.arraySize = spec.hasSecond ? 2 : 1;
            var e = effects.GetArrayElementAtIndex(0);
            e.FindPropertyRelative("kind").enumValueIndex = (int)spec.effect;
            e.FindPropertyRelative("amount").intValue = spec.amount;
            e.FindPropertyRelative("targetAbility").objectReferenceValue = spec.effectTarget == null ? null : assets[spec.effectTarget];
            if (spec.hasSecond) {
                var e2 = effects.GetArrayElementAtIndex(1);
                e2.FindPropertyRelative("kind").enumValueIndex = (int)spec.effect2;
                e2.FindPropertyRelative("amount").intValue = spec.amount2;
                e2.FindPropertyRelative("targetAbility").objectReferenceValue = null;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
        }

        // The tree.
        var tree = AssetDatabase.LoadAssetAtPath<SkillTreeDefinition>(SkillTreePath);
        if (tree == null) {
            tree = ScriptableObject.CreateInstance<SkillTreeDefinition>();
            AssetDatabase.CreateAsset(tree, SkillTreePath);
        }
        var treeSo = new SerializedObject(tree);
        var branches = treeSo.FindProperty("branches");
        branches.arraySize = BranchNames.Length;
        for (int b = 0; b < BranchNames.Length; b++) {
            var branch = branches.GetArrayElementAtIndex(b);
            branch.FindPropertyRelative("name").stringValue = BranchNames[b];
            var nodes = branch.FindPropertyRelative("nodes");
            var mine = new List<AbilitySpec>();
            foreach (var spec in AbilitySpecs) if (spec.branch == b) mine.Add(spec);
            nodes.arraySize = mine.Count;
            for (int n = 0; n < mine.Count; n++) {
                var node = nodes.GetArrayElementAtIndex(n);
                node.FindPropertyRelative("ability").objectReferenceValue = assets[mine[n].file];
                node.FindPropertyRelative("row").intValue = mine[n].row;
                node.FindPropertyRelative("column").intValue = mine[n].column;
                var requires = node.FindPropertyRelative("requires");
                requires.arraySize = mine[n].requires.Length;
                for (int r = 0; r < mine[n].requires.Length; r++) requires.GetArrayElementAtIndex(r).objectReferenceValue = assets[mine[n].requires[r]];
            }
        }
        var start = treeSo.FindProperty("startAbilities");
        start.arraySize = 1;
        start.GetArrayElementAtIndex(0).objectReferenceValue = assets["Brace"];
        treeSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(tree);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        var problems = new List<string>();
        bool valid = tree.Validate(problems);
        ToolCheck("SkillTree.Validate ohne Befund", valid, string.Join(" | ", problems));
        ToolCheck("Acht Knoten, zwei Zweige, Start = Brace", new List<SkillNode>(tree.AllNodes()).Count == 8 && tree.branches.Count == 2
            && tree.startAbilities.Count == 1 && tree.startAbilities[0] == assets["Brace"]);
        foreach (var spec in AbilitySpecs) {
            var a = assets[spec.file];
            ToolCheck("Icon " + spec.file + " 32x32 bei PPU 32", a.icon != null && a.icon.rect.width == 32 && a.icon.rect.height == 32 && a.icon.pixelsPerUnit == 32, a.icon == null ? "null" : a.icon.rect.ToString());
        }
        Debug.Log("[TOOL] Ability assets built");
    }

    private static void EnsureFolder(string parent, string name) {
        if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
    }

    // STYLE.md section 6: Sprite, PPU 32, point filter, no compression, no mip maps, full rect, centre pivot (16, 16).
    private static void ConfigureAbilityIcon(string path) {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) throw new Exception("No texture at " + path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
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

    // 5x7 letters, drawn at 2x. Rows from the top.
    private static readonly Dictionary<string, string[]> IconLetters = new Dictionary<string, string[]> {
        { "B", new[] { "####.", "#...#", "#...#", "####.", "#...#", "#...#", "####." } },
        { "H", new[] { "#...#", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" } },
        { "D", new[] { "####.", "#...#", "#...#", "#...#", "#...#", "#...#", "####." } },
        { "P", new[] { "####.", "#...#", "#...#", "####.", "#....", "#....", "#...." } },
        { "F", new[] { "#####", "#....", "#....", "####.", "#....", "#....", "#...." } },
        { "M", new[] { "#...#", "##.##", "#.#.#", "#...#", "#...#", "#...#", "#...#" } },
        { "S", new[] { ".####", "#....", "#....", ".###.", "....#", "....#", "####." } },
        { "N", new[] { "#...#", "##..#", "##..#", "#.#.#", "#..##", "#..##", "#...#" } },
    };

    // STYLE.md section 7: 32 px, flat surface in palette colours with a simple pattern (stripes), a letter on top.
    // Office Drill = cool steel blue, Ash and Lint = warm brick brown, so the branches differ by more than the letter.
    private static Texture2D DrawAbilityIcon(AbilitySpec spec) {
        Color32 fill, stripe, edge, outline;
        if (spec.branch == 0) {
            fill = Hex(0x38607c); stripe = Hex(0x414859); edge = Hex(0xb6cbcf); outline = Hex(0x2a2a3a);
        } else {
            fill = Hex(0x8f4029); stripe = Hex(0x62232f); edge = Hex(0xd3bfa9); outline = Hex(0x38262d);
        }
        Color32 letter = Hex(0xfdf7ed);
        var tex = new Texture2D(32, 32, TextureFormat.RGBA32, false);
        var px = new Color32[32 * 32];
        for (int y = 0; y < 32; y++) { // y counts from the top here
            for (int x = 0; x < 32; x++) {
                Color32 c;
                if (x == 0 || y == 0 || x == 31 || y == 31) c = outline;
                else if (x == 1 || y == 1 || x == 30 || y == 30) c = edge;
                else c = ((x + y) / 4) % 2 == 0 ? fill : stripe;
                px[(31 - y) * 32 + x] = c;
            }
        }
        string[] glyph = IconLetters[spec.letter];
        for (int gy = 0; gy < 7; gy++) {
            for (int gx = 0; gx < 5; gx++) {
                if (glyph[gy][gx] != '#') continue;
                for (int dy = 0; dy < 2; dy++) {
                    for (int dx = 0; dx < 2; dx++) {
                        int x = 11 + gx * 2 + dx, y = 9 + gy * 2 + dy;
                        px[(31 - (y + 1)) * 32 + x + 1] = outline; // shadow, one pixel down and right
                    }
                }
            }
        }
        for (int gy = 0; gy < 7; gy++) {
            for (int gx = 0; gx < 5; gx++) {
                if (glyph[gy][gx] != '#') continue;
                for (int dy = 0; dy < 2; dy++) {
                    for (int dx = 0; dx < 2; dx++) {
                        int x = 11 + gx * 2 + dx, y = 9 + gy * 2 + dy;
                        px[(31 - y) * 32 + x] = letter;
                    }
                }
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }

    private static Color32 Hex(int rgb) {
        return new Color32((byte)((rgb >> 16) & 255), (byte)((rgb >> 8) & 255), (byte)(rgb & 255), 255);
    }
}
#endif
