using Oculus.Interaction;
using UnityEngine;
#if UNITY_EDITOR
using UnityEngine.XR.OpenXR;
#endif

public sealed class IngredientPrep
{
    private const int SaltShakes = 3;
    private const int ZestStrokes = 3;
    private const float HopTime = 0.65f;
    private const float StrokeTime = 1.25f;
    private const float ShakeDistance = 0.036f;
    private const string ZestTechnique =
        "Use light pressure and slide the lemon toward the handle. Lift and turn to a fresh patch after each stroke. " +
        "Grate only the yellow peel, avoiding the white pith.";

    private readonly RecipeCard recipe;
    private readonly Transform grater;
    private readonly Transform pot;
    private readonly Prop shaker;
    private readonly Transform lemon;
    private readonly Vector3 lemonRest;
    private readonly Quaternion lemonRotation;
    private readonly Vector3 graterRest;
    private readonly Quaternion graterRotation;
    private readonly ParticleSystem saltGrains;
    private readonly ParticleSystem zestFlakes;
    private readonly Material saltMaterial;
    private readonly Material zestMaterial;
    private bool saltAvailable;
    private bool zestAvailable;
    private bool zestComplete;
    private bool gripWasHeld;
    private float demonstration = -1f;
    private int emittedStroke = -1;
    private int shakeCount;
    private Vector3? shakeOrigin;
    private Vector3 lastShake;

    public bool IsLemonZested => zestComplete;
    public bool ReservesGrip => zestAvailable || demonstration >= 0f;
    public bool IsSalted => shakeCount >= SaltShakes;
    public bool IsSaltingStep => saltAvailable;

    public IngredientPrep(RecipeCard recipe, Transform shaker, Transform lemon, Transform grater, Transform pot)
    {
        this.recipe = recipe;
        this.grater = grater;
        this.lemon = lemon;
        lemonRest = lemon.localPosition;
        lemonRotation = lemon.localRotation;
        graterRest = grater.localPosition;
        graterRotation = grater.localRotation;
        this.pot = pot;
        bool simulator = false;
#if UNITY_EDITOR
        simulator = OpenXRRuntime.name == "Meta XR Simulator";
#endif
        this.shaker = new Prop(shaker, new Vector3(0f, 0.05f, 0f), new Vector3(0.056f, 0.104f, 0.056f), simulator);
        saltGrains = CreateParticles("Salt grains", Color.white, out saltMaterial);
        zestFlakes = CreateParticles("Lemon zest", new Color32(255, 201, 34, 255), out zestMaterial);
    }

    public GrabInteractable FindSaltCandidate(Transform hand, bool useCarryTarget)
    {
        if (!saltAvailable || shaker.IsHeld)
            return null;
        // During the keyboard-guided step, the grip can pick up the shaker from the burner station.
        return useCarryTarget || shaker.CanGrab(hand, null) ? shaker.Interactable : null;
    }

    public void Update(bool readyForSalt, bool readyForZest, bool gripHeld)
    {
        saltAvailable = readyForSalt && !IsSalted;
        zestAvailable = readyForZest && !zestComplete;
        bool gripPressed = gripHeld && !gripWasHeld;
        gripWasHeld = gripHeld;
        shaker.ReturnOnRelease();

        if (saltAvailable && shaker.IsHeld)
            ShakeSalt();
        else
        {
            shakeOrigin = null;
            lastShake = Vector3.zero;
        }

        if (saltAvailable && !IsSalted)
        {
            if (!shaker.IsHeld)
                recipe.HighlightTool(shaker.Root);
            recipe.ShowPrepTip(shaker.Root.parent, shaker.StandOffset + new Vector3(0.025f, 0.26f, -0.035f),
                "Salt the water", shaker.IsHeld
                    ? "Tilt the shaker over the pot and give it a few shakes."
                    : "Shake a little salt into the water.", cue: shaker.IsHeld ? KikoCue.Tip : KikoCue.LookHere);
            return;
        }

        if (zestAvailable && gripPressed && demonstration < 0f)
            demonstration = 0f;

        if (demonstration >= 0f)
        {
            PlayZestDemonstration();
        }
        else if (zestAvailable)
        {
            recipe.HighlightTool(lemon);
            recipe.ShowPrepTip(grater, new Vector3(-0.03f, 0.29f, 0f),
                "Zest the lemon", "Watch how to zest a lemon.", cue: KikoCue.LookHere);
        }
        else if (!zestComplete)
        {
            recipe.ShowPrepTip(null, Vector3.zero, "", "");
        }
    }

