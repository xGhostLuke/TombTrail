#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Temporary test driver of the agent. Lives outside the repository and is never committed.
// S11 (2026-11-28): the UI as the player sees it, in the real Screen Space Overlay mode (Snap switches
// the canvas to Screen Space Camera, so its pictures say nothing about the overlay). OW9 on OpenWorld,
// U0 on Level1. With AGENT_SNAP_DIR also ui_<scene>.png and ui_<scene>_zoom179.png: the middle part a
// Game view at Scale 1.79x shows (Luke's saved Game view, UserSettings/Layouts/default-6000.dwlt).
public partial class AgentPlaytest {
    private const float GameViewZoom = 1.7850934f;

    private void AddUiSteps(Dictionary<string, Func<IEnumerator>> d) {
        if (OnOpenWorld) d["OW9 UI im Overlay"] = () => UiOverlay("OpenWorld", true);
        else if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("AGENT_SCENE"))) d["U0 UI im Overlay"] = () => UiOverlay("Level1", false);
    }

    private static Rect ScreenRect(RectTransform rt) {
        var c = new Vector3[4];
        rt.GetWorldCorners(c); // Screen Space Overlay: world corners are screen pixels
        return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
    }

    private static Rect ZoomedView(float zoom) {
        float w = Screen.width / zoom, h = Screen.height / zoom;
        return new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h);
    }

    private static bool Inside(Rect inner, Rect outer) {
        return inner.xMin >= outer.xMin - 0.5f && inner.yMin >= outer.yMin - 0.5f && inner.xMax <= outer.xMax + 0.5f && inner.yMax <= outer.yMax + 0.5f;
    }

    // Drawn means: active, enabled, visible colour, no CanvasGroup at 0, a size, and fully on screen.
    private void CheckDrawn(string label, Graphic g) {
        if (g == null) {
            Check(label + " vorhanden", false, "nicht gefunden");
            return;
        }
        var r = ScreenRect(g.rectTransform);
        var screen = new Rect(0, 0, Screen.width, Screen.height);
        float alpha = g.canvasRenderer.GetInheritedAlpha() * g.color.a;
        bool drawn = g.isActiveAndEnabled && alpha > 0.01f && r.width >= 1f && r.height >= 1f && Inside(r, screen);
        Check(label + " im Overlay sichtbar", drawn,
            "aktiv=" + g.isActiveAndEnabled + " alpha=" + alpha.ToString("0.00") + " rect=" + r + " screen=" + Screen.width + "x" + Screen.height);
        Debug.Log("[PLAYTEST] INFO " + label + " bei Game-View-Zoom " + GameViewZoom.ToString("0.00") + "x im Bild: " + Inside(r, ZoomedView(GameViewZoom))
            + " (sichtbarer Ausschnitt " + ZoomedView(GameViewZoom) + ")");
    }

    private IEnumerator UiOverlay(string scene, bool talk) {
        yield return Frames(5);
        var canvas = GameObject.Find("Canvas").GetComponent<Canvas>();
        Check("Canvas aktiv, Screen Space Overlay, Display 1", canvas.isActiveAndEnabled && canvas.renderMode == RenderMode.ScreenSpaceOverlay && canvas.targetDisplay == 0,
            canvas.renderMode + " display " + canvas.targetDisplay);
        Check("Canvas skaliert (scaleFactor > 0)", canvas.scaleFactor > 0f && canvas.transform.lossyScale.x > 0f, "scaleFactor " + canvas.scaleFactor + " scale " + canvas.transform.lossyScale);

        var hearts = canvas.GetComponentsInChildren<HeartScript>(true).Select(h => h.GetComponent<Image>()).ToArray();
        Check("Herzen unter dem Canvas", hearts.Length > 0, "Herzen " + hearts.Length);
        if (hearts.Length > 0) CheckDrawn("Erstes Herz (oben links)", hearts.OrderBy(h => ScreenRect(h.rectTransform).xMin).First());
        var box = canvas.GetComponentsInChildren<Image>(true).FirstOrDefault(i => i.name == "WeoponBox");
        CheckDrawn("Item-Feld WeoponBox (unten links)", box);
        var xpBar = canvas.GetComponentInChildren<XpBarScript>(true);
        CheckDrawn("XP-Leiste unter den Herzen", xpBar == null ? null : XpBarFrame(xpBar));

        if (talk) {
            TeleportPlayerWithCamera(OwNextToTraveler);
            yield return Frames(2);
            yield return Press(Key.E);
            yield return Frames(3);
            Check("Dialog am Reisenden offen", DialogueOpen && DialogueAlpha > 0.99f, "open " + DialogueOpen + " alpha " + DialogueAlpha);
            yield return SettleDialogue(); // the picture shows the whole text and the answers
            var panel = Dialogue.transform.Find("Panel");
            CheckDrawn("Dialogfenster Panel", panel == null ? null : panel.GetComponent<Image>());
        }

        string dir = Environment.GetEnvironmentVariable("AGENT_SNAP_DIR");
        if (!string.IsNullOrEmpty(dir)) {
            string file = "ui_" + scene.ToLowerInvariant() + ".png";
            Snap(file);
            var full = new Texture2D(2, 2);
            full.LoadImage(System.IO.File.ReadAllBytes(dir + "/" + file));
            int w = Mathf.RoundToInt(full.width / GameViewZoom), h = Mathf.RoundToInt(full.height / GameViewZoom);
            var crop = new Texture2D(w, h, TextureFormat.RGB24, false);
            crop.SetPixels(full.GetPixels((full.width - w) / 2, (full.height - h) / 2, w, h));
            crop.Apply();
            System.IO.File.WriteAllBytes(dir + "/ui_" + scene.ToLowerInvariant() + "_zoom179.png", crop.EncodeToPNG());
        }
    }
}
#endif
