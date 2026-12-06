using UnityEngine;

namespace LoveAtFirstBite.Flipping
{
    /// <summary>
    /// Marks an ingredient as flippable by the spatula. Put it on the same object as the
    /// ingredient's Rigidbody/Cookable. The SpatulaFlipController only flips objects that have
    /// this component AND are currently inside a pan.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Flippable : MonoBehaviour
    {
        [Tooltip("Seconds the flip animation takes.")]
        public float flipDuration = 0.35f;

        [Tooltip("How high (metres) the item lifts during the flip so it clears the pan.")]
        public float flipLift = 0.04f;

        /// <summary>True while a flip animation is playing (prevents re-triggering).</summary>
        public bool IsFlipping { get; private set; }

        Rigidbody m_Body;

        void Awake() => m_Body = GetComponent<Rigidbody>();

        /// <summary>Starts a 180-degree flip over flipDuration, lifting slightly to clear the pan.</summary>
        public void Flip()
        {
            if (IsFlipping) return;
            if (!gameObject.activeInHierarchy) return;
            StartCoroutine(FlipRoutine());
        }

        System.Collections.IEnumerator FlipRoutine()
        {
            IsFlipping = true;

            bool wasKinematic = m_Body.isKinematic;

            // Order matters. Go kinematic FIRST: Pan.CanStick rejects kinematic bodies, so the pan
            // immediately stops trying to (re)stick this item. THEN release the FixedJoint(s) that
            // already connect it to the pan. Doing it the other way lets the pan re-stick during the
            // one-frame gap and drag the pan along with the flip.
            m_Body.isKinematic = true;
            m_Body.linearVelocity = Vector3.zero;
            m_Body.angularVelocity = Vector3.zero;

            var cookable = GetComponent<Cookable>();
            var pans = Pan.Active;
            if (cookable != null && pans != null)
            {
                for (int i = 0; i < pans.Count; i++)
                    if (pans[i] != null) pans[i].Detach(cookable);
            }
            foreach (var joint in GetComponents<FixedJoint>())
                Destroy(joint);

            // Let the joint destruction take effect before moving the body.
            yield return new WaitForFixedUpdate();

            Vector3 startPos = m_Body.position;
            Quaternion startRot = m_Body.rotation;
            // Flip 180 degrees around the ingredient's forward axis (end over end, like a real flip).
            Quaternion endRot = Quaternion.AngleAxis(180f, transform.forward) * startRot;

            float t = 0f;
            while (t < flipDuration)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / flipDuration);
                float eased = u * u * (3f - 2f * u);
                float lift = Mathf.Sin(u * Mathf.PI) * flipLift;
                m_Body.MovePosition(startPos + Vector3.up * lift);
                m_Body.MoveRotation(Quaternion.Slerp(startRot, endRot, eased));
                yield return new WaitForFixedUpdate();
            }

            m_Body.MoveRotation(endRot);
            m_Body.position = startPos;
            m_Body.isKinematic = wasKinematic;
            m_Body.linearVelocity = Vector3.zero;
            m_Body.angularVelocity = Vector3.zero;

            IsFlipping = false;
            // The pan re-sticks the item automatically next FixedUpdate because it is resting in
            // the contents volume again, now flipped.
        }
    }
}
