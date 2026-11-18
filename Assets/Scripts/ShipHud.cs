using UnityEngine;
using UnityEngine.UI;

public class ShipHud : MonoBehaviour
{
    [SerializeField] Sprite healthFull;
    [SerializeField] Sprite healthEmpty;
    [SerializeField] Sprite fuelFull;
    [SerializeField] Sprite fuelEmpty;
    [SerializeField] Sprite shipIcon;

    [Tooltip("Fuel captured in the level is measured against this amount.")]
    [SerializeField] float maxFuel = 1f;

    [Tooltip("Fuel removed each second while thrust is held.")]
    [SerializeField] float fuelLostPerSecond = 0.05f;

    [SerializeField] bool buildHud = true;

    const float FillMinX = 467f / 2054f;
    const float FillMaxX = 1907f / 2054f;
    const float FillMinY = 140f / 392f;
    const float FillMaxY = 244f / 392f;

    Image healthImage;
    RectTransform fuelWindow;
    RectTransform fuelFill;
    float fuel;
    bool fuelActive = true;

    void Awake()
    {
        fuel = Mathf.Max(0f, maxFuel);
        if (buildHud) BuildHud();
        RefreshFuel();
    }

    public void ResetForEpisode()
    {
        fuel = Mathf.Max(0f, maxFuel);
        fuelActive = true;
        RefreshFuel();
        if (healthImage != null && healthFull != null)
        {
            healthImage.sprite = healthFull;
        }
    }

    void FixedUpdate()
    {
        if (!fuelActive || fuel <= 0f || fuelLostPerSecond <= 0f)
        {
            return;
        }

        Movement movement = GetComponent<Movement>();
        if (movement == null || !movement.IsApplyingThrust())
        {
            return;
        }

        fuel -= fuelLostPerSecond * Time.fixedDeltaTime;
        if (fuel > 0f)
        {
            RefreshFuel();
            return;
        }

        fuel = 0f;
        fuelActive = false;
        RefreshFuel();
        movement.enabled = false;

        CollisionHandler collisionHandler = GetComponent<CollisionHandler>();
        if (collisionHandler != null)
        {
            collisionHandler.SetFuelDepleted();
        }
    }

    public float CurrentFuel
    {
        get { return fuel; }
    }

    public float FuelFraction
    {
        get
        {
            if (maxFuel <= 0f)
            {
                return 0f;
            }

            return Mathf.Clamp01(fuel / maxFuel);
        }
    }

    public void AddFuel(float amount)
    {
        if (amount <= 0f)
        {
            return;
        }

        bool wasEmpty = fuel <= 0f;
        fuel = Mathf.Clamp(fuel + amount, 0f, Mathf.Max(0f, maxFuel));
        fuelActive = fuel > 0f;
        RefreshFuel();

        if (!wasEmpty || fuel <= 0f)
        {
            return;
        }

        Movement movement = GetComponent<Movement>();
        if (movement != null)
        {
            movement.enabled = true;
        }

        CollisionHandler collisionHandler = GetComponent<CollisionHandler>();
        if (collisionHandler != null)
        {
            collisionHandler.ClearFuelDepleted();
        }
    }

    public void ShowCrashed()
    {
        if (healthImage != null && healthEmpty != null)
        {
            healthImage.sprite = healthEmpty;
        }

        fuelActive = false;
    }

    void BuildHud()
    {
        GameObject canvasObject = new GameObject("Ship Hud");
        canvasObject.transform.SetParent(transform, false);

        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;

        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        float barWidth = 460f;
        float barHeight = barWidth * (392f / 2054f);
        float margin = 24f;
        float gap = 10f;
        float stackHeight = barHeight * 2f + gap;
        float iconSize = stackHeight;
        float barsX = margin + iconSize + gap;

        CreateIcon(canvasObject.transform, new Vector2(margin, margin), iconSize);
        healthImage = CreateBar(canvasObject.transform, "Health Bar", healthFull, new Vector2(barsX, margin + barHeight + gap), barWidth, barHeight);
        RectTransform fuelBar = CreateBar(canvasObject.transform, "Fuel Bar", fuelEmpty, new Vector2(barsX, margin), barWidth, barHeight).rectTransform;
        BuildFuelFill(fuelBar);
    }

    Image CreateBar(Transform parent, string name, Sprite sprite, Vector2 anchoredPosition, float width, float height)
    {
        GameObject barObject = new GameObject(name);
        barObject.transform.SetParent(parent, false);

        RectTransform rect = barObject.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.zero;
        rect.pivot = Vector2.zero;
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = new Vector2(width, height);

        Image image = barObject.AddComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        return image;
    }

    void CreateIcon(Transform parent, Vector2 anchoredPosition, float size)
    {
        GameObject iconObject = new GameObject("Ship Icon");
        iconObject.transform.SetParent(parent, false);

        RectTransform rect = iconObject.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.zero;
        rect.pivot = Vector2.zero;
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = new Vector2(size, size);

        Image image = iconObject.AddComponent<Image>();
        image.sprite = shipIcon;
        image.preserveAspect = true;
        image.raycastTarget = false;
    }

    void BuildFuelFill(RectTransform fuelBar)
    {
        GameObject maskObject = new GameObject("Fuel Fill Mask");
        maskObject.transform.SetParent(fuelBar, false);
        fuelWindow = maskObject.AddComponent<RectTransform>();
        fuelWindow.offsetMin = Vector2.zero;
        fuelWindow.offsetMax = Vector2.zero;
        maskObject.AddComponent<RectMask2D>();

        GameObject fillObject = new GameObject("Fuel Fill");
        fillObject.transform.SetParent(fuelWindow, false);
        fuelFill = fillObject.AddComponent<RectTransform>();
        fuelFill.offsetMin = Vector2.zero;
        fuelFill.offsetMax = Vector2.zero;
        Image fillImage = fillObject.AddComponent<Image>();
        fillImage.sprite = fuelFull;
        fillImage.raycastTarget = false;
    }

    void RefreshFuel()
    {
        if (fuelWindow == null || fuelFill == null)
        {
            return;
        }

        float amount = maxFuel <= 0f ? 0f : Mathf.Clamp01(fuel / maxFuel);
        float maxX = Mathf.Lerp(FillMinX, FillMaxX, amount);
        fuelWindow.anchorMin = new Vector2(FillMinX, FillMinY);
        fuelWindow.anchorMax = new Vector2(maxX, FillMaxY);

        float windowWidth = maxX - FillMinX;
        float windowHeight = FillMaxY - FillMinY;
        if (windowWidth <= 0.0001f || windowHeight <= 0.0001f)
        {
            fuelFill.gameObject.SetActive(false);
            return;
        }

        fuelFill.gameObject.SetActive(true);
        fuelFill.anchorMin = new Vector2(-FillMinX / windowWidth, -FillMinY / windowHeight);
        fuelFill.anchorMax = new Vector2((1f - FillMinX) / windowWidth, (1f - FillMinY) / windowHeight);
    }
}
