using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR;
#if UNITY_EDITOR
using UnityEngine.XR.OpenXR;
#endif

[DefaultExecutionOrder(-60)]
public sealed class RecipeCard : MonoBehaviour
{
    private static readonly (string Title, string Detail)[] Steps =
    {
        ("Fill the pot", "Fill the pot with 500 mL of water."),
        ("Boil the water", "Set the pot on the stove. Salt the water and bring it to a rolling boil."),
        ("Add the spaghetti", "Add " + KitchenOpening.SpaghettiAmount + " to the boiling water."),
        ("Cook the spaghetti", "Cook until the spaghetti is tender with a firm bite."),
        ("Prep the lemon", "Zest and juice 1 lemon."),
        ("Save pasta water", "Scoop out a little cooking water before draining the spaghetti."),
        ("Toss the spaghetti", "Toss with " + KitchenOpening.OliveOilAmount + ", the lemon zest and juice, and a splash of pasta water."),
        ("Finish and serve", "Finish with " + KitchenOpening.ParmesanAmount + ", grated, and black pepper.")
    };

    private static readonly Color TextColor = Color.white;
    private static readonly Color SecondaryText = new Color32(255, 255, 255, 224);
    private Color buttonIdle;
    private Color buttonHover;
    private Color buttonDisabled;
    private KikoCardMascot mascot;

    [SerializeField] private Shader overlayShader;
    [SerializeField] private Canvas waterMeterCanvas;
    [SerializeField] private Canvas boilTimerCanvas;
    [SerializeField] private Vector3 viewOffset = new Vector3(0f, 0.34f, 0.58f);

    private Canvas canvas;
    private KitchenOpening opening;
    private OVROverlayCanvas openingOverlay;
    private RectTransform panel;
    private Font font;
    private Material overlayMaterial;
    private Texture2D roundedTexture;
    private Sprite roundedSprite;
    private Text progress;
    private Text title;
    private Text detail;
    private Image previous;
    private Image next;
    private Image pointer;
    private Image waterMeter;
    private Text waterAmount;
    private Text waterStatus;
    private int displayedMl = -1;
    private Image boilTimer;
    private Text boilStatus;
    private Text boilTime;
    private int displayedSeconds = -1;
    private RectTransform stepFace;
    private const float FlipDuration = 0.26f;
    private int flipTarget = -1;
    private float flipElapsed;

    public bool IsOpening => opening != null && opening.IsActive;
    public bool IsScanningKitchen => opening != null && opening.IsScanningKitchen;
    public bool IsFillStep => !IsOpening && step == 0;
    public bool IsCookingSection => step >= 1 && step <= 3;
    private bool pastaReady;
    private bool served;
    private RectTransform[] stack;
    private Camera view;
    private OVRCameraRig rig;
    private OVROverlayCanvas xrOverlay;
    private int overlaySourceLayer = -1;
    private Camera[] sceneCameras;
    private bool[] sceneCameraSourceVisibility;
    private OVROverlayCanvas waterOverlay;
    private OVROverlayCanvas boilOverlay;
    private Canvas prepTip;
    private OVROverlayCanvas prepOverlay;
    private Text prepHeading;
    private Image prepChip;
    private RectTransform prepShadow;
    private RectTransform prepEdge;
    private RectTransform prepBackground;
    private Text prepChipLabel;
    private Color tipNavy;
    private Color tipWarning;
    private Color tipQuestion;
    private Color tipInk;
    private KikoCardMascot stationMascot;
    private Text prepInstructions;
    private RectTransform zestDemo;
    private RectTransform tipBubble;
    private CanvasGroup tipOpacity;
    private float tipOpenedAt;
    private float tipTextChangedAt;
    private int step;
    private bool wasTriggerHeld;
    private bool waterRequested;
    private bool boilRequested;
    private bool tipWithinViewDepth;
    private Transform tipFixture;
    private Vector3 tipOffset;
    private Vector3 tipWorldPosition;
    private TipRequest pendingTip;
    private Transform requestedTool;
    private Transform highlightedTool;
    private Renderer[] toolRenderers;
    private LineRenderer toolOutline;

    private struct TipRequest
    {
        public Transform Fixture;
        public Vector3 Offset;
        public string Heading;
        public string Instructions;
        public float Hop;
        public float Stroke;
        public bool ShowBubble;
        public float Tilt;
        public KikoCue Cue;
    }

    private const float CardScale = 0.00072f;
    private const float TipScale = 0.00118f;
    private static readonly Quaternion StationAngle = Quaternion.Euler(14f, 0f, 0f);

