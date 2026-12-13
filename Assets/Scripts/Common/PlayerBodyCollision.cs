using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Gravity;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Jump;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;

/// <summary>
/// Keeps the player's VR body and head outside solid room geometry (walls, kitchen counter, stove, table, bed,
/// chairs, fridge) during both joystick locomotion and physical room-scale / XR Device Simulator head movement.
///
/// Why this is needed:
/// 1. XRI's CharacterController only blocks joystick (ContinuousMoveProvider) movement. Physical head movement
///    (walking/leaning in Quest 3 or pressing W/A/S/D without Shift in XR Device Simulator) moves Main Camera
///    directly, and GravityProvider then teleports CharacterController.center into or across walls/counters.
/// 2. Kitchen_Set03's built-in stove (Gas_Stove) uses a hollow 13k-triangle non-convex MeshCollider; replacing it
///    with a solid BoxCollider makes it impenetrable and cheaper on Quest.
/// 3. JumpProvider / GrabMoveProvider and a 30 cm stepOffset on the default XRI rig allow climbing or hopping onto
///    the bed, chairs, counter, or stove.
///
/// Installed automatically on scene load via <see cref="InstallAll"/> so SampleScene does not need scene edits.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(XROrigin))]
public class PlayerBodyCollision : MonoBehaviour
{
    /// <summary>Body capsule radius in metres. Narrow enough for kitchen walkways (~43 cm by Chair_B), wide enough to keep eyes out of walls.</summary>
    public const float BodyRadius = 0.22f;

    /// <summary>Skin width around the CharacterController capsule.</summary>
    public const float BodySkinWidth = 0.02f;

    /// <summary>Small enough to block climbing onto the bed (30 cm), chairs (45 cm), or counter (85 cm), while still settling onto the floor.</summary>
    public const float BodyStepOffset = 0.08f;

    /// <summary>Minimum allowed capsule height in metres (always clamped >= 2 * radius + 0.1).</summary>
    public const float MinCapsuleHeight = 0.6f;

    /// <summary>Maximum allowed capsule height in metres.</summary>
    public const float MaxCapsuleHeight = 2.2f;

    XROrigin m_Origin;
    CharacterController m_Controller;
    XRBodyTransformer m_Transformer;
    Vector3 m_LastValidWorldPos;
    bool m_HasValidPos;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void InstallOnSceneLoad()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        InstallAll();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => InstallAll();

    /// <summary>Installs body collision on every XROrigin with a CharacterController and solidifies kitchen furniture colliders.</summary>
    public static int InstallAll()
    {
        SolidifyKitchenFurniture();

        var origins = Object.FindObjectsByType<XROrigin>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        int installed = 0;
        for (int i = 0; i < origins.Length; i++)
        {
            var origin = origins[i];
            if (origin == null) continue;
            var host = origin.Origin != null ? origin.Origin : origin.gameObject;
            if (!host.TryGetComponent<CharacterController>(out _)) continue;
            if (!origin.TryGetComponent<PlayerBodyCollision>(out _))
                origin.gameObject.AddComponent<PlayerBodyCollision>();
            installed++;
        }
        return installed;
    }

    /// <summary>
    /// Replaces hollow non-convex MeshColliders on static kitchen furniture (such as Kitchen_Set03/Gas_Stove) with
    /// solid BoxColliders fitted to each mesh's bounds, and ensures solid counter/stove meshes have colliders.
    /// </summary>
    public static void SolidifyKitchenFurniture()
    {
        var kitchenSet = GameObject.Find("Kitchen_Set03");
        if (kitchenSet != null)
            SolidifyHierarchy(kitchenSet.transform);

        var gasStove = GameObject.Find("GasStove01");
        if (gasStove != null && gasStove.GetComponentInChildren<Collider>(true) == null)
            SolidifyHierarchy(gasStove.transform);
    }

