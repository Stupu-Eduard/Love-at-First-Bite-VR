using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LoveAtFirstBite.Flipping
{
    /// <summary>
    /// Put this on the spatula. When the spatula is held and its TIP points at a Flippable
    /// ingredient that is inside a pan, a prompt appears above that ingredient. Pressing the
    /// bound button (A/X) flips the ingredient with a short animation.
    /// </summary>
    public class SpatulaFlipController : MonoBehaviour
    {
        [Header("Aiming")]
        [Tooltip("Transform at the spatula's tip; the aim ray starts here and goes along its forward (+Z). Defaults to this object.")]
        [SerializeField] Transform m_Tip;

        [Tooltip("Max distance (m) from the tip to a flippable ingredient.")]
        [SerializeField] float m_AimDistance = 0.6f;

        [Tooltip("Radius (m) of the aim check, so you don't need pixel-perfect aim.")]
        [SerializeField] float m_AimRadius = 0.08f;

        [Tooltip("Layers the aim ray can hit. Set to the ingredient layer(s); default = everything.")]
        [SerializeField] LayerMask m_AimMask = ~0;

        [Header("Input")]
        [Tooltip("Button that triggers the flip (bind to A/X on the controller holding the spatula).")]
        [SerializeField] InputActionReference m_FlipAction;

        [Header("Prompt")]
        [Tooltip("World-space UI shown above the targeted ingredient. Enabled/disabled by this script.")]
        [SerializeField] GameObject m_Prompt;

        [Tooltip("Height (m) above the ingredient to place the prompt.")]
        [SerializeField] float m_PromptHeight = 0.12f;

        XRGrabInteractable m_Grab;
        Flippable m_Target;
        readonly RaycastHit[] m_Hits = new RaycastHit[8];

        void Awake()
        {
            m_Grab = GetComponent<XRGrabInteractable>();
            if (m_Tip == null) m_Tip = transform;
            if (m_Prompt != null) m_Prompt.SetActive(false);
        }

        void OnEnable()
        {
            if (m_FlipAction != null && m_FlipAction.action != null)
            {
                m_FlipAction.action.performed += OnFlipPressed;
                m_FlipAction.action.Enable();
            }
        }

        void OnDisable()
        {
            if (m_FlipAction != null && m_FlipAction.action != null)
                m_FlipAction.action.performed -= OnFlipPressed;
            HidePrompt();
        }

        bool IsHeld => m_Grab != null && m_Grab.isSelected;

        void Update()
        {
            // Only aim while the spatula is held.
            if (!IsHeld)
            {
                SetTarget(null);
                return;
            }

            SetTarget(FindTarget());

            if (m_Target != null && m_Prompt != null)
            {
                // Keep the prompt above the targeted ingredient, facing the player's camera.
                Vector3 pos = m_Target.transform.position + Vector3.up * m_PromptHeight;
                m_Prompt.transform.position = pos;
                if (Camera.main != null)
                    m_Prompt.transform.rotation = Quaternion.LookRotation(
                        m_Prompt.transform.position - Camera.main.transform.position, Vector3.up);
            }
        }

        Flippable FindTarget()
        {
            // Spherecast from the tip along its forward for a flippable ingredient.
            int count = Physics.SphereCastNonAlloc(
                m_Tip.position, m_AimRadius, m_Tip.forward, m_Hits, m_AimDistance,
                m_AimMask, QueryTriggerInteraction.Ignore);

            Flippable best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var flip = m_Hits[i].collider.GetComponentInParent<Flippable>();
                if (flip == null || flip.IsFlipping) continue;
                if (!IsInAnyPan(flip)) continue; // in-pan only

                float d = m_Hits[i].distance;
                if (d < bestDist) { bestDist = d; best = flip; }
            }
            return best;
        }

        static bool IsInAnyPan(Flippable flip)
        {
            var pans = Pan.Active;
            if (pans == null) return false;
            var cookable = flip.GetComponent<Cookable>();
            for (int i = 0; i < pans.Count; i++)
            {
                var pan = pans[i];
                if (pan == null) continue;
                if (cookable != null && pan.IsStuck(cookable)) return true;
                if (pan.ContainsPoint(flip.transform.position)) return true;
            }
            return false;
        }

        void SetTarget(Flippable target)
        {
            if (m_Target == target) return;
            m_Target = target;
            if (m_Prompt != null) m_Prompt.SetActive(m_Target != null);
        }

        void HidePrompt()
        {
            m_Target = null;
            if (m_Prompt != null) m_Prompt.SetActive(false);
        }

        void OnFlipPressed(InputAction.CallbackContext _)
        {
            if (!IsHeld || m_Target == null) return;
            m_Target.Flip();
        }
    }
}