    private void Awake()
    {
        overlayMaterial = new Material(overlayShader);
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        CreateRoundedSprite();
        var tokens = KikoCardMascot.ReadData("kiko-tokens");
        Color ink = KikoCardMascot.ColorFrom(tokens, "ink");
        Color lavender = KikoCardMascot.ColorFrom(tokens, "lavenderLight");
        Color glass = KikoCardMascot.ColorFrom(tokens, "bgLight");
        buttonIdle = KikoCardMascot.ColorFrom(tokens, "navy");
        buttonHover = KikoCardMascot.ColorFrom(tokens, "royal");
        buttonDisabled = buttonIdle;
        buttonDisabled.a = 0.38f;
        glass.a = 0.90f;
        lavender.a = 0.65f;

        GameObject container = new GameObject("Recipe Cards", typeof(RectTransform), typeof(Canvas));
        container.transform.SetParent(transform, false);
        canvas = container.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 20;
        canvas.enabled = false;
        panel = (RectTransform)container.transform;
        panel.sizeDelta = new Vector2(356, 426);

        stack = new RectTransform[2];
        stack[1] = Shape("Back card", new Vector2(18, 22), new Vector2(290, 150),
            new Color(lavender.r, lavender.g, lavender.b, 0.40f)).rectTransform;
        stack[0] = Shape("Next card", new Vector2(10, 13), new Vector2(304, 158),
            lavender).rectTransform;
        stepFace = new GameObject("Recipe step face", typeof(RectTransform)).GetComponent<RectTransform>();
        Place(stepFace, Vector2.zero, new Vector2(356, 338));
        Shape("Card edge", new Vector2(0, 5), new Vector2(320, 174), new Color32(255, 255, 255, 232)).fillCenter = false;
        Shape("Active card", new Vector2(0, 5), new Vector2(317, 171), glass);

        Label("Recipe", KitchenOpening.LemonTitle.ToUpperInvariant(), new Vector2(-61, 63), new Vector2(158, 23), 16, ink, TextAnchor.MiddleLeft);
        progress = Label("Step number", "", new Vector2(94, 63), new Vector2(96, 23), 16, ink, TextAnchor.MiddleRight);
        title = Label("Step title", "", new Vector2(0, 27), new Vector2(286, 42), 31, ink, TextAnchor.MiddleLeft);
        detail = Label("Instructions", "", new Vector2(0, -33), new Vector2(286, 88), 20, ink, TextAnchor.UpperLeft);
        int faceIndex = stepFace.GetSiblingIndex();
        while (panel.childCount > faceIndex + 1)
            panel.GetChild(faceIndex + 1).SetParent(stepFace, false);

        previous = Shape("Previous", new Vector2(-82, -108), new Vector2(150, 44), buttonIdle);
        next = Shape("Next", new Vector2(82, -108), new Vector2(150, 44), buttonIdle);
        Label("Previous label", "‹  Previous", previous.rectTransform.anchoredPosition,
            new Vector2(140, 44), 22, TextColor, TextAnchor.MiddleCenter);
        Label("Next label", "Next  ›", next.rectTransform.anchoredPosition,
            new Vector2(140, 44), 22, TextColor, TextAnchor.MiddleCenter);
        var character = new GameObject("Kiko", typeof(RectTransform), typeof(KikoCardMascot));
        Place((RectTransform)character.transform, new Vector2(0f, 106f), new Vector2(96f, 78f));
        mascot = character.GetComponent<KikoCardMascot>();
        mascot.Initialize(overlayMaterial, font);

        waterMeterCanvas = PrepareStationCanvas(waterMeterCanvas, "Water Meter Display",
            GetComponent<PotFilling>().FaucetOutlet, new Vector3(0f, 0.25f, 0.12f));
        boilTimerCanvas = PrepareStationCanvas(boilTimerCanvas, "Boil Timer Display",
            GetComponent<BoilStep>().Burner, new Vector3(0f, 0.21f, 0f));
        waterMeter = CreateStatusPanel("Water meter", waterMeterCanvas, out waterStatus, out waterAmount);
        boilTimer = CreateStatusPanel("Boil timer", boilTimerCanvas, out boilStatus, out boilTime);
        pointer = Shape("Controller pointer", Vector2.zero, new Vector2(9, 9), TextColor);
        pointer.enabled = false;
        var filling = GetComponent<PotFilling>();
        var boil = GetComponent<BoilStep>();
        opening = new KitchenOpening(transform, font, roundedSprite, overlayMaterial,
            new[] { filling.Pot, filling.FaucetOutlet, boil.Burner, boil.MeasuringCup });
        canvas.gameObject.SetActive(false);
        ShowStep();
    }

    private void OnDisable()
    {
        pendingTip = default;
        requestedTool = null;
        if (toolOutline != null)
            toolOutline.enabled = false;
        tipWithinViewDepth = false;
        tipFixture = null;
        if (canvas != null)
            canvas.gameObject.SetActive(false);
        if (opening != null)
            opening.Display.gameObject.SetActive(false);
        if (waterMeterCanvas != null)
            waterMeterCanvas.gameObject.SetActive(false);
        if (boilTimerCanvas != null)
            boilTimerCanvas.gameObject.SetActive(false);
        if (prepTip != null)
            prepTip.gameObject.SetActive(false);
        RestoreSceneCameraVisibility();
    }

