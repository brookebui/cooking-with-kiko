using Oculus.Interaction;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR;
#if UNITY_EDITOR
using Keyboard = UnityEngine.InputSystem.Keyboard;
using UnityEngine.XR.OpenXR;
#endif

[RequireComponent(typeof(RecipeCard))]
public sealed class PotFilling : MonoBehaviour
{
    private const int CapacityMl = 500;
    private const float FillRate = 160f;
    private const float PotRimHeight = 0.145f;
    private const float FillRadius = 0.105f;
    private const float GrabReach = 0.24f;
    private const float RayReach = 1.5f;

    [SerializeField] private Transform pot;
    [SerializeField] private Transform leftHandle;
    [SerializeField] private Transform rightHandle;
    [SerializeField] private Transform sink;
    [SerializeField] private Transform faucetOutlet;
    [SerializeField] private Transform waterSurface;
    [SerializeField] private Material guideMaterial;

    private RecipeCard recipe;
    private OVRCameraRig rig;
    private Rigidbody body;
    private Grabbable grabbable;
    private GrabInteractable grabInteractable;
    private Transform simulatorCarryTarget;
    private Transform simulatorPastaTarget;
    private Transform simulatorSaltTarget;
    private BoilStep boiling;
    private bool potGrabLocked;
    private bool potWasKinematic;
    private float waterMl;
    private LineRenderer potOutline;
    private LineRenderer sinkOutline;
    private LineRenderer stream;

    public Material GuideMaterial => guideMaterial;
    public Transform Pot => pot;
    public Transform FaucetOutlet => faucetOutlet;
    public bool IsGripHeld => leftGrip?.Active == true || rightGrip?.Active == true;
    private ControllerGrip leftGrip;
    private ControllerGrip rightGrip;
    public bool IsFull => waterMl >= CapacityMl;
    public bool IsHeld => grabbable != null && grabbable.SelectingPointsCount > 0;

    private void Awake()
    {
        recipe = GetComponent<RecipeCard>();
        boiling = GetComponent<BoilStep>();
        rig = GetComponentInChildren<OVRCameraRig>();
        body = pot.GetComponent<Rigidbody>();
        grabbable = pot.GetComponent<Grabbable>();
        grabInteractable = pot.GetComponent<GrabInteractable>();
        waterSurface.gameObject.SetActive(false);
        waterSurface.GetComponent<Collider>().enabled = false;

        Vector3[] rim = new Vector3[48];
        for (int i = 0; i < rim.Length; i++)
        {
            float angle = 2f * Mathf.PI * i / rim.Length;
            rim[i] = new Vector3(0.136f * Mathf.Cos(angle), PotRimHeight + 0.003f, 0.136f * Mathf.Sin(angle));
        }
        potOutline = CreateLine("Blue pot outline", pot, rim, true, 0.009f);
        sinkOutline = CreateLine("Blue sink outline", sink, new[]
        {
            new Vector3(-0.254f, 0.904f, 0.149f), new Vector3(0.254f, 0.904f, 0.149f),
            new Vector3(0.254f, 0.904f, 0.531f), new Vector3(-0.254f, 0.904f, 0.531f)
        }, true, 0.009f);
        stream = CreateLine("Water stream", faucetOutlet, new Vector3[2], false, 0.012f);
        stream.useWorldSpace = true;
        stream.enabled = false;
        potOutline.enabled = false;
        sinkOutline.enabled = false;
    }

    public bool ShowOpeningTarget(Transform target)
    {
        potOutline.enabled = target == pot;
        sinkOutline.enabled = target == faucetOutlet;
        return potOutline.enabled || sinkOutline.enabled;
    }

    private void Start()
    {
#if UNITY_EDITOR
        if (OpenXRRuntime.name == "Meta XR Simulator")
        {
            // The simulator can carry the active pot while WASD moves the player.
            simulatorCarryTarget = new GameObject("Simulator pot carry point").transform;
            simulatorCarryTarget.SetParent(transform, false);
            simulatorCarryTarget.localPosition = new Vector3(0f, 0.91f, 0.61f);
            grabInteractable.UseClosestPointAsGrabSource = false;
            grabInteractable.InjectOptionalGrabSource(pot);

            if (boiling != null)
            {
                simulatorPastaTarget = new GameObject("Simulator pasta carry point").transform;
                simulatorPastaTarget.SetParent(transform, false);
                simulatorPastaTarget.localPosition = new Vector3(0f, 1.19f, 0.61f);
                simulatorSaltTarget = new GameObject("Simulator salt carry point").transform;
                simulatorSaltTarget.SetParent(transform, false);
                simulatorSaltTarget.localPosition = new Vector3(0f, 1.20f, 0.61f);
                simulatorSaltTarget.localRotation = Quaternion.Euler(0f, 0f, 155f);

            }
        }
#endif
        SetupControllerGrab(rig.leftControllerAnchor, XRNode.LeftHand, OVRInput.Controller.LTouch);
        SetupControllerGrab(rig.rightControllerAnchor, XRNode.RightHand, OVRInput.Controller.RTouch);
    }

