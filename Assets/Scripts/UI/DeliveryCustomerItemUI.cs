using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Tarjeta vertical minimalista de un cliente dentro del DeliveryPanel.
/// Reutiliza Ticket.png y BARRA.png; muestra avatar, barra de paciencia y
/// resalta con color (verde/amarillo/rojo) al arrastrar un platillo encima.
/// </summary>
public class DeliveryCustomerItemUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Header("Referencias UI")]
    [SerializeField] private Image ticketBackground;
    [SerializeField] private Image avatarImage;
    [SerializeField] private Sprite[] emotionSprites;
    [SerializeField] private Image patienceFillImage;
    [SerializeField] private TextMeshProUGUI nameText;
    [SerializeField] private TextMeshProUGUI likesText;
    [SerializeField] private TextMeshProUGUI dislikesText;
    [SerializeField] private Image hoverHighlight;
    [SerializeField] private Gradient patienceGradient;

    private CustomerInstance customerInstance;
    private DeliveryPanelUI deliveryPanel;
    private DropCustomerTargetUI dropTargetComp;

    public CustomerInstance CustomerInstance => customerInstance;

    private void Awake()
    {
        dropTargetComp = GetComponent<DropCustomerTargetUI>();
        if (dropTargetComp == null) dropTargetComp = gameObject.AddComponent<DropCustomerTargetUI>();

        if (patienceGradient == null || patienceGradient.colorKeys.Length == 0)
        {
            patienceGradient = new Gradient();
            patienceGradient.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.9f, 0.2f, 0.2f), 0f),
                    new GradientColorKey(new Color(0.95f, 0.8f, 0.1f), 0.5f),
                    new GradientColorKey(new Color(0.22f, 0.85f, 0.34f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(1f, 1f)
                }
            );
        }
    }

    public void Setup(CustomerInstance instance, DeliveryPanelUI panel)
    {
        customerInstance = instance;
        deliveryPanel = panel;

        if (instance == null || instance.Data == null)
        {
            gameObject.SetActive(false);
            return;
        }

        gameObject.SetActive(true);

        if (avatarImage != null)
        {
            if (emotionSprites != null && emotionSprites.Length > 0)
            {
                avatarImage.preserveAspect = true;
                avatarImage.gameObject.SetActive(true);
            }
            else
            {
                avatarImage.sprite = instance.Data.avatar;
                avatarImage.preserveAspect = true;
                avatarImage.gameObject.SetActive(instance.Data.avatar != null);
            }
        }

        if (nameText != null)
        {
            nameText.text = instance.Data.customerName;
        }

        if (likesText != null)
        {
            likesText.text = instance.Data.likedTags != null && instance.Data.likedTags.Count > 0
                ? "<color=#4CAF50>+</color> " + string.Join(", ", instance.Data.likedTags)
                : "";
        }

        if (dislikesText != null)
        {
            dislikesText.text = instance.Data.dislikedTags != null && instance.Data.dislikedTags.Count > 0
                ? "<color=#E53935>-</color> " + string.Join(", ", instance.Data.dislikedTags)
                : "";
        }

        UpdatePatience(instance.NormalizedPatience);

        if (dropTargetComp != null)
        {
            dropTargetComp.Setup(instance, panel);
        }

        SetHoverHighlight(false, Color.clear);
    }

    public void UpdatePatience(float normalized)
    {
        float clamped = Mathf.Clamp01(normalized);
        if (patienceFillImage != null)
        {
            patienceFillImage.fillAmount = clamped;
            patienceFillImage.color = patienceGradient.Evaluate(clamped);
        }

        if (avatarImage != null && emotionSprites != null && emotionSprites.Length > 0)
        {
            int index = Mathf.Clamp(Mathf.FloorToInt((1f - clamped) * emotionSprites.Length), 0, emotionSprites.Length - 1);
            Sprite emotion = emotionSprites[index];
            if (emotion != null)
            {
                avatarImage.sprite = emotion;
                avatarImage.gameObject.SetActive(true);
            }
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (eventData.pointerDrag == null || customerInstance == null || customerInstance.Data == null) return;

        DraggableDishUI dragged = eventData.pointerDrag.GetComponent<DraggableDishUI>();
        if (dragged == null || dragged.DishData == null) return;

        int score = DeliveryManager.Instance != null
            ? DeliveryManager.Instance.CalculateSatisfactionScore(dragged.DishData, customerInstance.Data)
            : 0;

        Color tint = score > 0
            ? new Color(0.25f, 0.85f, 0.35f, 0.35f)
            : (score == 0 ? new Color(0.98f, 0.86f, 0.25f, 0.35f) : new Color(0.92f, 0.25f, 0.25f, 0.35f));

        SetHoverHighlight(true, tint);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        SetHoverHighlight(false, Color.clear);
    }

    private void SetHoverHighlight(bool active, Color color)
    {
        if (hoverHighlight != null)
        {
            hoverHighlight.gameObject.SetActive(active);
            hoverHighlight.color = color;
        }
    }
}
