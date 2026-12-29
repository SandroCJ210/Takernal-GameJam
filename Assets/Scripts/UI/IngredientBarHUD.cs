using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Barra inferior siempre visible que muestra los ingredientes recolectados por el jugador
/// (agrupados con su contador xN) y resalta con un brillo/pulso los que forman parte
/// de alguna receta crafteable.
/// </summary>
public class IngredientBarHUD : MonoBehaviour
{
    [Header("Referencias de Juego")]
    [SerializeField] private PlayerIngredientInventory inventory;
    [SerializeField] private DishRecipeBookSO recipeBook;

    [Header("Referencias de UI")]
    [SerializeField] private Transform itemsContainer;
    [SerializeField] private Image tabBadgeImage;
    [SerializeField] private TMP_FontAsset labelFont;

    [Header("Estilo de Items")]
    [SerializeField] private Vector2 itemSize = new Vector2(44f, 44f);
    [SerializeField] private Color craftableGlowColor = new Color(1f, 0.88f, 0.3f, 0.9f);
    [SerializeField] private Color tabIdleColor = new Color(0.28f, 0.28f, 0.32f, 0.95f);
    [SerializeField] private Color tabReadyColor = new Color(0.95f, 0.78f, 0.22f, 1f);
    [SerializeField] private float pulseSpeed = 4.5f;
    [SerializeField] private float pulseScaleAmount = 0.08f;

    private readonly List<IngredientSlotView> activeSlots = new List<IngredientSlotView>();
    private bool hasCraftableRecipe;

    private class IngredientSlotView
    {
        public GameObject root;
        public RectTransform rect;
        public Image iconImage;
        public Image glowImage;
        public TextMeshProUGUI countText;
        public bool isCraftable;
    }

    private void Awake()
    {
        if (itemsContainer == null)
        {
            itemsContainer = transform;
        }
    }

    private void Start()
    {
        ResolveReferences();
        SubscribeInventory();
        Refresh();
    }

    private void OnDestroy()
    {
        UnsubscribeInventory();
    }

    private void Update()
    {
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * pulseSpeed);

        for (int i = 0; i < activeSlots.Count; i++)
        {
            IngredientSlotView slot = activeSlots[i];
            if (slot.root == null) continue;

            if (slot.isCraftable)
            {
                float scale = 1f + pulseScaleAmount * pulse;
                slot.rect.localScale = new Vector3(scale, scale, 1f);

                if (slot.glowImage != null)
                {
                    Color c = craftableGlowColor;
                    c.a = Mathf.Lerp(0.35f, 0.95f, pulse);
                    slot.glowImage.color = c;
                }
            }
            else
            {
                slot.rect.localScale = Vector3.one;
            }
        }

