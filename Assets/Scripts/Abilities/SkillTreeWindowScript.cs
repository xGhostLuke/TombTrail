using System.Collections.Generic;
using System.Text;

using TMPro;

using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The skill tree window (key K, plan "Fähigkeiten" step 4): the abilities as an icon grid with lines from the
/// requirements, the skill points and a detail area. Learning costs no turn and works with awake enemies.
/// Keys while open: arrows choose a node, Enter learns it, K or Escape closes. The mouse chooses a node by pointer
/// or click and learns with the Learn button. The root covers the whole screen and catches every click, like the
/// trade window, and the window blocks the player (<see cref="BlocksPlayer"/>, asked by <see cref="GameController.IsMyTurn"/>).
/// The node views are made at run time from the tree of <see cref="PlayerAbilities"/>, so a prefab without nodes is enough.
/// </summary>
[DefaultExecutionOrder(-50)] // before the player and the bar: a key that opens or closes the window must not also act in this frame
public class SkillTreeWindowScript : WindowController {
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private TextMeshProUGUI pointsText;
    [SerializeField] private RectTransform treeArea;
    [SerializeField] private SkillNodeView nodeTemplate;
    [SerializeField] private Image lineTemplate;
    [SerializeField] private TextMeshProUGUI branchTitleTemplate;
    [SerializeField] private TextMeshProUGUI nameText;
    [SerializeField] private TextMeshProUGUI infoText;
    [SerializeField] private TextMeshProUGUI descriptionText;
    [SerializeField] private TextMeshProUGUI requiresText;
    [SerializeField] private TextMeshProUGUI statusText;
    [SerializeField] private Button learnButton;
    [SerializeField] private TextMeshProUGUI learnLabel;
    [SerializeField] private Button closeButton;

    [Header("Layout (pixels of the 3840x2160 canvas)")]
    [SerializeField] private Vector2 nodePitch = new Vector2(290f, 270f);
    [SerializeField] private float branchGap = 160f;
    [SerializeField] private float branchTitleHeight = 110f;
    [SerializeField] private float lineThickness = 8f;

    [Header("Lines")]
    [SerializeField] private Color lineColor = new Color(0.32f, 0.32f, 0.36f, 1f);
    [SerializeField] private Color learnedLineColor = new Color(0.9f, 0.78f, 0.45f, 1f);

    private readonly List<SkillNodeView> views = new List<SkillNodeView>();
    private readonly List<LineView> lines = new List<LineView>();
    private readonly List<GameObject> made = new List<GameObject>();
    private PlayerAbilities abilities;
    private SkillTreeDefinition builtTree;
    private GameController gameController;
    private SkillNodeView selected;
    private bool isOpen;
    private int lastToggleFrame = -1;

    private class LineView {
        public Image image;
        public AbilityDefinition from;
        public AbilityDefinition to;
    }

    /// <summary>True while the window is open.</summary>
    public bool IsOpen {
        get { return isOpen; }
    }

    /// <summary>The node views of the tree, in the order of the tree. Empty until the window was opened with a tree.</summary>
    public IReadOnlyList<SkillNodeView> NodeViews {
        get { return views; }
    }

    /// <summary>The chosen node, null if the tree is empty.</summary>
    public SkillNode SelectedNode {
        get { return selected != null ? selected.Node : null; }
    }

    /// <summary>Number of lines drawn between nodes.</summary>
    public int LineCount {
        get { return lines.Count; }
    }

    /// <summary>The headline over the branches, in order.</summary>
    public IReadOnlyList<string> BranchTitles {
        get {
            List<string> titles = new List<string>();
            foreach (GameObject go in made) {
                TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
                if (text != null) {
                    titles.Add(text.text);
                }
            }
            return titles;
        }
    }

    /// <summary>The text of the points line ("Points: 1").</summary>
    public string PointsLabel {
        get { return pointsText != null ? pointsText.text : ""; }
    }

    /// <summary>Name of the chosen ability in the detail area.</summary>
    public string DetailName {
        get { return nameText != null ? nameText.text : ""; }
    }

