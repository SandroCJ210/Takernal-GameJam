using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Elemento visual de un platillo armado en la bandeja del DeliveryPanel.
/// Soporta doble interacción intuitiva:
/// - Arrastrar hacia una tarjeta de cliente para entregarlo.
/// - Mantener presionado (~0.5s) para transformarse sin perder el platillo (con cooldown).
/// </summary>
public class DeliveryDishItemUI : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler, IPointerEnterHandler
{
    [Header("Referencias UI")]
    [SerializeField] private Image iconImage;
    [SerializeField] private Image selectionBorder;
    [SerializeField] private Image holdProgressFill;
    [SerializeField] private Image cooldownOverlay;
    [SerializeField] private TextMeshProUGUI cooldownText;

    [Header("Hold to Transform")]
    [SerializeField] private float holdDuration = 0.5f;

    private DishFormDataSO dishForm;
    private PlayerFormController playerForm;
    private DraggableDishUI draggableComp;
    private Action<DishFormDataSO> onTransformTriggered;

    private bool isHolding;
    private bool triggeredDuringHold;
    private float holdTimer;

    public DishData DishData => dishForm != null ? dishForm.Dish : null;
    public DishFormDataSO DishForm => dishForm;

    private void Awake()
    {
        draggableComp = GetComponent<DraggableDishUI>();
        if (draggableComp == null) draggableComp = gameObject.AddComponent<DraggableDishUI>();
    }

    public void Setup(DishFormDataSO form, PlayerFormController player, Canvas parentCanvas, Action<DishFormDataSO> onTransform)
    {
        dishForm = form;
        playerForm = player;
        onTransformTriggered = onTransform;

        if (form == null || form.Dish == null)
        {
            gameObject.SetActive(false);
            return;
        }

        gameObject.SetActive(true);

        if (iconImage != null)
        {
            iconImage.sprite = form.Dish.icon;
            iconImage.preserveAspect = true;
            iconImage.gameObject.SetActive(form.Dish.icon != null);
        }

        if (draggableComp != null)
        {
            draggableComp.Setup(form.Dish, parentCanvas);
        }

        SetSelected(false);
        ResetHold();
        UpdateCooldownVisual();
    }

    private void Update()
    {
        UpdateCooldownVisual();

        if (!isHolding || triggeredDuringHold) return;
        if (playerForm == null || !playerForm.CanTransformToCraftedDish(dishForm))
        {
            ResetHold();
            return;
        }

        holdTimer += Time.unscaledDeltaTime;
        if (holdProgressFill != null)
        {
            holdProgressFill.fillAmount = Mathf.Clamp01(holdTimer / Mathf.Max(0.05f, holdDuration));
            holdProgressFill.gameObject.SetActive(true);
        }

        if (holdTimer >= holdDuration)
        {
            triggeredDuringHold = true;
            isHolding = false;
            if (holdProgressFill != null) holdProgressFill.gameObject.SetActive(false);
            onTransformTriggered?.Invoke(dishForm);
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        if (playerForm == null || !playerForm.CanTransformToCraftedDish(dishForm)) return;

        isHolding = true;
        triggeredDuringHold = false;
        holdTimer = 0f;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        ResetHold();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        SetSelected(false);
        ResetHold();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        SetSelected(true);
    }

    public void SetSelected(bool isSelected)
    {
        if (selectionBorder != null)
        {
            selectionBorder.gameObject.SetActive(isSelected);
        }
    }

    private void ResetHold()
    {
        isHolding = false;
        holdTimer = 0f;
        if (holdProgressFill != null)
        {
            holdProgressFill.fillAmount = 0f;
            holdProgressFill.gameObject.SetActive(false);
        }
    }

    private void UpdateCooldownVisual()
    {
        if (playerForm == null || dishForm == null)
        {
            if (cooldownOverlay != null) cooldownOverlay.gameObject.SetActive(false);
            if (cooldownText != null) cooldownText.gameObject.SetActive(false);
            return;
        }

        float cd = playerForm.GetDishTransformCooldown(dishForm);
        bool onCooldown = cd > 0.05f;

        if (cooldownOverlay != null)
        {
            cooldownOverlay.gameObject.SetActive(onCooldown);
            if (onCooldown)
            {
                cooldownOverlay.fillAmount = playerForm.GetDishTransformCooldownNormalized(dishForm);
            }
        }

        if (cooldownText != null)
        {
            cooldownText.gameObject.SetActive(onCooldown);
            if (onCooldown)
            {
                cooldownText.text = $"{Mathf.CeilToInt(cd)}s";
            }
        }
    }
}
