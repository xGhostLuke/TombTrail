using System.Collections.Generic;

using TMPro;

using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// List window to buy from a merchant with marks: name, price and remaining stock per line.
/// Keys: up/down choose, Enter buys the chosen line, 1 to 9 buy that line, Escape closes.
/// A click on a line buys it too. The root covers the whole screen and catches every click,
/// like the dialogue window, so nothing behind it is hit while shopping.
/// Owned by story step 7 (track T); NpcController (track D) only calls <see cref="Open"/>.
/// </summary>
public class TradeWindowScript : WindowController {
    private const int NumberKeys = 9;

    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private TextMeshProUGUI marksText;
    [SerializeField] private TextMeshProUGUI statusText;
    [SerializeField] private Button rowTemplate;
    [SerializeField] private Button closeButton;
    [SerializeField] private Color rowColor = new Color(0.22f, 0.22f, 0.25f, 1f);
    [SerializeField] private Color selectedRowColor = new Color(0.38f, 0.34f, 0.2f, 1f);
    [SerializeField] private Color soldOutTextColor = new Color(0.5f, 0.5f, 0.5f, 1f);

    private readonly List<Row> rows = new List<Row>();
    private string merchantId;
    private MerchantStock stock;
    private GameController gameController;
    private bool isOpen;
    private int lastToggleFrame = -1;
    private int selected;

    private class Row {
        public Button button;
        public Image image;
        public TextMeshProUGUI label;
        public MerchantOffer offer;
    }

    /// <summary>True while the window is open.</summary>
    public bool IsOpen {
        get { return isOpen; }
    }

    private void Awake() {
        HideWindow();
        if (closeButton != null) {
            closeButton.onClick.AddListener(Close);
        }
    }

    private void Update() {
        // The frame check stops the key that opened the window from also buying or closing in the same frame.
        if (!isOpen || Time.frameCount == lastToggleFrame) {
            return;
        }
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) {
            return;
        }
        if (keyboard.escapeKey.wasPressedThisFrame) {
            Close();
            return;
        }
        if (rows.Count == 0) {
            return;
        }
        if (keyboard.downArrowKey.wasPressedThisFrame) {
            Select(( selected + 1 ) % rows.Count);
        } else if (keyboard.upArrowKey.wasPressedThisFrame) {
            Select(( selected - 1 + rows.Count ) % rows.Count);
        } else if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame) {
            TryBuy(selected);
            return;
        }
        for (int i = 0; i < Mathf.Min(rows.Count, NumberKeys); i++) {
            if (keyboard[Key.Digit1 + i].wasPressedThisFrame) {
                Select(i);
                TryBuy(i);
                return;
            }
        }
    }

    /// <summary>
    /// True while the window is open and in the frame it closes, so the key that closes it cannot also move the player.
    /// </summary>
    public bool BlocksPlayer() {
        return isOpen || Time.frameCount == lastToggleFrame;
    }

    /// <summary>
    /// Opens the window for the merchant with this id and stock.
    /// </summary>
    public void Open(string merchantId, MerchantStock stock) {
        if (stock == null) {
            Debug.LogError("TradeWindowScript.Open: merchant '" + merchantId + "' has no stock.", this);
            return;
        }
        this.merchantId = merchantId;
        this.stock = stock;
        isOpen = true;
        lastToggleFrame = Time.frameCount;
        selected = 0;
        ShowWindow();
        statusText.text = "";
        Rebuild();
    }

    /// <summary>
    /// Buys one piece of the line. Everything that stops the purchase is a line in the log
    /// and changes nothing: sold out, too few marks, no room in the pack.
    /// </summary>
    /// <returns>True if the piece was bought</returns>
    public bool TryBuy(int index) {
        if (!isOpen || index < 0 || index >= rows.Count) {
            return false;
        }
        MerchantOffer offer = rows[index].offer;
        ItemObject item = offer.item;
        RunState run = GameSession.Run;
        string refusal = null;
        if (stock.GetRemaining(merchantId, offer) <= 0) {
            refusal = "The " + item.name + " is sold out.";
        } else if (run.marks < item.value) {
            refusal = "You need " + item.value + " marks for the " + item.name + ", you have " + run.marks + ".";
        } else if (!PlayerInventory().TryAdd(item)) {
            refusal = "No room for " + item.name + " in your pack.";
        }
        if (refusal != null) {
            Report(refusal);
            Refresh();
            return false;
        }
        // The pack has taken the item already, so paying and counting cannot fail halfway.
        run.marks -= item.value;
        run.AddSold(merchantId, item, 1);
        Report("You buy " + item.name + " for " + item.value + " marks.");
        Refresh();
        return true;
    }

    private Inventory PlayerInventory() {
        if (gameController == null) {
            gameController = FindAnyObjectByType<GameController>();
        }
        return gameController.playerController.GetInventory();
    }

    // The log and the line in the window say the same, so the answer is also there when the log is closed.
    private void Report(string message) {
        statusText.text = message;
        if (gameController == null) {
            gameController = FindAnyObjectByType<GameController>();
        }
        if (gameController != null && gameController.infoTab != null) {
            gameController.infoTab.StandardLogMessage(message);
        } else {
            Debug.Log(message);
        }
    }

    private void Close() {
        isOpen = false;
        lastToggleFrame = Time.frameCount;
        ClearRows();
        HideWindow();
    }

    private void Select(int index) {
        selected = index;
        Refresh();
    }

    private void Rebuild() {
        ClearRows();
        foreach (MerchantOffer offer in stock.offers) {
            if (offer == null || offer.item == null) {
                continue;
            }
            if (offer.item.value <= 0) {
                Debug.LogWarning(offer.item.name + " has no price (value 0) and is left out of the list.", stock);
                continue;
            }
            Row row = new Row { offer = offer };
            int index = rows.Count;
            row.button = Instantiate(rowTemplate, rowTemplate.transform.parent);
            row.button.gameObject.SetActive(true);
            row.button.onClick.AddListener(() => {
                Select(index);
                TryBuy(index);
            });
            row.image = row.button.GetComponent<Image>();
            row.label = row.button.GetComponentInChildren<TextMeshProUGUI>();
            rows.Add(row);
        }
        selected = Mathf.Clamp(selected, 0, Mathf.Max(0, rows.Count - 1));
        Refresh();
    }

    private void ClearRows() {
        foreach (Row row in rows) {
            Destroy(row.button.gameObject);
        }
        rows.Clear();
    }

    private void Refresh() {
        string merchantName = string.IsNullOrEmpty(merchantId) ? "Trade" : char.ToUpper(merchantId[0]) + merchantId.Substring(1);
        titleText.text = merchantName;
        marksText.text = "Marks: " + GameSession.Run.marks;
        for (int i = 0; i < rows.Count; i++) {
            Row row = rows[i];
            int remaining = stock.GetRemaining(merchantId, row.offer);
            // The columns sit at fixed places, so names of any length keep prices and stock in line.
            row.label.text = ( i + 1 ) + ". " + row.offer.item.name + "<pos=62%>" + row.offer.item.value + " marks<pos=84%>"
                + ( remaining > 0 ? "x" + remaining : "sold out" );
            row.label.color = remaining > 0 ? Color.white : soldOutTextColor;
            row.image.color = i == selected ? selectedRowColor : rowColor;
        }
    }
}
