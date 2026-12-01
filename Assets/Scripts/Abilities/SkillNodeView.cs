using System;

using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>How a node of the skill tree stands for the player.</summary>
public enum SkillNodeState {
    /// <summary>Already learned.</summary>
    Learned,
    /// <summary>Not learned, every requirement met and a skill point left.</summary>
    Learnable,
    /// <summary>Not learned and not learnable now (a requirement or the point is missing).</summary>
    Locked
}

/// <summary>
/// One node of the skill tree window: the 32x32 icon of the ability in a frame.
/// The state is never shown by colour alone: a learned node carries a check mark, a locked one a lock
/// (and a dimmed icon), a learnable one a plus and a glowing double frame. The chosen node has a white outer frame.
/// A click or the pointer on the node is reported to the window, which chooses it.
/// </summary>
public class SkillNodeView : MonoBehaviour, IPointerEnterHandler {
    /// <summary>Name of the symbol on a learned node.</summary>
    public const string CheckSymbol = "check";
    /// <summary>Name of the symbol on a learnable node.</summary>
    public const string PlusSymbol = "plus";
    /// <summary>Name of the symbol on a locked node.</summary>
    public const string LockSymbol = "lock";

    [SerializeField] private Button button;
    [SerializeField] private Image cursor;
    [SerializeField] private Image glow;
    [SerializeField] private Image frame;
    [SerializeField] private Image background;
    [SerializeField] private Image icon;
    [SerializeField] private Image badge;
    [SerializeField] private Sprite checkSprite;
    [SerializeField] private Sprite plusSprite;
    [SerializeField] private Sprite lockSprite;

    [SerializeField] private Color learnedFrame = new Color(0.9f, 0.78f, 0.45f, 1f);
    [SerializeField] private Color learnableFrame = new Color(0.62f, 0.56f, 0.4f, 1f);
    [SerializeField] private Color lockedFrame = new Color(0.25f, 0.25f, 0.28f, 1f);
    [SerializeField] private Color glowColor = new Color(1f, 0.9f, 0.45f, 1f);
    [SerializeField] private Color cursorColor = new Color(1f, 1f, 1f, 1f);

    private bool wired;

    /// <summary>Raised when the node is clicked.</summary>
    public event Action<SkillNodeView> Clicked;

    /// <summary>Raised when the pointer enters the node.</summary>
    public event Action<SkillNodeView> Hovered;

    /// <summary>The node shown.</summary>
    public SkillNode Node { get; private set; }

    /// <summary>The state shown.</summary>
    public SkillNodeState State { get; private set; }

    /// <summary>True while this is the chosen node.</summary>
    public bool IsSelected { get; private set; }

    /// <summary>The symbol on the node: "check" (learned), "plus" (learnable) or "lock" (locked).</summary>
    public string Symbol {
        get {
            if (badge == null || !badge.enabled || badge.sprite == null) {
                return "";
            }
            return State == SkillNodeState.Learned ? CheckSymbol : State == SkillNodeState.Learnable ? PlusSymbol : LockSymbol;
        }
    }

    /// <summary>The state as a word ("learned", "learnable", "locked"), for the log of a test.</summary>
    public string StateLabel {
        get { return State.ToString().ToLowerInvariant(); }
    }

    /// <summary>True while the glowing frame of a learnable node is shown.</summary>
    public bool IsGlowing {
        get { return glow != null && glow.enabled; }
    }

    /// <summary>True while the icon is dimmed (locked).</summary>
    public bool IsDimmed {
        get { return icon != null && icon.color.a < 0.99f; }
    }

    private void Awake() {
        Wire();
    }

    private void Wire() {
        if (wired) {
            return;
        }
        wired = true;
        if (button != null) {
            button.onClick.AddListener(() => Clicked?.Invoke(this));
        }
    }

    /// <summary>Shows a node in a state, chosen or not.</summary>
    public void Show(SkillNode node, SkillNodeState state, bool selected) {
        Wire();
        Node = node;
        State = state;
        IsSelected = selected;
        AbilityDefinition ability = node != null ? node.ability : null;
        bool hasIcon = ability != null && ability.icon != null;
        icon.enabled = hasIcon;
        icon.sprite = hasIcon ? ability.icon : null;
        icon.color = state == SkillNodeState.Locked ? new Color(1f, 1f, 1f, 0.35f) : Color.white;

        frame.color = state == SkillNodeState.Learned ? learnedFrame : state == SkillNodeState.Learnable ? learnableFrame : lockedFrame;
        glow.enabled = state == SkillNodeState.Learnable;
        glow.color = glowColor;
        cursor.enabled = selected;
        cursor.color = cursorColor;

        Sprite symbol = state == SkillNodeState.Learned ? checkSprite : state == SkillNodeState.Learnable ? plusSprite : lockSprite;
        badge.sprite = symbol;
        badge.enabled = symbol != null;
    }

    /// <inheritdoc />
    public void OnPointerEnter(PointerEventData eventData) {
        Hovered?.Invoke(this);
    }

    /// <summary>The click of the button, also for a test that has no pointer.</summary>
    public void Click() {
        Wire();
        Clicked?.Invoke(this);
    }

    /// <summary>The middle of the node on the screen, for a test that clicks it.</summary>
    public Vector3 ScreenPosition() {
        return ( (RectTransform)transform ).TransformPoint(( (RectTransform)transform ).rect.center);
    }
}
