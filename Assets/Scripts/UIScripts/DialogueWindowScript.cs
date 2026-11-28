using System;
using System.Collections.Generic;

using TMPro;

using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Shows a conversation and reports the chosen answers, the quest rules live in NpcController.
/// The root covers the whole screen and catches every click, so picking up or dropping
/// items is impossible during a talk even though those clicks do not ask whose turn it is.
/// The text types itself in (typewriter): any key or click that would operate the dialogue
/// shows the whole text first, and the answers only react once the text is complete.
/// </summary>
public class DialogueWindowScript : WindowController {
    private const int NumberKeys = 9;
    private const float MaxFrameTime = 0.1f;

    [SerializeField] private TextMeshProUGUI speakerText;
    [SerializeField] private TextMeshProUGUI bodyText;
    [SerializeField] private Button answerTemplate;
    [SerializeField] private string leaveLabel = "Leave";
    [Header("Typewriter")]
    [Tooltip("Off shows the whole text at once.")]
    [SerializeField] private bool typewriter = true;
    [SerializeField] private float charactersPerSecond = 45f;
    [Tooltip("Extra pause in seconds after . ! ? at the end of a word, 0 for none.")]
    [SerializeField] private float sentencePause = 0.25f;
    [Tooltip("Extra pause in seconds after a comma at the end of a word, 0 for none.")]
    [SerializeField] private float commaPause = 0.12f;

    private readonly List<GameObject> answerButtons = new List<GameObject>();
    private readonly List<Action> choices = new List<Action>();
    private DialogueObject dialogue;
    private Func<DialogueAnswer, string> resolveAnswer;
    private bool isOpen;
    private bool canLeaveWithKey;
    private int lastToggleFrame = -1;
    private bool typing;
    private bool revealPending;
    private int totalCharacters;
    private int visibleCharacters;
    private float typingTimer;
    private float pendingPause;

    /// <summary>
    /// Switches the typewriter on or off, for a later settings menu. Takes effect with the next text.
    /// </summary>
    public bool TypewriterEnabled {
        get { return typewriter; }
        set { typewriter = value; }
    }

    /// <summary>
    /// True while the text of the current node is still typing in.
    /// </summary>
    public bool IsTyping {
        get { return typing; }
    }

    private void Awake() {
        HideWindow();
    }

    private void Update() {
        // The frame check stops the E that opened the window from also closing it.
        if (!isOpen || Time.frameCount == lastToggleFrame) {
            return;
        }
        Keyboard keyboard = Keyboard.current;
        if (typing) {
            // Everything that would answer or close now only completes the text, so a double tap cannot skip a choice.
            if (WantsToSkip(keyboard)) {
                FinishTyping();
            } else {
                AdvanceTyping(Mathf.Min(Time.unscaledDeltaTime, MaxFrameTime));
            }
            return;
        }
        for (int i = 0; i < Mathf.Min(choices.Count, NumberKeys); i++) {
            if (keyboard[Key.Digit1 + i].wasPressedThisFrame) {
                choices[i]();
                return;
            }
        }
        // Only plain text can be left with E. An offer needs a real choice, so nobody accepts one by tapping E twice.
        if (canLeaveWithKey && ( keyboard.eKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame )) {
            Close();
        }
    }

    private void LateUpdate() {
        // Late, so a click that skipped the text in Update cannot land on a button that became clickable in the same frame.
        if (revealPending) {
            revealPending = false;
            SetAnswersVisible(true);
        }
    }

    /// <summary>
    /// True during a conversation and in the frame it ends, so the E that closes the
    /// window cannot start the same conversation again.
    /// </summary>
    public bool BlocksPlayer() {
        return isOpen || Time.frameCount == lastToggleFrame;
    }

    /// <summary>
    /// Opens a conversation.
    /// </summary>
    /// <param name="answerHandler">Carries out an answer and returns the node to continue with, empty to end</param>
    public void Open(string speaker, DialogueObject conversation, string startNode, Func<DialogueAnswer, string> answerHandler) {
        dialogue = conversation;
        resolveAnswer = answerHandler;
        speakerText.text = speaker;
        isOpen = true;
        lastToggleFrame = Time.frameCount;
        ShowWindow();
        ShowNode(startNode);
    }

    private void ShowNode(string nodeName) {
        DialogueNode node = dialogue.FindNode(nodeName);
        if (node == null) {
            Debug.LogError(dialogue.name + " has no node '" + nodeName + "'.", dialogue);
            Close();
            return;
        }
        bodyText.text = ReplacePlaceholders(node.text);
        ClearAnswers();
        canLeaveWithKey = node.answers.Length == 0;
        if (canLeaveWithKey) {
            AddAnswer(leaveLabel, Close);
        } else {
            foreach (DialogueAnswer answer in node.answers) {
                AddAnswer(answer.text, () => Choose(answer));
            }
        }
        // A new node always ends a running effect and starts its own, with the answers added above.
        BeginTyping();
    }

