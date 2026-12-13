using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Turns the phone into the distraction of the game: the crush sends messages and the player has 15 seconds to pick
/// up the phone and press a reply, while the food keeps cooking.
///
/// When a message arrives the phone chimes from where it lies (3D sound) and shakes on the table, and repeats that
/// every Ping Interval until it is picked up. A controller that already holds the phone vibrates instead.
/// The chat and the reply buttons are only shown while the phone is held (see <see cref="PhoneScreen"/>).
/// The timing and the mood rules live in <see cref="PhoneChat"/>. The messages come from a
/// <see cref="PhoneConversation"/> asset, or from the built-in default text when none is assigned.
///
/// Put it on the grabbable phone (Rigidbody + XRGrabInteractable + BoxCollider).
/// Menu: Tools > Love at First Bite > Setup Phone.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(AudioSource))]
public class PhoneMessenger : MonoBehaviour
{
    [Header("Content")]
    [Tooltip("Messages she sends, with the reply options. Empty uses the built-in default conversation.")]
    [SerializeField] PhoneConversation m_Conversation;

    [Header("Timing (seconds)")]
    [Tooltip("Wait for the kitchen round (the 10 minute timer) to start the messages, and stop them when it ends. " +
             "Without a KitchenRound in the scene the messages start at Play.")]
    [SerializeField] bool m_FollowRound = true;

    [Tooltip("Length of the round. Every message arrives, and can be answered, inside it.")]
    [SerializeField, Min(30f)] float m_RoundSeconds = 600f;

    [Tooltip("Earliest arrival of the first message after the round starts.")]
    [SerializeField, Min(0f)] float m_FirstMessageAfter = 10f;

    [Tooltip("Shortest time between two messages. The real gaps are random and often longer.")]
    [SerializeField, Min(1f)] float m_MinInterval = 30f;

    [Tooltip("Time the player has to reply.")]
    [SerializeField, Min(1f)] float m_ReplySeconds = 15f;

    [Header("Mood")]
    [SerializeField, Range(0f, 100f)] float m_StartMood = 100f;

    [Tooltip("Mood lost for every message left without a reply.")]
    [SerializeField, Min(0f)] float m_IgnorePenalty = 15f;

    [Header("Notification")]
    [Tooltip("Sound played from the phone. Empty uses a generated two-tone chime.")]
    [SerializeField] AudioClip m_NotificationClip;

    [SerializeField, Range(0f, 1f)] float m_Volume = 0.9f;

    [Tooltip("While a message waits and the phone is not held, the chime and the shake repeat this often.")]
    [SerializeField, Min(0.5f)] float m_PingInterval = 2.5f;

    [Tooltip("Vibration of the controller holding the phone when a message arrives.")]
    [SerializeField, Range(0f, 1f)] float m_HapticAmplitude = 0.6f;

    [SerializeField, Min(0f)] float m_HapticDuration = 0.25f;

    [Tooltip("How long the phone shakes on the table at each chime.")]
    [SerializeField, Min(0f)] float m_BuzzDuration = 0.6f;

    [Tooltip("How far (m) the model moves while it shakes. Only the model moves, not the Rigidbody.")]
    [SerializeField, Min(0f)] float m_BuzzAmount = 0.0015f;

    [Header("Screen")]
    [Tooltip("Model that shakes on the table. Empty uses the child that holds the first renderer.")]
    [SerializeField] Transform m_Visual;

    [Tooltip("Put the screen on the other big face of the phone.")]
    [SerializeField] bool m_ScreenOnBack;

    [Tooltip("Turn the screen 180 degrees, for when the text shows upside down.")]
    [SerializeField] bool m_FlipScreen;

    [Tooltip("Gap (m) between the phone body and the screen. Raise it if the model shows through while the phone moves.")]
    [SerializeField, Min(0f)] float m_ScreenLift = 0.005f;

    [Tooltip("Moves the screen in meters: x across the phone, y along it (toward the top of the text). " +
             "Changes apply live in Play mode; the outline shows in the Scene view when the phone is selected.")]
    [SerializeField] Vector2 m_ScreenOffset = Vector2.zero;

    [Tooltip("Border left free around the screen, as a fraction of the phone face on each side.")]
    [SerializeField, Range(0f, 0.3f)] float m_ScreenMargin = 0.06f;

    [Tooltip("Extra size multiplier of the screen.")]
    [SerializeField, Range(0.3f, 1.2f)] float m_ScreenSize = 1f;

