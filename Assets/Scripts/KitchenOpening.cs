using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;
using UnityEngine.XR;
#if UNITY_EDITOR
using UnityEngine.XR.OpenXR;
#endif

public sealed class KitchenOpening
{
    public const string LemonTitle = "Lemon spaghetti";
    public const string SpaghettiAmount = "200 g spaghetti";
    public const string OliveOilAmount = "1 tbsp olive oil";
    public const string ParmesanAmount = "40 g Parmesan";

    private enum Page { Recipes, ScanReady, Scanning, ScanComplete, Cooking }

    private static readonly (string Title, string Time, string Summary, string Ingredients, string Method)[] Recipes =
    {
        ("Lemon pasta", "20 min  ·  2 servings", "A bright, silky weeknight pasta.",
            SpaghettiAmount + "\n1 lemon\n" + OliveOilAmount + "\n" + ParmesanAmount + "\nSalt and pepper",
            "1. Boil pasta in salted water.\n2. Zest and juice the lemon.\n3. Toss pasta with oil, lemon and a splash of pasta water.\n4. Finish with Parmesan and pepper."),
        ("Avocado toast", "10 min  ·  2 servings", "Creamy avocado on crisp sourdough.",
            "2 slices sourdough\n1 ripe avocado\n½ lemon\nChili flakes\nSalt",
            "1. Toast the bread.\n2. Mash the avocado with lemon.\n3. Spread on the toast.\n4. Finish with salt and chili flakes."),
        ("Garden salad", "15 min  ·  2 servings", "Crisp greens and a simple dressing.",
            "2 cups mixed greens\n1 cucumber\n1 cup cherry tomatoes\n2 tbsp olive oil\n1 tbsp vinegar",
            "1. Wash the vegetables.\n2. Slice the cucumber and tomatoes.\n3. Whisk the oil and vinegar.\n4. Toss everything in a bowl.")
    };

    private readonly RectTransform rect;
    private readonly RectTransform recipePage;
    private readonly RectTransform toolsPage;
    private readonly RectTransform browserBrand;
    private readonly RectTransform browserSteps;
    private readonly RectTransform scanRecipe;
    private readonly RectTransform scanInventory;
    private readonly RectTransform scanFooter;
    private readonly RectTransform scanAction;
    private readonly RectTransform scanDetails;
    private readonly Text scanRecipeTitle;
    private readonly Text scanRecipeTime;
    private readonly Image previous;
    private readonly Image next;
    private readonly Image select;
    private readonly Image back;
    private readonly Image beginScan;
    private readonly Image start;
    private readonly Image scanTrack;
    private readonly Image scanFill;
    private readonly Image pointer;
    private readonly Text selectLabel;
    private readonly Text title;
    private readonly Text subtitle;
    private readonly Image[] recipeIndicators;
    private readonly Text ingredients;
    private readonly Text method;
    private readonly Text progress;
    private readonly Text scanTitle;
    private readonly Text scanInstructions;
    private readonly Text scanProgress;
    private readonly KikoCardMascot guide;
    private readonly Text[] toolStatuses;
    private readonly Image[] toolRows;
    private readonly Transform[] tools;
    private readonly Font regular;
    private readonly Font bold;
    private readonly Sprite shape;
    private readonly Material material;
    private readonly Color ink;
    private readonly Color navy;
    private readonly Color royal;
    private readonly Color lavender;
    private readonly Color glass;
    private Page page;
    private int selected;
    private int currentTool;
    private float scanTargetStartedAt;
    private const float DisplayDistance = 0.94f;
    private float browserScale;
    private Vector3 browserPosition;
    private int discovered;
    private bool leftTriggerWasHeld;
    private bool rightTriggerWasHeld;
    private bool primaryWasHeld;
    private int thumbstickDirection;

