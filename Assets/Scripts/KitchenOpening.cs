using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;
using UnityEngine.XR;

public sealed class KitchenOpening
{
    public const string LemonTitle = "Lemon spaghetti";
    public const string SpaghettiAmount = "200 g spaghetti";
    public const string OliveOilAmount = "1 tbsp olive oil";
    public const string ParmesanAmount = "40 g Parmesan";

    private enum Page { Recipes, Scan, Cooking }

    private static readonly (string Title, string Time, string Summary, string Ingredients, string Method)[] Recipes =
    {
        (LemonTitle, "20 min  ·  2 servings", "Bright lemon, silky spaghetti, and Parmesan.",
            SpaghettiAmount + "\n1 lemon\n" + OliveOilAmount + "\n" + ParmesanAmount + "\nSalt and pepper",
            "1. Boil the spaghetti in salted water.\n2. Zest and juice the lemon.\n3. Toss with oil, lemon, and a splash of pasta water.\n4. Finish with Parmesan and pepper."),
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
    private readonly RectTransform backdrop;
    private readonly Image previous;
    private readonly Image next;
    private readonly Image select;
    private readonly Image back;
    private readonly Image start;
    private readonly Image pointer;
    private readonly Text selectLabel;
    private readonly Text title;
    private readonly Text subtitle;
    private readonly Text summary;
    private readonly Text ingredients;
    private readonly Text method;
    private readonly Text progress;
    private readonly Text scanTitle;
    private readonly Text scanInstructions;
    private readonly Text scanProgress;
    private readonly KikoCardMascot guide;
    private readonly Text[] toolLabels;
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
    private Vector3 browserPosition;
    private Vector3 scanPosition;
    private int discovered;
    private bool leftTriggerWasHeld;
    private bool rightTriggerWasHeld;
    private bool primaryWasHeld;
    private int thumbstickDirection;

    public Canvas Display { get; }
    public bool IsActive => page != Page.Cooking;
    public bool IsScanningKitchen => page == Page.Scan;
    private bool ScanComplete => discovered == tools.Length;
    public Transform ToolTarget => IsScanningKitchen && !ScanComplete ? tools[currentTool] : null;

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
        rect.sizeDelta = new Vector2(920f, 650f);
        host.SetActive(false);

        backdrop = MakeImage(rect, "Opening backdrop", Vector2.zero, new Vector2(782, 572), glass).rectTransform;
        var headerMascot = new GameObject("Kiko welcome", typeof(RectTransform), typeof(KikoCardMascot));
        Place((RectTransform)headerMascot.transform, rect, new Vector2(-322, 225), new Vector2(80, 80));
        headerMascot.transform.localScale = Vector3.one * 0.55f;
        guide = headerMascot.GetComponent<KikoCardMascot>();
        guide.Initialize(material, regular);
        MakeText(rect, "Kitchen title", "Cooking with Kiko", new Vector2(-130, 243), new Vector2(310, 36), 28, true);

        recipePage = Group("Recipe browser", rect);
        MakeImage(recipePage, "Recipe heading background", new Vector2(0, 145), new Vector2(702, 134), lavender);
        title = MakeText(recipePage, "Recipe title", "", new Vector2(0, 174), new Vector2(636, 78), 39, true);
        title.verticalOverflow = VerticalWrapMode.Overflow;
        subtitle = MakeText(recipePage, "Recipe time and portions", "", new Vector2(0, 132), new Vector2(636, 28), 22, true);
        summary = MakeText(recipePage, "Recipe description", "", new Vector2(0, 103), new Vector2(636, 26), 20);
        MakeText(recipePage, "Ingredients heading", "Ingredients", new Vector2(-189, 53), new Vector2(302, 31), 24, true);
        MakeText(recipePage, "Method heading", "Method", new Vector2(161, 53), new Vector2(372, 31), 24, true);
        ingredients = MakeText(recipePage, "Ingredients", "", new Vector2(-189, -51), new Vector2(302, 158), 23,
            alignment: TextAnchor.UpperLeft);
        method = MakeText(recipePage, "Method", "", new Vector2(161, -51), new Vector2(372, 158), 23,
            alignment: TextAnchor.UpperLeft);
        previous = Button(recipePage, "Previous recipe", "‹", new Vector2(-320, -197), new Vector2(62, 58), false, 34);
        next = Button(recipePage, "Next recipe", "›", new Vector2(320, -197), new Vector2(62, 58), false, 34);
        select = Button(recipePage, "Select recipe", "Select recipe", new Vector2(0, -197), new Vector2(360, 58), true, 24);
        selectLabel = select.GetComponentInChildren<Text>();
        progress = MakeText(recipePage, "Recipe number", "", new Vector2(0, -246), new Vector2(244, 28), 17, true,
            TextAnchor.MiddleCenter);

        toolsPage = Group("Kitchen scan", rect);
        scanTitle = MakeText(toolsPage, "Scan heading", "", new Vector2(-72, 167), new Vector2(546, 56), 39, true);
        scanInstructions = MakeText(toolsPage, "Scan instructions", "", new Vector2(0, 111), new Vector2(690, 40), 22);
        scanProgress = MakeText(toolsPage, "Detected tool count", "", new Vector2(268, 167), new Vector2(152, 32), 20, true,
            TextAnchor.MiddleRight);
        string[] toolNames = { "Pot", "Sink faucet", "Stovetop", "Measuring cup" };
        toolLabels = new Text[toolNames.Length];
        toolRows = new Image[toolNames.Length];
        for (int i = 0; i < toolNames.Length; i++)
        {
            Vector2 position = new Vector2(i % 2 == 0 ? -177f : 177f, 56f - i / 2 * 55f);
            toolRows[i] = MakeImage(toolsPage, toolNames[i] + " row", position, new Vector2(336, 44), Color.white);
            toolLabels[i] = MakeText(toolsPage, toolNames[i], toolNames[i], position,
                new Vector2(300, 36), 23, true);
        }
        back = Button(toolsPage, "Back to recipes", "‹  Back to recipes", new Vector2(-202, -62), new Vector2(277, 58), false, 22);
        start = Button(toolsPage, "Start cooking", "Start cooking", new Vector2(142, -62), new Vector2(395, 58), true, 24);

        pointer = MakeImage(rect, "Opening pointer", Vector2.zero, new Vector2(11, 11), Color.white);
        pointer.enabled = false;
        toolsPage.gameObject.SetActive(false);
        ShowRecipe();
    }

