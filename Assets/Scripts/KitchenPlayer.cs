using Oculus.Interaction.Input;
using Oculus.Interaction.Locomotion;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
#if UNITY_EDITOR
using UnityEngine.XR.OpenXR;
#endif

[RequireComponent(typeof(SlideLocomotionBroadcaster))]
public sealed class KitchenPlayer : MonoBehaviour, IAxis2D
{
    [SerializeField] private Vector2 lateralRange = new Vector2(-0.84f, 0.84f);
    [SerializeField] private Vector2 depthRange = new Vector2(-1.05f, -0.23f);
    [SerializeField] private float moveSpeed = 0.85f;

    private SlideLocomotionBroadcaster slide;

#if UNITY_EDITOR
    [SerializeField] private float simulatorLookDown = 40f;
    [SerializeField] private float simulatorStartEyeHeight = 1.78f;

    private OVRCameraRig rig;
    private Vector3 previousSimulatedHeadPosition;
    private bool hasSimulatedHeadPosition;

#endif

    private void Awake()
    {
        slide = GetComponent<SlideLocomotionBroadcaster>();
        slide.InjectAxis2D(this);
#if UNITY_EDITOR
        rig = GetComponentInChildren<OVRCameraRig>();
#endif
    }

    private void OnEnable()
    {
        slide.WhenLocomotionPerformed += MoveAlongKitchenFloor;
#if UNITY_EDITOR
        Application.onBeforeRender += HoldSimulatorView;
#endif
    }

    private void OnDisable()
    {
        slide.WhenLocomotionPerformed -= MoveAlongKitchenFloor;
#if UNITY_EDITOR
        Application.onBeforeRender -= HoldSimulatorView;
        hasSimulatedHeadPosition = false;
#endif
    }

#if UNITY_EDITOR
    private void LateUpdate()
    {
        if (!TryGetSimulatorPose(out Vector3 eyePosition, out Quaternion eyeRotation))
        {
            hasSimulatedHeadPosition = false;
            return;
        }

        // In the Simulator window, Meta maps WASD to simulated headset translation.
        // Use its floor-plane motion for locomotion before removing it from the view.
        if (hasSimulatedHeadPosition && ReadKeyboard() == Vector2.zero)
        {
            Vector3 delta = eyePosition - previousSimulatedHeadPosition;
            delta.y = 0f;
            if (delta.sqrMagnitude < 0.0625f)
            {
                Quaternion heading = Quaternion.Euler(0f, eyeRotation.eulerAngles.y, 0f);
                ApplyDisplacement(Quaternion.Inverse(heading) * delta);
            }
        }

        previousSimulatedHeadPosition = eyePosition;
        hasSimulatedHeadPosition = true;
        FrameSimulatorView(eyePosition, eyeRotation);
    }

    [BeforeRenderOrder(10000)]
    private void HoldSimulatorView()
    {
        if (TryGetSimulatorPose(out Vector3 eyePosition, out Quaternion eyeRotation))
            FrameSimulatorView(eyePosition, eyeRotation);
    }

    private bool TryGetSimulatorPose(out Vector3 eyePosition, out Quaternion eyeRotation)
    {
        eyePosition = default;
        eyeRotation = Quaternion.identity;
        if (OpenXRRuntime.name != "Meta XR Simulator" || rig == null || rig.trackingSpace == null)
            return false;

        UnityEngine.XR.InputDevice headset = InputDevices.GetDeviceAtXRNode(XRNode.Head);
        return headset.TryGetFeatureValue(UnityEngine.XR.CommonUsages.isTracked, out bool tracked) && tracked &&
               headset.TryGetFeatureValue(UnityEngine.XR.CommonUsages.centerEyePosition, out eyePosition) &&
               headset.TryGetFeatureValue(UnityEngine.XR.CommonUsages.centerEyeRotation, out eyeRotation);
    }

    private void FrameSimulatorView(Vector3 eyePosition, Quaternion eyeRotation)
    {
        // Cancel simulated head translation and rotation so only the player root can move the view.
        Transform trackingSpace = rig.trackingSpace;
        Quaternion startRotation = Quaternion.Euler(simulatorLookDown, 0f, 0f);
        trackingSpace.localRotation = startRotation * Quaternion.Inverse(eyeRotation);
        trackingSpace.localPosition = Vector3.up * simulatorStartEyeHeight -
                                      trackingSpace.localRotation * eyePosition;
    }
#endif

    Vector2 IAxis2D.Value() => ReadKeyboard();

    private static Vector2 ReadKeyboard()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || !Application.isFocused)
            return Vector2.zero;

        float x = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
        float z = (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
        return Vector2.ClampMagnitude(new Vector2(x, z), 1f);
    }

    private void MoveAlongKitchenFloor(LocomotionEvent locomotion)
    {
        ApplyDisplacement(locomotion.Pose.position * (moveSpeed * Time.deltaTime));
    }

    private void ApplyDisplacement(Vector3 displacement)
    {
        Vector3 position = transform.localPosition;
        position.x = Mathf.Clamp(position.x + displacement.x, lateralRange.x, lateralRange.y);
        position.z = Mathf.Clamp(position.z + displacement.z, depthRange.x, depthRange.y);
        transform.localPosition = position;
    }
}
