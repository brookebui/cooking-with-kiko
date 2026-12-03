using UnityEngine;
using UnityEngine.Rendering;
using Oculus.Interaction;
#if UNITY_EDITOR
using UnityEngine.XR.OpenXR;
#endif

[RequireComponent(typeof(RecipeCard))]
[RequireComponent(typeof(PotFilling))]
public sealed class BoilStep : MonoBehaviour
{
    private const float TotalSeconds = 300f;
    private const float PastaSeconds = TotalSeconds / 2f;
    private const float PourDuration = 0.65f;
    private const float DemoTimeScale = 15f;
    private const float BurnerPlacementRadius = 0.13f;
    private const int BubbleCount = 12;

    [SerializeField] private Transform pot;
    [SerializeField] private Transform waterSurface;
    [SerializeField] private Transform burner;
    [SerializeField] private Transform heatKnob;
    [SerializeField] private Transform pastaBox;
    [SerializeField] private Transform saltShaker;
    [SerializeField] private Transform lemon;
    [SerializeField] private Transform grater;
    [SerializeField] private Material guideMaterial;

    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    private RecipeCard recipe;
    private PotFilling filling;
    private IngredientPrep ingredients;
    private PastaFinishing finishing;
    private bool preparingLemon;
    public bool ReservesFinishingGrip => finishing != null && finishing.ReservesGrip;
    private LineRenderer burnerOutline;
    private Renderer knobRenderer;
    private Renderer burnerRenderer;
    private MaterialPropertyBlock heatTint;
    private Quaternion knobOff;
    private GameObject bubbles;
    private readonly Transform[] bubbleShapes = new Transform[BubbleCount];
    private bool heatOn;
    private enum Phase { HeatingWater, AddPasta, Pouring, CookingPasta, Done }

    private Phase phase;
    private float secondsLeft = TotalSeconds;
    private Collider boxCollider;
    private Vector3 boxRestPosition;
    private Quaternion boxRestRotation;
    private LineRenderer pastaOutline;
    private GameObject noodles;
    private Material noodleMaterial;
    private Grabbable pastaGrabbable;
    private GrabInteractable pastaInteractable;
    private bool pastaWasHeld;
    private Vector3 pourStart;
    private Quaternion pourRotation;
    private float pourElapsed;

    public Transform Burner => burner;
    public IngredientPrep Ingredients => ingredients;

    private void Awake()
    {
        recipe = GetComponent<RecipeCard>();
        filling = GetComponent<PotFilling>();
        ingredients = new IngredientPrep(recipe, saltShaker, lemon, grater, pot);
        if (pastaBox == null)
            pastaBox = pot.parent.Find("Pasta Box");
        boxCollider = pastaBox.GetComponent<Collider>();
        boxRestPosition = pastaBox.localPosition;
        boxRestRotation = pastaBox.localRotation;
        ConfigurePastaGrab();
        CreatePastaVisuals();
        finishing = new PastaFinishing(recipe, lemon, grater, pot, waterSurface, noodles.transform, filling.FaucetOutlet);
        knobOff = heatKnob.localRotation;
        knobRenderer = heatKnob.GetComponent<Renderer>();
        burnerRenderer = burner.GetComponent<Renderer>();
        heatTint = new MaterialPropertyBlock();
        heatTint.SetColor(BaseColor, new Color(0.92f, 0.28f, 0.08f));
        CreateBurnerOutline();
        CreateBubbles();
    }

