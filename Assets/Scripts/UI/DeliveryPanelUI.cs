using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Controla el DeliveryPanel minimalista (TAB / ESC):
/// - Barra superior: ingredientes recolectados arrastrables hacia la zona de mezcla.
/// - Bandeja izquierda: zona de mezcla (con preview + Craftear) y lista de platillos armados
///   (arrastrar para entregar / mantener presionado para transformarse con cooldown).
/// - Zona derecha: 3 slots de tarjetas verticales de clientes (reutilizando Ticket.png).
/// </summary>
public class DeliveryPanelUI : MonoBehaviour
{
    public static DeliveryPanelUI Instance { get; private set; }

    [Header("Raíz del Panel")]
    [SerializeField] private GameObject panelRoot;

    [Header("Barra Superior de Ingredientes")]
    [SerializeField] private Transform ingredientsContainer;
    [SerializeField] private TMP_FontAsset labelFont;

    [Header("Bandeja Izquierda (Mezcla + Platillos)")]
    [SerializeField] private MixingZoneUI mixingZone;
    [SerializeField] private Transform dishesContainer;
    [SerializeField] private DeliveryDishItemUI dishItemPrefab;

    [Header("Zona Derecha (Clientes)")]
    [SerializeField] private Transform customersContainer;
    [SerializeField] private DeliveryCustomerItemUI customerItemPrefab;
    [SerializeField] private int maxCustomerSlots = 3;

    [Header("Sprites Placeholders / Reutilizados")]
    [SerializeField] private Sprite emptySlotOutlineSprite;

    [Header("Referencias")]
    [SerializeField] private PlayerFormController player;

    private Canvas parentCanvas;
    private readonly List<GameObject> spawnedIngredientItems = new List<GameObject>();
    private readonly List<DeliveryDishItemUI> spawnedDishItems = new List<DeliveryDishItemUI>();
    private readonly List<GameObject> spawnedCustomerSlots = new List<GameObject>();

    public bool IsOpen => panelRoot != null ? panelRoot.activeSelf : gameObject.activeSelf;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        parentCanvas = GetComponentInParent<Canvas>();