    private void LateUpdate()
    {
        if (recipe.IsOpening)
            return;

        bool held = IsHeld;

        Vector3 outlet = faucetOutlet.position - Vector3.up * (faucetOutlet.lossyScale.y * 0.5f);
        Vector3 rim = pot.position + Vector3.up * PotRimHeight;
        Vector2 openingOffset = new Vector2(outlet.x - rim.x, outlet.z - rim.z);
        float clearance = outlet.y - rim.y;
        bool filling = held && openingOffset.sqrMagnitude <= FillRadius * FillRadius &&
                       clearance >= 0f && clearance <= 0.22f && waterMl < CapacityMl;

        if (filling)
        {
            waterMl = Mathf.MoveTowards(waterMl, CapacityMl, FillRate * Time.deltaTime);
            Vector3 level = waterSurface.localPosition;
            level.y = Mathf.Lerp(0.025f, 0.105f, waterMl / CapacityMl);
            waterSurface.localPosition = level;
            waterSurface.gameObject.SetActive(true);
            stream.SetPosition(0, outlet);
            stream.SetPosition(1, new Vector3(outlet.x, waterSurface.position.y, outlet.z));
            if (IsFull)
                recipe.AdvanceAfterFilling();
        }

        stream.enabled = filling && waterMl < CapacityMl;
        bool guide = !IsFull;
        potOutline.enabled = guide && !held;
        sinkOutline.enabled = guide && held && !filling;
        recipe.ShowWaterMeter(!IsFull, filling,
            Mathf.FloorToInt(waterMl), CapacityMl);
    }

    private void SetupControllerGrab(Transform anchor, XRNode hand, OVRInput.Controller touch)
    {
        var grabObject = new GameObject("Kitchen Grab Interactor");
        grabObject.transform.SetParent(anchor, false);

        Rigidbody controllerBody = grabObject.AddComponent<Rigidbody>();
        controllerBody.useGravity = false;
        controllerBody.isKinematic = true;

        SphereCollider trigger = grabObject.AddComponent<SphereCollider>();
        trigger.radius = GrabReach;
        trigger.isTrigger = true;

        ActiveStateSelector selector = grabObject.AddComponent<ActiveStateSelector>();
        var grip = new ControllerGrip(hand, touch);
        if (hand == XRNode.LeftHand)
            leftGrip = grip;
        else
            rightGrip = grip;
        selector.InjectActiveState(grip);

        GrabInteractor interactor = grabObject.AddComponent<GrabInteractor>();
        interactor.InjectAllGrabInteractor(selector, controllerBody);
        interactor.SetComputeCandidateOverride(() =>
        {
            if (recipe.IsOpening)
                return null;

            IngredientPrep ingredients = boiling?.Ingredients;
            if (ingredients != null && ingredients.IsSaltingStep)
            {
                interactor.InjectOptionalGrabTarget(simulatorSaltTarget != null ? simulatorSaltTarget : anchor);
                return ingredients.FindSaltCandidate(anchor, simulatorSaltTarget != null);
            }

            GrabInteractable pasta = potGrabLocked ? boiling?.FindPastaCandidate(anchor, simulatorPastaTarget) : null;
            if (pasta != null)
            {
                interactor.InjectOptionalGrabTarget(simulatorPastaTarget != null ? simulatorPastaTarget : anchor);
                return pasta;
            }

            if ((ingredients != null && ingredients.ReservesGrip) || boiling?.ReservesFinishingGrip == true)
                return null;

            interactor.InjectOptionalGrabTarget(simulatorCarryTarget != null ? simulatorCarryTarget : anchor);
            return potGrabLocked ? null : FindPotCandidate(anchor);
        }, false);
    }

    public void SetPotGrabLocked(bool locked)
    {
        if (potGrabLocked == locked)
            return;

        potGrabLocked = locked;
        if (locked)
        {
            potWasKinematic = body.isKinematic;
            grabInteractable.enabled = false;
            body.isKinematic = true;
        }
        else
        {
            body.isKinematic = potWasKinematic;
            grabInteractable.enabled = true;
        }
    }

    private GrabInteractable FindPotCandidate(Transform anchor)
    {
        if (simulatorCarryTarget != null &&
            (pot.position - simulatorCarryTarget.position).sqrMagnitude <= 0.26f)
            return grabInteractable;

        Vector3 position = anchor.position;
        bool withinReach = (position - leftHandle.position).sqrMagnitude <= GrabReach * GrabReach ||
                           (position - rightHandle.position).sqrMagnitude <= GrabReach * GrabReach;
        if (withinReach)
            return grabInteractable;

        return Physics.Raycast(position, anchor.forward, out RaycastHit hit, RayReach,
                   Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
               hit.collider.attachedRigidbody == body ? grabInteractable : null;
    }

    private sealed class ControllerGrip : IActiveState
    {
        private readonly XRNode hand;
        private readonly OVRInput.Controller touch;

        public ControllerGrip(XRNode hand, OVRInput.Controller touch)
        {
            this.hand = hand;
            this.touch = touch;
        }

        public bool Active
        {
            get
            {
#if UNITY_EDITOR
                if (hand == XRNode.LeftHand && Application.isFocused && Keyboard.current?.uKey.isPressed == true)
                    return true;
#endif
                UnityEngine.XR.InputDevice controller = InputDevices.GetDeviceAtXRNode(hand);
                return (controller.TryGetFeatureValue(CommonUsages.gripButton, out bool pressed) && pressed) ||
                       (controller.TryGetFeatureValue(CommonUsages.grip, out float grip) && grip >= 0.55f) ||
                       OVRInput.Get(OVRInput.Button.PrimaryHandTrigger, touch);
            }
        }
    }

    private LineRenderer CreateLine(string name, Transform parent, Vector3[] points, bool closed, float width)
    {
        var lineObject = new GameObject(name, typeof(LineRenderer));
        lineObject.transform.SetParent(parent, false);
        LineRenderer line = lineObject.GetComponent<LineRenderer>();
        line.useWorldSpace = false;
        line.loop = closed;
        line.positionCount = points.Length;
        line.SetPositions(points);
        line.widthMultiplier = width;
        line.numCornerVertices = 3;
        line.sharedMaterial = guideMaterial;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        return line;
    }
}
