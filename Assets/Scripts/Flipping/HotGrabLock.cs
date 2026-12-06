using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LoveAtFirstBite.Flipping
{
    /// <summary>
    /// Blocks hand-grab on an ingredient while it is HOT (resting in a pan that currently has
    /// heat), so hot food can only be moved with the spatula. When off the heat it is hand-grabbable
    /// again.
    ///
    /// It does NOT disable the XRGrabInteractable component (that deregisters it from the
    /// Interaction Manager and breaks the pan's stick/cook loop). Instead it swaps the
    /// interactable's interaction-layer mask: empty while hot (nothing can select it), restored
    /// when cool. The component stays enabled and registered, so cooking/sticking keep working.
    /// </summary>
    [RequireComponent(typeof(Cookable))]
    public class HotGrabLock : MonoBehaviour
    {
        XRGrabInteractable m_Grab;
        Cookable m_Cookable;
        InteractionLayerMask m_OriginalLayers;
        bool m_Captured;

        /// <summary>True when the item is on a heated pan right now.</summary>
        public bool IsHot { get; private set; }

        void Awake()
        {
            m_Grab = GetComponent<XRGrabInteractable>();
            m_Cookable = GetComponent<Cookable>();
            if (m_Grab != null)
            {
                m_OriginalLayers = m_Grab.interactionLayers;
                m_Captured = true;
            }
        }

        void FixedUpdate()
        {
            bool hot = ComputeHot();
            if (hot == IsHot) return;
            IsHot = hot;

            if (m_Grab == null || !m_Captured) return;
            // Don't change anything while it's actually held.
            if (m_Grab.isSelected) return;

            // Empty mask = no interactor can grab it; restore the original mask when cool.
            m_Grab.interactionLayers = hot ? (InteractionLayerMask)0 : m_OriginalLayers;
        }

        bool ComputeHot()
        {
            var pans = Pan.Active;
            if (pans == null || m_Cookable == null) return false;
            for (int i = 0; i < pans.Count; i++)
            {
                var pan = pans[i];
                if (pan == null) continue;
                bool inThisPan = pan.IsStuck(m_Cookable) || pan.ContainsPoint(transform.position);
                if (inThisPan && pan.CurrentHeat > 0f) return true;
            }
            return false;
        }
    }
}