    public Canvas Display { get; }
    public bool IsActive => page != Page.Cooking;
    public bool IsScanningKitchen => page == Page.Scanning;
    public Transform ToolTarget => IsScanningKitchen ? tools[currentTool] : null;

    private Image PrimaryAction => page switch
    {
        Page.Recipes => select,
        Page.ScanReady => beginScan,
        Page.ScanComplete => start,
        _ => null
    };

    public KitchenOpening(Transform parent, Font fallback, Sprite shape, Material material, Transform[] tools)
    {
        this.tools = tools;
        this.shape = shape;
        this.material = material;
        regular = Resources.Load<Font>("Kiko/Nunito-SemiBold") ?? fallback;
        bold = Resources.Load<Font>("Kiko/Nunito-ExtraBold") ?? regular;

        var tokens = KikoCardMascot.ReadData("kiko-tokens");
        ink = KikoCardMascot.ColorFrom(tokens, "ink");
        navy = KikoCardMascot.ColorFrom(tokens, "navy");
        royal = KikoCardMascot.ColorFrom(tokens, "royal");
        lavender = KikoCardMascot.ColorFrom(tokens, "lavenderLight");
        glass = KikoCardMascot.ColorFrom(tokens, "bgLight");
        glass.a = 0.97f;

        var host = new GameObject("Kiko kitchen opening", typeof(RectTransform), typeof(Canvas));
        host.transform.SetParent(parent, false);
        Display = host.GetComponent<Canvas>();
        Display.renderMode = RenderMode.WorldSpace;
        Display.sortingOrder = 20;
        rect = (RectTransform)host.transform;
        rect.sizeDelta = new Vector2(1500f, 945f);
        host.SetActive(false);

        recipePage = Group("Recipe browser", rect);
        browserBrand = Group("Opening brand", recipePage);
        MakeText(browserBrand, "Wordmark", "kiko.", new Vector2(55, 0), new Vector2(110, 76), 43, true);
        browserSteps = MakeText(recipePage, "Opening steps", "01  Recipes    /    02  Scan", Vector2.zero,
            new Vector2(320, 36), 22, true, TextAnchor.MiddleRight).rectTransform;

        Color recipeSurface = glass;
        recipeSurface.a = 1f;
        MakeImage(recipePage, "Recipe surface", new Vector2(0, -9), new Vector2(810, 746), recipeSurface);
        MakeText(recipePage, "Recipe collection", "MY RECIPES   /   UPLOADED", new Vector2(0, 331),
            new Vector2(740, 27), 19, true);
        MakeImage(recipePage, "Recipe heading background", new Vector2(0, 234), new Vector2(740, 126), lavender);
        title = MakeText(recipePage, "Recipe title", "", new Vector2(0, 254), new Vector2(688, 68), 52, true);
        subtitle = MakeText(recipePage, "Recipe details", "", new Vector2(0, 209), new Vector2(688, 32), 22, true);
        MakeText(recipePage, "Ingredients heading", "INGREDIENTS", new Vector2(-222, 135), new Vector2(296, 29), 21, true);
        MakeText(recipePage, "Method heading", "METHOD", new Vector2(171, 135), new Vector2(398, 29), 21, true);
        Color divider = ink;
        divider.a = 0.19f;
        MakeImage(recipePage, "Column divider", new Vector2(-58, -18), new Vector2(2, 312), divider);
        ingredients = MakeText(recipePage, "Ingredients", "", new Vector2(-222, -38), new Vector2(296, 286), 26,
            alignment: TextAnchor.UpperLeft);
        method = MakeText(recipePage, "Method", "", new Vector2(171, -38), new Vector2(398, 286), 24,
            alignment: TextAnchor.UpperLeft);
        previous = Button(recipePage, "Previous recipe", "‹", new Vector2(-468, -3), new Vector2(80, 80), false, 48);
        next = Button(recipePage, "Next recipe", "›", new Vector2(468, -3), new Vector2(80, 80), false, 48);
        select = Button(recipePage, "Select recipe", "Select recipe  →", new Vector2(0, -306), new Vector2(740, 75), true, 30);
        selectLabel = select.GetComponentInChildren<Text>();
        progress = MakeText(recipePage, "Recipe number", "", new Vector2(-232, -224), new Vector2(276, 32), 22);
        recipeIndicators = new Image[Recipes.Length];
        for (int i = 0; i < recipeIndicators.Length; i++)
        {
            float x = (i - (recipeIndicators.Length - 1) * 0.5f) * 28f;
            recipeIndicators[i] = MakeImage(recipePage, $"Recipe indicator {i + 1}", new Vector2(x, -224),
                new Vector2(14, 14), lavender);
        }
        MakeText(recipePage, "Browse instructions", "Use the arrows to browse", new Vector2(0, -416),
            new Vector2(540, 32), 21, true, TextAnchor.MiddleCenter).color = Color.white;

        toolsPage = Group("Kitchen scan", rect);
        scanRecipe = Group("Selected recipe", toolsPage);
        MakeImage(scanRecipe, "Selected recipe surface", Vector2.zero, new Vector2(330, 200), recipeSurface);
        MakeText(scanRecipe, "Selected recipe heading", "SELECTED RECIPE", new Vector2(0, 66),
            new Vector2(286, 30), 18, true);
        scanRecipeTitle = MakeText(scanRecipe, "Selected recipe title", "", new Vector2(0, 28),
            new Vector2(286, 54), 36, true);
        scanRecipeTime = MakeText(scanRecipe, "Selected recipe details", "", new Vector2(0, -13),
            new Vector2(286, 33), 21);
        back = Button(scanRecipe, "Back to recipes", "‹  Back to recipes", new Vector2(0, -58),
            new Vector2(286, 48), false, 22);

        scanInventory = Group("Kitchen inventory", toolsPage);
        MakeImage(scanInventory, "Inventory surface", Vector2.zero, new Vector2(352, 384), recipeSurface);
        MakeText(scanInventory, "Inventory heading", "Kitchen inventory", new Vector2(-26, 150),
            new Vector2(264, 54), 29, true);
        MakeText(scanInventory, "Inventory description", "MATCHED TO YOUR RECIPE", new Vector2(0, 106),
            new Vector2(308, 29), 16, true);
        scanProgress = MakeText(scanInventory, "Detected tool count", "", new Vector2(0, 68),
            new Vector2(308, 40), 22, true);

        var mascot = new GameObject("Kiko scanning guide", typeof(RectTransform), typeof(KikoCardMascot));
        Place((RectTransform)mascot.transform, scanInventory, new Vector2(132, 150), new Vector2(76, 76));
        mascot.transform.localScale = Vector3.one * 0.55f;
        guide = mascot.GetComponent<KikoCardMascot>();
        guide.Initialize(material, regular);

        string[] toolNames = { "Pot", "Sink faucet", "Stovetop", "Measuring cup" };
        toolStatuses = new Text[toolNames.Length];
        toolRows = new Image[toolNames.Length];
        for (int i = 0; i < toolNames.Length; i++)
        {
            Vector2 position = new Vector2(0, 18f - i * 53f);
            toolRows[i] = MakeImage(scanInventory, toolNames[i] + " row", position, new Vector2(308, 45), Color.white);
            MakeText(toolRows[i].rectTransform, toolNames[i], toolNames[i], new Vector2(-54, 0),
                new Vector2(175, 34), 21, true);
            toolStatuses[i] = MakeText(toolRows[i].rectTransform, "Detection status", "", new Vector2(92, 0),
                new Vector2(95, 32), 17, true, TextAnchor.MiddleRight);
        }

        scanFooter = MakeImage(toolsPage, "Scan status surface", new Vector2(0, -379),
            new Vector2(1050, 120), recipeSurface).rectTransform;
        scanDetails = Group("Scan instructions", scanFooter);
        scanTitle = MakeText(scanDetails, "Scan heading", "", new Vector2(0, 20), new Vector2(480, 50), 32, true);
        scanInstructions = MakeText(scanDetails, "Scan instructions", "", new Vector2(0, -24),
            new Vector2(480, 52), 21);
        scanAction = Group("Scan actions", scanFooter);
        beginScan = Button(scanAction, "Start kitchen scan", "Start kitchen scan", Vector2.zero,
            new Vector2(270, 66), true, 24);
        start = Button(scanAction, "Start cooking", "Start cooking  →", Vector2.zero,
            new Vector2(270, 66), true, 24);
        scanTrack = MakeImage(scanAction, "Scan progress track", Vector2.zero, new Vector2(270, 14), lavender);
        scanFill = MakeImage(scanTrack.rectTransform, "Scan progress", Vector2.zero, new Vector2(270, 14), navy);
        scanFill.rectTransform.anchorMin = Vector2.zero;
        scanFill.rectTransform.anchorMax = Vector2.one;
        scanFill.rectTransform.offsetMin = scanFill.rectTransform.offsetMax = Vector2.zero;

        pointer = MakeImage(rect, "Opening pointer", Vector2.zero, new Vector2(11, 11), Color.white);
        pointer.enabled = false;
        toolsPage.gameObject.SetActive(false);
        ShowRecipe();
    }

