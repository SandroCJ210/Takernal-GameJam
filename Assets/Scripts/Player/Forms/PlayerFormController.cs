using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

public enum PlayerFormState
{
    BaseIngredient,
    Dish
}

public enum PlayerDishEndReason
{
    Expired,
    Delivered,
    Cancelled
}

public class PlayerFormController : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private PlayerIngredientInventory inventory;
    [SerializeField] private DishRecipeBookSO recipeBook;
    [SerializeField] private PlayerCombat combat;
    [SerializeField] private AbilityController abilities;
    [SerializeField] private PlayerMovement movement;
    [SerializeField] private Transform formVisualParent;

    [Header("Forma base")]
    [SerializeField] private PlayerFormDataSO baseForm;

    private PlayerFormDataSO currentForm;
    private DishFormDataSO activeDishForm;
    private GameObject currentFormInstance;
    private float dishTimeRemaining;

    private readonly List<DishFormDataSO> craftedDishes = new List<DishFormDataSO>();
    private readonly Dictionary<string, float> dishTransformCooldowns = new Dictionary<string, float>();
    private readonly List<string> cooldownKeysBuffer = new List<string>();

    public PlayerFormState CurrentState { get; private set; } = PlayerFormState.BaseIngredient;
    public PlayerFormDataSO BaseForm => baseForm;
    public PlayerFormDataSO CurrentForm => currentForm;
    public DishFormDataSO ActiveDishForm => activeDishForm;
    public DishData CurrentDish => activeDishForm != null ? activeDishForm.Dish : null;
    public DishRecipeBookSO RecipeBook => recipeBook;
    public PlayerIngredientInventory Inventory => inventory;
    public IReadOnlyList<DishFormDataSO> CraftedDishes => craftedDishes;
    public float DishTimeRemaining => dishTimeRemaining;
    public bool IsDishFormActive => CurrentState == PlayerFormState.Dish && activeDishForm != null;

    public float DishTimeNormalized
    {
        get
        {
            if (activeDishForm == null || activeDishForm.Duration <= 0f) return 0f;
            return Mathf.Clamp01(dishTimeRemaining / activeDishForm.Duration);
        }
    }

    public event Action<PlayerFormDataSO> OnFormChanged;
    public event Action<DishFormDataSO> OnDishFormStarted;
    public event Action<DishFormDataSO, PlayerDishEndReason> OnDishFormEnded;
    public event Action OnCraftedDishesChanged;

    private void Awake()
    {
        if (inventory == null) inventory = GetComponent<PlayerIngredientInventory>();
        if (combat == null) combat = GetComponent<PlayerCombat>();
        if (abilities == null) abilities = GetComponent<AbilityController>();
        if (movement == null) movement = GetComponent<PlayerMovement>();
        if (formVisualParent == null) formVisualParent = transform;
    }

    private void Start()
    {
        if (baseForm != null)
            SetBaseForm(baseForm, true);

        if (InputHandler.Instance != null)
            InputHandler.Instance.OnUltimateRecieved += HandleUltimateInput;
    }

    private void OnDestroy()
    {
        if (InputHandler.Instance != null)
            InputHandler.Instance.OnUltimateRecieved -= HandleUltimateInput;
    }

    private void Update()
    {
        if (DeliveryPanelUI.Instance != null && DeliveryPanelUI.Instance.IsOpen) return;

        TickDishCooldowns(Time.deltaTime);

        if (!IsDishFormActive) return;
        if (activeDishForm.Duration <= 0f) return;

        dishTimeRemaining -= Time.deltaTime;
        if (dishTimeRemaining <= 0f)
            EndDishForm(PlayerDishEndReason.Expired);
    }

    private void TickDishCooldowns(float deltaTime)
    {
        if (dishTransformCooldowns.Count == 0 || deltaTime <= 0f) return;

        cooldownKeysBuffer.Clear();
        foreach (var kvp in dishTransformCooldowns)
            cooldownKeysBuffer.Add(kvp.Key);

        for (int i = 0; i < cooldownKeysBuffer.Count; i++)
        {
            string key = cooldownKeysBuffer[i];
            float remaining = dishTransformCooldowns[key] - deltaTime;
            if (remaining <= 0f)
                dishTransformCooldowns.Remove(key);
            else
                dishTransformCooldowns[key] = remaining;
        }
    }

    public bool TryCraftDish(DishFormDataSO dishForm)
    {
        if (dishForm == null || dishForm.Dish == null || inventory == null) return false;
        if (!inventory.HasIngredients(dishForm.RequiredIngredients)) return false;
        if (!inventory.ConsumeIngredients(dishForm.RequiredIngredients)) return false;

        craftedDishes.Add(dishForm);
        OnCraftedDishesChanged?.Invoke();
        return true;
    }

    public bool HasCraftedDish(DishData dish)
    {
        if (dish == null) return false;
        for (int i = 0; i < craftedDishes.Count; i++)
        {
            if (craftedDishes[i] != null && IsSameDish(craftedDishes[i].Dish, dish))
                return true;
        }
        return false;
    }

    public bool CanDeliverDish(DishData dish)
    {
        if (dish == null) return false;
        return HasCraftedDish(dish) || (IsDishFormActive && IsCurrentDish(dish));
    }

    public float GetDishTransformCooldown(DishFormDataSO dishForm)
    {
        if (dishForm == null || dishForm.Dish == null) return 0f;
        string key = GetDishKey(dishForm.Dish);
        return dishTransformCooldowns.TryGetValue(key, out float remaining) ? Mathf.Max(0f, remaining) : 0f;
    }

    public float GetDishTransformCooldownNormalized(DishFormDataSO dishForm)
    {
        if (dishForm == null || dishForm.TransformCooldown <= 0f) return 0f;
        return Mathf.Clamp01(GetDishTransformCooldown(dishForm) / dishForm.TransformCooldown);
    }

    public bool CanTransformToCraftedDish(DishFormDataSO dishForm)
    {
        if (dishForm == null || dishForm.Dish == null) return false;
        if (!craftedDishes.Contains(dishForm)) return false;
        return GetDishTransformCooldown(dishForm) <= 0f;
    }

    public bool TryTransformToCraftedDish(DishFormDataSO dishForm)
    {
        if (!CanTransformToCraftedDish(dishForm)) return false;

        if (activeDishForm != null && activeDishForm != dishForm)
        {
            EndDishForm(PlayerDishEndReason.Cancelled);
        }

        activeDishForm = dishForm;
        dishTimeRemaining = dishForm.Duration;
        CurrentState = PlayerFormState.Dish;

        if (dishForm.TransformCooldown > 0f)
        {
            dishTransformCooldowns[GetDishKey(dishForm.Dish)] = dishForm.TransformCooldown;
        }

        ApplyForm(dishForm);
        OnDishFormStarted?.Invoke(dishForm);
        OnCraftedDishesChanged?.Invoke();
        return true;
    }

    public bool ConsumeDishForDelivery(DishData dish, out DishData deliveredDish)
    {
        deliveredDish = dish;
        if (dish == null) return false;

        bool removedFromCrafted = false;
        for (int i = 0; i < craftedDishes.Count; i++)
        {
            if (craftedDishes[i] != null && IsSameDish(craftedDishes[i].Dish, dish))
            {
                deliveredDish = craftedDishes[i].Dish;
                craftedDishes.RemoveAt(i);
                removedFromCrafted = true;
                break;
            }
        }

        bool wasActive = IsDishFormActive && IsCurrentDish(dish);
        if (!removedFromCrafted && !wasActive) return false;

        // Si el jugador estaba transformado en ese platillo y no tiene otra copia, volver a forma base
        if (wasActive && !HasCraftedDish(dish))
        {
            EndDishForm(PlayerDishEndReason.Delivered);
        }

        if (removedFromCrafted)
        {
            OnCraftedDishesChanged?.Invoke();
        }

        return true;
    }

    private static string GetDishKey(DishData dish)
    {
        if (dish == null) return string.Empty;
        return !string.IsNullOrEmpty(dish.id) ? dish.id : dish.name;
    }

    public bool SetBaseForm(PlayerFormDataSO form, bool applyImmediately = false)
    {
        if (form == null || form.IsDishForm) return false;

        baseForm = form;
        if (applyImmediately || CurrentState == PlayerFormState.BaseIngredient)
            ApplyForm(baseForm);

        return true;
    }

    public bool TryTransformToDish(DishData dish)
    {
        if (recipeBook == null || dish == null) return false;

        DishFormDataSO dishForm = recipeBook.FindDishForm(dish);
        return TryTransformToDish(dishForm);
    }

    public bool CanTransformToDish(DishFormDataSO dishForm)
    {
        if (dishForm == null || dishForm.Dish == null) return false;
        if (CurrentState == PlayerFormState.Dish) return false;

        return inventory != null && inventory.HasIngredients(dishForm.RequiredIngredients);
    }

    public bool CanTransformToDish(DishData dish)
    {
        if (recipeBook == null || dish == null) return false;

        return CanTransformToDish(recipeBook.FindDishForm(dish));
    }

    public bool IsCurrentDish(DishData dish)
    {
        return IsSameDish(CurrentDish, dish);
    }

    public bool TryTransformToFirstCraftableDish()
    {
        if (CurrentState == PlayerFormState.Dish) return false;

        // 1. Reutilizar el primer platillo ya armado en DeliveryPanel que no esté en cooldown
        for (int i = 0; i < craftedDishes.Count; i++)
        {
            DishFormDataSO existing = craftedDishes[i];
            if (CanTransformToCraftedDish(existing))
                return TryTransformToCraftedDish(existing);
        }

        // 2. Opción A (conservativa): si ya hay platillos en la bandeja pero están en cooldown,
        //    no gastar ingredientes automáticamente en craftear otro.
        if (craftedDishes.Count > 0) return false;

        // 3. No hay platillos: craftear el primero disponible y transformarse registrándolo en DeliveryPanel
        if (recipeBook == null || inventory == null) return false;
        List<DishFormDataSO> craftableDishes = recipeBook.GetCraftableDishes(inventory);
        if (craftableDishes.Count == 0) return false;

        DishFormDataSO first = craftableDishes[0];
        if (!TryCraftDish(first)) return false;
        return TryTransformToCraftedDish(first);
    }

    public bool TryTransformToDish(DishFormDataSO dishForm)
    {
        if (CurrentState == PlayerFormState.Dish) return false;
        if (dishForm == null || dishForm.Dish == null) return false;

        // Reutilizar si ya está en la bandeja y disponible; si no, craftear primero para registrarlo
        if (craftedDishes.Contains(dishForm))
            return TryTransformToCraftedDish(dishForm);

        if (!TryCraftDish(dishForm)) return false;
        return TryTransformToCraftedDish(dishForm);
    }

    public bool ConsumeCurrentDishForDelivery()
    {
        DishData deliveredDish;
        return ConsumeCurrentDishForDelivery(out deliveredDish);
    }

    public bool ConsumeCurrentDishForDelivery(out DishData deliveredDish)
    {
        deliveredDish = CurrentDish;
        if (!IsDishFormActive) return false;

        EndDishForm(PlayerDishEndReason.Delivered);
        return true;
    }

    public void RevertToBaseForm()
    {
        if (CurrentState == PlayerFormState.Dish)
        {
            EndDishForm(PlayerDishEndReason.Cancelled);
            return;
        }

        if (baseForm != null)
            ApplyForm(baseForm);
    }

    private void EndDishForm(PlayerDishEndReason reason)
    {
        if (activeDishForm == null) return;

        DishFormDataSO endedDishForm = activeDishForm;
        activeDishForm = null;
        dishTimeRemaining = 0f;
        CurrentState = PlayerFormState.BaseIngredient;

        if (baseForm != null)
            ApplyForm(baseForm);

        OnDishFormEnded?.Invoke(endedDishForm, reason);
    }

    private void HandleUltimateInput()
    {
        if (DeliveryPanelUI.Instance != null && DeliveryPanelUI.Instance.IsOpen) return;
        TryTransformToFirstCraftableDish();
    }

    private void ApplyForm(PlayerFormDataSO form)
    {
        if (form == null) return;

        currentForm = form;

        if (combat != null)
        {
            combat.CancelCurrentAttack();
            combat.SetFirstAttack(form.FirstAttack);
        }

        if (abilities != null)
            abilities.ReplaceFormAbilities(form.FormAbilities);

        if (movement != null && form.OverrideMovement)
            movement.SetMovementTuning(form.Acceleration, form.MaxSpeed, form.Drag);

        ReplaceFormVisual(form);
        OnFormChanged?.Invoke(form);
    }

    private void ReplaceFormVisual(PlayerFormDataSO form)
    {
        if (currentFormInstance != null)
            Destroy(currentFormInstance);

        if (form.FormPrefab == null) return;

        currentFormInstance = Instantiate(form.FormPrefab, formVisualParent);
        currentFormInstance.transform.localPosition = Vector3.zero;
        currentFormInstance.transform.localRotation = Quaternion.identity;

        if (combat == null) return;

        Animator formAnimator = currentFormInstance.GetComponentInChildren<Animator>();
        Hitbox formHitbox = currentFormInstance.GetComponentInChildren<Hitbox>();
        combat.SetCombatReferences(formAnimator, formHitbox);

        if (movement != null)
            movement.SetAnimator(formAnimator);
    }

    private static bool IsSameDish(DishData a, DishData b)
    {
        if (a == null || b == null) return false;
        if (a == b) return true;
        if (string.IsNullOrEmpty(a.id) || string.IsNullOrEmpty(b.id)) return false;

        return a.id == b.id;
    }
}