    /// <summary>
    /// Replaces {knight} with the English ordinal of the current knight's number ("second", "21st").
    /// </summary>
    public static string ReplacePlaceholders(string text) {
        if (string.IsNullOrEmpty(text) || !text.Contains("{knight}")) {
            return text;
        }
        return text.Replace("{knight}", Ordinal(GameSession.Meta.knightNumber));
    }

    private static readonly string[] OrdinalWords = {
        "zeroth", "first", "second", "third", "fourth", "fifth", "sixth", "seventh", "eighth", "ninth", "tenth",
        "eleventh", "twelfth", "thirteenth", "fourteenth", "fifteenth", "sixteenth", "seventeenth", "eighteenth",
        "nineteenth", "twentieth"
    };

    /// <summary>
    /// English ordinal: words up to "twentieth", then digits with the suffix ("21st", "112th").
    /// </summary>
    public static string Ordinal(int number) {
        if (number >= 1 && number < OrdinalWords.Length) {
            return OrdinalWords[number];
        }
        int lastTwo = Mathf.Abs(number) % 100;
        int last = lastTwo % 10;
        string suffix = lastTwo >= 11 && lastTwo <= 13 ? "th" : last == 1 ? "st" : last == 2 ? "nd" : last == 3 ? "rd" : "th";
        return number + suffix;
    }

    private void BeginTyping() {
        // The layout needs the whole text, only the number of visible characters grows, so nothing jumps.
        bodyText.ForceMeshUpdate();
        totalCharacters = bodyText.textInfo.characterCount;
        visibleCharacters = 0;
        typingTimer = 0f;
        pendingPause = 0f;
        typing = typewriter && charactersPerSecond > 0f && totalCharacters > 0;
        bodyText.maxVisibleCharacters = typing ? 0 : int.MaxValue;
        revealPending = false;
        SetAnswersVisible(!typing);
    }

    private void AdvanceTyping(float deltaTime) {
        typingTimer += deltaTime;
        float perCharacter = 1f / charactersPerSecond;
        while (visibleCharacters < totalCharacters && typingTimer >= perCharacter + pendingPause) {
            typingTimer -= perCharacter + pendingPause;
            visibleCharacters++;
            pendingPause = PauseAfter(visibleCharacters - 1);
        }
        if (visibleCharacters >= totalCharacters) {
            FinishTyping();
        } else {
            bodyText.maxVisibleCharacters = visibleCharacters;
        }
    }

    // Only a mark at the end of a word pauses, so "..." and "?!" do not stall once per mark.
    private float PauseAfter(int index) {
        TMP_CharacterInfo[] characters = bodyText.textInfo.characterInfo;
        bool endsWord = index + 1 >= totalCharacters || char.IsWhiteSpace(characters[index + 1].character);
        if (!endsWord) {
            return 0f;
        }
        switch (characters[index].character) {
            case '.':
            case '!':
            case '?':
                return Mathf.Max(0f, sentencePause);
            case ',':
                return Mathf.Max(0f, commaPause);
            default:
                return 0f;
        }
    }

    private void FinishTyping() {
        typing = false;
        bodyText.maxVisibleCharacters = int.MaxValue;
        revealPending = true;
    }

    // The keys and the click that operate the dialogue otherwise.
    private static bool WantsToSkip(Keyboard keyboard) {
        if (keyboard != null) {
            if (keyboard.eKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame) {
                return true;
            }
            for (int i = 0; i < NumberKeys; i++) {
                if (keyboard[Key.Digit1 + i].wasPressedThisFrame) {
                    return true;
                }
            }
        }
        Mouse mouse = Mouse.current;
        return mouse != null && mouse.leftButton.wasPressedThisFrame;
    }

    // Hidden answers keep their place in the layout, so the window does not change size, but cannot be clicked.
    private void SetAnswersVisible(bool visible) {
        foreach (GameObject button in answerButtons) {
            CanvasGroup group = button.GetComponent<CanvasGroup>();
            group.alpha = visible ? 1f : 0f;
            group.interactable = visible;
            group.blocksRaycasts = visible;
        }
    }

    private void Choose(DialogueAnswer answer) {
        string next = resolveAnswer(answer);
        if (string.IsNullOrEmpty(next)) {
            Close();
        } else {
            ShowNode(next);
        }
    }

    private void AddAnswer(string label, Action onChosen) {
        Button button = Instantiate(answerTemplate, answerTemplate.transform.parent);
        button.gameObject.SetActive(true);
        // The number tells keyboard players which key picks this answer.
        button.GetComponentInChildren<TextMeshProUGUI>().text = ( choices.Count + 1 ) + ". " + label;
        button.onClick.AddListener(() => onChosen());
        if (button.GetComponent<CanvasGroup>() == null) {
            button.gameObject.AddComponent<CanvasGroup>();
        }
        answerButtons.Add(button.gameObject);
        choices.Add(onChosen);
    }

    private void ClearAnswers() {
        foreach (GameObject button in answerButtons) {
            Destroy(button);
        }
        answerButtons.Clear();
        choices.Clear();
    }

    private void Close() {
        isOpen = false;
        typing = false;
        revealPending = false;
        lastToggleFrame = Time.frameCount;
        ClearAnswers();
        HideWindow();
    }
}
