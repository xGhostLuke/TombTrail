#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;

using UnityEngine;
using UnityEngine.Rendering.Universal;

// Temporary test driver of the agent. Lives outside the repository and is never committed.
// Pixel Perfect Camera (STYLE.md section 9, decision 1): settings, integer zoom per screen height, framing snapshots.
public partial class AgentPlaytest {
    private void AddCameraSteps(Dictionary<string, Func<IEnumerator>> d) {
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("AGENT_SCENE"))) return; // Level1 only
        d["CAM Kamera 32 px"] = CamPixelPerfect;
    }

    private IEnumerator CamPixelPerfect() {
        var cam = Camera.main;
        var ppc = cam.GetComponent<PixelPerfectCamera>();
        Check("PixelPerfectCamera vorhanden", ppc != null);
        if (ppc == null) yield break;
        Check("PPU 32, Referenz 960x540", ppc.assetsPPU == 32 && ppc.refResolutionX == 960 && ppc.refResolutionY == 540,
            ppc.assetsPPU + " " + ppc.refResolutionX + "x" + ppc.refResolutionY);
        Check("Crop None, Pixel Snapping", ppc.cropFrame == PixelPerfectCamera.CropFrame.None && ppc.gridSnapping == PixelPerfectCamera.GridSnapping.PixelSnapping,
            ppc.cropFrame + " " + ppc.gridSnapping);
        Check("Kamera orthographisch", cam.orthographic);

        yield return Frames(300); // the camera flight has to end, otherwise the map is still off screen
        // Batchmode frames crawl and the flight never arrives; put the camera on the player for the pictures.
        cam.transform.position = new Vector3(P.transform.position.x, P.transform.position.y, cam.transform.position.z);
        yield return Frames(2);
        Debug.Log("[PLAYTEST] Kamera: screen " + Screen.width + "x" + Screen.height + " ortho " + cam.orthographicSize + " ppc " + ppc.orthographicSize + " position " + cam.transform.position);

        // The component sizes the view from the render target, so a render texture stands in for each screen.
        float o1080 = SnapSized("camera_1080p.png", 1920, 1080);
        Check("1080p: Zoom 2, Orthographic Size 8.4375 (30 x 16.9 Felder)", Mathf.Abs(o1080 - 8.4375f) < 0.001f, o1080.ToString("F4"));
        float o1440 = SnapSized("camera_1440p.png", 2560, 1440);
        Check("1440p: Zoom 2, Orthographic Size 11.25 (40 x 22.5 Felder)", Mathf.Abs(o1440 - 11.25f) < 0.001f, o1440.ToString("F4"));
        float o2160 = SnapSized("camera_2160p.png", 3840, 2160);
        Check("4K: Zoom 4, Orthographic Size 8.4375 (30 x 16.9 Felder)", Mathf.Abs(o2160 - 8.4375f) < 0.001f, o2160.ToString("F4"));

        // Mouse mapping stays intact: the player's tile centre maps to the screen and back onto the same tile.
        var tile = P.GetXY();
        var world = GC.TileToWorldCoordinate(tile.x, tile.y);
        var screen = cam.WorldToScreenPoint(world);
        var back = GC.WorldToTileCoordinate(cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, cam.nearClipPlane)));
        Check("Bildschirm zu Feld hin und zurück", back == tile, back + " vs " + tile);
    }

    /// <summary>Renders the main camera into a render texture of the given size and returns the orthographic size used.</summary>
    private float SnapSized(string file, int width, int height) {
        var cam = Camera.main;
        var canvas = GameObject.Find("Canvas").GetComponent<Canvas>();
        var mode = canvas.renderMode;
        var previous = canvas.worldCamera;
        int order = canvas.sortingOrder, layer = canvas.sortingLayerID;
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = 1f;
        canvas.sortingLayerID = SortingLayer.layers[SortingLayer.layers.Length - 1].id;
        canvas.sortingOrder = 1000;
        Canvas.ForceUpdateCanvases();
        var rt = new RenderTexture(width, height, 24);
        cam.targetTexture = rt;
        cam.Render();
        cam.Render();
        float ortho = cam.orthographicSize;
        RenderTexture.active = rt;
        var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        tex.Apply();
        var dir = Environment.GetEnvironmentVariable("AGENT_SNAP_DIR");
        if (!string.IsNullOrEmpty(dir)) System.IO.File.WriteAllBytes(dir + "/" + file, tex.EncodeToPNG());
        cam.targetTexture = null;
        RenderTexture.active = null;
        rt.Release();
        canvas.renderMode = mode;
        canvas.worldCamera = previous;
        canvas.sortingOrder = order;
        canvas.sortingLayerID = layer;
        Debug.Log("[PLAYTEST] Bild " + file + " (" + width + "x" + height + ") ortho " + ortho);
        return ortho;
    }
}
#endif
