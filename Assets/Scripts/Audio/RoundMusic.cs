using UnityEngine;

namespace LoveAtFirstBite.Audio
{
    /// <summary>
    /// Drives the round's music based on the KitchenRound timer:
    ///  - chill_music plays while the round runs normally,
    ///  - at 90s left it switches to graba, whose pitch rises as time runs out (faster/more urgent),
    ///  - in the last 20s a tick plays once per second (speeding up near zero).
    /// When the round ends, everything stops.
    ///
    /// Put this on a GameObject with three AudioSources assigned below. KitchenRound.SecondsLeft
    /// provides the time left.
    /// </summary>
    public class RoundMusic : MonoBehaviour
    {
        [Header("Round")]
        [SerializeField] KitchenRound m_Round;

        [Header("Audio sources")]
        [Tooltip("Plays chill_music (looping) during the calm part of the round.")]
        [SerializeField] AudioSource m_ChillSource;
        [Tooltip("Plays graba (looping). Its pitch rises as time runs out.")]
        [SerializeField] AudioSource m_RushSource;
        [Tooltip("Plays a short tick clip once per second in the final seconds.")]
        [SerializeField] AudioSource m_TickSource;

        [Header("Timing (seconds left)")]
        [Tooltip("When this many seconds remain, chill stops and graba (rush) starts.")]
        [SerializeField] float m_RushAt = 90f;
        [Tooltip("When this many seconds remain, the tick starts.")]
        [SerializeField] float m_TickAt = 20f;

        [Header("Rush pitch ramp")]
        [Tooltip("Graba pitch when the rush begins.")]
        [SerializeField] float m_RushStartPitch = 1.0f;
        [Tooltip("Graba pitch at 0 seconds left (higher = faster/more urgent).")]
        [SerializeField] float m_RushEndPitch = 1.4f;

        bool m_WasRunning;
        bool m_RushStarted;
        bool m_TickStarted;
        float m_NextTickAt;

        void Update()
        {
            if (m_Round == null) return;

            bool running = m_Round.IsRunning;

            // Round just started: begin chill music, reset state.
            if (running && !m_WasRunning) StartRound();
            // Round just ended: stop everything.
            if (!running && m_WasRunning) StopAll();
            m_WasRunning = running;

            if (!running) return;

            float left = m_Round.SecondsLeft;

            // Switch chill -> graba when we cross into the rush window.
            if (!m_RushStarted && left <= m_RushAt)
            {
                m_RushStarted = true;
                if (m_ChillSource != null) m_ChillSource.Stop();
                if (m_RushSource != null) { m_RushSource.loop = true; m_RushSource.Play(); }
            }

            // Ramp graba's pitch from start to end pitch over the rush window down to 0.
            if (m_RushStarted && m_RushSource != null)
            {
                float t = 1f - Mathf.Clamp01(left / Mathf.Max(0.01f, m_RushAt)); // 0 at rush start -> 1 at zero
                m_RushSource.pitch = Mathf.Lerp(m_RushStartPitch, m_RushEndPitch, t);
            }

            // Tick once per second in the final window, speeding up slightly as it approaches zero.
            if (left <= m_TickAt)
            {
                if (!m_TickStarted) { m_TickStarted = true; m_NextTickAt = Time.time; }
                if (Time.time >= m_NextTickAt && m_TickSource != null && m_TickSource.clip != null)
                {
                    m_TickSource.PlayOneShot(m_TickSource.clip);
                    // Interval shrinks from 1.0s down to ~0.4s as time runs out.
                    float interval = Mathf.Lerp(0.4f, 1.0f, Mathf.Clamp01(left / m_TickAt));
                    m_NextTickAt = Time.time + interval;
                }
            }
        }

        void StartRound()
        {
            m_RushStarted = false;
            m_TickStarted = false;
            if (m_RushSource != null) m_RushSource.Stop();
            if (m_TickSource != null) m_TickSource.Stop();
            if (m_ChillSource != null)
            {
                m_ChillSource.loop = true;
                m_ChillSource.pitch = 1f;
                m_ChillSource.Play();
            }
        }

        void StopAll()
        {
            if (m_ChillSource != null) m_ChillSource.Stop();
            if (m_RushSource != null) m_RushSource.Stop();
            if (m_TickSource != null) m_TickSource.Stop();
        }
    }
}