    private void LateUpdate()
    {
        if (view == null)
        {
            // Use the same camera as Meta's compositor so the layer is submitted in head space.
            view = OVRManager.FindMainCamera();
            if (view == null)
                return;

            rig = view.GetComponentInParent<OVRCameraRig>();
            panel.SetParent(view.transform, false);
            // Keep the whole stack, including Kiko, inside the upper edge of the view.
            Vector3 topMargin = view.transform.InverseTransformPoint(
                view.ViewportToWorldPoint(new Vector3(0.5f, 0.975f, viewOffset.z)));
            Vector3 rightMargin = view.transform.InverseTransformPoint(
                view.ViewportToWorldPoint(new Vector3(0.96f, 0.5f, viewOffset.z)));
            float scale = Mathf.Min(CardScale, rightMargin.x * 2f / panel.rect.width);
            float cardHeight = Mathf.Min(viewOffset.y, topMargin.y - panel.rect.height * scale * 0.5f);
#if UNITY_EDITOR
            // The simulator's single-eye mirror leaves more headroom than the Unity camera projection.
            if (OpenXRRuntime.name == "Meta XR Simulator")
                cardHeight += 0.085f;
#endif
            panel.localPosition = new Vector3(rightMargin.x - panel.rect.width * scale * 0.5f,
                cardHeight, viewOffset.z);
            panel.localRotation = Quaternion.identity;
            panel.localScale = Vector3.one * scale;
            canvas.worldCamera = view;
            canvas.enabled = true;
            opening.AttachTo(view);
        }

        if (sceneCameras == null && OVRManager.isHmdPresent)
            HideOverlaySourcesFromSceneCameras();

        UnityEngine.XR.InputDevice controller = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        bool tracked = controller.TryGetFeatureValue(UnityEngine.XR.CommonUsages.isTracked, out bool isTracked) && isTracked;
        bool trigger = tracked && (controller.TryGetFeatureValue(UnityEngine.XR.CommonUsages.triggerButton, out bool pressed)
            ? pressed : OVRInput.Get(OVRInput.Button.PrimaryIndexTrigger, OVRInput.Controller.RTouch));
        Transform aim = tracked && rig != null ? rig.rightControllerAnchor : null;

        if (IsOpening)
        {
            if (!opening.Display.gameObject.activeSelf)
                opening.Display.gameObject.SetActive(true);
            if (openingOverlay == null && sceneCameras != null)
                openingOverlay = CreateOverlay(opening.Display, 2048);
            KeepOverlayReadable(openingOverlay);
            opening.UpdateInput(view, rig);
            if (!IsOpening)
            {
                GetComponent<PotFilling>().ShowOpeningTarget(null);
                opening.Display.gameObject.SetActive(false);
            }
            wasTriggerHeld = trigger;
            return;
        }

        if (!canvas.gameObject.activeSelf)
            canvas.gameObject.SetActive(true);
        if (xrOverlay == null && sceneCameras != null)
            xrOverlay = CreateOverlay(canvas, 2048);

        KeepOverlayReadable(xrOverlay);
        KeepOverlayReadable(waterOverlay);
        KeepOverlayReadable(boilOverlay);
        KeepOverlayReadable(prepOverlay);

        bool previousHit = false;
        bool nextHit = false;
        bool advance = false;
        bool goBack = false;
        Mouse mouse = Mouse.current;
        if (mouse != null && Application.isFocused &&
            HitCard(view.ScreenPointToRay(mouse.position.ReadValue()), out Vector2 mousePoint))
        {
            previousHit = previous.rectTransform.rect.Contains(mousePoint - previous.rectTransform.anchoredPosition);
            nextHit = next.rectTransform.rect.Contains(mousePoint - next.rectTransform.anchoredPosition);
            goBack = previousHit && mouse.leftButton.wasPressedThisFrame;
            advance = nextHit && mouse.leftButton.wasPressedThisFrame;
        }

        pointer.enabled = false;
        if (aim != null && HitCard(new Ray(aim.position, aim.forward), out Vector2 controllerPoint))
        {
            bool previousAimed = previous.rectTransform.rect.Contains(controllerPoint - previous.rectTransform.anchoredPosition);
            bool nextAimed = next.rectTransform.rect.Contains(controllerPoint - next.rectTransform.anchoredPosition);
            pointer.enabled = (previousAimed && step > 0) || (nextAimed && step < Steps.Length - 1);
            pointer.rectTransform.anchoredPosition = controllerPoint;
            previousHit |= previousAimed;
            nextHit |= nextAimed;
            goBack |= previousAimed && trigger && !wasTriggerHeld;
            advance |= nextAimed && trigger && !wasTriggerHeld;
        }

        wasTriggerHeld = trigger;
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && Application.isFocused)
        {
            goBack |= keyboard.pageUpKey.wasPressedThisFrame;
            advance |= keyboard.pageDownKey.wasPressedThisFrame;
        }