    [Tooltip("Paint the model's own screen (materials whose name starts with 'Screen') glossy black, " +
             "so its picture never shows through the phone screen.")]
    [SerializeField] bool m_BlackenModelScreen = true;

    [Header("Holding")]
    [Tooltip("Resize the phone's BoxCollider to the visible model at Play, so the phone can be grabbed from any part of it.")]
    [SerializeField] bool m_FitColliderToModel = true;
    [Tooltip("When grabbed, the phone stands upright in the hand with the screen facing you, " +
             "instead of keeping the angle it had on the table. Ignored when the grab already has an Attach Transform.")]
    [SerializeField] bool m_HoldUpright = true;

    [Tooltip("Where the hand holds the phone along its length: 0 = middle, 1 = bottom edge. " +
             "Higher keeps the hand further below the screen. Applies live in Play mode.")]
    [SerializeField, Range(0f, 1.2f)] float m_GripAlong = 0.8f;

    [Tooltip("How far (m) behind the screen the hand is held, so the hand stays behind the phone. Applies live in Play mode.")]
    [SerializeField, Range(0f, 0.1f)] float m_GripBehind = 0.015f;

    [Tooltip("Answer with the keyboard while the phone is held: Up/Down choose a reply, Enter sends it. " +
             "Meant for the XR Device Simulator; keys 1-3 are taken by the simulator.")]
    [SerializeField] bool m_KeyboardReplies = true;

    [Header("Debug")]
    [Tooltip("Seed for the random gaps and follow-ups. 0 picks a new one every run.")]
    [SerializeField] int m_Seed;

    PhoneChat m_Chat;
    bool m_WaitingForWakeUp;
    string m_Invitation;
    public event System.Action<double> InvitationDelivered;
    PhoneScreen m_Screen;
    PhoneConversation m_RuntimeConversation;
    XRGrabInteractable m_Grab;
    AudioSource m_Audio;
    AudioClip m_GeneratedClip;
    IXRSelectInteractor m_Holder;

    float m_NextPingTime;
    float m_BuzzUntil;
    Vector3 m_VisualRest;
    bool m_Buzzing;
    int m_Selected;
    Bounds m_Body;
    Transform m_Attach;
    Material m_BlackScreenMaterial;
    bool m_Started;
    KitchenRound m_Round;
    float m_NextRoundSearch;

    /// <summary>The conversation state (phase, mood, lines). Null before Awake.</summary>
    public PhoneChat Chat => m_Chat;

    public bool IsHeld => m_Grab != null && m_Grab.isSelected;

    public float Mood => m_Chat != null ? m_Chat.Mood : m_StartMood;

    /// <summary>Answers the waiting message with reply number <paramref name="option"/>.</summary>
    public bool Answer(int option) => m_Chat != null && m_Chat.TryAnswer(option);

    void Awake()
    {
        m_Grab = GetComponent<XRGrabInteractable>();
        m_Audio = GetComponent<AudioSource>();
        SetupAudio();

        if (m_Visual == null) m_Visual = FindVisual();
        if (m_Visual != null) m_VisualRest = m_Visual.localPosition;
        m_Body = PhoneScreen.MeasureBody(transform, m_Visual); // before any shake moves the model
        FitColliderToModel();
        SetupUprightAttach();
        if (m_BlackenModelScreen) BlackenModelScreen();

        var conversation = m_Conversation;
        if (conversation == null)
        {
            m_RuntimeConversation = PhoneConversation.CreateDefault();
            conversation = m_RuntimeConversation;
        }

        m_Invitation = conversation.Invitation;
        var settings = new PhoneChat.Settings
        {
            RoundDuration = m_RoundSeconds,
            FirstDelay = m_FirstMessageAfter,
            MinGap = m_MinInterval,
            ReplyWindow = m_ReplySeconds,
            StartMood = m_StartMood,
            IgnorePenalty = m_IgnorePenalty,
        };
        m_Chat = new PhoneChat(conversation.Messages, conversation.IgnoredFollowUps, settings, m_Seed);
        m_Chat.MessageArrived += OnMessageArrived;
        m_Chat.LinesChanged += OnLinesChanged;

        m_Screen = new PhoneScreen();
        var follow = m_Grab != null && m_Grab.predictedVisualsTransform != null ? m_Grab.predictedVisualsTransform : m_Visual;
        m_Screen.Build(transform, m_Body, ScreenPlacement(), conversation.ContactName, Camera.main, follow);
        m_Screen.ReplyClicked += OnReplyClicked;
    }