        if (tabBadgeImage != null)
        {
            tabBadgeImage.color = hasCraftableRecipe
                ? Color.Lerp(tabIdleColor, tabReadyColor, 0.45f + 0.55f * pulse)
                : tabIdleColor;
        }
    }

    private void ResolveReferences()
    {
        if (inventory == null)
        {
            inventory = FindFirstObjectByType<PlayerIngredientInventory>();
        }

        if (recipeBook == null)
        {
            PlayerFormController formController = FindFirstObjectByType<PlayerFormController>();
            if (formController != null)
            {
                // En runtime se prefiere asignar recipeBook desde Inspector,
                // pero mantenemos la barra funcional aunque no se haya asignado aún.
            }
        }
    }

    private void SubscribeInventory()
    {
        if (inventory != null)
        {
            inventory.OnIngredientsChanged += Refresh;
        }
    }

    private void UnsubscribeInventory()
    {
        if (inventory != null)
        {
            inventory.OnIngredientsChanged -= Refresh;
        }
    }

    public void Refresh()
    {
        ClearSlots();
        hasCraftableRecipe = false;

        if (inventory == null || itemsContainer == null) return;

        IReadOnlyList<IngredientData> rawIngredients = inventory.Ingredients;
        if (rawIngredients == null || rawIngredients.Count == 0) return;

        // Agrupar ingredientes preservando orden de aparición
        List<IngredientData> orderedIngredients = new List<IngredientData>();
        Dictionary<string, int> counts = new Dictionary<string, int>();

        for (int i = 0; i < rawIngredients.Count; i++)
        {
            IngredientData ing = rawIngredients[i];
            if (ing == null) continue;

            string key = GetIngredientKey(ing);
            if (!counts.ContainsKey(key))
            {
                counts[key] = 1;
                orderedIngredients.Add(ing);
            }
            else
            {
                counts[key]++;
            }
        }

        // Detectar ingredientes que participan en alguna receta crafteable
        HashSet<string> craftableKeys = new HashSet<string>();
        if (recipeBook != null)
        {
            List<DishFormDataSO> craftableDishes = recipeBook.GetCraftableDishes(inventory);
            hasCraftableRecipe = craftableDishes.Count > 0;

            for (int d = 0; d < craftableDishes.Count; d++)
            {
                DishFormDataSO dishForm = craftableDishes[d];
                if (dishForm == null || dishForm.RequiredIngredients == null) continue;

                for (int r = 0; r < dishForm.RequiredIngredients.Count; r++)
                {
                    IngredientData req = dishForm.RequiredIngredients[r];
                    if (req != null)
                    {
                        craftableKeys.Add(GetIngredientKey(req));
                    }
                }
            }
        }

        // Construir slots visuales
        for (int i = 0; i < orderedIngredients.Count; i++)
        {
            IngredientData ing = orderedIngredients[i];
            string key = GetIngredientKey(ing);
            int qty = counts[key];
            bool isCraftable = craftableKeys.Contains(key);

            activeSlots.Add(CreateSlotView(ing, qty, isCraftable));
        }
    }

    private IngredientSlotView CreateSlotView(IngredientData data, int count, bool isCraftable)
    {
        GameObject root = new GameObject($"Ing_{data.displayName}", typeof(RectTransform), typeof(LayoutElement));
        root.transform.SetParent(itemsContainer, false);

        RectTransform rect = root.GetComponent<RectTransform>();
        rect.sizeDelta = itemSize;

        LayoutElement layout = root.GetComponent<LayoutElement>();
        layout.preferredWidth = itemSize.x;
        layout.preferredHeight = itemSize.y;

        // Halo / brillo detrás del icono si participa en una receta crafteable
        GameObject glowObj = new GameObject("Glow", typeof(RectTransform), typeof(Image));
        glowObj.transform.SetParent(root.transform, false);
        RectTransform glowRect = glowObj.GetComponent<RectTransform>();
        glowRect.anchorMin = Vector2.zero;
        glowRect.anchorMax = Vector2.one;
        glowRect.offsetMin = new Vector2(-4f, -4f);
        glowRect.offsetMax = new Vector2(4f, 4f);

        Image glowImage = glowObj.GetComponent<Image>();
        glowImage.color = craftableGlowColor;
        glowImage.raycastTarget = false;
        glowObj.SetActive(isCraftable);

        // Icono del ingrediente
        GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        iconObj.transform.SetParent(root.transform, false);
        RectTransform iconRect = iconObj.GetComponent<RectTransform>();
        iconRect.anchorMin = new Vector2(0.08f, 0.14f);
        iconRect.anchorMax = new Vector2(0.92f, 0.96f);
        iconRect.offsetMin = Vector2.zero;
        iconRect.offsetMax = Vector2.zero;

        Image iconImage = iconObj.GetComponent<Image>();
        iconImage.sprite = data.icon;
        iconImage.preserveAspect = true;
        iconImage.raycastTarget = false;
        if (data.icon == null)
        {
            iconImage.color = new Color(1f, 1f, 1f, 0.35f);
        }

        // Contador xN en esquina inferior derecha
        GameObject countObj = new GameObject("Count", typeof(RectTransform), typeof(TextMeshProUGUI));
        countObj.transform.SetParent(root.transform, false);
        RectTransform countRect = countObj.GetComponent<RectTransform>();
        countRect.anchorMin = new Vector2(0.35f, 0f);
        countRect.anchorMax = new Vector2(1.08f, 0.42f);
        countRect.offsetMin = Vector2.zero;
        countRect.offsetMax = Vector2.zero;

        TextMeshProUGUI countText = countObj.GetComponent<TextMeshProUGUI>();
        if (labelFont != null) countText.font = labelFont;
        countText.text = $"x{count}";
        countText.fontSize = 14f;
        countText.fontStyle = FontStyles.Bold;
        countText.alignment = TextAlignmentOptions.BottomRight;
        countText.color = Color.white;
        countText.outlineWidth = 0.28f;
        countText.outlineColor = Color.black;
        countText.raycastTarget = false;

        return new IngredientSlotView
        {
            root = root,
            rect = rect,
            iconImage = iconImage,
            glowImage = glowImage,
            countText = countText,
            isCraftable = isCraftable
        };
    }

    private void ClearSlots()
    {
        for (int i = 0; i < activeSlots.Count; i++)
        {
            if (activeSlots[i].root != null)
            {
                Destroy(activeSlots[i].root);
            }
        }
        activeSlots.Clear();
    }

    private static string GetIngredientKey(IngredientData ingredient)
    {
        if (ingredient == null) return string.Empty;
        return !string.IsNullOrEmpty(ingredient.id) ? ingredient.id : ingredient.name;
    }
}