        if (panelRoot != null)
        {
            panelRoot.SetActive(false);
        }
    }

    private void Start()
    {
        ResolvePlayer();
    }

    public void TogglePanel()
    {
        if (IsOpen) ClosePanel();
        else OpenPanel();
    }

    public void OpenPanel()
    {
        transform.SetAsLastSibling();

        if (panelRoot != null) panelRoot.SetActive(true);
        else gameObject.SetActive(true);

        Time.timeScale = 0f;

        ResolvePlayer();
        if (mixingZone != null)
        {
            mixingZone.Setup(player, RefreshLists);
        }

        RefreshLists();
        GameEvents.OnDeliveryPanelOpened?.Invoke();
    }

    public void ClosePanel()
    {
        if (panelRoot != null) panelRoot.SetActive(false);
        else gameObject.SetActive(false);

        if (mixingZone != null)
        {
            mixingZone.ClearMix();
        }

        Time.timeScale = 1f;
        GameEvents.OnDeliveryPanelClosed?.Invoke();
    }

    public void RefreshLists()
    {
        ResolvePlayer();
        PopulateIngredients();
        PopulateDishes();
        PopulateCustomers();
    }

    public void DeliverDishToCustomer(DishData dish, CustomerInstance customer)
    {
        if (dish == null || customer == null) return;
        ResolvePlayer();

        if (DeliveryManager.Instance == null)
        {
            Debug.LogWarning("[DeliveryPanelUI] No se encontró DeliveryManager en la escena.");
            return;
        }

        DeliveryManager.Instance.TryDeliver(dish, customer, player);
        RefreshLists();
    }

    private void HandleTransformFromTray(DishFormDataSO dishForm)
    {
        ResolvePlayer();
        if (player == null || dishForm == null) return;

        if (player.TryTransformToCraftedDish(dishForm))
        {
            RefreshLists();
        }
    }

    private void PopulateIngredients()
    {
        for (int i = 0; i < spawnedIngredientItems.Count; i++)
        {
            if (spawnedIngredientItems[i] != null) Destroy(spawnedIngredientItems[i]);
        }
        spawnedIngredientItems.Clear();

        if (ingredientsContainer == null || player == null || player.Inventory == null) return;

        IReadOnlyList<IngredientData> raw = player.Inventory.Ingredients;
        List<IngredientData> ordered = new List<IngredientData>();
        Dictionary<string, int> counts = new Dictionary<string, int>();

        for (int i = 0; i < raw.Count; i++)
        {
            IngredientData ing = raw[i];
            if (ing == null) continue;
            string key = !string.IsNullOrEmpty(ing.id) ? ing.id : ing.name;
            if (!counts.ContainsKey(key))
            {
                counts[key] = 1;
                ordered.Add(ing);
            }
            else
            {
                counts[key]++;
            }
        }

        for (int i = 0; i < ordered.Count; i++)
        {
            IngredientData ing = ordered[i];
            string key = !string.IsNullOrEmpty(ing.id) ? ing.id : ing.name;
            int qty = counts[key];

            GameObject itemObj = CreateIngredientDragItem(ing, qty);
            spawnedIngredientItems.Add(itemObj);
        }
    }

    private GameObject CreateIngredientDragItem(IngredientData data, int count)
    {
        GameObject root = new GameObject($"DragIng_{data.displayName}", typeof(RectTransform), typeof(Image), typeof(LayoutElement), typeof(DraggableIngredientUI));
        root.transform.SetParent(ingredientsContainer, false);

        RectTransform rect = root.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(36f, 36f);

        LayoutElement le = root.GetComponent<LayoutElement>();
        le.preferredWidth = 36f;
        le.preferredHeight = 36f;

        Image img = root.GetComponent<Image>();
        img.sprite = data.icon;
        img.preserveAspect = true;
        if (data.icon == null) img.color = new Color(1f, 0.9f, 0.6f, 0.7f);

        GameObject countObj = new GameObject("Count", typeof(RectTransform), typeof(TextMeshProUGUI));
        countObj.transform.SetParent(root.transform, false);
        RectTransform cRect = countObj.GetComponent<RectTransform>();
        cRect.anchorMin = new Vector2(0.3f, 0f);
        cRect.anchorMax = new Vector2(1.08f, 0.42f);
        cRect.offsetMin = Vector2.zero;
        cRect.offsetMax = Vector2.zero;

        TextMeshProUGUI tmp = countObj.GetComponent<TextMeshProUGUI>();
        if (labelFont != null) tmp.font = labelFont;
        tmp.text = $"x{count}";
        tmp.fontSize = 13f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.BottomRight;
        tmp.color = Color.white;
        tmp.outlineWidth = 0.28f;
        tmp.outlineColor = Color.black;
        tmp.raycastTarget = false;

        DraggableIngredientUI drag = root.GetComponent<DraggableIngredientUI>();
        drag.Setup(data, parentCanvas);

        return root;
    }

    private void PopulateDishes()
    {
        for (int i = 0; i < spawnedDishItems.Count; i++)
        {
            if (spawnedDishItems[i] != null) Destroy(spawnedDishItems[i].gameObject);
        }
        spawnedDishItems.Clear();

        if (dishesContainer == null || player == null) return;

        IReadOnlyList<DishFormDataSO> crafted = player.CraftedDishes;
        for (int i = 0; i < crafted.Count; i++)
        {
            DishFormDataSO form = crafted[i];
            if (form == null || form.Dish == null) continue;

            DeliveryDishItemUI itemUI = dishItemPrefab != null
                ? Instantiate(dishItemPrefab, dishesContainer)
                : CreateFallbackDishItem();

            itemUI.Setup(form, player, parentCanvas, HandleTransformFromTray);
            spawnedDishItems.Add(itemUI);
        }
    }

    private DeliveryDishItemUI CreateFallbackDishItem()
    {
        GameObject obj = new GameObject("DishItem", typeof(RectTransform), typeof(Image), typeof(DeliveryDishItemUI));
        obj.transform.SetParent(dishesContainer, false);
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(68f, 68f);
        return obj.GetComponent<DeliveryDishItemUI>();
    }

    private void PopulateCustomers()
    {
        for (int i = 0; i < spawnedCustomerSlots.Count; i++)
        {
            if (spawnedCustomerSlots[i] != null) Destroy(spawnedCustomerSlots[i]);
        }
        spawnedCustomerSlots.Clear();

        if (customersContainer == null) return;

        CustomerInstance[] activeSlots = CustomerManager.Instance != null ? CustomerManager.Instance.ActiveSlots : null;
        int totalSlots = activeSlots != null ? Mathf.Max(maxCustomerSlots, activeSlots.Length) : maxCustomerSlots;

        for (int i = 0; i < totalSlots; i++)
        {
            CustomerInstance customer = (activeSlots != null && i < activeSlots.Length) ? activeSlots[i] : null;
            if (customer != null && customer.Data != null && customerItemPrefab != null)
            {
                DeliveryCustomerItemUI card = Instantiate(customerItemPrefab, customersContainer);
                card.Setup(customer, this);
                spawnedCustomerSlots.Add(card.gameObject);
            }
            else
            {
                GameObject empty = CreateEmptyCustomerSlotFrame();
                spawnedCustomerSlots.Add(empty);
            }
        }
    }

    private GameObject CreateEmptyCustomerSlotFrame()
    {
        GameObject frame = new GameObject("EmptyCustomerSlot", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(LayoutElement));
        frame.transform.SetParent(customersContainer, false);

        LayoutElement le = frame.GetComponent<LayoutElement>();
        le.preferredWidth = 148f;
        le.preferredHeight = 250f;

        Image img = frame.GetComponent<Image>();
        img.sprite = emptySlotOutlineSprite;
        img.color = new Color(1f, 1f, 1f, 0.06f);
        img.raycastTarget = false;

        Outline outline = frame.GetComponent<Outline>();
        outline.effectColor = new Color(1f, 1f, 1f, 0.55f);
        outline.effectDistance = new Vector2(2f, -2f);

        return frame;
    }

    private void ResolvePlayer()
    {
        if (player == null)
        {
            player = FindFirstObjectByType<PlayerFormController>();
        }
        if (player == null)
        {
            GameObject playerObj = GameObject.FindWithTag("Player");
            if (playerObj != null) player = playerObj.GetComponent<PlayerFormController>();
        }
    }
}
