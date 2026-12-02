#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;

using UnityEngine;

using Scripts;
using UnityEngine.InputSystem;

// Temporary test driver of the agent. Lives outside the repository and is never committed.
// Typewriter in the dialogue window (S13, 2026-11-28): the one scenario that plays the effect in real time.
// TW0 on Level1 (villager next to the start), OW10 on OpenWorld (villager square). All other scenarios settle the
// typing with a real E press first (SettleDialogue, used by Press / Click / ClickAt).
public partial class AgentPlaytest {
    private TMPro.TextMeshProUGUI DialogueBodyText { get { return (TMPro.TextMeshProUGUI)F(Dialogue, "bodyText"); } }
    private int BodyTotal { get { return DialogueBodyText.textInfo.characterCount; } }
    private int BodyVisible { get { return Mathf.Min(DialogueBodyText.maxVisibleCharacters, BodyTotal); } }

    private bool AnswersUsable {
        get {
            return AnswerButtons.Count > 0 && AnswerButtons.All(b => {
                var g = b.GetComponent<CanvasGroup>();
                return g != null && g.alpha == 1f && g.interactable && g.blocksRaycasts;
            });
        }
    }

    private bool AnswersHidden {
        get {
            return AnswerButtons.Count > 0 && AnswerButtons.All(b => {
                var g = b.GetComponent<CanvasGroup>();
                return g != null && g.alpha == 0f && !g.interactable && !g.blocksRaycasts;
            });
        }
    }

    // Completes a running typewriter the way a player does, with E, so the old scenarios can answer at once.
    private IEnumerator SettleDialogue() {
        if (!DialogueTyping) yield break;
        yield return PressRaw(Key.E);
    }

    private void DialogueCall(string method, params object[] args) {
        Dialogue.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Invoke(Dialogue, args);
    }

