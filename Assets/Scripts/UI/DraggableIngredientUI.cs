using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Permite arrastrar un ingrediente desde la barra superior del DeliveryPanel hacia la zona de mezcla.
/// </summary>
public class DraggableIngredientUI : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    private IngredientData ingredientData;
    private Canvas parentCanvas;
    private GameObject dragIconObject;
    private RectTransform dragIconRect;
    private CanvasGroup canvasGroup;

    public IngredientData IngredientData => ingredientData;

    public void Setup(IngredientData data, Canvas canvas)
    {
        ingredientData = data;
        parentCanvas = canvas;
        canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null) canvasGroup = gameObject.AddComponent<CanvasGroup>();
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (ingredientData == null) return;

        dragIconObject = new GameObject("IngredientDragPreview");
        dragIconObject.transform.SetParent(parentCanvas != null ? parentCanvas.transform : transform.root, false);
        dragIconObject.transform.SetAsLastSibling();

        Image img = dragIconObject.AddComponent<Image>();
        img.sprite = ingredientData.icon;
        img.preserveAspect = true;
        img.raycastTarget = false;
        if (ingredientData.icon == null)
        {
            img.color = new Color(1f, 0.9f, 0.6f, 0.8f);
        }

        dragIconRect = dragIconObject.GetComponent<RectTransform>();
        dragIconRect.sizeDelta = new Vector2(44f, 44f);

        if (canvasGroup != null) canvasGroup.alpha = 0.45f;

        UpdateDragPosition(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (dragIconObject != null)
        {
            UpdateDragPosition(eventData);
        }
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        CleanupDragPreview();
    }

    private void OnDisable() => CleanupDragPreview();
    private void OnDestroy() => CleanupDragPreview();

    public void CleanupDragPreview()
    {
        if (dragIconObject != null)
        {
            Destroy(dragIconObject);
            dragIconObject = null;
        }

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
        }
    }

    private void UpdateDragPosition(PointerEventData eventData)
    {
        if (dragIconRect == null) return;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            parentCanvas != null ? (RectTransform)parentCanvas.transform : (RectTransform)dragIconRect.parent,
            eventData.position,
            parentCanvas != null && parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? parentCanvas.worldCamera : null,
            out Vector2 mousePos
        );
        dragIconRect.anchoredPosition = mousePos;
    }
}