    PhoneScreen.Placement ScreenPlacement() => new PhoneScreen.Placement
    {
        OnBack = m_ScreenOnBack,
        Flip = m_FlipScreen,
        Lift = m_ScreenLift,
        UnitsPerMeter = 5000f,
        Margin = m_ScreenMargin,
        Offset = m_ScreenOffset,
        SizeScale = m_ScreenSize,
    };

#if UNITY_EDITOR
    // Lets the screen settings be tuned live in Play mode.
    void OnValidate()
    {
        if (!Application.isPlaying || m_Screen == null) return;
        m_Screen.Place(transform, m_Body, ScreenPlacement());
        if (m_Attach != null) PlaceAttach(m_Attach);
    }

    // Outline of the screen in the Scene view, so it can be placed without pressing Play.
    void OnDrawGizmosSelected()
    {
        var body = Application.isPlaying ? m_Body : PhoneScreen.MeasureBody(transform, m_Visual != null ? m_Visual : FindVisual());
        var layout = PhoneScreen.ComputeLayout(transform, body, ScreenPlacement());

        Gizmos.matrix = transform.localToWorldMatrix * Matrix4x4.TRS(layout.LocalPosition, layout.LocalRotation, layout.LocalScale);
        Gizmos.color = new Color(0f, 0.8f, 1f, 0.9f);
        Gizmos.DrawWireCube(Vector3.zero, new Vector3(layout.Size.x, layout.Size.y, 0f));
        Gizmos.color = new Color(0f, 0.8f, 1f, 0.25f);
        Gizmos.DrawCube(Vector3.zero, new Vector3(layout.Size.x, layout.Size.y, 0f));
        // Small bar at the top edge of the text.
        Gizmos.color = Color.yellow;
        Gizmos.DrawCube(new Vector3(0f, layout.Size.y * 0.45f, 0f), new Vector3(layout.Size.x * 0.3f, layout.Size.y * 0.03f, 0f));
        Gizmos.matrix = Matrix4x4.identity;
    }
#endif

    void OnEnable()
    {
        if (m_Grab == null) return;
        m_Grab.selectEntered.AddListener(OnGrabbed);
        m_Grab.selectExited.AddListener(OnReleased);
    }

    void OnDisable()
    {
        if (m_Grab != null)
        {
            m_Grab.selectEntered.RemoveListener(OnGrabbed);
            m_Grab.selectExited.RemoveListener(OnReleased);
        }
        StopBuzz();
    }

    void OnDestroy()
    {
        if (m_Chat != null)
        {
            m_Chat.MessageArrived -= OnMessageArrived;
            m_Chat.LinesChanged -= OnLinesChanged;
        }
        if (m_Screen != null)
        {
            m_Screen.ReplyClicked -= OnReplyClicked;
            m_Screen.Destroy();
        }
        if (m_GeneratedClip != null) Destroy(m_GeneratedClip);
        if (m_RuntimeConversation != null) Destroy(m_RuntimeConversation);
        if (m_BlackScreenMaterial != null) Destroy(m_BlackScreenMaterial);
        if (m_Round != null) m_Round.OnMealServed -= OnRoundEnded;
    }

    // The messages run with the kitchen round: they start when the round is running and stop when the meal is served
    // or the time is up. A scene without a KitchenRound starts them right away.
    bool CheckStarted()
    {
        if (m_Started) return true;

        if (m_FollowRound)
        {
            if (m_Round == null && Time.unscaledTime >= m_NextRoundSearch)
            {
                m_NextRoundSearch = Time.unscaledTime + 0.5f;
                m_Round = FindFirstObjectByType<KitchenRound>(FindObjectsInactive.Include);
            }
            if (m_Round != null)
            {
                if (!m_Round.IsRunning) return false; // the round starts after the wake-up invitation
                m_Round.OnMealServed += OnRoundEnded;
            }
        }

        m_Started = true;
        return true;
    }

    void OnRoundEnded(PlateResult result)
    {
        m_Chat?.Stop();
        StopBuzz();
    }

    public void WaitForWakeUp() => m_WaitingForWakeUp = true;

    public void DeliverWakeUpInvitation()
    {
        if (!m_WaitingForWakeUp || !m_Chat.DeliverInvitation(m_Invitation)) return;
        m_WaitingForWakeUp = false;
        Ping();
        m_Screen.Render(m_Chat, IsHeld);
        InvitationDelivered?.Invoke(Time.timeAsDouble);
        if (!IsHeld && Camera.main != null)
            m_Screen.ShowBedsideNotification(Camera.main.transform, m_Invitation);
    }