        if (goBack != advance && flipTarget < 0)
            BeginFlip(Mathf.Clamp(step + (advance ? 1 : -1), 0, Steps.Length - 1));

        previous.color = step == 0 ? buttonDisabled : previousHit ? buttonHover : buttonIdle;
        next.color = step == Steps.Length - 1 ? buttonDisabled : nextHit ? buttonHover : buttonIdle;
    }

    private bool HitCard(Ray ray, out Vector2 point)
    {
        point = default;
        if (!new Plane(panel.forward, panel.position).Raycast(ray, out float distance))
            return false;

        point = panel.InverseTransformPoint(ray.GetPoint(distance));
        return panel.rect.Contains(point);
    }

    private void Update()
    {
        // Apply queued station changes before Meta captures the canvas textures in Update.
        if (view != null)
        {
            if (IsOpening)
            {
                Transform target = opening.ToolTarget;
                requestedTool = GetComponent<PotFilling>().ShowOpeningTarget(target) ? null : target;
                UpdateToolHighlight();
                return;
            }

            UpdateStationDisplays();
        }

        if (flipTarget < 0)
            return;

        flipElapsed += Time.unscaledDeltaTime;
        float fraction = Mathf.Clamp01(flipElapsed / FlipDuration);
        if (fraction >= 0.5f && step != flipTarget)
        {
            step = flipTarget;
            ShowStep();
        }

        stepFace.localScale = new Vector3(Mathf.Max(0.025f, Mathf.Abs(Mathf.Cos(fraction * Mathf.PI))), 1f, 1f);
        if (fraction >= 1f)
            flipTarget = -1;
    }

    public void AdvanceAfterFilling()
    {
        if (IsFillStep)
        {
            mascot.ReactToCompletion();
            BeginFlip(1);
        }
    }

    public void AdvanceAfterBoiling() => CompleteStep(1);
    public void AdvanceAfterAddingPasta() => CompleteStep(2);

    public void FinishCookingPasta()
    {
        pastaReady = true;
        if (step == 3)
        {
            ShowStep();
            mascot.ReactToCompletion();
        }
    }

    public void ShowCookingStep(int recipeStep)
    {
        if (flipTarget == recipeStep || (flipTarget < 0 && step == recipeStep))
            return;
        mascot.ReactToCompletion();
        BeginFlip(recipeStep);
    }

    public void ShowServed()
    {
        served = true;
        ShowStep();
        mascot.ReactToCompletion();
    }

    private void CompleteStep(int completed)
    {
        if (step != completed)
            return;

        mascot.ReactToCompletion();
        BeginFlip(completed + 1);
    }

    private void BeginFlip(int target)
    {
        if (target == step)
            return;

        flipTarget = target;
        flipElapsed = 0f;
    }

    public void ShowBoilTimer(bool visible, string status, int seconds)
    {
        boilRequested = visible;
        if (!visible)
            return;

        if (boilStatus.text != status)
        {
            boilStatus.text = status;
        }
        if (displayedSeconds != seconds)
        {
            boilTime.text = $"{seconds / 60:00}:{seconds % 60:00}";
            displayedSeconds = seconds;
        }
    }

    private static Canvas PrepareStationCanvas(Canvas display, string name, Transform fixture, Vector3 offset)
    {
        if (display == null)
            display = new GameObject(name, typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();

        var rect = (RectTransform)display.transform;
        rect.SetParent(fixture.parent, false);
        rect.SetPositionAndRotation(fixture.position + offset, StationAngle);
        rect.localScale = Vector3.one * 0.00135f;
        rect.sizeDelta = new Vector2(268, 54);
        display.renderMode = RenderMode.WorldSpace;
        return display;
    }

    public void ShowPrepTip(Transform fixture, Vector3 offset, string heading, string instructions,
        float hop = -1f, float stroke = 0f, bool showBubble = true, float tilt = 0f, KikoCue cue = KikoCue.Tip)
    {
        pendingTip = new TipRequest
        {
            Fixture = fixture,
            Offset = offset,
            Heading = heading,
            Instructions = instructions,
            Hop = hop,
            Stroke = stroke,
            ShowBubble = showBubble,
            Tilt = tilt,
            Cue = cue
        };
    }

    private void UpdateStationDisplays()
    {
        // Gameplay can replace or clear a tip during a step transition. Submit the final request once.
        TipRequest tip = pendingTip;
        pendingTip = default;
        RenderPrepTip(tip);

        SetStatusVisible(waterMeterCanvas, ref waterOverlay,
            waterRequested && view.WorldToViewportPoint(waterMeterCanvas.transform.position).z > 0.20f);
        SetStatusVisible(boilTimerCanvas, ref boilOverlay, boilRequested);
        UpdateToolHighlight();
    }

    private void RenderPrepTip(TipRequest tip)
    {
        Transform fixture = tip.Fixture;
        if (fixture != tipFixture || tip.Offset != tipOffset)
        {
            tipFixture = fixture;
            tipOffset = tip.Offset;
            if (fixture != null)
                tipWorldPosition = fixture.position + tip.Offset + Vector3.forward * 0.08f;
            if (tipBubble != null)
                tipBubble.gameObject.SetActive(false);
        }

        float hop = tip.Hop;
        float depth = Vector3.Dot(tipWorldPosition - view.transform.position, view.transform.forward);
        tipWithinViewDepth = fixture != null && depth > (tipWithinViewDepth ? 0.20f : 0.30f);
        mascot.gameObject.SetActive(!tipWithinViewDepth);
        if (!tipWithinViewDepth)
        {
            if (prepTip != null)
                SetStatusVisible(prepTip, ref prepOverlay, false);
            if (tipBubble != null)
                tipBubble.gameObject.SetActive(false);
            return;
        }

        if (prepTip == null)
        {
            prepTip = PrepareStationCanvas(null, "Kiko at the station", fixture, Vector3.zero);
            var rect = (RectTransform)prepTip.transform;
            rect.SetParent(transform, false);
            rect.sizeDelta = new Vector2(490, 680);
            var tokens = KikoCardMascot.ReadData("kiko-tokens");
            Color glass = KikoCardMascot.ColorFrom(tokens, "bgLight");
            glass.a = 0.94f;
            tipInk = KikoCardMascot.ColorFrom(tokens, "ink");
            tipNavy = KikoCardMascot.ColorFrom(tokens, "navy");
            tipWarning = KikoCardMascot.ColorFrom(tokens, "warning");
            tipQuestion = KikoCardMascot.ColorFrom(tokens, "lavender");
            CreateTipBubble(rect, glass);
            var guide = new GameObject("Kiko demonstrates the technique", typeof(RectTransform), typeof(KikoCardMascot));
            zestDemo = (RectTransform)guide.transform;
            Place(zestDemo, new Vector2(0f, 48f), new Vector2(70f, 70f), rect);
            stationMascot = guide.GetComponent<KikoCardMascot>();
            stationMascot.Initialize(overlayMaterial, font);
        }

        prepTip.transform.SetPositionAndRotation(tipWorldPosition, StationAngle);
        prepTip.transform.localScale = Vector3.one * TipScale;
        // Only the character moves. Never translate an active text overlay across the view.
        float landingHop = hop >= 0f ? Mathf.Sin(Mathf.Clamp01(hop) * Mathf.PI) : 0f;
        Vector2 kikoPosition = new Vector2(-114f, 59f + 24f * landingHop - 14f * tip.Stroke);
        zestDemo.localScale = Vector3.one * 0.62f;

        RenderTipBubble(tip);
        Vector3 toolPosition = requestedTool != null ? requestedTool.position : fixture.position + tip.Offset;
        Vector3 toolInCanvas = prepTip.transform.InverseTransformPoint(toolPosition);
        Vector2 gaze = (Vector2)toolInCanvas - kikoPosition;
        stationMascot.ShowCue(tip.Cue, gaze);
        zestDemo.anchoredPosition = kikoPosition;
        zestDemo.localRotation = Quaternion.Euler(0f, 0f, tip.Tilt);
        SetStatusVisible(prepTip, ref prepOverlay, true);
    }

    public void HighlightTool(Transform tool) => requestedTool = tool;

    private void UpdateToolHighlight()
    {
        Transform tool = requestedTool;
        requestedTool = null;
        if (tool == null)
        {
            if (toolOutline != null)
                toolOutline.enabled = false;
            return;
        }

        if (toolOutline == null)
        {
            var outline = new GameObject("Cooking tool highlight");
            outline.transform.SetParent(transform, false);
            toolOutline = outline.AddComponent<LineRenderer>();
            toolOutline.sharedMaterial = GetComponent<PotFilling>().GuideMaterial;
            toolOutline.loop = true;
            toolOutline.positionCount = 32;
            toolOutline.widthMultiplier = 0.004f;
            toolOutline.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            toolOutline.receiveShadows = false;
        }
        if (highlightedTool != tool)
        {
            highlightedTool = tool;
            toolRenderers = tool.GetComponentsInChildren<Renderer>();
        }
        if (toolRenderers.Length == 0)
        {
            toolOutline.enabled = false;
            return;
        }

        Bounds bounds = toolRenderers[0].bounds;
        foreach (Renderer part in toolRenderers)
            if (part.enabled && part.gameObject.activeInHierarchy)
                bounds.Encapsulate(part.bounds);
        Vector3 center = new Vector3(bounds.center.x, bounds.max.y + 0.006f, bounds.center.z);
        for (int i = 0; i < toolOutline.positionCount; i++)
        {
            float angle = 2f * Mathf.PI * i / toolOutline.positionCount;
            toolOutline.SetPosition(i, center + new Vector3(
                (bounds.extents.x + 0.012f) * Mathf.Cos(angle), 0f,
                (bounds.extents.z + 0.012f) * Mathf.Sin(angle)));
        }
        toolOutline.enabled = true;
    }

    private void CreateTipBubble(RectTransform parent, Color glass)
    {
        tipBubble = (RectTransform)new GameObject("Technique tip", typeof(RectTransform), typeof(CanvasGroup)).transform;
        Place(tipBubble, new Vector2(-114f, 112f), Vector2.zero, parent);
        tipOpacity = tipBubble.GetComponent<CanvasGroup>();
        Color shadow = tipInk;
        shadow.a = 0.18f;
        Image shadowImage = Shape("Tip shadow", new Vector2(119f, 67f), new Vector2(350f, 149f), shadow, tipBubble);
        shadowImage.material = overlayMaterial;
        prepShadow = shadowImage.rectTransform;
        Image tail = Shape("Bubble tail", new Vector2(0f, 1f), new Vector2(17f, 17f), glass, tipBubble);
        tail.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        tail.material = overlayMaterial;
        Image edge = Shape("Tip edge", new Vector2(114f, 75f), new Vector2(350f, 150f),
            new Color(1f, 1f, 1f, 0.95f), tipBubble);
        edge.material = overlayMaterial;
        prepEdge = edge.rectTransform;
        Image background = Shape("Tip glass", new Vector2(114f, 75f), new Vector2(346f, 146f), glass, tipBubble);
        background.material = overlayMaterial;
        prepBackground = background.rectTransform;
        prepChip = Shape("Tip cue chip", new Vector2(-108f, 49f), new Vector2(102f, 25f), tipNavy, background.rectTransform);
        prepChip.material = overlayMaterial;
        prepChipLabel = Label("Cue", "", Vector2.zero, new Vector2(102f, 24f), 15,
            Color.white, TextAnchor.MiddleCenter, prepChip.rectTransform);
        prepHeading = Label("Tip heading", "", new Vector2(0f, 21f), new Vector2(310f, 28f), 21,
            tipInk, TextAnchor.MiddleLeft, background.rectTransform);
        prepInstructions = Label("Tip instructions", "", new Vector2(0f, -32f), new Vector2(310f, 74f), 17,
            tipInk, TextAnchor.UpperLeft, background.rectTransform);
        prepInstructions.fontStyle = FontStyle.Bold;
        prepChipLabel.material = prepHeading.material = prepInstructions.material = overlayMaterial;
        tipBubble.gameObject.SetActive(false);
    }

    private void RenderTipBubble(TipRequest tip)
    {
        if (!tip.ShowBubble)
        {
            tipBubble.gameObject.SetActive(false);
            return;
        }

        (string label, Color color) = tip.Cue switch
        {
            KikoCue.LookHere => ($"✦ Step {step + 1}", tipNavy),
            KikoCue.Careful => ("! Careful", tipWarning),
            KikoCue.Unsure => ("? Check", tipQuestion),
            _ => ("✦ Tip", tipNavy)
        };
        prepChip.color = color;
        prepChipLabel.color = tip.Cue == KikoCue.Careful || tip.Cue == KikoCue.Unsure ? tipInk : Color.white;
        if (prepChipLabel.text != label)
            prepChipLabel.text = label;

        float now = Time.unscaledTime;
        bool opening = !tipBubble.gameObject.activeSelf;
        if (opening)
            tipOpenedAt = now;
        tipBubble.gameObject.SetActive(true);
        if (prepHeading.text != tip.Heading || prepInstructions.text != tip.Instructions)
        {
            prepHeading.text = tip.Heading;
            prepInstructions.text = tip.Instructions;
            FitTipText();
            tipTextChangedAt = opening ? now - 0.2f : now;
        }

        float time = now - tipOpenedAt;
        float springTime = Mathf.Max(0f, time - 0.15f);
        const float decay = 5.5f;
        const float frequency = 11.39f;
        float spring = 1f - Mathf.Exp(-decay * springTime) *
            (Mathf.Cos(frequency * springTime) + decay / frequency * Mathf.Sin(frequency * springTime));
        tipBubble.localScale = Vector3.one * (0.4f + 0.6f * spring);
        tipOpacity.alpha = Mathf.Clamp01(springTime / 0.17f);
        tipBubble.anchoredPosition = new Vector2(-114f, 112f + 3f * Mathf.Sin(time * 2f * Mathf.PI / 2.6f));
        float reveal = Mathf.Clamp01((now - tipTextChangedAt) / 0.20f);
        Color textColor = tipInk;
        textColor.a = Mathf.Lerp(0.35f, 1f, reveal);
        prepHeading.color = prepInstructions.color = textColor;
        prepInstructions.rectTransform.anchoredPosition = new Vector2(0f, -36f + 4f * reveal);
    }

    private void FitTipText()
    {
        const float baseBodyHeight = 74f;
        const float maxBodyHeight = 100f;
        const float lineClearance = 7f;

        prepHeading.fontSize = 21;
        while (prepHeading.fontSize > 12 && prepHeading.preferredWidth > prepHeading.rectTransform.rect.width)
            prepHeading.fontSize--;

        prepInstructions.fontSize = 17;
        float preferredBodyHeight = Mathf.Ceil(prepInstructions.preferredHeight) + lineClearance;
        while (prepInstructions.fontSize > 12 && preferredBodyHeight > maxBodyHeight)
        {
            prepInstructions.fontSize--;
            preferredBodyHeight = Mathf.Ceil(prepInstructions.preferredHeight) + lineClearance;
        }

        float bodyHeight = Mathf.Max(baseBodyHeight, preferredBodyHeight);
        float extra = bodyHeight - baseBodyHeight;
        float lift = extra * 0.5f;
        prepInstructions.rectTransform.sizeDelta = new Vector2(310f, bodyHeight);
        prepChip.rectTransform.anchoredPosition = new Vector2(-108f, 49f + lift);
        prepHeading.rectTransform.anchoredPosition = new Vector2(0f, 21f + lift);
        prepShadow.sizeDelta = new Vector2(350f, 149f + extra);
        prepShadow.anchoredPosition = new Vector2(119f, 67f + lift);
        prepEdge.sizeDelta = new Vector2(350f, 150f + extra);
        prepEdge.anchoredPosition = new Vector2(114f, 75f + lift);
        prepBackground.sizeDelta = new Vector2(346f, 146f + extra);
        prepBackground.anchoredPosition = new Vector2(114f, 75f + lift);
    }

    private Image CreateStatusPanel(string name, Canvas stationCanvas, out Text status, out Text value)
    {
        stationCanvas.gameObject.SetActive(false);
        return CreateStatusPanel(name, (RectTransform)stationCanvas.transform, Vector2.zero, out status, out value);
    }

    private Image CreateStatusPanel(string name, RectTransform display, Vector2 position, out Text status, out Text value)
    {
        Image background = Shape(name, position, new Vector2(268, 54),
            new Color32(0, 0, 0, 206), display);
        status = Label(name + " status", "", new Vector2(0, 13), new Vector2(254, 20), 16,
            SecondaryText, TextAnchor.MiddleCenter, background.rectTransform);
        value = Label(name + " value", "", new Vector2(0, -9), new Vector2(254, 26), 22,
            TextColor, TextAnchor.MiddleCenter, background.rectTransform);
        background.material = overlayMaterial;
        status.material = overlayMaterial;
        value.material = overlayMaterial;
        return background;
    }

    private void SetStatusVisible(Canvas station, ref OVROverlayCanvas overlay, bool visible)
    {
        if (station.gameObject.activeSelf != visible)
            station.gameObject.SetActive(visible);
        if (!visible || sceneCameras == null)
            return;

        if (overlay == null)
            overlay = CreateOverlay(station, 512);
        KeepOverlayReadable(overlay);
    }

    private void HideOverlaySourcesFromSceneCameras()
    {
        overlaySourceLayer = LayerMask.NameToLayer("Kitchen UI Overlay Source");
        if (overlaySourceLayer < 0)
            return;

        // The SDK temporarily moves its source graphics to its own capture layer.
        // Keep the source graphics out of the eye cameras between captures.
        sceneCameras = rig != null ? rig.GetComponentsInChildren<Camera>(true) : new[] { view };
        sceneCameraSourceVisibility = new bool[sceneCameras.Length];
        int mask = 1 << overlaySourceLayer;
        for (int i = 0; i < sceneCameras.Length; i++)
        {
            // An existing overlay can have its own offscreen camera under the rig.
            if (sceneCameras[i].GetComponentInParent<OVROverlayCanvas>() != null)
                continue;
            sceneCameraSourceVisibility[i] = (sceneCameras[i].cullingMask & mask) != 0;
            sceneCameras[i].cullingMask &= ~mask;
        }
    }

    private void RestoreSceneCameraVisibility()
    {
        if (sceneCameras == null)
            return;

        int mask = 1 << overlaySourceLayer;
        for (int i = 0; i < sceneCameras.Length; i++)
            if (sceneCameras[i] != null && sceneCameraSourceVisibility[i])
                sceneCameras[i].cullingMask |= mask;
        sceneCameras = null;
        sceneCameraSourceVisibility = null;
    }

    private OVROverlayCanvas CreateOverlay(Canvas source, int maxTextureSize)
    {
        foreach (Transform child in source.GetComponentsInChildren<Transform>(true))
            child.gameObject.layer = overlaySourceLayer;

        var overlay = source.gameObject.AddComponent<OVROverlayCanvas>();
        overlay.rectTransform = (RectTransform)source.transform;
        overlay.compositionMode = OVROverlayCanvas.CompositionMode.DepthTested;
        overlay.maxTextureSize = maxTextureSize;
        return overlay;
    }

    private static void KeepOverlayReadable(OVROverlayCanvas overlay)
    {
        if (overlay != null && overlay.Overlay != null)
            overlay.Overlay.noDepthBufferTesting = true;
    }

    public void ShowWaterMeter(bool visible, bool filling, int milliliters, int capacity)
    {
        waterRequested = visible;
        if (!visible)
            return;

        string status = milliliters >= capacity ? "POT FILLED" : filling ? "FILLING" : "PLACE UNDER FAUCET";
        if (waterStatus.text != status)
            waterStatus.text = status;
        if (displayedMl != milliliters)
        {
            waterAmount.text = $"{milliliters} / {capacity} mL";
            displayedMl = milliliters;
        }
    }

    private void ShowStep()
    {
        mascot.ShowRecipeStep(step, pastaReady);
        progress.text = $"{step + 1} / {Steps.Length}";
        bool finished = step == 3 && pastaReady;
        title.text = finished ? "Pasta is ready" : Steps[step].Title;
        detail.text = finished ? "Check for a firm bite. Save a splash of cooking water, then drain the spaghetti." : Steps[step].Detail;
        if (served && step == Steps.Length - 1)
        {
            title.text = "Ready to serve";
            detail.text = "Serve the lemon spaghetti warm.";
        }
        for (int i = 0; i < stack.Length; i++)
            stack[i].gameObject.SetActive(step + i + 1 < Steps.Length);
    }

    private Image Shape(string name, Vector2 position, Vector2 size, Color color, RectTransform parent = null)
    {
        var item = new GameObject(name, typeof(RectTransform), typeof(Image));
        Place((RectTransform)item.transform, position, size, parent);
        Image image = item.GetComponent<Image>();
        image.sprite = roundedSprite;
        if (parent == null)
            image.material = overlayMaterial;
        image.type = Image.Type.Sliced;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private Text Label(string name, string value, Vector2 position, Vector2 size,
        int fontSize, Color color, TextAnchor alignment, RectTransform parent = null)
    {
        var item = new GameObject(name, typeof(RectTransform), typeof(Text));
        Place((RectTransform)item.transform, position, size, parent);
        Text label = item.GetComponent<Text>();
        label.font = font;
        if (parent == null)
            label.material = overlayMaterial;
        label.text = value;
        label.fontSize = fontSize;
        label.fontStyle = alignment == TextAnchor.UpperLeft ? FontStyle.Normal : FontStyle.Bold;
        label.alignment = alignment;
        label.color = color;
        label.raycastTarget = false;
        return label;
    }

    private void Place(RectTransform item, Vector2 position, Vector2 size, RectTransform parent = null)
    {
        item.SetParent(parent != null ? parent : panel, false);
        item.anchorMin = item.anchorMax = item.pivot = new Vector2(0.5f, 0.5f);
        item.anchoredPosition = position;
        item.sizeDelta = size;
    }

    private void CreateRoundedSprite()
    {
        const int size = 48;
        const int radius = 15;
        roundedTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        roundedTexture.wrapMode = TextureWrapMode.Clamp;
        Color32[] pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(0f, Mathf.Abs(x + 0.5f - size * 0.5f) - (size * 0.5f - radius));
                float dy = Mathf.Max(0f, Mathf.Abs(y + 0.5f - size * 0.5f) - (size * 0.5f - radius));
                byte alpha = (byte)(255 * Mathf.Clamp01(radius + 0.5f - Mathf.Sqrt(dx * dx + dy * dy)));
                pixels[y * size + x] = new Color32(255, 255, 255, alpha);
            }
        }

        roundedTexture.SetPixels32(pixels);
        roundedTexture.Apply(false, true);
        roundedSprite = Sprite.Create(roundedTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
            100f, 0, SpriteMeshType.FullRect, Vector4.one * radius);
    }

    private void OnDestroy()
    {
        if (canvas != null)
            Destroy(canvas.gameObject);
        if (opening != null && opening.Display != null)
            Destroy(opening.Display.gameObject);
        if (waterMeter != null)
            Destroy(waterMeter.gameObject);
        if (boilTimer != null)
            Destroy(boilTimer.gameObject);
        Destroy(overlayMaterial);
        Destroy(roundedSprite);
        Destroy(roundedTexture);
    }
}
