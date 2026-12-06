using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LoveAtFirstBite.Flipping
{
    /// <summary>
    /// Scoop hot food onto the spatula. Hold the spatula, aim its tip at a HOT ingredient (one
    /// whose HotGrabLock.IsHot is true), press the Scoop button (B/Y) to lift it onto the spatula
    /// surface; it rides along until you press again to set it down where the spatula is.
    /// </summary>
    public class SpatulaCarry : MonoBehaviour
    {
        [Header("Aiming")]
        [Tooltip("Spatula tip; aim ray starts here along +Z. Defaults to this object.")]
        [SerializeField] Transform m_Tip;
        [Tooltip("Point on the spatula head where carried food sits. Defaults to the tip.")]
        [SerializeField] Transform m_CarryAnchor;
        [SerializeField] float m_AimDistance = 0.6f;
        [SerializeField] float m_AimRadius = 0.08f;
        [SerializeField] LayerMask m_AimMask = ~0;

        [Header("Input")]
        [Tooltip("Scoop / set-down button. Bind to the secondary button (B/Y) of the hand holding the spatula.")]
        [SerializeField] InputActionReference m_ScoopAction;

        [Header("Prompt")]
        [Tooltip("World-space UI shown above a scoopable hot item. Enabled/disabled by this script.")]
        [SerializeField] GameObject m_Prompt;
        [SerializeField] float m_PromptHeight = 0.12f;

        [Header("Carry")]
        [Tooltip("Local offset from the carry anchor where the food sits (raise Y so it rests ON the surface, not clipping into it).")]
        [SerializeField] Vector3 m_CarryOffset = new Vector3(0f, 0.02f, 0f);

        XRGrabInteractable m_Grab;
        readonly RaycastHit[] m_Hits = new RaycastHit[8];

        HotGrabLock m_Aimed;    // currently aimed-at scoopable item
        HotGrabLock m_Carried;  // item currently riding the spatula
        Rigidbody m_CarriedBody;
        bool m_CarriedWasKinematic;
        readonly System.Collections.Generic.List<Collider> m_IgnoredPairs = new System.Collections.Generic.List<Collider>();
        Collider[] m_SpatulaColliders;

        void Awake()
        {
            m_Grab = GetComponent<XRGrabInteractable>();
            if (m_Tip == null) m_Tip = transform;
            if (m_CarryAnchor == null) m_CarryAnchor = m_Tip;
            if (m_Prompt != null) m_Prompt.SetActive(false);
            m_SpatulaColliders = GetComponentsInChildren<Collider>(true);
        }

        void OnEnable()
        {
            if (m_ScoopAction != null && m_ScoopAction.action != null)
            {
                m_ScoopAction.action.performed += OnScoopPressed;
                m_ScoopAction.action.Enable();
            }
        }

        void OnDisable()
        {
            if (m_ScoopAction != null && m_ScoopAction.action != null)
                m_ScoopAction.action.performed -= OnScoopPressed;
            if (m_Prompt != null) m_Prompt.SetActive(false);
        }

        bool IsHeld => m_Grab != null && m_Grab.isSelected;

        void Update()
        {
            // Dropping the spatula sets the carried item down safely.
            if (!IsHeld)
            {
                if (m_Carried != null) Drop();
                SetAimed(null);
                return;
            }

            if (m_Carried == null)
            {
                SetAimed(FindScoopable());
                if (m_Aimed != null && m_Prompt != null)
                {
                    m_Prompt.transform.position = m_Aimed.transform.position + Vector3.up * m_PromptHeight;
                    if (Camera.main != null)
                        m_Prompt.transform.rotation = Quaternion.LookRotation(
                            m_Prompt.transform.position - Camera.main.transform.position, Vector3.up);
                }
            }
            else
            {
                // Keep the carried item glued to the carry anchor, resting on the surface.
                SetAimed(null);
                m_Carried.transform.position = m_CarryAnchor.TransformPoint(m_CarryOffset);
                m_Carried.transform.rotation = m_CarryAnchor.rotation;
            }
        }

        HotGrabLock FindScoopable()
        {
            int count = Physics.SphereCastNonAlloc(
                m_Tip.position, m_AimRadius, m_Tip.forward, m_Hits, m_AimDistance,
                m_AimMask, QueryTriggerInteraction.Ignore);

            HotGrabLock best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var hot = m_Hits[i].collider.GetComponentInParent<HotGrabLock>();
                if (hot == null || !hot.IsHot) continue; // only hot food is scoopable
                if (m_Hits[i].distance < bestDist) { bestDist = m_Hits[i].distance; best = hot; }
            }
            return best;
        }

        void SetAimed(HotGrabLock item)
        {
            if (m_Aimed == item) return;
            m_Aimed = item;
            if (m_Prompt != null) m_Prompt.SetActive(m_Aimed != null);
        }

        void OnScoopPressed(InputAction.CallbackContext _)
        {
            if (!IsHeld) return;
            if (m_Carried != null) Drop();
            else if (m_Aimed != null) Scoop(m_Aimed);
        }

        void Scoop(HotGrabLock item)
        {
            // Release it from any pan first (same joint-safety as flipping).
            var cookable = item.GetComponent<Cookable>();
            var pans = Pan.Active;
            if (cookable != null && pans != null)
                for (int i = 0; i < pans.Count; i++)
                    if (pans[i] != null) pans[i].Detach(cookable);
            foreach (var j in item.GetComponents<FixedJoint>()) Destroy(j);

            m_Carried = item;
            m_CarriedBody = item.GetComponent<Rigidbody>();
            if (m_CarriedBody != null)
            {
                m_CarriedWasKinematic = m_CarriedBody.isKinematic;
                m_CarriedBody.isKinematic = true;        // ride along, no physics fighting
                m_CarriedBody.linearVelocity = Vector3.zero;
                m_CarriedBody.angularVelocity = Vector3.zero;
            }

            // Stop the carried item's colliders from pushing the spatula around (the twitching).
            m_IgnoredPairs.Clear();
            foreach (var ic in item.GetComponentsInChildren<Collider>(true))
            {
                if (ic == null) continue;
                foreach (var sc in m_SpatulaColliders)
                {
                    if (sc == null) continue;
                    Physics.IgnoreCollision(ic, sc, true);
                }
                m_IgnoredPairs.Add(ic);
            }

            // Parent to the spatula so it moves with it.
            item.transform.SetParent(m_CarryAnchor, true);
            item.transform.position = m_CarryAnchor.TransformPoint(m_CarryOffset);
            item.transform.rotation = m_CarryAnchor.rotation;
            SetAimed(null);
        }

        void Drop()
        {
            if (m_Carried == null) return;

            m_Carried.transform.SetParent(null, true);

            // Re-enable collisions between the dropped item and the spatula.
            foreach (var ic in m_IgnoredPairs)
            {
                if (ic == null) continue;
                foreach (var sc in m_SpatulaColliders)
                {
                    if (sc == null) continue;
                    Physics.IgnoreCollision(ic, sc, false);
                }
            }
            m_IgnoredPairs.Clear();

            if (m_CarriedBody != null)
            {
                m_CarriedBody.isKinematic = m_CarriedWasKinematic;
                m_CarriedBody.linearVelocity = Vector3.zero;
                m_CarriedBody.angularVelocity = Vector3.zero;
            }
            m_Carried = null;
            m_CarriedBody = null;
        }
    }
}