    private void LateUpdate()
    {
        bool potOnBurner = filling.IsFull && IsPotOnBurner();
        bool readyForLemon = phase == Phase.Done ||
            (phase == Phase.CookingPasta && secondsLeft <= PastaSeconds - 32f);
        ingredients.Update(potOnBurner && phase == Phase.HeatingWater,
            readyForLemon, filling.IsGripHeld);
        if (!preparingLemon && readyForLemon)
        {
            preparingLemon = true;
            recipe.ShowCookingStep(4);
        }
        bool shouldHeat = potOnBurner && ingredients.IsSalted && phase != Phase.Done;
        if (heatOn != shouldHeat)
            SetHeat(shouldHeat);

        bool pastaHeld = pastaGrabbable.SelectingPointsCount > 0;
        bool pastaReleased = pastaWasHeld && !pastaHeld;
        pastaWasHeld = pastaHeld;
        switch (phase)
        {
            case Phase.HeatingWater when heatOn:
                secondsLeft = Mathf.MoveTowards(secondsLeft, PastaSeconds, Time.deltaTime * DemoTimeScale);
                if (secondsLeft == PastaSeconds)
                {
                    phase = Phase.AddPasta;
                    filling.SetPotGrabLocked(true);
                    recipe.AdvanceAfterBoiling();
                }
                break;
            case Phase.AddPasta when pastaReleased:
                if (heatOn && IsReleasedOverPot())
                {
                    phase = Phase.Pouring;
                    pourElapsed = 0f;
                    pourStart = pastaBox.position;
                    pourRotation = pastaBox.rotation;
                    boxCollider.enabled = false;
                }
                else
                {
                    RestorePastaBox();
                }
                break;
            case Phase.Pouring:
                if (!potOnBurner)
                {
                    RestorePastaBox();
                    phase = Phase.AddPasta;
                    break;
                }
                AnimatePour();
                break;
            case Phase.CookingPasta when heatOn:
                secondsLeft = Mathf.MoveTowards(secondsLeft, 0f, Time.deltaTime * DemoTimeScale);
                if (secondsLeft <= 0f)
                {
                    phase = Phase.Done;
                    SetHeat(false);
                    filling.SetPotGrabLocked(true);
                    recipe.FinishCookingPasta();
                }
                break;
        }

        finishing.Update(ingredients.IsLemonZested, phase == Phase.Done, filling.IsGripHeld);
        float warmup = 1f - (secondsLeft - PastaSeconds) / PastaSeconds;
        bool showBubbles = heatOn && warmup >= 0.12f;
        if (bubbles.activeSelf != showBubbles)
            bubbles.SetActive(showBubbles);
        if (showBubbles)
            AnimateBubbles(Mathf.Lerp(0.35f, 1f, warmup));

        pastaOutline.enabled = phase == Phase.AddPasta && potOnBurner && !pastaHeld;
        burnerOutline.enabled = filling.IsFull && recipe.IsCookingSection && !potOnBurner && phase != Phase.Done;
        string status = GetTimerStatus(potOnBurner, pastaHeld);
        recipe.ShowBoilTimer((recipe.IsCookingSection || phase == Phase.CookingPasta || phase == Phase.Done) && !finishing.HasReservedWater, status, Mathf.CeilToInt(secondsLeft));
    }

    private string GetTimerStatus(bool potOnBurner, bool pastaHeld)
    {
        if (phase == Phase.Done)
            return "PASTA READY";
        if (!filling.IsFull)
            return "FILL THE POT FIRST";
        if (!potOnBurner)
            return "SET POT ON STOVE";
        if (!ingredients.IsSalted)
            return "SALT THE WATER";
        switch (phase)
        {
            case Phase.AddPasta:
                return pastaHeld ? "POUR IN THE SPAGHETTI" : "WATER BOILING · ADD SPAGHETTI";
            case Phase.Pouring:
                return "ADDING PASTA";
            case Phase.CookingPasta:
                return "PASTA COOKING";
            default:
                return "HEATING WATER";
        }
    }

    private void ConfigurePastaGrab()
    {
        Rigidbody body = pastaBox.gameObject.AddComponent<Rigidbody>();
        body.useGravity = false;
        body.isKinematic = true;

        pastaGrabbable = pastaBox.gameObject.AddComponent<Grabbable>();
        pastaGrabbable.MaxGrabPoints = 1;
        pastaGrabbable.InjectOptionalTargetTransform(pastaBox);
        pastaGrabbable.InjectOptionalRigidbody(body);
        pastaGrabbable.InjectOptionalThrowWhenUnselected(false);

        pastaInteractable = pastaBox.gameObject.AddComponent<GrabInteractable>();
        pastaInteractable.InjectRigidbody(body);
        pastaInteractable.InjectOptionalPointableElement(pastaGrabbable);
        pastaInteractable.MaxSelectingInteractors = 1;
        pastaInteractable.UseClosestPointAsGrabSource = true;
#if UNITY_EDITOR
        if (OpenXRRuntime.name == "Meta XR Simulator")
        {
            pastaInteractable.UseClosestPointAsGrabSource = false;
            pastaInteractable.InjectOptionalGrabSource(pastaBox);
        }
#endif
    }

