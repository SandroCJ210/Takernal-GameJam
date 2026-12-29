using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Zona de mezcla dentro del DeliveryPanel.
/// El jugador arrastra ingredientes aquí para previsualizar qué receta se obtendría
/// y pulsa el botón Craftear para crear el platillo.
/// </summary>
public class MixingZoneUI : MonoBehaviour, IDropHandler
{
    [Header("Referencias UI")]
    [SerializeField] private Transform mixedIconsContainer;
    [SerializeField] private Image previewIcon;
    [SerializeField] private TextMeshProUGUI previewNameText;
    [SerializeField] private Button craftButton;
    [SerializeField] private Button clearButton;
    [SerializeField] private Image zoneBackground;
    [SerializeField] private TMP_FontAsset labelFont;

    [Header("Colores")]
    [SerializeField] private Color idleColor = new Color(0.2f, 0.22f, 0.27f, 0.88f);
    [SerializeField] private Color matchColor = new Color(0.24f, 0.36f, 0.24f, 0.94f);

    private readonly List<IngredientData> mixedIngredients = new List<IngredientData>();
    private readonly List<GameObject> spawnedIcons = new List<GameObject>();

    private PlayerFormController playerForm;
    private DishFormDataSO matchedRecipe;
    private Action onCraftedCallback;

    public IReadOnlyList<IngredientData> MixedIngredients => mixedIngredients;

    private void Awake()
    {
        if (craftButton != null)
        {
            craftButton.onClick.AddListener(OnCraftClicked);
        }

        if (clearButton != null)
        {
            clearButton.onClick.AddListener(ClearMix);
        }
    }

    public void Setup(PlayerFormController player, Action onCrafted)
    {
        playerForm = player;
        onCraftedCallback = onCrafted;
        RefreshUI();
    }

    public void OnDrop(PointerEventData eventData)
    {
        if (eventData.pointerDrag == null) return;

        DraggableIngredientUI dragged = eventData.pointerDrag.GetComponent<DraggableIngredientUI>();
        if (dragged != null && dragged.IngredientData != null)
        {
            TryAddIngredient(dragged.IngredientData);
        }
    }

    public bool TryAddIngredient(IngredientData ingredient)
    {
        if (ingredient == null || playerForm == null || playerForm.Inventory == null) return false;

        int owned = playerForm.Inventory.CountIngredient(ingredient);
        int alreadyInMix = CountInMix(ingredient);
        if (alreadyInMix >= owned) return false;

        mixedIngredients.Add(ingredient);
        RefreshUI();
        return true;
    }

    public void RemoveIngredientAt(int index)
    {
        if (index < 0 || index >= mixedIngredients.Count) return;
        mixedIngredients.RemoveAt(index);
        RefreshUI();
    }

    public void ClearMix()
    {
        mixedIngredients.Clear();
        matchedRecipe = null;
        RefreshUI();
    }

    public int CountInMix(IngredientData ingredient)
    {
        if (ingredient == null) return 0;
        int count = 0;
        for (int i = 0; i < mixedIngredients.Count; i++)
        {
            if (IsSameIngredient(mixedIngredients[i], ingredient))
                count++;
        }
        return count;
    }

    private void OnCraftClicked()
    {
        if (matchedRecipe == null || playerForm == null) return;

        if (playerForm.TryCraftDish(matchedRecipe))
        {
            mixedIngredients.Clear();
            matchedRecipe = null;
            RefreshUI();
            onCraftedCallback?.Invoke();
        }
    }

    private void RefreshUI()
    {
        // Limpiar iconos previos
        for (int i = 0; i < spawnedIcons.Count; i++)
        {
            if (spawnedIcons[i] != null) Destroy(spawnedIcons[i]);
        }
        spawnedIcons.Clear();

        if (mixedIconsContainer != null)
        {
            for (int i = 0; i < mixedIngredients.Count; i++)
            {
                int idx = i;
                IngredientData ing = mixedIngredients[i];
                GameObject btnObj = new GameObject($"Mix_{ing.displayName}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
                btnObj.transform.SetParent(mixedIconsContainer, false);

                RectTransform btnRect = btnObj.GetComponent<RectTransform>();
                btnRect.sizeDelta = new Vector2(28f, 28f);

                LayoutElement le = btnObj.GetComponent<LayoutElement>();
                le.preferredWidth = 28f;
                le.preferredHeight = 28f;

                Image img = btnObj.GetComponent<Image>();
                img.sprite = ing.icon;
                img.preserveAspect = true;
                if (ing.icon == null) img.color = new Color(1f, 1f, 1f, 0.5f);

                Button btn = btnObj.GetComponent<Button>();
                btn.onClick.AddListener(() => RemoveIngredientAt(idx));

                spawnedIcons.Add(btnObj);
            }
        }

        matchedRecipe = FindExactMatchingRecipe();
        bool hasMatch = matchedRecipe != null && matchedRecipe.Dish != null;

        if (zoneBackground != null)
        {
            zoneBackground.color = hasMatch ? matchColor : idleColor;
        }

        if (previewIcon != null)
        {
            if (hasMatch && matchedRecipe.Dish.icon != null)
            {
                previewIcon.sprite = matchedRecipe.Dish.icon;
                previewIcon.gameObject.SetActive(true);
            }
            else
            {
                previewIcon.gameObject.SetActive(false);
            }
        }

        if (previewNameText != null)
        {
            previewNameText.text = hasMatch ? matchedRecipe.Dish.displayName : (mixedIngredients.Count > 0 ? "?" : "");
            if (labelFont != null) previewNameText.font = labelFont;
        }

        if (craftButton != null)
        {
            craftButton.interactable = hasMatch;
        }

        if (clearButton != null)
        {
            clearButton.gameObject.SetActive(mixedIngredients.Count > 0);
        }
    }

    private DishFormDataSO FindExactMatchingRecipe()
    {
        if (playerForm == null || playerForm.RecipeBook == null || mixedIngredients.Count == 0)
            return null;

        IReadOnlyList<DishFormDataSO> forms = playerForm.RecipeBook.DishForms;
        for (int i = 0; i < forms.Count; i++)
        {
            DishFormDataSO form = forms[i];
            if (form == null || form.Dish == null) continue;
            IReadOnlyList<IngredientData> req = form.RequiredIngredients;
            if (req == null || req.Count == 0) continue;

            if (MatchesIngredientsExact(req, mixedIngredients))
                return form;
        }

        return null;
    }

    private static bool MatchesIngredientsExact(IReadOnlyList<IngredientData> required, List<IngredientData> current)
    {
        if (required.Count != current.Count) return false;

        bool[] used = new bool[current.Count];
        for (int i = 0; i < required.Count; i++)
        {
            bool found = false;
            for (int j = 0; j < current.Count; j++)
            {
                if (used[j]) continue;
                if (IsSameIngredient(required[i], current[j]))
                {
                    used[j] = true;
                    found = true;
                    break;
                }
            }
            if (!found) return false;
        }

        return true;
    }

    private static bool IsSameIngredient(IngredientData a, IngredientData b)
    {
        if (a == null || b == null) return false;
        if (a == b) return true;
        if (string.IsNullOrEmpty(a.id) || string.IsNullOrEmpty(b.id)) return false;
        return a.id == b.id;
    }
}