    private void ShakeSalt()
    {
        Vector3 position = shaker.Root.position;
        Vector3 offset = pot.InverseTransformPoint(position);
        if (new Vector2(offset.x, offset.z).sqrMagnitude > 0.145f * 0.145f ||
            offset.y < 0.18f || offset.y > 0.52f || Vector3.Dot(shaker.Root.up, Vector3.up) > 0.25f)
        {
            shakeOrigin = null;
            lastShake = Vector3.zero;
            return;
        }

        Vector3 movement = position - (shakeOrigin ?? position);
        shakeOrigin ??= position;
        if (movement.sqrMagnitude < ShakeDistance * ShakeDistance ||
            (lastShake != Vector3.zero && Vector3.Dot(lastShake, movement.normalized) > -0.3f))
            return;

        shakeOrigin = position;
        lastShake = movement.normalized;
        shakeCount++;
        Vector3 cap = shaker.Root.TransformPoint(0f, 0.102f, 0f);
        Emit(saltGrains, cap, Vector3.down * 0.35f, 0.24f, 0.004f, 18);
    }

    private void PlayZestDemonstration()
    {
        const float liftTime = 0.48f;
        const float readingTime = 2.6f;
        demonstration += Time.unscaledDeltaTime;
        float actionTime = demonstration - HopTime;
        float strokeTime = actionTime - liftTime;
        float strokesEnd = StrokeTime * ZestStrokes;
        float raised = Mathf.SmoothStep(0f, 1f, actionTime / liftTime) *
                       (1f - Mathf.SmoothStep(0f, 1f, (strokeTime - strokesEnd) / liftTime));
        grater.localPosition = graterRest + Vector3.up * (0.11f * raised);
        grater.localRotation = graterRotation * Quaternion.Euler(-24f * raised, 0f, 0f);

        float withinStrokes = Mathf.Clamp(strokeTime, 0f, strokesEnd - 0.001f);
        int stroke = Mathf.FloorToInt(withinStrokes / StrokeTime);
        float cycle = Mathf.Repeat(withinStrokes, StrokeTime) / StrokeTime;
        float down = Mathf.SmoothStep(0f, 1f, cycle / 0.48f);
        float reset = Mathf.SmoothStep(0f, 1f, (cycle - 0.48f) / 0.52f);
        Vector3 contact = grater.TransformPoint(0f, 0.036f + 0.05f * Mathf.Sin(reset * Mathf.PI),
            Mathf.Lerp(0.058f, -0.025f, down - reset));
        lemon.position = Vector3.Lerp(lemon.parent.TransformPoint(lemonRest), contact, raised);
        lemon.localRotation = lemonRotation * Quaternion.Euler(0f, 0f, 62f * (stroke + reset) * raised);

        if (strokeTime >= 0f && cycle >= 0.44f && stroke != emittedStroke)
        {
            emittedStroke = stroke;
            Emit(zestFlakes, grater.TransformPoint(0f, 0.014f, -0.013f),
                grater.up * 0.13f - grater.forward * 0.12f, 0.29f, 0.006f, 12);
        }

        float returnStart = HopTime + liftTime + strokesEnd + liftTime + readingTime;
        float hop = Mathf.Clamp01(demonstration / HopTime) -
                    Mathf.Clamp01((demonstration - returnStart) / HopTime);
        bool showingTechnique = demonstration >= HopTime + 0.15f && demonstration < returnStart;
        recipe.ShowPrepTip(grater.parent, grater.parent.TransformVector(graterRest) + new Vector3(-0.035f, 0.29f, 0f),
            "Zest the lemon", ZestTechnique, hop, down - reset, showingTechnique);

        if (demonstration >= returnStart + HopTime)
        {
            demonstration = -1f;
            zestComplete = true;
            zestAvailable = false;
            recipe.ShowPrepTip(null, Vector3.zero, "", "");
        }
    }

