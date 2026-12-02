#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Test driver (XP bar, 2026-12-02): SC8 on OpenWorld, runs in RunSession (filter "SC").
// The bar from AgentSceneTool.XpBar.cs in the real Screen Space Overlay: one bar, under the hearts, drawn, catches no click,
// level text and fill follow AddXp across a level up, the values stay across the stairs to Dungeon1.
// With AGENT_SNAP_DIR the picture xp_bar.png. U0 / OW9 (AgentPlaytest.UI.cs) check the bar is drawn in Level1 and OpenWorld.
public partial class AgentPlaytest {
    private void AddXpBarSteps(Dictionary<string, Func<IEnumerator>> d) {
        if (OnOpenWorld) d["SC8 XP-Leiste"] = SC8XpBar;
    }

    private static XpBarScript[] XpBars {
        get { return GameObject.Find("Canvas").GetComponentsInChildren<XpBarScript>(true); }
    }

    private static Image XpBarFrame(XpBarScript bar) {
        var frame = bar.transform.Find("Frame");
        return frame == null ? null : frame.GetComponent<Image>();
    }

    private string XpValues(XpBarScript bar) {
        return "text=" + bar.LevelText + " fill=" + bar.FillAmount.ToString("0.000") + " | level=" + P.GetLevel() + " xp=" + P.GetXp() + " next=" + P.GetXpToNextLevel();
    }

    private bool XpShows(XpBarScript bar, int level, int xp, int next) {
        return P.GetLevel() == level && P.GetXp() == xp && P.GetXpToNextLevel() == next
            && bar.LevelText == "Lv " + level && Mathf.Abs(bar.FillAmount - (float)xp / next) < 0.001f;
    }

    private IEnumerator SC8XpBar() {
        yield return Frames(3);
        var bars = XpBars;
        Check("Genau eine XP-Leiste im Canvas", bars.Length == 1, "Leisten " + bars.Length);
        if (bars.Length != 1) yield break;
        var bar = bars[0];

        // Fresh run: what the scene says.
        Check("Frischer Lauf: Lv 1, Leiste passt zu den Szenenwerten",
            bar.LevelText == "Lv " + P.GetLevel() && P.GetLevel() == 1 && Mathf.Abs(bar.FillAmount - XpBarScript.Fraction(P.GetXp(), P.GetXpToNextLevel())) < 0.001f, XpValues(bar));
        Check("Fraction: ohne Schwelle 0, nie über 1", XpBarScript.Fraction(5, 0) == 0f && XpBarScript.Fraction(250, 100) == 1f && XpBarScript.Fraction(25, 100) == 0.25f);

        // Layout in the real overlay: under the hearts, left-aligned, as wide as their row, fully on screen.
        var hearts = GameObject.Find("Canvas").GetComponentsInChildren<HeartScript>(true).Select(h => ScreenRect((RectTransform)h.transform)).ToArray();
        float heartsLeft = hearts.Min(r => r.xMin), heartsRight = hearts.Max(r => r.xMax), heartsBottom = hearts.Min(r => r.yMin);
        var barRect = ScreenRect((RectTransform)bar.transform);
        Check("Leiste unter den Herzen (überlappt nicht)", barRect.yMax <= heartsBottom + 0.5f && heartsBottom - barRect.yMax < 20f,
            "Leiste " + barRect + " Herzen unten " + heartsBottom);
        Check("Leiste links bündig und so breit wie die Herzreihe", Mathf.Abs(barRect.xMin - heartsLeft) < 1f && Mathf.Abs(barRect.xMax - heartsRight) < 1f,
            "Leiste " + barRect.xMin + ".." + barRect.xMax + " Herzen " + heartsLeft + ".." + heartsRight);
        CheckDrawn("XP-Leiste Rahmen", XpBarFrame(bar));
        Check("Nichts an der Leiste fängt Klicks", bar.GetComponentsInChildren<Graphic>(true).All(g => !g.raycastTarget));

        // Known start values, then real XP through AddXp (log line, level up with the rest carried over).
        SetF(P, "level", 1);
        SetF(P, "xp", 0);
        SetF(P, "xpToNextLevel", 100);
        yield return Frames(1);
        Check("0/100: Lv 1, leer", XpShows(bar, 1, 0, 100), XpValues(bar));
        P.AddXp(30);
        yield return Frames(1);
        Check("+30: Lv 1, 30 %", XpShows(bar, 1, 30, 100), XpValues(bar));
        Check("Log nennt die XP", LogText.Contains("Gained 30 XP (30/100)."), "Log endet mit: " + LogText.Substring(Math.Max(0, LogText.Length - 120)));
        P.AddXp(80);
        yield return Frames(1);
        Check("+80: Level-Up, Lv 2, Rest 10 von 200", XpShows(bar, 2, 10, 200), XpValues(bar));
        P.AddXp(130);
        yield return Frames(1);
        Check("+130: Lv 2, 70 %", XpShows(bar, 2, 140, 200), XpValues(bar));

        string dir = Environment.GetEnvironmentVariable("AGENT_SNAP_DIR");
        if (!string.IsNullOrEmpty(dir)) Snap("xp_bar.png");

        // Down the stairs: the new scene has its own canvas and bar, the values come with the player.
        TeleportPlayerWithCamera(OwNextToStairs);
        yield return Press(Key.D);
        yield return WaitForScene("Dungeon1");
        yield return Frames(2);
        Check("Dungeon1 aktiv", SceneName == "Dungeon1", SceneName);
        bars = XpBars;
        Check("Dungeon1: genau eine XP-Leiste", bars.Length == 1, "Leisten " + bars.Length);
        if (bars.Length == 1) {
            Check("Dungeon1: Lv 2, 70 %", XpShows(bars[0], 2, 140, 200), XpValues(bars[0]));
            CheckDrawn("Dungeon1: XP-Leiste Rahmen", XpBarFrame(bars[0]));
        }
    }
}
#endif