    void Update()
    {
        // The timed messages run with the kitchen round; the wake-up invitation is delivered separately.
        bool started = CheckStarted();
        if (started && !m_WaitingForWakeUp) m_Chat.Tick(Time.deltaTime);

        bool held = IsHeld;
        if (m_Chat.CurrentPhase == PhoneChat.Phase.Pending && !held && Time.time >= m_NextPingTime)
            Ping();

        int selected = HandleKeyboard(held);
        UpdateBuzz(held);
        m_Screen.Render(m_Chat, held, selected);
    }

    // Up/Down move the highlight over the reply buttons, Enter sends the highlighted one.
    // Returns the highlighted reply, or -1 when the keyboard is not in use.
    int HandleKeyboard(bool held)
    {
        if (!m_KeyboardReplies || !held || m_Chat.CurrentPhase != PhoneChat.Phase.Pending) return -1;

        int count = Mathf.Min(PhoneChat.RepliesOf(m_Chat.Current).Count, PhoneScreen.MaxButtons);
        m_Selected = Mathf.Clamp(m_Selected, 0, count - 1);

        var keyboard = Keyboard.current;
        if (keyboard == null) return m_Selected;

        if (keyboard.upArrowKey.wasPressedThisFrame) m_Selected = (m_Selected - 1 + count) % count;
        if (keyboard.downArrowKey.wasPressedThisFrame) m_Selected = (m_Selected + 1) % count;

        if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
        {
            Answer(m_Selected);
            return -1;
        }
        return m_Selected;
    }

    // An attach point whose axes match the screen: XRGrabInteractable lines it up with the hand, so the screen
    // ends up facing back along the controller (toward the player) with its top pointing up.
    void SetupUprightAttach()
    {
        if (!m_HoldUpright || m_Grab == null) return;
        if (m_Grab.attachTransform != null && m_Grab.attachTransform != transform) return;

        var attach = new GameObject("PhoneAttach").transform;
        attach.SetParent(transform, false);
        PlaceAttach(attach);
        m_Grab.attachTransform = attach;
        m_Attach = attach;
    }

    // The grab collider covers the whole visible model, so the phone can be picked up from any part of it.
    // Only the collider changes; the attach point (where the hand holds it) stays as set in SetupUprightAttach.
    void FitColliderToModel()
    {
        if (!m_FitColliderToModel || m_Visual == null) return;
        var box = GetComponent<BoxCollider>();
        if (box == null) return;
        box.center = m_Body.center;
        box.size = m_Body.size;
    }

    // The hand holds the lower part of the phone, a little behind it, so the screen stays above and in front of the hand.
    void PlaceAttach(Transform attach)
    {
        var rotation = PhoneScreen.FaceRotation(m_ScreenOnBack, m_FlipScreen);
        Vector3 up = rotation * Vector3.up;                 // toward the top of the text, phone-local
        Vector3 toViewer = m_ScreenOnBack ? Vector3.down : Vector3.up;
        float metersPerLocalNormal = Mathf.Max(transform.TransformVector(toViewer).magnitude, 1e-6f);

        float halfLength = Mathf.Abs(Vector3.Dot(m_Body.extents, new Vector3(Mathf.Abs(up.x), Mathf.Abs(up.y), Mathf.Abs(up.z))));
        float halfThickness = m_Body.extents.y;

        attach.localPosition = m_Body.center
                               - up * (halfLength * m_GripAlong)
                               - toViewer * (halfThickness + m_GripBehind / metersPerLocalNormal);
        attach.localRotation = rotation;
    }