    static void SolidifyHierarchy(Transform root)
    {
        var meshColliders = root.GetComponentsInChildren<MeshCollider>(true);
        for (int i = 0; i < meshColliders.Length; i++)
        {
            var mc = meshColliders[i];
            if (mc == null || !mc.enabled || mc.isTrigger || mc.convex) continue;

            var mesh = mc.sharedMesh;
            if (mesh == null && mc.TryGetComponent<MeshFilter>(out var mf))
                mesh = mf.sharedMesh;
            if (mesh == null) continue;

            var bounds = mesh.bounds;
            if (bounds.size.sqrMagnitude <= 1e-8f) continue;

            if (!mc.TryGetComponent<BoxCollider>(out var box))
                box = mc.gameObject.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = bounds.size;
            box.isTrigger = false;
            box.enabled = true;

            mc.enabled = false;
        }

        // Ensure every rendered piece of the counter/stove has at least one solid collider on itself or an ancestor.
        var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            var mr = renderers[i];
            if (mr == null || !mr.enabled) continue;
            if (HasActiveSolidColliderInAncestors(mr.transform, root)) continue;
            if (!mr.TryGetComponent<MeshFilter>(out var mf) || mf.sharedMesh == null) continue;

            var bounds = mf.sharedMesh.bounds;
            if (bounds.size.sqrMagnitude <= 1e-8f) continue;

            var box = mr.gameObject.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = bounds.size;
            box.isTrigger = false;
        }
    }

    static bool HasActiveSolidColliderInAncestors(Transform current, Transform stopAt)
    {
        while (current != null)
        {
            var cols = current.GetComponents<Collider>();
            for (int i = 0; i < cols.Length; i++)
                if (cols[i] != null && cols[i].enabled && !cols[i].isTrigger)
                    return true;
            if (current == stopAt) break;
            current = current.parent;
        }
        return false;
    }

    /// <summary>
    /// Computes the horizontal XZ offset to apply to the XR Origin so the player's world-space head stops at the
    /// collision point returned by CharacterController.Move. Returns zero when unblocked.
    /// </summary>
    public static Vector3 ComputeOriginPushback(Vector3 requestedDelta, Vector3 actualDelta)
    {
        return new Vector3(actualDelta.x - requestedDelta.x, 0f, actualDelta.z - requestedDelta.z);
    }

    /// <summary>Clamps the body capsule height so it always stays valid for the capsule radius.</summary>
    public static float ComputeCapsuleHeight(float cameraHeight, float radius,
        float minHeight = MinCapsuleHeight, float maxHeight = MaxCapsuleHeight)
    {
        float floor = Mathf.Max(minHeight, radius * 2f + 0.1f);
        return Mathf.Clamp(cameraHeight, floor, Mathf.Max(floor, maxHeight));
    }

    void Awake()
    {
        m_Origin = GetComponent<XROrigin>();
        var originGo = m_Origin.Origin != null ? m_Origin.Origin : gameObject;
        m_Controller = originGo.GetComponent<CharacterController>();
        if (m_Controller == null) m_Controller = GetComponent<CharacterController>();
        m_Transformer = GetComponentInChildren<XRBodyTransformer>(true);

        ConfigureRig();
    }

    void OnEnable()
    {
        if (m_Transformer != null)
        {
            m_Transformer.beforeApplyTransformations += OnBeforeBodyTransform;
            m_Transformer.afterApplyTransformations += OnAfterBodyTransform;
        }

        SyncInitialPosition();
    }

    void OnDisable()
    {
        if (m_Transformer != null)
        {
            m_Transformer.beforeApplyTransformations -= OnBeforeBodyTransform;
            m_Transformer.afterApplyTransformations -= OnAfterBodyTransform;
        }
    }

    void LateUpdate()
    {
        ResolveHeadDisplacement();
    }

    void ConfigureRig()
    {
        if (m_Controller != null)
        {
            m_Controller.radius = BodyRadius;
            m_Controller.skinWidth = BodySkinWidth;
            m_Controller.stepOffset = BodyStepOffset;
            m_Controller.minMoveDistance = 0f;
        }

        // Prevent GravityProvider from blindly teleporting CharacterController.center inside walls/furniture.
        foreach (var gravity in GetComponentsInChildren<GravityProvider>(true))
            gravity.updateCharacterControllerCenterEachFrame = false;

        // Disable jump and grab-move in the kitchen so the player cannot hop onto the counter/stove or pull through walls.
        foreach (var jump in GetComponentsInChildren<JumpProvider>(true))
            jump.enabled = false;
        foreach (var grabMove in GetComponentsInChildren<GrabMoveProvider>(true))
            grabMove.enabled = false;
        foreach (var twoHanded in GetComponentsInChildren<TwoHandedGrabMoveProvider>(true))
            twoHanded.enabled = false;
    }

    Transform OriginTransform => m_Origin != null && m_Origin.Origin != null ? m_Origin.Origin.transform : transform;

    Transform CameraTransform
    {
        get
        {
            if (m_Origin != null && m_Origin.Camera != null) return m_Origin.Camera.transform;
            var cam = GetComponentInChildren<Camera>();
            return cam != null ? cam.transform : null;
        }
    }

    // Rebase the sweep after an intentional spawn/teleport, as well as on enable.
    public void SyncInitialPosition()
    {
        var cam = CameraTransform;
        if (cam == null || m_Controller == null)
        {
            m_HasValidPos = false;
            return;
        }

        var origin = OriginTransform;
        UpdateCapsuleToWorldXZ(origin, cam.position);
        m_LastValidWorldPos = new Vector3(cam.position.x, origin.position.y, cam.position.z);
        m_HasValidPos = true;
    }

    void OnBeforeBodyTransform(XRBodyTransformer _)
    {
        // Push the head/body out of any wall or counter BEFORE joystick locomotion calls CharacterController.Move.
        ResolveHeadDisplacement();
    }

    void OnAfterBodyTransform(ApplyBodyTransformationsEventArgs _)
    {
        var cam = CameraTransform;
        if (cam == null || m_Controller == null) return;

        var origin = OriginTransform;
        UpdateCapsuleToWorldXZ(origin, cam.position);
        m_LastValidWorldPos = new Vector3(cam.position.x, origin.position.y, cam.position.z);
        m_HasValidPos = true;
    }

    /// <summary>
    /// Sweeps the CharacterController from the last valid horizontal head position to the current head position.
    /// If blocked by a wall, counter, stove, or furniture collider, pushes the XR Origin back so the head cannot
    /// penetrate the obstacle while preserving smooth sliding along surfaces.
    /// </summary>
    public void ResolveHeadDisplacement()
    {
        if (m_Controller == null || !m_Controller.enabled) return;
        var cam = CameraTransform;
        if (cam == null) return;

        var origin = OriginTransform;
        if (!m_HasValidPos)
        {
            SyncInitialPosition();
            return;
        }

        Vector3 headWorld = cam.position;
        Vector3 prevWorld = new Vector3(m_LastValidWorldPos.x, origin.position.y, m_LastValidWorldPos.z);
        Vector3 requestedDelta = new Vector3(headWorld.x - prevWorld.x, 0f, headWorld.z - prevWorld.z);

        // Place capsule at the last confirmed valid world XZ before sweeping (handles snap turns cleanly).
        float centerY = UpdateCapsuleToWorldXZ(origin, prevWorld);

        if (requestedDelta.sqrMagnitude <= 1e-8f)
            return;

        Physics.SyncTransforms();

        Vector3 beforeOrigin = origin.position;
        m_Controller.Move(requestedDelta);
        Vector3 afterOrigin = origin.position;

        Vector3 actualDelta = new Vector3(afterOrigin.x - beforeOrigin.x, 0f, afterOrigin.z - beforeOrigin.z);
        Vector3 pushback = ComputeOriginPushback(requestedDelta, actualDelta);

        // Apply horizontal pushback while preserving any vertical depenetration (e.g. settling onto the floor).
        origin.position = new Vector3(beforeOrigin.x + pushback.x, afterOrigin.y, beforeOrigin.z + pushback.z);

        Vector3 newHeadLocal = origin.InverseTransformPoint(cam.position);
        m_Controller.center = new Vector3(newHeadLocal.x, centerY, newHeadLocal.z);
        m_LastValidWorldPos = new Vector3(prevWorld.x + actualDelta.x, origin.position.y, prevWorld.z + actualDelta.z);

        Physics.SyncTransforms();
    }

    float UpdateCapsuleToWorldXZ(Transform origin, Vector3 worldPos)
    {
        var cam = CameraTransform;
        float camHeight = cam != null ? origin.InverseTransformPoint(cam.position).y : 1.6f;
        float height = ComputeCapsuleHeight(camHeight, m_Controller.radius);
        float centerY = height * 0.5f + m_Controller.skinWidth;

        Vector3 local = origin.InverseTransformPoint(worldPos);
        m_Controller.height = height;
        m_Controller.center = new Vector3(local.x, centerY, local.z);
        return centerY;
    }
}
