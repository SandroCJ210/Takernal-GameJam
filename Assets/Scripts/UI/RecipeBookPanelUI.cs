using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Panel minimalista de Recetario (tecla B / botón HUD debajo de WaveBanner).
/// Lee dinámicamente DishRecipeBookSO y muestra filas tipo:
/// [Ingrediente] x1 + [Ingrediente] x1 = [Platillo]
/// Pausa el juego mientras está abierto.
/// </summary>
public class RecipeBookPanelUI : MonoBehaviour
{
    public static RecipeBookPanelUI Instance { get; private set; }

    [Header("Referencias")]
    [SerializeField] private DishRecipeBookSO recipeBook;
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private Transform rowsContainer;
    [SerializeField] private TMP_FontAsset labelFont;

    [Header("Estilo de Fila")]
    [SerializeField] private float iconSize = 36f;
    [SerializeField] private Color symbolColor = new Color(0.22f, 0.2f, 0.18f, 1f);

    private readonly List<GameObject> spawnedRows = new List<GameObject>();

    public bool IsOpen => panelRoot != null && panelRoot.activeSelf;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        if (panelRoot != null)
        {
            panelRoot.SetActive(false);
        }
    }

    private void Update()
    {
        if (Keyboard.current == null) return;

        if (Keyboard.current.bKey.wasPressedThisFrame)
        {
            TogglePanel();
        }
        else if (IsOpen && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            ClosePanel();
        }
    }

    public void TogglePanel()
    {
        if (IsOpen) ClosePanel();
        else OpenPanel();
    }

    public void OpenPanel()
    {
        // No abrir encima del DeliveryPanel
        if (DeliveryPanelUI.Instance != null && DeliveryPanelUI.Instance.IsOpen) return;

        ResolveRecipeBook();
        RebuildRows();

        if (panelRoot != null)
        {
            panelRoot.transform.SetAsLastSibling();
            panelRoot.SetActive(true);
        }

        Time.timeScale = 0f;
    }

    public void ClosePanel()
    {
        if (panelRoot != null)
        {
            panelRoot.SetActive(false);
        }

        Time.timeScale = 1f;
    }

    private void ResolveRecipeBook()
    {
        if (recipeBook != null) return;

        PlayerFormController form = FindFirstObjectByType<PlayerFormController>();
        if (form != null)
        {
            recipeBook = form.RecipeBook;
        }
    }

    private void RebuildRows()
    {
        for (int i = 0; i < spawnedRows.Count; i++)
        {
            if (spawnedRows[i] != null) Destroy(spawnedRows[i]);
        }
        spawnedRows.Clear();

        if (recipeBook == null || rowsContainer == null) return;

        IReadOnlyList<DishFormDataSO> forms = recipeBook.DishForms;
        for (int i = 0; i < forms.Count; i++)
        {
            DishFormDataSO form = forms[i];
            if (form == null || form.Dish == null) continue;

            spawnedRows.Add(CreateRecipeRow(form));
        }
    }

    private GameObject CreateRecipeRow(DishFormDataSO form)
    {
        GameObject row = new GameObject($"Recipe_{form.Dish.displayName}", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        row.transform.SetParent(rowsContainer, false);

        RectTransform rowRect = row.GetComponent<RectTransform>();
        rowRect.sizeDelta = new Vector2(260f, iconSize + 12f);

        LayoutElement rowLE = row.GetComponent<LayoutElement>();
        rowLE.preferredHeight = iconSize + 12f;

        HorizontalLayoutGroup hlg = row.GetComponent<HorizontalLayoutGroup>();
        hlg.spacing = 6f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        // Agrupar ingredientes repetidos preservando orden
        List<IngredientData> ordered = new List<IngredientData>();
        Dictionary<string, int> counts = new Dictionary<string, int>();

        IReadOnlyList<IngredientData> req = form.RequiredIngredients;
        if (req != null)
        {
            for (int i = 0; i < req.Count; i++)
            {
                IngredientData ing = req[i];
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
        }

        for (int i = 0; i < ordered.Count; i++)
        {
            if (i > 0)
            {
                CreateSymbol(row.transform, "+", 16f);
            }

            IngredientData ing = ordered[i];
            string key = !string.IsNullOrEmpty(ing.id) ? ing.id : ing.name;
            CreateIconWithCount(row.transform, ing.icon, counts[key]);
        }

        CreateSymbol(row.transform, "=", 18f);
        CreateIconWithCount(row.transform, form.Dish.icon, 0);

        return row;
    }

    private void CreateIconWithCount(Transform parent, Sprite sprite, int count)
    {
        GameObject obj = new GameObject("Icon", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        obj.transform.SetParent(parent, false);

        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(iconSize, iconSize);

        LayoutElement le = obj.GetComponent<LayoutElement>();
        le.preferredWidth = iconSize;
        le.preferredHeight = iconSize;

        Image img = obj.GetComponent<Image>();
        img.sprite = sprite;
        img.preserveAspect = true;
        img.raycastTarget = false;
        if (sprite == null) img.color = new Color(0.5f, 0.5f, 0.5f, 0.4f);

        if (count > 0)
        {
            GameObject cObj = new GameObject("Count", typeof(RectTransform), typeof(TextMeshProUGUI));
            cObj.transform.SetParent(obj.transform, false);
            RectTransform cRect = cObj.GetComponent<RectTransform>();
            cRect.anchorMin = new Vector2(0.35f, 0f);
            cRect.anchorMax = new Vector2(1.1f, 0.45f);
            cRect.offsetMin = Vector2.zero;
            cRect.offsetMax = Vector2.zero;

            TextMeshProUGUI tmp = cObj.GetComponent<TextMeshProUGUI>();
            if (labelFont != null) tmp.font = labelFont;
            tmp.text = $"x{count}";
            tmp.fontSize = 12f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.BottomRight;
            tmp.color = Color.white;
            tmp.outlineWidth = 0.28f;
            tmp.outlineColor = Color.black;
            tmp.raycastTarget = false;
        }
    }

    private void CreateSymbol(Transform parent, string symbol, float width)
    {
        GameObject obj = new GameObject($"Sym_{symbol}", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
        obj.transform.SetParent(parent, false);

        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(width, iconSize);

        LayoutElement le = obj.GetComponent<LayoutElement>();
        le.preferredWidth = width;
        le.preferredHeight = iconSize;

        TextMeshProUGUI tmp = obj.GetComponent<TextMeshProUGUI>();
        if (labelFont != null) tmp.font = labelFont;
        tmp.text = symbol;
        tmp.fontSize = 20f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = symbolColor;
        tmp.raycastTarget = false;
    }
}