    // Gives the model's own screen a glossy black copy of its material. The copy keeps the shader, so it also works in builds.
    void BlackenModelScreen()
    {
        if (m_Visual == null) return;

        foreach (var renderer in m_Visual.GetComponentsInChildren<Renderer>(true))
        {
            var materials = renderer.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < materials.Length; i++)
            {
                var material = materials[i];
                if (material == null || !material.name.StartsWith("Screen", System.StringComparison.OrdinalIgnoreCase)) continue;

                if (m_BlackScreenMaterial == null)
                {
                    m_BlackScreenMaterial = new Material(material) { name = "PhoneScreen_Black" };
                    if (m_BlackScreenMaterial.HasProperty("_BaseMap")) m_BlackScreenMaterial.SetTexture("_BaseMap", null);
                    if (m_BlackScreenMaterial.HasProperty("_MainTex")) m_BlackScreenMaterial.SetTexture("_MainTex", null);
                    if (m_BlackScreenMaterial.HasProperty("_BaseColor")) m_BlackScreenMaterial.SetColor("_BaseColor", new Color(0.02f, 0.02f, 0.025f));
                    if (m_BlackScreenMaterial.HasProperty("_Color")) m_BlackScreenMaterial.SetColor("_Color", new Color(0.02f, 0.02f, 0.025f));
                    if (m_BlackScreenMaterial.HasProperty("_EmissionColor")) m_BlackScreenMaterial.SetColor("_EmissionColor", Color.black);
                    m_BlackScreenMaterial.DisableKeyword("_EMISSION");
                    if (m_BlackScreenMaterial.HasProperty("_Smoothness")) m_BlackScreenMaterial.SetFloat("_Smoothness", 0.85f);
                }
                materials[i] = m_BlackScreenMaterial;
                changed = true;
            }
            if (changed) renderer.sharedMaterials = materials;
        }
    }

    void OnMessageArrived(PhoneConversation.Message message)
    {
        m_Selected = 0;
        Ping();
    }

    void OnLinesChanged() => m_Screen?.MarkLinesDirty();

    void OnReplyClicked(int option) => Answer(option);

    void OnGrabbed(SelectEnterEventArgs args)
    {
        m_Holder = args.interactorObject;
        StopBuzz();
    }

    void OnReleased(SelectExitEventArgs args)
    {
        m_Holder = m_Grab != null && m_Grab.isSelected ? m_Grab.firstInteractorSelecting : null;
    }

    void Ping()
    {
        m_NextPingTime = Time.time + m_PingInterval;

        var clip = m_NotificationClip != null ? m_NotificationClip : m_GeneratedClip;
        if (clip != null) m_Audio.PlayOneShot(clip, m_Volume);

        if (IsHeld) SendHaptic();
        else m_BuzzUntil = Time.time + m_BuzzDuration;
    }

    void SendHaptic()
    {
        if (m_HapticAmplitude <= 0f || m_HapticDuration <= 0f) return;
        if (m_Holder is XRBaseInputInteractor input) input.SendHapticImpulse(m_HapticAmplitude, m_HapticDuration);
    }

    // Shakes only the model, around its rest position, in the horizontal plane of the world.
    void UpdateBuzz(bool held)
    {
        if (m_Visual == null) return;

        if (!held && Time.time < m_BuzzUntil)
        {
            var offset = new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)) * m_BuzzAmount;
            var parent = m_Visual.parent;
            m_Visual.localPosition = m_VisualRest + (parent != null ? parent.InverseTransformVector(offset) : offset);
            m_Buzzing = true;
        }
        else if (m_Buzzing)
        {
            StopBuzz();
        }
    }

    void StopBuzz()
    {
        if (m_Visual != null && m_Buzzing) m_Visual.localPosition = m_VisualRest;
        m_Buzzing = false;
    }

    void SetupAudio()
    {
        m_Audio.playOnAwake = false;
        m_Audio.loop = false;
        m_Audio.spatialBlend = 1f;
        m_Audio.rolloffMode = AudioRolloffMode.Logarithmic;
        m_Audio.minDistance = 0.6f;
        m_Audio.maxDistance = 12f;
        m_Audio.dopplerLevel = 0f;

        if (m_NotificationClip == null) m_GeneratedClip = CreateChime();
    }

    // The direct child that holds the first renderer under the phone, so the whole model shakes together.
    Transform FindVisual()
    {
        var renderer = GetComponentInChildren<Renderer>(true);
        if (renderer == null || renderer.transform == transform) return null;

        var t = renderer.transform;
        while (t.parent != null && t.parent != transform) t = t.parent;
        return t.parent == transform ? t : null;
    }

    // Two short rising notes, like a message tone.
    static AudioClip CreateChime()
    {
        const int sampleRate = 44100;
        const float noteSeconds = 0.14f;
        const float gapSeconds = 0.04f;
        float[] frequencies = { 1046.5f, 1568f };

        int noteSamples = (int)(sampleRate * noteSeconds);
        int gapSamples = (int)(sampleRate * gapSeconds);
        var data = new float[noteSamples * frequencies.Length + gapSamples * (frequencies.Length - 1)];

        int offset = 0;
        foreach (float frequency in frequencies)
        {
            for (int i = 0; i < noteSamples; i++)
            {
                float t = i / (float)sampleRate;
                float attack = Mathf.Min(1f, i / (sampleRate * 0.005f));
                float envelope = attack * Mathf.Exp(-t * 18f);
                data[offset + i] = Mathf.Sin(2f * Mathf.PI * frequency * t) * envelope * 0.6f;
            }
            offset += noteSamples + gapSamples;
        }

        var clip = AudioClip.Create("PhoneChime", data.Length, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