    public GrabInteractable FindPastaCandidate(Transform hand, Transform carryTarget)
    {
        if (phase != Phase.AddPasta || !heatOn)
            return null;
        if (carryTarget != null && (carryTarget.position - pastaBox.position).sqrMagnitude <= 0.30f)
            return pastaInteractable;
        if ((boxCollider.ClosestPoint(hand.position) - hand.position).sqrMagnitude <= 0.04f)
            return pastaInteractable;

        return Physics.Raycast(hand.position, hand.forward, out RaycastHit hit, 1.5f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.collider == boxCollider
            ? pastaInteractable : null;
    }

    private bool IsReleasedOverPot()
    {
        Vector3 offset = pot.InverseTransformPoint(pastaBox.position);
        return offset.x * offset.x + offset.z * offset.z <= 0.115f * 0.115f &&
               offset.y >= 0.145f && offset.y <= 0.50f;
    }

    private void AnimatePour()
    {
        pourElapsed += Time.deltaTime;
        float progress = Mathf.Clamp01(pourElapsed / PourDuration);
        Vector3 abovePot = pot.position + Vector3.up * 0.31f;
        Quaternion upright = pastaBox.parent.rotation * boxRestRotation;
        Quaternion tilted = upright * Quaternion.Euler(0f, 0f, -125f);
        if (progress < 0.55f)
        {
            float tilt = Mathf.SmoothStep(0f, 1f, progress / 0.55f);
            pastaBox.SetPositionAndRotation(Vector3.Lerp(pourStart, abovePot, tilt),
                Quaternion.Slerp(pourRotation, tilted, tilt));
        }
        else
        {
            float settle = Mathf.SmoothStep(0f, 1f, (progress - 0.55f) / 0.45f);
            pastaBox.SetPositionAndRotation(
                Vector3.Lerp(abovePot, pastaBox.parent.TransformPoint(boxRestPosition), settle),
                Quaternion.Slerp(tilted, upright, settle));
        }
        if (progress >= 0.5f)
            noodles.SetActive(true);
        if (progress < 1f)
            return;

        RestorePastaBox();
        pastaBox.gameObject.SetActive(false);
        finishing.SetOutServingBowl();
        phase = Phase.CookingPasta;
        filling.SetPotGrabLocked(false);
        recipe.AdvanceAfterAddingPasta();
    }

    private void RestorePastaBox()
    {
        pastaBox.localPosition = boxRestPosition;
        pastaBox.localRotation = boxRestRotation;
        boxCollider.enabled = true;
        if (phase == Phase.Pouring && pourElapsed < PourDuration)
            noodles.SetActive(false);
    }

    private void CreatePastaVisuals()
    {
        var outline = new GameObject("Pasta pickup highlight", typeof(LineRenderer));
        outline.transform.SetParent(pastaBox.parent, false);
        outline.transform.localPosition = boxRestPosition;
        pastaOutline = outline.GetComponent<LineRenderer>();
        pastaOutline.useWorldSpace = false;
        pastaOutline.loop = true;
        pastaOutline.widthMultiplier = 0.008f;
        pastaOutline.sharedMaterial = guideMaterial;
        pastaOutline.shadowCastingMode = ShadowCastingMode.Off;
        Vector3 half = pastaBox.localScale * 0.5f + Vector3.one * 0.006f;
        pastaOutline.positionCount = 4;
        pastaOutline.SetPositions(new[]
        {
            new Vector3(-half.x, half.y, -half.z), new Vector3(half.x, half.y, -half.z),
            new Vector3(half.x, half.y, half.z), new Vector3(-half.x, half.y, half.z)
        });
        pastaOutline.enabled = false;

        noodles = new GameObject("Pasta in pot");
        noodles.transform.SetParent(waterSurface.parent, false);
        noodleMaterial = new Material(guideMaterial);
        noodleMaterial.SetColor(BaseColor, new Color(0.96f, 0.70f, 0.30f));
        for (int i = 0; i < 8; i++)
        {
            var strand = new GameObject("Pasta strand", typeof(LineRenderer));
            strand.transform.SetParent(noodles.transform, false);
            var line = strand.GetComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.widthMultiplier = 0.005f;
            line.sharedMaterial = noodleMaterial;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.positionCount = 8;
            float angle = i * 2.4f;
            for (int j = 0; j < line.positionCount; j++)
            {
                float u = j / 7f - 0.5f;
                Vector3 point = new Vector3(0.046f * Mathf.Sin(u * Mathf.PI), 0f, u * 0.14f);
                line.SetPosition(j, Quaternion.Euler(0f, angle * Mathf.Rad2Deg, 0f) * point +
                    new Vector3(Mathf.Cos(angle) * 0.021f, 0.103f + i * 0.001f, Mathf.Sin(angle) * 0.021f));
            }
        }
        noodles.SetActive(false);
    }

    private void OnDestroy()
    {
        ingredients?.Dispose();
        finishing?.Dispose();
        Destroy(noodleMaterial);
    }

    private bool IsPotOnBurner()
    {
        Vector3 offset = pot.position - burner.position;
        float floorDistanceSquared = offset.x * offset.x + offset.z * offset.z;
        return !filling.IsHeld && floorDistanceSquared <= BurnerPlacementRadius * BurnerPlacementRadius &&
               Mathf.Abs(offset.y) <= 0.045f;
    }

    private void SetHeat(bool enabled)
    {
        heatOn = enabled;
        heatKnob.localRotation = knobOff * Quaternion.Euler(0f, 105f * (enabled ? 1f : 0f), 0f);
        knobRenderer.SetPropertyBlock(enabled ? heatTint : null);
        burnerRenderer.SetPropertyBlock(enabled ? heatTint : null);
    }

    private void CreateBurnerOutline()
    {
        var outline = new GameObject("Blue burner outline", typeof(LineRenderer));
        outline.transform.SetParent(burner.parent, false);
        outline.transform.localPosition = burner.localPosition + Vector3.up * 0.008f;
        burnerOutline = outline.GetComponent<LineRenderer>();
        burnerOutline.useWorldSpace = false;
        burnerOutline.loop = true;
        burnerOutline.widthMultiplier = 0.009f;
        burnerOutline.sharedMaterial = guideMaterial;
        burnerOutline.shadowCastingMode = ShadowCastingMode.Off;
        burnerOutline.positionCount = 48;
        for (int i = 0; i < burnerOutline.positionCount; i++)
        {
            float angle = 2f * Mathf.PI * i / burnerOutline.positionCount;
            burnerOutline.SetPosition(i, new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 0.151f);
        }
        burnerOutline.enabled = false;
    }

    private void CreateBubbles()
    {
        bubbles = new GameObject("Rolling boil bubbles");
        bubbles.transform.SetParent(pot, false);
        Material waterMaterial = waterSurface.GetComponent<Renderer>().sharedMaterial;
        for (int i = 0; i < BubbleCount; i++)
        {
            GameObject bubble = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bubble.name = "Boil bubble";
            bubble.transform.SetParent(bubbles.transform, false);
            Collider collider = bubble.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            bubble.GetComponent<Renderer>().sharedMaterial = waterMaterial;
            bubbleShapes[i] = bubble.transform;
        }
        bubbles.SetActive(false);
    }

    private void AnimateBubbles(float intensity)
    {
        for (int i = 0; i < bubbleShapes.Length; i++)
        {
            float phase = Mathf.Repeat(Time.time * (2.1f + (i % 3) * 0.4f) + i * 0.17f, 1f);
            float angle = i * 2.4f;
            float radius = 0.027f + (i % 4) * 0.021f;
            Transform bubble = bubbleShapes[i];
            bubble.localPosition = new Vector3(Mathf.Cos(angle) * radius,
                waterSurface.localPosition.y + 0.015f * phase, Mathf.Sin(angle) * radius);
            bubble.localScale = Vector3.one * (0.007f + 0.012f * Mathf.Sin(phase * Mathf.PI)) * intensity;
        }
    }
}