    /// <summary>Line with active/passive, target and cooldown in the detail area.</summary>
    public string DetailInfo {
        get { return infoText != null ? infoText.text : ""; }
    }

    /// <summary>The description in the detail area.</summary>
    public string DetailDescription {
        get { return descriptionText != null ? descriptionText.text : ""; }
    }

    /// <summary>The requirements line in the detail area.</summary>
    public string DetailRequires {
        get { return requiresText != null ? requiresText.text : ""; }
    }

    /// <summary>The status line in the detail area (learned, ready, or why not).</summary>
    public string DetailStatus {
        get { return statusText != null ? statusText.text : ""; }
    }

    /// <summary>True while the Learn button can be used.</summary>
    public bool CanLearnSelected {
        get { return learnButton != null && learnButton.interactable; }
    }

    private void Awake() {
        if (cg != null) {
            HideWindow();
        }
        if (nodeTemplate != null) {
            nodeTemplate.gameObject.SetActive(false);
        }
        if (lineTemplate != null) {
            lineTemplate.gameObject.SetActive(false);
        }
        if (branchTitleTemplate != null) {
            branchTitleTemplate.gameObject.SetActive(false);
        }
        if (learnButton != null) {
            learnButton.onClick.AddListener(() => TryLearnSelected());
        }
        if (closeButton != null) {
            closeButton.onClick.AddListener(Close);
        }
    }

    private void OnDisable() {
        Unsubscribe();
    }