    public void AttachTo(Camera camera)
    {
        rect.SetParent(camera.transform, false);
        float upperEdge = camera.transform.InverseTransformPoint(
            camera.ViewportToWorldPoint(new Vector3(0.5f, 0.96f, DisplayDistance))).y;

        float sideEdge = camera.transform.InverseTransformPoint(
            camera.ViewportToWorldPoint(new Vector3(0.96f, 0.5f, DisplayDistance))).x;
        browserScale = Mathf.Min(upperEdge / 442f, sideEdge / 523f);
        browserPosition = new Vector3(0f, 0f, DisplayDistance);
        float headerEdge = Mathf.Min(705f, sideEdge / browserScale);
#if UNITY_EDITOR
        // Frame the recipe browser within the simulator's cropped single-eye mirror.
        if (OpenXRRuntime.name == "Meta XR Simulator")
        {
            browserPosition.x = 195f * browserScale;
            browserScale *= 1.28f;
            headerEdge = 525f;
        }
#endif
        browserBrand.anchoredPosition = new Vector2(-headerEdge, 419);
        browserSteps.anchoredPosition = new Vector2(headerEdge - 160f, 419);
        scanRecipe.anchoredPosition = new Vector2(165f - headerEdge, 338);
        scanInventory.anchoredPosition = new Vector2(headerEdge - 176f, 246);
        scanFooter.sizeDelta = new Vector2(2f * headerEdge, 120);
        scanDetails.anchoredPosition = new Vector2(262f - headerEdge, 0);
        scanAction.anchoredPosition = new Vector2(headerEdge - 157f, 0);
        rect.localRotation = Quaternion.identity;
        rect.localPosition = browserPosition;
        rect.localScale = Vector3.one * browserScale;
        Display.worldCamera = camera;
    }

