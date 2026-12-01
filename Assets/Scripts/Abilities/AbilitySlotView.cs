using System;

using TMPro;

using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// One place on the ability bar: key digit, icon, name, cooldown number and a badge.
/// The state is never shown by colour alone: a cooling ability shows the turns left as a number (and is dimmed),
/// a held Brace charge shows the badge "HELD" and a thicker frame, an ability waiting for its target shows "AIM".
/// A click on the place is the same as its key (<see cref="Clicked"/>, the bar decides).
/// </summary>
public class AbilitySlotView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler {
    /// <summary>Text of the badge while Brace's charge is held.</summary>
    public const string HeldBadge = "HELD";
    /// <summary>Text of the badge while the ability waits for its target.</summary>
    public const string AimBadge = "AIM";
    /// <summary>Name shown on a place without an ability.</summary>
    public const string EmptyName = "--";

    private const float NormalBorder = 6f;
    private const float StrongBorder = 16f;

    [SerializeField] private Button button;
    [SerializeField] private Image frame;
    [SerializeField] private Image background;
    [SerializeField] private Image icon;
    [SerializeField] private TextMeshProUGUI keyText;
    [SerializeField] private TextMeshProUGUI nameText;
    [SerializeField] private TextMeshProUGUI cooldownText;
    [SerializeField] private GameObject badge;
    [SerializeField] private TextMeshProUGUI badgeText;

    [SerializeField] private Color readyFrame = new Color(0.62f, 0.56f, 0.4f, 1f);
    [SerializeField] private Color readyBackground = new Color(0.17f, 0.17f, 0.21f, 1f);
    [SerializeField] private Color coolingFrame = new Color(0.3f, 0.3f, 0.33f, 1f);
    [SerializeField] private Color coolingBackground = new Color(0.07f, 0.07f, 0.09f, 1f);
    [SerializeField] private Color heldFrame = new Color(1f, 0.82f, 0.3f, 1f);
    [SerializeField] private Color aimFrame = new Color(1f, 1f, 1f, 1f);

    private bool wired;

    /// <summary>Raised when the place is clicked (an empty place too, the bar ignores it).</summary>
    public event Action<AbilitySlotView> Clicked;

    /// <summary>Raised when the pointer enters the place.</summary>
    public event Action<AbilitySlotView> HoverStarted;

    /// <summary>Raised when the pointer leaves the place (also when it is disabled while hovered).</summary>
    public event Action<AbilitySlotView> HoverEnded;

    /// <summary>Index on the bar, 0 to 3. The key is the index plus one.</summary>
    public int Index { get; private set; }

    /// <summary>The ability shown, null for an empty place.</summary>
    public AbilityDefinition Ability { get; private set; }

    /// <summary>Turns left on the shown ability, 0 if ready or empty.</summary>
    public int Remaining { get; private set; }

    /// <summary>True while the place is shown dimmed (cooling or empty).</summary>
    public bool IsDimmed { get; private set; }

    /// <summary>The text of the number on the place, empty if none is shown.</summary>
    public string CooldownLabel {
        get { return cooldownText != null && cooldownText.gameObject.activeSelf ? cooldownText.text : ""; }
    }

    /// <summary>The text of the badge, empty if none is shown ("HELD", "AIM").</summary>
    public string BadgeLabel {
        get { return badge != null && badge.activeSelf && badgeText != null ? badgeText.text : ""; }
    }

    /// <summary>The key digit shown ("1" to "4").</summary>
    public string KeyLabel {
        get { return keyText != null ? keyText.text : ""; }
    }

    /// <summary>The name shown on the place.</summary>
    public string NameLabel {
        get { return nameText != null ? nameText.text : ""; }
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

    private void OnDisable() {
        HoverEnded?.Invoke(this);
    }

    /// <summary>Sets which place this is (the key digit follows).</summary>
    public void SetIndex(int index) {
        Index = index;
        if (keyText != null) {
            keyText.text = ( index + 1 ).ToString();
        }
    }

    /// <summary>
    /// Shows an ability or, with null, an empty place.
    /// </summary>
    /// <param name="remaining">Turns until it can be used again, 0 if ready</param>
    /// <param name="guardHeld">Brace's charge is held (only the ability that raises a guard is marked)</param>
    /// <param name="aiming">The ability waits for its target</param>
    public void Show(AbilityDefinition ability, int remaining, bool guardHeld, bool aiming) {
        Wire();
        Ability = ability;
        Remaining = ability == null ? 0 : Mathf.Max(0, remaining);
        bool cooling = Remaining > 0;
        IsDimmed = ability == null || cooling;

        nameText.text = ability == null ? EmptyName : ability.displayName;
        bool hasIcon = ability != null && ability.icon != null;
        icon.enabled = hasIcon;
        icon.sprite = hasIcon ? ability.icon : null;
        icon.color = cooling ? new Color(1f, 1f, 1f, 0.4f) : Color.white;

        cooldownText.gameObject.SetActive(cooling);
        cooldownText.text = cooling ? Remaining.ToString() : "";

        string badgeLabel = aiming ? AimBadge : guardHeld ? HeldBadge : "";
        badge.SetActive(badgeLabel.Length > 0);
        badgeText.text = badgeLabel;

        Color frameColor = aiming ? aimFrame : guardHeld ? heldFrame : IsDimmed ? coolingFrame : readyFrame;
        frame.color = frameColor;
        background.color = IsDimmed ? coolingBackground : readyBackground;
        float border = aiming || guardHeld ? StrongBorder : NormalBorder;
        RectTransform rect = background.rectTransform;
        rect.offsetMin = new Vector2(border, border);
        rect.offsetMax = new Vector2(-border, -border);

        float textAlpha = IsDimmed ? 0.55f : 1f;
        nameText.color = new Color(1f, 1f, 1f, textAlpha);
        keyText.color = new Color(0.95f, 0.85f, 0.5f, textAlpha);
        // An empty place has nothing to click.
        if (button != null) {
            button.interactable = ability != null;
        }
    }

    /// <inheritdoc />
    public void OnPointerEnter(PointerEventData eventData) {
        HoverStarted?.Invoke(this);
    }

    /// <inheritdoc />
    public void OnPointerExit(PointerEventData eventData) {
        HoverEnded?.Invoke(this);
    }

    /// <summary>The click of the button, also for a test that has no pointer.</summary>
    public void Click() {
        Wire();
        Clicked?.Invoke(this);
    }
}