    private void Update() {
        Keyboard keyboard = Keyboard.current;
        // The frame check stops the key that opened or closed the window from also acting in the same frame.
        if (keyboard == null || Time.frameCount == lastToggleFrame) {
            return;
        }
        if (!isOpen) {
            if (keyboard.kKey.wasPressedThisFrame && CanOpenNow()) {
                Open();
            }
            return;
        }
        if (keyboard.escapeKey.wasPressedThisFrame || keyboard.kKey.wasPressedThisFrame) {
            Close();
            return;
        }
        if (keyboard.downArrowKey.wasPressedThisFrame) {
            MoveSelection(0, 1);
        } else if (keyboard.upArrowKey.wasPressedThisFrame) {
            MoveSelection(0, -1);
        } else if (keyboard.rightArrowKey.wasPressedThisFrame) {
            MoveSelection(1, 0);
        } else if (keyboard.leftArrowKey.wasPressedThisFrame) {
            MoveSelection(-1, 0);
        } else if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame) {
            TryLearnSelected();
        }
    }

    /// <summary>
    /// True while the window is open and in the frame it closes (or opens), so the key that closes it cannot also move the player
    /// (same rule as the dialogue and trade windows).
    /// </summary>
    public bool BlocksPlayer() {
        return isOpen || Time.frameCount == lastToggleFrame;
    }

    /// <summary>
    /// Opens the window: stops aiming, shows the tree of the player and chooses the first learnable node.
    /// Without a player's abilities the window still opens (empty), so the block on the player works anyway.
    /// </summary>
    public void Open() {
        AbilityTargeting.Cancel();
        isOpen = true;
        lastToggleFrame = Time.frameCount;
        if (cg != null) {
            ShowWindow();
        }
        FindAbilities();
        Subscribe();
        Rebuild();
        ChooseStart();
        Refresh();
    }

    /// <summary>Closes the window and hides it.</summary>
    public void Close() {
        isOpen = false;
        lastToggleFrame = Time.frameCount;
        Unsubscribe();
        if (cg != null) {
            HideWindow();
        }
    }

    /// <summary>Chooses the node of this ability, if the tree has it.</summary>
    /// <returns>True if it was chosen</returns>
    public bool Select(AbilityDefinition ability) {
        foreach (SkillNodeView view in views) {
            if (view.Node.ability == ability) {
                Select(view);
                return true;
            }
        }
        return false;
    }

    /// <summary>Learns the chosen node, if the player's abilities allow it (point and requirements).</summary>
    /// <returns>True if it was learned</returns>
    public bool TryLearnSelected() {
        if (!isOpen || selected == null || abilities == null) {
            return false;
        }
        SkillNode node = selected.Node;
        if (!abilities.Learn(node)) {
            // The reason stays in the status line: no new log line for a key press that does nothing.
            Refresh();
            return false;
        }
        Report("You learn " + node.ability.displayName + ".");
        Refresh();
        return true;
    }

    // K opens only when nothing else holds the player: no dialogue, no trade, no game over.
    private bool CanOpenNow() {
        if (gameController == null) {
            gameController = FindAnyObjectByType<GameController>();
        }
        if (gameController != null) {
            if (gameController.IsGameOver()) {
                return false;
            }
            if (gameController.dialogueWindow != null && gameController.dialogueWindow.BlocksPlayer()) {
                return false;
            }
        }
        TradeWindowScript trade = FindAnyObjectByType<TradeWindowScript>(FindObjectsInactive.Include);
        if (trade != null && trade.BlocksPlayer()) {
            return false;
        }
        return FindAbilities() != null;
    }

    private PlayerAbilities FindAbilities() {
        if (abilities == null) {
            abilities = FindAnyObjectByType<PlayerAbilities>();
        }
        return abilities;
    }

    private void Subscribe() {
        if (abilities != null) {
            abilities.Changed -= OnChanged;
            abilities.Changed += OnChanged;
        }
    }

    private void Unsubscribe() {
        if (abilities != null) {
            abilities.Changed -= OnChanged;
        }
    }

    private void OnChanged() {
        if (isOpen) {
            if (abilities.Tree != builtTree) {
                Rebuild();
                ChooseStart();
            }
            Refresh();
        }
    }

    // ---- tree ----

    private void ClearTree() {
        foreach (GameObject go in made) {
            if (go != null) {
                Destroy(go);
            }
        }
        made.Clear();
        views.Clear();
        lines.Clear();
        selected = null;
    }

    // Lays the nodes out by (row, column) and draws a line from every requirement to its node. The grid is centred in the tree area.
    private void Rebuild() {
        SkillTreeDefinition tree = abilities != null ? abilities.Tree : null;
        if (tree == builtTree && ( views.Count > 0 || tree == null )) {
            return;
        }
        ClearTree();
        builtTree = tree;
        if (tree == null || treeArea == null || nodeTemplate == null) {
            return;
        }
        Vector2 nodeSize = ( (RectTransform)nodeTemplate.transform ).sizeDelta;
        Dictionary<AbilityDefinition, Vector2> centres = new Dictionary<AbilityDefinition, Vector2>();
        float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
        for (int b = 0; b < tree.branches.Count; b++) {
            foreach (SkillNode node in tree.branches[b].nodes) {
                if (node.ability == null) {
                    continue;
                }
                Vector2 centre = new Vector2(node.column * nodePitch.x + b * branchGap, -node.row * nodePitch.y);
                centres[node.ability] = centre;
                minX = Mathf.Min(minX, centre.x - nodeSize.x / 2f);
                maxX = Mathf.Max(maxX, centre.x + nodeSize.x / 2f);
                minY = Mathf.Min(minY, centre.y - nodeSize.y / 2f);
                maxY = Mathf.Max(maxY, centre.y + nodeSize.y / 2f);
            }
        }
        if (centres.Count == 0) {
            return;
        }
        // The headlines sit above the top row; the whole block (headlines and grid) is centred.
        float top = maxY + branchTitleHeight;
        Vector2 shift = new Vector2(( minX + maxX ) / 2f, ( top + minY ) / 2f);

        // Lines first, so every node covers the ends of its lines.
        foreach (SkillNode node in tree.AllNodes()) {
            if (node.ability == null) {
                continue;
            }
            foreach (AbilityDefinition required in node.requires) {
                if (required != null && centres.ContainsKey(required)) {
                    lines.Add(MakeLine(required, node.ability, centres[required] - shift, centres[node.ability] - shift));
                }
            }
        }
        for (int b = 0; b < tree.branches.Count; b++) {
            SkillBranch branch = tree.branches[b];
            float branchMin = float.MaxValue, branchMax = float.MinValue;
            foreach (SkillNode node in branch.nodes) {
                if (node.ability != null) {
                    float x = centres[node.ability].x;
                    branchMin = Mathf.Min(branchMin, x);
                    branchMax = Mathf.Max(branchMax, x);
                }
            }
            if (branchMin <= branchMax && branchTitleTemplate != null) {
                MakeBranchTitle(branch.name, new Vector2(( branchMin + branchMax ) / 2f - shift.x, maxY + branchTitleHeight / 2f - shift.y));
            }
        }
        foreach (SkillNode node in tree.AllNodes()) {
            if (node.ability == null) {
                continue;
            }
            SkillNodeView view = Instantiate(nodeTemplate, treeArea);
            view.gameObject.name = "Node " + node.ability.displayName;
            view.gameObject.SetActive(true);
            view.Show(node, SkillNodeState.Locked, false); // binds the node; the real state follows in Refresh
            RectTransform rect = (RectTransform)view.transform;
            rect.anchoredPosition = centres[node.ability] - shift;
            view.Clicked += OnNodeClicked;
            view.Hovered += OnNodeHovered;
            views.Add(view);
            made.Add(view.gameObject);
        }
    }

    private LineView MakeLine(AbilityDefinition from, AbilityDefinition to, Vector2 a, Vector2 b) {
        Image image = Instantiate(lineTemplate, treeArea);
        image.gameObject.name = "Line " + from.displayName + " to " + to.displayName;
        image.gameObject.SetActive(true);
        RectTransform rect = image.rectTransform;
        Vector2 delta = b - a;
        rect.anchoredPosition = ( a + b ) / 2f;
        rect.sizeDelta = new Vector2(delta.magnitude, lineThickness);
        rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        made.Add(image.gameObject);
        return new LineView { image = image, from = from, to = to };
    }

    private void MakeBranchTitle(string title, Vector2 position) {
        TextMeshProUGUI text = Instantiate(branchTitleTemplate, treeArea);
        text.gameObject.name = "Branch " + title;
        text.gameObject.SetActive(true);
        text.text = title.ToUpperInvariant();
        text.rectTransform.anchoredPosition = position;
        made.Add(text.gameObject);
    }

    // The first learnable node, otherwise the first node: a level-up opens on something to learn.
    private void ChooseStart() {
        selected = null;
        foreach (SkillNodeView view in views) {
            if (abilities != null && !abilities.IsLearned(view.Node.ability) && abilities.CanLearn(view.Node, out string _)) {
                selected = view;
                return;
            }
        }
        if (views.Count > 0) {
            selected = views[0];
        }
    }

    // ---- choosing ----

    private void OnNodeClicked(SkillNodeView view) {
        Select(view);
    }

    private void OnNodeHovered(SkillNodeView view) {
        if (isOpen && view != selected) {
            Select(view);
        }
    }

    private void Select(SkillNodeView view) {
        selected = view;
        Refresh();
    }

    // Left and right stay in the row (the nearest node on that side, over the branch gap too). Up and down go to the nearest
    // row on that side and take the node in it that is nearest in column (the first one on a tie), so the diamond of a branch
    // is walked the way its lines run.
    private void MoveSelection(int dColumn, int dRow) {
        if (selected == null) {
            return;
        }
        SkillNodeView best = null;
        int bestAlong = int.MaxValue;
        int bestAcross = int.MaxValue;
        foreach (SkillNodeView view in views) {
            if (view == selected) {
                continue;
            }
            int columns = view.Node.column - selected.Node.column;
            int rows = view.Node.row - selected.Node.row;
            int along = dColumn != 0 ? columns * dColumn : rows * dRow;
            int across = dColumn != 0 ? Mathf.Abs(rows) : Mathf.Abs(columns);
            if (along <= 0 || ( dColumn != 0 && across != 0 )) {
                continue;
            }
            if (along < bestAlong || ( along == bestAlong && across < bestAcross )) {
                bestAlong = along;
                bestAcross = across;
                best = view;
            }
        }
        if (best != null) {
            Select(best);
        }
    }

    // ---- drawing ----

    private SkillNodeState StateOf(SkillNode node) {
        if (abilities.IsLearned(node.ability)) {
            return SkillNodeState.Learned;
        }
        return abilities.CanLearn(node, out string _) ? SkillNodeState.Learnable : SkillNodeState.Locked;
    }

    private void Refresh() {
        if (abilities == null) {
            if (pointsText != null) {
                pointsText.text = "Points: 0";
            }
            return;
        }
        foreach (SkillNodeView view in views) {
            view.Show(view.Node, StateOf(view.Node), view == selected);
        }
        foreach (LineView line in lines) {
            bool learned = abilities.IsLearned(line.from) && abilities.IsLearned(line.to);
            line.image.color = learned ? learnedLineColor : lineColor;
            line.image.rectTransform.sizeDelta = new Vector2(line.image.rectTransform.sizeDelta.x, learned ? lineThickness * 1.5f : lineThickness);
        }
        if (pointsText != null) {
            pointsText.text = "Points: " + abilities.SkillPoints;
        }
        RefreshDetails();
    }

    private void RefreshDetails() {
        // A bare component without the prefab (a test) has no texts: nothing to draw, but opening and blocking still work.
        if (nameText == null || infoText == null || descriptionText == null || requiresText == null || statusText == null) {
            return;
        }
        SkillNode node = SelectedNode;
        if (node == null || node.ability == null) {
            nameText.text = "";
            infoText.text = "";
            descriptionText.text = "";
            requiresText.text = "";
            statusText.text = "";
            SetLearnButton(false);
            return;
        }
        AbilityDefinition ability = node.ability;
        nameText.text = ability.displayName;
        infoText.text = InfoLine(ability);
        descriptionText.text = ability.description;
        requiresText.text = RequiresLine(node);
        string reason;
        bool learnable = abilities.CanLearn(node, out reason);
        if (abilities.IsLearned(ability)) {
            statusText.text = "Learned.";
        } else if (learnable) {
            statusText.text = "Ready to learn. Costs 1 skill point.";
        } else {
            statusText.text = reason;
        }
        SetLearnButton(learnable);
    }

    private void SetLearnButton(bool learnable) {
        if (learnButton != null) {
            learnButton.interactable = learnable;
        }
        if (learnLabel != null) {
            learnLabel.text = learnable ? "Learn (Enter)" : "Learn";
            learnLabel.color = learnable ? Color.white : new Color(1f, 1f, 1f, 0.4f);
        }
    }

    private string InfoLine(AbilityDefinition ability) {
        StringBuilder text = new StringBuilder();
        text.Append(ability.kind == AbilityKind.Active ? "Active" : "Passive");
        if (ability.kind == AbilityKind.Active) {
            text.Append(" | ").Append(ability.target == AbilityTarget.Self ? "self" : "adjacent enemy");
        }
        if (ability.cooldownTurns > 0) {
            int effective = abilities.GetEffectiveCooldown(ability);
            text.Append(" | cooldown ").Append(effective);
            List<string> notes = new List<string>();
            if (effective != ability.cooldownTurns) {
                notes.Add("base " + ability.cooldownTurns);
            }
            if (ability.cooldownOnlyInCombat) {
                notes.Add("in combat");
            }
            if (notes.Count > 0) {
                text.Append(" (").Append(string.Join(", ", notes)).Append(')');
            }
        }
        return text.ToString();
    }

    private string RequiresLine(SkillNode node) {
        if (node.requires.Count == 0) {
            return "Requires: nothing";
        }
        StringBuilder text = new StringBuilder("Requires: ");
        for (int i = 0; i < node.requires.Count; i++) {
            AbilityDefinition required = node.requires[i];
            if (i > 0) {
                text.Append(", ");
            }
            text.Append(required != null ? required.displayName : "?");
            text.Append(abilities.IsLearned(required) ? " (learned)" : " (missing)");
        }
        return text.ToString();
    }

    // The log and the line in the window say the same, so the answer is also there when the log is closed.
    private void Report(string message) {
        if (gameController == null) {
            gameController = FindAnyObjectByType<GameController>();
        }
        if (gameController != null && gameController.infoTab != null) {
            gameController.infoTab.StandardLogMessage(message);
        } else {
            Debug.Log(message);
        }
    }
}