    public void UpdateInput(Camera camera, OVRCameraRig rig)
    {
        pointer.enabled = false;
        if (IsScanningKitchen)
            UpdateScan(camera);

        Image hovered = null;
        Image clicked = null;
        Mouse mouse = Mouse.current;
        if (Application.isFocused && mouse != null &&
            FindButton(camera.ScreenPointToRay(mouse.position.ReadValue()), out _) is Image mouseButton)
        {
            hovered = mouseButton;
            if (mouse.leftButton.wasPressedThisFrame)
                clicked = mouseButton;
        }

        UnityEngine.XR.InputDevice left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
        UnityEngine.XR.InputDevice right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        bool leftTrigger = IsTriggerHeld(left, OVRInput.Controller.LTouch);
        bool rightTrigger = IsTriggerHeld(right, OVRInput.Controller.RTouch);
        if (rig != null)
        {
            ReadPointer(GetAimRay(XRController.leftHand, rig.trackingSpace, rig.leftControllerAnchor),
                leftTrigger && !leftTriggerWasHeld, ref hovered, ref clicked);
            ReadPointer(GetAimRay(XRController.rightHand, rig.trackingSpace, rig.rightControllerAnchor),
                rightTrigger && !rightTriggerWasHeld, ref hovered, ref clicked);
        }
        leftTriggerWasHeld = leftTrigger;
        rightTriggerWasHeld = rightTrigger;

        float leftX = ReadHorizontal(left, OVRInput.Controller.LTouch);
        float rightX = ReadHorizontal(right, OVRInput.Controller.RTouch);
        float horizontal = Mathf.Abs(leftX) >= Mathf.Abs(rightX) ? leftX : rightX;
        if (Mathf.Abs(horizontal) < 0.28f)
            thumbstickDirection = 0;
        else if (Mathf.Abs(horizontal) >= 0.6f)
        {
            int direction = horizontal > 0f ? 1 : -1;
            if (page == Page.Recipes && direction != thumbstickDirection)
                clicked = direction > 0 ? next : previous;
            thumbstickDirection = direction;
        }

        bool primary = IsPrimaryHeld(left, OVRInput.RawButton.X) || IsPrimaryHeld(right, OVRInput.RawButton.A);
        if (primary && !primaryWasHeld)
            clicked = PrimaryAction;
        primaryWasHeld = primary;

        Keyboard keyboard = Keyboard.current;
        if (Application.isFocused && keyboard != null)
        {
            if (page == Page.Recipes && keyboard.leftArrowKey.wasPressedThisFrame)
                clicked = previous;
            if (page == Page.Recipes && keyboard.rightArrowKey.wasPressedThisFrame)
                clicked = next;
            if (keyboard.enterKey.wasPressedThisFrame)
                clicked = PrimaryAction;
            if (page != Page.Recipes && keyboard.escapeKey.wasPressedThisFrame)
                clicked = back;
        }

        if (page == Page.Recipes)
        {
            previous.color = hovered == previous ? lavender : Color.white;
            next.color = hovered == next ? lavender : Color.white;
            select.color = selected == 0 ? hovered == select ? royal : navy : lavender;
        }
        else
        {
            back.color = hovered == back ? lavender : Color.white;
            beginScan.color = hovered == beginScan ? royal : navy;
            start.color = hovered == start ? royal : navy;
        }
        Activate(clicked);
    }

