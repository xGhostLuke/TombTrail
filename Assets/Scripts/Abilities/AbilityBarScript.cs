using System.Collections.Generic;
using System.Text;

using Scripts;

using TMPro;

using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// The ability bar at the bottom of the screen: four places for the active abilities in the order they were learned.
/// Keys 1 to 4 and a click on a place do the same: use the ability. One that needs an adjacent enemy takes the only
/// one automatically; with several the bar starts aiming (<see cref="AbilityTargeting"/>): the enemies are marked,
/// a click on one of them chooses it, Escape or a right click stops. A click next to them chooses nothing.
/// The keys only work when <see cref="GameController.IsMyTurn"/> says so, so they do nothing in a dialogue, in the
/// trade or skill tree window, after Game Over and while the scene changes (also in the frame a window closes).
/// </summary>
public class AbilityBarScript : MonoBehaviour {
    private const int SearchEveryFrames = 15;

    [SerializeField] private CanvasGroup group;
    [SerializeField] private AbilitySlotView[] slots;
    [SerializeField] private GameObject infoRoot;
    [SerializeField] private TextMeshProUGUI infoTitle;
    [SerializeField] private TextMeshProUGUI infoBody;

    private PlayerAbilities abilities;
    private GameController gameController;
    private AbilitySlotView hovered;
    private bool guardShown;
    private int aimStartFrame = -1;
    private bool subscribed;

    /// <summary>How often the bar called <see cref="PlayerAbilities.TryUse"/> (also for calls that returned false).</summary>
    public int UseAttempts { get; private set; }

    /// <summary>The ability of the last call of TryUse, null before the first.</summary>
    public AbilityDefinition LastAttemptAbility { get; private set; }

    /// <summary>The target of the last call of TryUse, null for Self.</summary>
    public EnemyController LastAttemptTarget { get; private set; }

    /// <summary>The places of the bar in key order.</summary>
    public IReadOnlyList<AbilitySlotView> Slots {
        get { return slots; }
    }

    /// <summary>True while the bar is shown (the player has the abilities component).</summary>
    public bool IsShown {
        get { return group != null && group.alpha > 0f; }
    }

    /// <summary>The text of the info panel above the bar (hover or aiming), empty if it is hidden.</summary>
    public string InfoText {
        get { return infoRoot != null && infoRoot.activeSelf ? infoTitle.text + "\n" + infoBody.text : ""; }
    }

    private void Awake() {
        for (int i = 0; i < slots.Length; i++) {
            slots[i].SetIndex(i);
            slots[i].Clicked += OnSlotClicked;
            slots[i].HoverStarted += OnHoverStarted;
            slots[i].HoverEnded += OnHoverEnded;
        }
        SetShown(false);
    }

    private void OnEnable() {
        Resolve();
        Refresh();
    }

    private void OnDisable() {
        // A bar that goes away must not leave an aim behind that blocks the attack.
        if (AbilityTargeting.IsAiming) {
            AbilityTargeting.Cancel();
        }
        Unbind();
    }

    private void OnDestroy() {
        Unbind();
    }

    /// <summary>Uses these abilities (the bar finds the player's component itself, a test can set it).</summary>
    public void Bind(PlayerAbilities newAbilities) {
        if (abilities == newAbilities) {
            return;
        }
        Unbind();
        abilities = newAbilities;
        if (abilities != null) {
            abilities.Changed += Refresh;
            subscribed = true;
        }
        Refresh();
    }

    private void Unbind() {
        if (abilities != null && subscribed) {
            abilities.Changed -= Refresh;
        }
        subscribed = false;
        abilities = null;
    }

    private void Resolve() {
        if (gameController == null) {
            gameController = FindAnyObjectByType<GameController>();
        }
        if (abilities == null && gameController != null && gameController.playerController != null) {
            Bind(gameController.playerController.GetComponent<PlayerAbilities>());
        }
    }

