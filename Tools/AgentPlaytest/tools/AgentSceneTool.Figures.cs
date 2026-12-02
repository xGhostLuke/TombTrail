#if UNITY_EDITOR
using System;
using System.Linq;

using UnityEditor;
using UnityEditor.SceneManagement;

using UnityEngine;

// Temporary tool of the agent. Lives outside the repository and is never committed.
// Run O-2026-11-28-a, S10: pictures of the 32 px figures (traveler, skeleton, bat) in OpenWorld, edit mode without fog.
// Opens the scene without saving it.
public static partial class AgentSceneTool {
    public static void SnapOpenWorldFigures() {
        EditorSceneManager.OpenScene(OpenWorldScenePath);
        var traveler = GameObject.Find("Traveler");
        var bat = GameObject.Find("Bat (36,20)");
        var skeleton = GameObject.Find("MapSpawns").GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("Skeleton")).gameObject;
        foreach (var go in new[] { traveler, bat, skeleton }) {
            var r = go.GetComponentInChildren<SpriteRenderer>();
            ToolCheck(go.name + ": ein Feld groß, Wurzel-Skalierung 1", r != null && Mathf.Abs(r.bounds.size.x - 1f) < 0.01f && Mathf.Abs(r.bounds.size.y - 1f) < 0.01f && go.transform.localScale == Vector3.one,
                r == null ? "kein Renderer" : "bounds " + r.bounds.size + " scale " + go.transform.localScale + " sprite " + r.sprite.name + " ppu " + r.sprite.pixelsPerUnit);
            ToolCheck(go.name + ": Sprite mittig auf dem Feld", r != null && Vector2.Distance(r.bounds.center, go.transform.position) < 0.01f, r == null ? "" : r.bounds.center + " vs " + go.transform.position);
        }
        Vector3 camera = Camera.main.transform.position;
        // Traveler and the bat of the meadow in one 1080p frame at the game's zoom 2, then closer at zoom 4.
        Vector3 between = (traveler.transform.position + bat.transform.position) / 2f;
        FigureSnap("figures_meadow.png", between, 1080f / 128f);
        FigureSnap("figures_traveler_bat_zoom4.png", between, 1080f / 256f);
        FigureSnap("figures_skeleton_zoom4.png", skeleton.transform.position, 1080f / 256f);
        Camera.main.transform.position = camera;
    }

    private static void FigureSnap(string file, Vector3 position, float ortho) {
        var dir = Environment.GetEnvironmentVariable("AGENT_SNAP_DIR");
        if (string.IsNullOrEmpty(dir)) return;
        var cam = Camera.main;
        float old = cam.orthographicSize;
        cam.transform.position = new Vector3(position.x, position.y, cam.transform.position.z);
        cam.orthographicSize = ortho;
        var rt = new RenderTexture(1920, 1080, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
        tex.Apply();
        System.IO.File.WriteAllBytes(dir + "/" + file, tex.EncodeToPNG());
        cam.targetTexture = null;
        RenderTexture.active = null;
        rt.Release();
        cam.orthographicSize = old;
        Debug.Log("[TOOL] Bild " + file + " bei " + position + " ortho " + ortho);
    }
}
#endif