    private static Ray? GetAimRay(XRController device, Transform trackingSpace, Transform grip)
    {
        // OpenXR and Input System can both provide an aim pose, with different wrapper types.
        InputControl aim = device?.TryGetChildControl("aimPose");
        var position = aim?.TryGetChildControl("position") as Vector3Control;
        var rotation = aim?.TryGetChildControl("rotation") as QuaternionControl;
        var tracked = aim?.TryGetChildControl("isTracked") as ButtonControl;
        if (trackingSpace != null && position != null && rotation != null && (tracked == null || tracked.isPressed))
        {
            return new Ray(trackingSpace.TransformPoint(position.ReadValue()),
                trackingSpace.TransformDirection(rotation.ReadValue() * Vector3.forward));
        }
        return grip != null ? new Ray(grip.position, grip.forward) : (Ray?)null;
    }

    private void ReadPointer(Ray? ray, bool pressed, ref Image hovered, ref Image clicked)
    {
        if (!ray.HasValue || !(FindButton(ray.Value, out Vector2 point) is Image button))
            return;

        pointer.enabled = true;
        pointer.rectTransform.anchoredPosition = point;
        hovered = button;
        if (pressed)
            clicked = button;
    }

    private static bool IsTriggerHeld(UnityEngine.XR.InputDevice device, OVRInput.Controller hand) =>
        (device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.triggerButton, out bool held) && held) ||
        (device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.trigger, out float amount) && amount >= 0.55f) ||
        OVRInput.Get(OVRInput.Button.PrimaryIndexTrigger, hand);

    private static bool IsPrimaryHeld(UnityEngine.XR.InputDevice device, OVRInput.RawButton button) =>
        (device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out bool held) && held) || OVRInput.Get(button);

    private static float ReadHorizontal(UnityEngine.XR.InputDevice device, OVRInput.Controller hand)
    {
        device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primary2DAxis, out Vector2 axis);
        float touch = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick, hand).x;
        return Mathf.Abs(axis.x) >= Mathf.Abs(touch) ? axis.x : touch;
    }

    private Image FindButton(Ray ray, out Vector2 point)
    {
        point = default;
        if (!new Plane(rect.forward, rect.position).Raycast(ray, out float distance))
            return null;

        point = rect.InverseTransformPoint(ray.GetPoint(distance));
        if (page == Page.Recipes)
        {
            if (Hit(previous, point)) return previous;
            if (Hit(next, point)) return next;
            return selected == 0 && Hit(select, point) ? select : null;
        }
        if (Hit(back, point)) return back;
        Image action = PrimaryAction;
        return action != null && Hit(action, point) ? action : null;
    }

    private bool Hit(Image button, Vector2 point) =>
        button.rectTransform.rect.Contains(button.rectTransform.InverseTransformPoint(rect.TransformPoint(point)));

    private void Activate(Image button)
    {
        if (button == previous || button == next)
        {
            selected = (selected + Recipes.Length + (button == previous ? -1 : 1)) % Recipes.Length;
            ShowRecipe();
        }
        else if (button == select && selected == 0)
        {
            page = Page.ScanReady;
            recipePage.gameObject.SetActive(false);
            toolsPage.gameObject.SetActive(true);
            var recipe = Recipes[selected];
            scanRecipeTitle.text = recipe.Title;
            scanRecipeTime.text = recipe.Time;
            guide.ShowCue(KikoCue.Tip, Vector2.zero);
            UpdateScanDisplay();
        }
        else if (button == beginScan && page == Page.ScanReady)
        {
            page = Page.Scanning;
            currentTool = 0;
            discovered = 0;
            scanTargetStartedAt = Time.unscaledTime;
            guide.ShowCue(KikoCue.Thinking, Vector2.zero);
            UpdateScanDisplay();
            UpdateScanProgress(0f);
        }
        else if (button == back)
        {
            page = Page.Recipes;
            toolsPage.gameObject.SetActive(false);
            recipePage.gameObject.SetActive(true);
        }
        else if (button == start && page == Page.ScanComplete)
        {
            page = Page.Cooking;
        }
    }

    private void ShowRecipe()
    {
        var recipe = Recipes[selected];
        title.text = recipe.Title;
        subtitle.text = $"{recipe.Time}  ·  {recipe.Summary}";
        ingredients.text = recipe.Ingredients;
        method.text = recipe.Method;
        progress.text = $"Recipe {selected + 1} of {Recipes.Length}";
        for (int i = 0; i < recipeIndicators.Length; i++)
            recipeIndicators[i].color = i == selected ? navy : lavender;
        selectLabel.text = selected == 0 ? "Select recipe  →" : "Preview only";
        selectLabel.color = selected == 0 ? Color.white : ink;
    }

    private void UpdateScan(Camera camera)
    {
        float elapsed = Time.unscaledTime - scanTargetStartedAt;
        Vector3 target = camera.WorldToViewportPoint(tools[currentTool].position);
        bool withinScan = target.z > 0f && target.x > 0.06f && target.x < 0.94f && target.y > 0.06f && target.y < 0.94f;
        const float maxScanTime = 2.8f;
        if (elapsed < maxScanTime && !(elapsed >= 1.35f && withinScan))
        {
            float fraction = (discovered + Mathf.Clamp01(elapsed / maxScanTime)) / tools.Length;
            UpdateScanProgress(fraction);
            return;
        }

        discovered++;
        if (discovered == tools.Length)
        {
            page = Page.ScanComplete;
            guide.ShowCue(KikoCue.Tip, Vector2.zero);
            guide.ReactToCompletion();
        }
        else
        {
            currentTool++;
            scanTargetStartedAt = Time.unscaledTime;
        }
        UpdateScanDisplay();
    }

    private void UpdateScanDisplay()
    {
        bool ready = page == Page.ScanReady;
        bool complete = page == Page.ScanComplete;
        scanInventory.gameObject.SetActive(!ready);
        beginScan.gameObject.SetActive(ready);
        scanTrack.gameObject.SetActive(IsScanningKitchen);
        start.gameObject.SetActive(complete);
        scanTitle.text = ready ? "Scan your kitchen" : complete ? "Kitchen mapped" : "Scanning your kitchen…";
        if (ready)
            scanInstructions.text = $"Kiko will look for the tools for {Recipes[selected].Title}.";
        else if (complete)
            scanInstructions.text = "Kiko found the tools you need.";
        scanProgress.text = $"{discovered} / {tools.Length} tools found";
        for (int i = 0; i < toolRows.Length; i++)
        {
            bool found = i < discovered;
            bool finding = IsScanningKitchen && i == currentTool;
            toolRows[i].color = finding ? lavender : found ? Color.Lerp(Color.white, lavender, 0.28f) : Color.white;
            toolStatuses[i].text = found ? "✓ Found" : finding ? "Scanning" : "Waiting";
        }
    }

    private void UpdateScanProgress(float fraction)
    {
        int percent = Mathf.FloorToInt(fraction * 100f);
        scanInstructions.text = $"{percent}%  ·  Slowly pan left and right.";
        scanFill.rectTransform.anchorMax = new Vector2(fraction, 1f);
        scanFill.enabled = percent > 0;
    }

    private RectTransform Group(string name, RectTransform parent)
    {
        var group = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        Place(group, parent, Vector2.zero, rect.sizeDelta);
        return group;
    }

    private Image Button(RectTransform parent, string name, string label, Vector2 position, Vector2 size, bool primary, int fontSize)
    {
        Image button = MakeImage(parent, name, position, size, primary ? navy : Color.white);
        var text = MakeText(button.rectTransform, "Button label", label, Vector2.zero, size - Vector2.one * 8,
            fontSize, true, TextAnchor.MiddleCenter);
        text.color = primary ? Color.white : navy;
        return button;
    }

    private Image MakeImage(RectTransform parent, string name, Vector2 position, Vector2 size, Color color)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        Place(image.rectTransform, parent, position, size);
        image.sprite = shape;
        image.type = Image.Type.Sliced;
        image.material = material;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private Text MakeText(RectTransform parent, string name, string copy, Vector2 position, Vector2 size, int fontSize,
        bool emphasized = false, TextAnchor alignment = TextAnchor.MiddleLeft)
    {
        var text = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        Place(text.rectTransform, parent, position, size);
        text.text = copy;
        text.font = emphasized ? bold : regular;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = ink;
        text.material = material;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = Mathf.Max(14, fontSize - 5);
        text.resizeTextMaxSize = fontSize;
        text.raycastTarget = false;
        return text;
    }

    private static void Place(RectTransform child, RectTransform parent, Vector2 position, Vector2 size)
    {
        child.SetParent(parent, false);
        child.anchorMin = child.anchorMax = child.pivot = new Vector2(0.5f, 0.5f);
        child.anchoredPosition = position;
        child.sizeDelta = size;
    }
}