    private static ParticleSystem CreateParticles(string name, Color color, out Material material)
    {
        var host = new GameObject(name);
        var particles = host.AddComponent<ParticleSystem>();
        var main = particles.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 0.4f;
        var emission = particles.emission;
        emission.enabled = false;
        var shape = particles.shape;
        shape.enabled = false;

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        material = new Material(shader);
        material.SetColor("_BaseColor", color);
        host.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
        particles.Play();
        return particles;
    }

    private static void Emit(ParticleSystem particles, Vector3 origin, Vector3 direction, float lifetime, float size, int count)
    {
        for (int i = 0; i < count; i++)
        {
            particles.Emit(new ParticleSystem.EmitParams
            {
                position = origin + Random.insideUnitSphere * 0.011f,
                velocity = direction + Random.insideUnitSphere * 0.10f,
                startLifetime = lifetime,
                startSize = size * Random.Range(0.65f, 1.3f)
            }, 1);
        }
    }

    public void Dispose()
    {
        Object.Destroy(saltGrains.gameObject);
        Object.Destroy(zestFlakes.gameObject);
        Object.Destroy(saltMaterial);
        Object.Destroy(zestMaterial);
    }

    private sealed class Prop
    {
        private readonly BoxCollider collider;
        private readonly Grabbable grabbable;
        private readonly Vector3 restPosition;
        private readonly Quaternion restRotation;
        private bool wasHeld;

        public Transform Root { get; }
        public GrabInteractable Interactable { get; }
        public bool IsHeld => grabbable.SelectingPointsCount > 0;
        public Vector3 StandOffset => Root.parent.TransformVector(restPosition);

        public Prop(Transform root, Vector3 center, Vector3 size, bool useCarryTarget)
        {
            Root = root;
            restPosition = root.localPosition;
            restRotation = root.localRotation;

            collider = root.gameObject.AddComponent<BoxCollider>();
            collider.center = center;
            collider.size = size;
            var body = root.gameObject.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.isKinematic = true;

            grabbable = root.gameObject.AddComponent<Grabbable>();
            grabbable.MaxGrabPoints = 1;
            grabbable.InjectOptionalTargetTransform(root);
            grabbable.InjectOptionalRigidbody(body);
            grabbable.InjectOptionalThrowWhenUnselected(false);

            Interactable = root.gameObject.AddComponent<GrabInteractable>();
            Interactable.InjectRigidbody(body);
            Interactable.InjectOptionalPointableElement(grabbable);
            Interactable.MaxSelectingInteractors = 1;
            Interactable.UseClosestPointAsGrabSource = !useCarryTarget;
            if (useCarryTarget)
                Interactable.InjectOptionalGrabSource(root);
        }

        public bool CanGrab(Transform hand, Transform carryTarget)
        {
            if (IsHeld)
                return false;
            if (carryTarget != null)
            {
                Vector3 delta = Root.position - carryTarget.position;
                return new Vector2(delta.x, delta.z).sqrMagnitude <= 0.27f * 0.27f;
            }
            return (collider.ClosestPoint(hand.position) - hand.position).sqrMagnitude <= 0.20f * 0.20f ||
                   (Physics.Raycast(hand.position, hand.forward, out RaycastHit hit, 1.5f) && hit.collider == collider);
        }

        public void ReturnOnRelease()
        {
            bool held = IsHeld;
            if (wasHeld && !held)
                Root.SetLocalPositionAndRotation(restPosition, restRotation);
            wasHeld = held;
        }
    }
}