    private IEnumerator TypewriterScenario(Func<IEnumerator> approach) {
        yield return approach();
        float cps = (float)F(Dialogue, "charactersPerSecond");
        Check("TW: Vorgabe Tempo 40 bis 50 Zeichen/s", cps >= 40f && cps <= 50f, "cps " + cps);

        // A: the offer types in over time, the answers wait.
        float started = Time.realtimeSinceStartup;
        yield return PressRaw(Key.E);
        Check("TW: Fenster offen und tippt", DialogueOpen && Dialogue.IsTyping, "open " + DialogueOpen + " typing " + Dialogue.IsTyping);
        int total = BodyTotal;
        Check("TW: Text anfangs unvollständig", BodyVisible < total && total > 20, BodyVisible + " von " + total);
        Check("TW: Ganzer Text steht im Feld (Layout stabil)", DialogueBody.Contains("stole my silver ring"), DialogueBody);
        Check("TW: Antworten da, aber versteckt und gesperrt", AnswersHidden && AnswerButtons.Count == 2, "Knöpfe " + AnswerButtons.Count);
        yield return Frames(20);
        int mid = BodyVisible;
        Debug.Log("[PLAYTEST] INFO TW nach 20 Frames " + mid + " von " + total + " Zeichen");
        while (Dialogue.IsTyping && Time.realtimeSinceStartup - started < 15f) yield return null;
        float took = Time.realtimeSinceStartup - started;
        float least = total / cps * 0.8f;
        Check("TW: Nach Zeit vollständig", !Dialogue.IsTyping && BodyVisible == total, BodyVisible + " von " + total);
        Check("TW: Dauer passt zum Tempo", took >= least && took < 15f, took.ToString("0.00") + " s, mindestens " + least.ToString("0.00") + " s");
        yield return Frames(2);
        Check("TW: Antworten danach bedienbar", AnswersUsable);

        // B: plain text, E completes first and only the second E closes.
        yield return PressRaw(Key.Digit2);
        Check("TW: Antwort 2 zeigt neuen Text, tippt wieder", DialogueOpen && Dialogue.IsTyping && DialogueBody.Contains("change your mind") && AnswersHidden && AnswerButtons.Count == 1, DialogueBody);
        yield return PressRaw(Key.E);
        Check("TW: E zeigt sofort alles und schließt nicht", DialogueOpen && !Dialogue.IsTyping && BodyVisible == BodyTotal, "open " + DialogueOpen);
        Check("TW: Danach Knopf bedienbar", AnswersUsable);
        yield return PressRaw(Key.E);
        Check("TW: Zweites E schließt", !DialogueOpen && !Dialogue.IsTyping);

        // C: a digit key during the typing completes the text and does not pick the answer.
        yield return PressRaw(Key.E);
        Check("TW: Neues Gespräch tippt", DialogueOpen && Dialogue.IsTyping);
        yield return PressRaw(Key.Digit1);
        Check("TW: Ziffer zeigt sofort alles", DialogueOpen && !Dialogue.IsTyping && BodyVisible == BodyTotal, BodyVisible + " von " + BodyTotal);
        Check("TW: Ziffer wählt keine Antwort", TheQuest.state == QuestState.Open && DialogueBody.Contains("stole my silver ring"), TheQuest.state + " " + DialogueBody);
        Check("TW: Antworten erst jetzt bedienbar", AnswersUsable);
        yield return PressRaw(Key.Digit2);
        yield return PressRaw(Key.E); // completes the text of the declined node
        yield return PressRaw(Key.E); // closes
        Check("TW: Zu", !DialogueOpen);

        // D: a click on an answer during the typing completes the text and does not pick it; the next click does.
        yield return PressRaw(Key.E);
        Check("TW: Gespräch für den Klick tippt", DialogueOpen && Dialogue.IsTyping && AnswersHidden);
        Vector2 answerPos = ScreenOf(AnswerButtons[0].GetComponent<RectTransform>());
        yield return ClickAtRaw(answerPos);
        Check("TW: Klick zeigt sofort alles und nimmt nicht an", DialogueOpen && !Dialogue.IsTyping && TheQuest.state == QuestState.Open && BodyVisible == BodyTotal, TheQuest.state + " " + BodyVisible + " von " + BodyTotal);
        Check("TW: Antworten nach dem Klick bedienbar", AnswersUsable);
        yield return ClickAtRaw(answerPos);
        Check("TW: Zweiter Klick nimmt an", TheQuest.state == QuestState.Accepted && DialogueBody.Contains("Be careful"), TheQuest.state + " " + DialogueBody);

        // E: a node change while typing restarts cleanly with the new text.
        Check("TW: Neuer Knoten tippt", Dialogue.IsTyping);
        DialogueCall("ShowNode", "reminder");
        Check("TW: Knotenwechsel startet den neuen Text von vorn", Dialogue.IsTyping && DialogueBody.Contains("Please find my silver ring") && BodyVisible == 0 && AnswersHidden, DialogueBody + " sichtbar " + BodyVisible);
        yield return Frames(5);
        Check("TW: Neuer Text läuft", Dialogue.IsTyping && BodyVisible < BodyTotal && AnswerButtons.Count == 1);

        // F: closing while typing leaves no effect behind.
        DialogueCall("Close");
        Check("TW: Schließen beim Tippen", !DialogueOpen && !Dialogue.IsTyping && DialogueAlpha == 0f);
        yield return Frames(10);
        Check("TW: Nichts läuft nach dem Schließen weiter", !DialogueOpen && !Dialogue.IsTyping && AnswerButtons.Count == 0 && DialogueAlpha == 0f);
        yield return PressRaw(Key.E);
        Check("TW: Danach startet ein neues Gespräch frisch", DialogueOpen && Dialogue.IsTyping && BodyVisible < BodyTotal);
        yield return PressRaw(Key.E);
        yield return PressRaw(Key.E);
        Check("TW: Geschlossen", !DialogueOpen);

        // G: the switch shows everything at once and the answers at once.
        Dialogue.TypewriterEnabled = false;
        yield return PressRaw(Key.E);
        Check("TW: Schalter aus: kein Tippen, alles sofort", DialogueOpen && !Dialogue.IsTyping && BodyVisible == BodyTotal && AnswersUsable);
        yield return PressRaw(Key.E);
        Check("TW: Schalter aus: E schließt wie vorher", !DialogueOpen);
        Dialogue.TypewriterEnabled = true;
    }
}
#endif