    private void Update() {
        // The player or the component may come after the bar (a scene builds up), so look again now and then.
        if (( abilities == null || gameController == null ) && Time.frameCount % SearchEveryFrames == 0) {
            Resolve();
        }
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) {
            return;
        }
        for (int i = 0; i < slots.Length; i++) {
            if (keyboard[Key.Digit1 + i].wasPressedThisFrame) {
                UseSlot(i); // looks for the component itself if the bar has none yet
                return;
            }
        }
    }

    // After every Update, so GameController (which runs first) has seen "aiming" in this frame before an aim ends:
    // the click that chooses the target can then never also be an attack.
    private void LateUpdate() {
        if (abilities == null) {
            return;
        }
        if (guardShown != GameSession.Run.guardCharged) {
            Refresh();
        }
        if (AbilityTargeting.IsAiming) {
            UpdateAiming();
        }
    }

    private void UpdateAiming() {
        if (!AbilityTargeting.StillValid() || gameController == null || !gameController.IsMyTurn(TurnOwner.Player)) {
            StopAiming();
            return;
        }
        AbilityTargeting.AnimateMarkers(Time.unscaledTime);
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) {
            StopAiming();
            return;
        }
        if (mouse == null) {
            return;
        }
        if (mouse.rightButton.wasPressedThisFrame) {
            StopAiming();
            return;
        }
        // The click that began the aiming (a click on a place of the bar) must not choose in the same frame.
        if (!mouse.leftButton.wasPressedThisFrame || Time.frameCount == aimStartFrame || IsPointerOverUi()) {
            return;
        }
        EnemyController target = AbilityTargeting.CandidateAt(gameController.GetTileHoveredByMouse());
        if (target == null) {
            return; // a click next to the enemies chooses nothing, the aiming goes on
        }
        AbilityDefinition ability = AbilityTargeting.Pending;
        StopAiming();
        Attempt(ability, target);
    }

    /// <summary>
    /// What the key of this place does: uses the ability, starts aiming or explains in the log why not.
    /// A click on the place calls the same. Does nothing when it is not the player's turn.
    /// </summary>
    /// <returns>True if the ability was used (the turn is spent)</returns>
    public bool UseSlot(int index) {
        Resolve();
        if (abilities == null || gameController == null || index < 0 || index >= slots.Length) {
            return false;
        }
        if (!gameController.IsMyTurn(TurnOwner.Player)) {
            return false;
        }
        AbilityDefinition ability = slots[index].Ability;
        if (AbilityTargeting.IsAiming) {
            bool same = AbilityTargeting.Pending == ability;
            StopAiming();
            if (same) {
                return false; // the same key again takes the aim back
            }
        }
        if (ability == null) {
            return false;
        }
        if (!abilities.CanUse(ability, out string reason)) {
            Say(reason);
            return false;
        }
        if (ability.target == AbilityTarget.Self) {
            return Attempt(ability, null);
        }
        List<EnemyController> adjacent = AbilityTargeting.FindAdjacentEnemies();
        if (adjacent.Count == 0) {
            Say(ability.displayName + " needs an enemy next to you.");
            return false;
        }
        if (adjacent.Count == 1) {
            return Attempt(ability, adjacent[0]);
        }
        aimStartFrame = Time.frameCount;
        AbilityTargeting.Begin(ability);
        Refresh();
        return false;
    }

    private bool Attempt(AbilityDefinition ability, EnemyController target) {
        UseAttempts++;
        LastAttemptAbility = ability;
        LastAttemptTarget = target;
        bool used = abilities.TryUse(ability, target);
        Refresh();
        return used;
    }

    private void StopAiming() {
        AbilityTargeting.Cancel();
        Refresh();
    }

    private void Say(string message) {
        if (gameController != null && gameController.infoTab != null) {
            gameController.infoTab.StandardLogMessage(message);
        } else {
            Debug.Log(message);
        }
    }

    private void OnSlotClicked(AbilitySlotView slot) {
        UseSlot(slot.Index);
    }

    private void OnHoverStarted(AbilitySlotView slot) {
        hovered = slot;
        RefreshInfo();
    }

    private void OnHoverEnded(AbilitySlotView slot) {
        if (hovered == slot) {
            hovered = null;
        }
        RefreshInfo();
    }

    /// <summary>Brings the places and the info panel up to date. Called on every change of the abilities.</summary>
    public void Refresh() {
        guardShown = GameSession.Run.guardCharged;
        bool hasAbilities = abilities != null;
        SetShown(hasAbilities);
        if (!hasAbilities) {
            AbilityTargeting.Cancel();
        }
        IReadOnlyList<AbilityDefinition> bar = hasAbilities ? abilities.BarSlots : null;
        for (int i = 0; i < slots.Length; i++) {
            AbilityDefinition ability = bar != null && i < bar.Count ? bar[i] : null;
            int remaining = ability != null ? abilities.GetRemainingCooldown(ability) : 0;
            bool aiming = ability != null && AbilityTargeting.IsAiming && AbilityTargeting.Pending == ability;
            slots[i].Show(ability, remaining, ability != null && guardShown && RaisesGuard(ability), aiming);
        }
        RefreshInfo();
    }

    private void SetShown(bool shown) {
        if (group == null) {
            return;
        }
        group.alpha = shown ? 1f : 0f;
        group.blocksRaycasts = shown;
        group.interactable = shown;
    }

    private void RefreshInfo() {
        if (infoRoot == null) {
            return;
        }
        if (hovered != null && hovered.Ability != null) {
            infoTitle.text = hovered.Ability.displayName;
            infoBody.text = Describe(hovered.Ability, hovered.Remaining, guardShown && RaisesGuard(hovered.Ability));
            infoRoot.SetActive(true);
        } else if (AbilityTargeting.IsAiming && AbilityTargeting.Pending != null) {
            infoTitle.text = AbilityTargeting.Pending.displayName;
            infoBody.text = "Choose a target: click a marked enemy.\nEsc or right click: cancel.";
            infoRoot.SetActive(true);
        } else {
            infoRoot.SetActive(false);
        }
    }

    private static bool RaisesGuard(AbilityDefinition ability) {
        foreach (AbilityEffect effect in ability.effects) {
            if (effect != null && effect.kind == AbilityEffectKind.GuardNextHit) {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// The hover text: how it is used, the text of the ability, its numbers and its state in words.
    /// </summary>
    public static string Describe(AbilityDefinition ability, int remaining, bool guardHeld) {
        StringBuilder text = new StringBuilder();
        text.Append(ability.kind == AbilityKind.Active ? "active" : "passive");
        text.Append(", ").Append(ability.target == AbilityTarget.Self ? "self" : "adjacent enemy");
        text.Append(", cooldown ").Append(ability.cooldownTurns);
        if (ability.cooldownOnlyInCombat) {
            text.Append(" (in combat)");
        }
        text.Append('\n').Append(ability.description);
        string numbers = DescribeEffects(ability);
        if (numbers.Length > 0) {
            text.Append('\n').Append(numbers);
        }
        text.Append('\n');
        if (guardHeld) {
            text.Append("Charge held: the next hit misses. ");
        }
        text.Append(remaining > 0 ? "Ready in " + remaining + ( remaining == 1 ? " turn." : " turns." ) : "Ready.");
        return text.ToString();
    }

    private static string DescribeEffects(AbilityDefinition ability) {
        List<string> parts = new List<string>();
        foreach (AbilityEffect effect in ability.effects) {
            if (effect == null) {
                continue;
            }
            switch (effect.kind) {
                case AbilityEffectKind.Heal:
                    parts.Add("heals " + effect.amount);
                    break;
                case AbilityEffectKind.GuardNextHit:
                    parts.Add("blocks the next hit");
                    break;
                case AbilityEffectKind.Stun:
                    parts.Add("stuns " + effect.amount + ( effect.amount == 1 ? " turn" : " turns" ));
                    break;
                case AbilityEffectKind.Damage:
                    parts.Add(effect.amount + " damage");
                    break;
                case AbilityEffectKind.PotionBonus:
                    parts.Add("potions heal " + effect.amount + " more");
                    break;
                case AbilityEffectKind.CooldownDelta:
                    parts.Add("cooldown " + ( effect.amount > 0 ? "+" : "" ) + effect.amount);
                    break;
                case AbilityEffectKind.RiposteOnGuard:
                    parts.Add("strikes back when it blocks");
                    break;
                case AbilityEffectKind.CheatDeath:
                    parts.Add("saves you at 1 health");
                    break;
            }
        }
        return parts.Count == 0 ? "" : string.Join(", ", parts) + ".";
    }

    private static bool IsPointerOverUi() {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }
}