    public void AttachTo(Camera camera)
    {
        rect.SetParent(camera.transform, false);
        const float distance = 0.94f;
        Vector3 right = camera.ViewportToWorldPoint(new Vector3(0.88f, 0.5f, distance));
        Vector3 top = camera.ViewportToWorldPoint(new Vector3(0.5f, 0.86f, distance));
        float scale = Mathf.Min(0.0010f, 2f * camera.transform.InverseTransformPoint(right).x / rect.rect.width,
            2f * camera.transform.InverseTransformPoint(top).y / rect.rect.height);
        float upperEdge = camera.transform.InverseTransformPoint(
            camera.ViewportToWorldPoint(new Vector3(0.5f, 0.96f, distance))).y;
        float height = Mathf.Min(0.34f, upperEdge - 286f * scale);
        browserPosition = new Vector3(0f, height, distance);
        scanPosition = new Vector3(0f, Mathf.Min(0.50f, upperEdge - 286f * scale), distance);
        rect.localPosition = IsScanningKitchen ? scanPosition : browserPosition;
        rect.localRotation = Quaternion.identity;
        rect.localScale = Vector3.one * scale;
        Display.worldCamera = camera;
    }

    public void UpdateInput(Camera camera, OVRCameraRig rig)
    {
        pointer.enabled = false;
        if (IsScanningKitchen && !ScanComplete)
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
            clicked = page == Page.Recipes ? select : ScanComplete ? start : null;
        primaryWasHeld = primary;

        Keyboard keyboard = Keyboard.current;
        if (Application.isFocused && keyboard != null)
        {
            if (page == Page.Recipes && keyboard.leftArrowKey.wasPressedThisFrame)
                clicked = previous;
            if (page == Page.Recipes && keyboard.rightArrowKey.wasPressedThisFrame)
                clicked = next;
            if (keyboard.enterKey.wasPressedThisFrame)
                clicked = page == Page.Recipes ? select : ScanComplete ? start : null;
            if (page == Page.Scan && keyboard.escapeKey.wasPressedThisFrame)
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
        return ScanComplete && Hit(start, point) ? start : null;
    }

    private static bool Hit(Image button, Vector2 point) =>
        button.rectTransform.rect.Contains(point - button.rectTransform.anchoredPosition);

    private void Activate(Image button)
    {
        if (button == previous || button == next)
        {
            selected = (selected + Recipes.Length + (button == previous ? -1 : 1)) % Recipes.Length;
            ShowRecipe();
        }
        else if (button == select && selected == 0)
        {
            page = Page.Scan;
            recipePage.gameObject.SetActive(false);
            toolsPage.gameObject.SetActive(true);
            backdrop.anchoredPosition = new Vector2(0f, 94f);
            backdrop.sizeDelta = new Vector2(782f, 384f);
            rect.localPosition = scanPosition;
            currentTool = 0;
            discovered = 0;
            scanTargetStartedAt = Time.unscaledTime;
            guide.ShowCue(KikoCue.Thinking, Vector2.zero);
            UpdateScanDisplay();
        }
        else if (button == back)
        {
            page = Page.Recipes;
            toolsPage.gameObject.SetActive(false);
            recipePage.gameObject.SetActive(true);
            backdrop.anchoredPosition = Vector2.zero;
            backdrop.sizeDelta = new Vector2(782f, 572f);
            rect.localPosition = browserPosition;
            guide.ShowCue(KikoCue.Tip, Vector2.zero);
        }
        else if (button == start && ScanComplete)
        {
            page = Page.Cooking;
        }
    }

    private void ShowRecipe()
    {
        var recipe = Recipes[selected];
        title.text = recipe.Title;
        subtitle.text = recipe.Time;
        summary.text = recipe.Summary;
        ingredients.text = recipe.Ingredients;
        method.text = recipe.Method;
        progress.text = $"{selected + 1} / {Recipes.Length}";
        selectLabel.text = selected == 0 ? "Select recipe" : "Preview only";
        selectLabel.color = selected == 0 ? Color.white : ink;
    }

    private void UpdateScan(Camera camera)
    {
        float elapsed = Time.unscaledTime - scanTargetStartedAt;
        Vector3 target = camera.WorldToViewportPoint(tools[currentTool].position);
        bool withinScan = target.z > 0f && target.x > 0.06f && target.x < 0.94f && target.y > 0.06f && target.y < 0.94f;
        if (elapsed < 2.8f && !(elapsed >= 1.35f && withinScan))
            return;

        discovered++;
        if (ScanComplete)
        {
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
        scanTitle.text = ScanComplete ? "Kitchen mapped" : "Kiko is scanning";
        scanInstructions.text = ScanComplete ? "Kiko found the tools for lemon spaghetti."
            : "Slowly pan left and right so Kiko can find your kitchen tools.";
        scanProgress.text = $"{discovered} / {tools.Length} found";
        start.gameObject.SetActive(ScanComplete);
        for (int i = 0; i < toolRows.Length; i++)
        {
            bool mapped = i < discovered;
            bool finding = !ScanComplete && i == currentTool;
            toolRows[i].color = finding ? lavender : Color.white;
            toolLabels[i].color = mapped || finding ? navy : ink;
            if (mapped && !toolLabels[i].text.StartsWith("✓ "))
                toolLabels[i].text = "✓ " + toolLabels[i].text;
            else if (!mapped && toolLabels[i].text.StartsWith("✓ "))
                toolLabels[i].text = toolLabels[i].text.Substring(2);
        }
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
