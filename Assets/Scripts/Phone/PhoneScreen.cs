using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;
using Object = UnityEngine.Object;

/// <summary>
/// The phone display, built in code as a world-space canvas lying on one face of the phone collider.
///
/// While the phone is on the table the screen is off, or shows a lock-screen notification with a countdown when a
/// message waits. Only when the phone is held does it show the chat and the reply buttons, so the player has to pick
/// it up to answer. The buttons work with the XR ray and poke interactors (TrackedDeviceGraphicRaycaster) and with
/// the mouse (GraphicRaycaster).
/// </summary>
public class PhoneScreen
{
    public struct Placement
    {
        /// <summary>Put the screen on the -Y face of the phone instead of +Y.</summary>
        public bool OnBack;
        /// <summary>Turn the screen 180 degrees, for when the text shows upside down.</summary>
        public bool Flip;
        /// <summary>Gap in meters between the face and the screen.</summary>
        public float Lift;
        /// <summary>Canvas units per meter. 5000 means 1 unit = 0.2 mm.</summary>
        public float UnitsPerMeter;
        /// <summary>Border left free on each side, as a fraction of the face size.</summary>
        public float Margin;
        /// <summary>Shift of the screen in meters: x across the phone, y along it (toward the top of the text).</summary>
        public Vector2 Offset;
        /// <summary>Multiplies the screen size after the margin.</summary>
        public float SizeScale;
    }

    /// <summary>Pose and size of the screen, in the local space of the phone.</summary>
    public struct Layout
    {
        public Vector3 LocalPosition;
        public Quaternion LocalRotation;
        public Vector3 LocalScale;
        /// <summary>Canvas size in canvas units.</summary>
        public Vector2 Size;
    }

    const float Pad = 12f;
    const float HeaderHeight = 64f;
    const float BarHeight = 8f;
    const float ButtonHeight = 58f;
    const float ButtonGap = 8f;

    /// <summary>Most reply buttons the screen can show.</summary>
    public const int MaxButtons = 3;
    const float RepliesHeight = MaxButtons * ButtonHeight + (MaxButtons - 1) * ButtonGap;
    const float ChatFontSize = 22f;
    const float BubblePad = 10f;
    const float BubbleGap = 8f;
    const float BubbleWidthFraction = 0.78f;

    static readonly Color k_Background = new Color(0.07f, 0.08f, 0.10f);
    static readonly Color k_Header = new Color(0.12f, 0.14f, 0.18f);
    static readonly Color k_BarBack = new Color(0.20f, 0.22f, 0.26f);
    static readonly Color k_Urgent = new Color(0.92f, 0.25f, 0.20f);
    static readonly Color k_Calm = new Color(0.25f, 0.80f, 0.40f);
    static readonly Color k_HerBubble = new Color(0.20f, 0.23f, 0.29f);
    static readonly Color k_MyBubble = new Color(0.18f, 0.45f, 0.90f);
    static readonly Color k_Button = new Color(0.18f, 0.45f, 0.90f);
    static readonly Color k_ButtonSelected = Color.white;
    static readonly Color k_ButtonSelectedText = new Color(0.10f, 0.25f, 0.60f);
    static readonly Color k_Off = Color.black;
    static readonly Color k_Dim = new Color(0.65f, 0.68f, 0.72f);
    static readonly Color k_Warning = new Color(1f, 0.82f, 0.30f);

    /// <summary>Raised when a reply button is pressed, with its index.</summary>
    public event Action<int> ReplyClicked;

    GameObject m_Root;
    Vector2 m_Size;
    GraphicRaycaster m_Raycaster;
    TrackedDeviceGraphicRaycaster m_TrackedRaycaster;
    Transform m_Follow;
    Matrix4x4 m_FollowRestInPhone = Matrix4x4.identity;

    TextMeshProUGUI m_Mood;
    GameObject m_Bar;
    RectTransform m_BarFill;
    Image m_BarFillImage;
    RectTransform m_Chat;
    TextMeshProUGUI m_Hint;
    GameObject m_Replies;
    readonly List<Button> m_Buttons = new List<Button>();
    readonly List<TextMeshProUGUI> m_ButtonLabels = new List<TextMeshProUGUI>();

    GameObject m_Lock;
    GameObject m_LockContent;
    TextMeshProUGUI m_InvitationPreview;
    GameObject m_BedsideNotification;
    string m_ContactName;
    TextMeshProUGUI m_LockCountdown;
    RectTransform m_LockBarFill;
    Image m_LockBarFillImage;

    readonly List<GameObject> m_Bubbles = new List<GameObject>();
    bool m_BubblesDirty = true;
    float m_ChatBottom = -1f;
    PhoneConversation.Message m_ShownMessage;
    bool m_ShownAnyMessage;
    int m_ShownMood = -1;
    int m_ShownSeconds = -1;
    int m_ShownSelected = -2;

    public GameObject Root => m_Root;

    /// <summary>Creates the canvas under <paramref name="phone"/>, on a face of <paramref name="face"/>.</summary>
    /// <param name="face">Box of the phone body in the phone's local space (see <see cref="MeasureBody"/>).</param>
    /// <param name="follow">
    /// Model the screen sticks to (a child of the phone, at its rest pose now). While the phone is held, XRI can
    /// move the model ahead of the Rigidbody (predicted visuals); a screen on the Rigidbody would then lag behind
    /// the model and flicker through it. Null keeps the screen on the phone itself.
    /// </param>
    public void Build(Transform phone, Bounds face, Placement placement, string contactName, Camera eventCamera,
        Transform follow = null)
    {
        if (m_Root != null) Destroy();
        m_ContactName = contactName;

        m_Follow = follow != null && follow != phone && follow.IsChildOf(phone) ? follow : null;
        m_FollowRestInPhone = m_Follow != null ? phone.worldToLocalMatrix * m_Follow.localToWorldMatrix : Matrix4x4.identity;

        m_Root = new GameObject("PhoneScreen", typeof(RectTransform));
        m_Root.layer = phone.gameObject.layer;
        var root = (RectTransform)m_Root.transform;
        root.SetParent(m_Follow != null ? m_Follow : phone, false);

        var canvas = m_Root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = eventCamera;
        m_Raycaster = m_Root.AddComponent<GraphicRaycaster>();
        m_TrackedRaycaster = m_Root.AddComponent<TrackedDeviceGraphicRaycaster>();

        root.pivot = new Vector2(0.5f, 0.5f);
        Place(phone, face, placement);

        BuildChatView(root, contactName);
        BuildLockView(root, contactName);
    }

    /// <summary>Moves and resizes an already built screen. Safe to call every time a setting changes.</summary>
    public void Place(Transform phone, Bounds face, Placement placement)
    {
        if (m_Root == null) return;

        var layout = ComputeLayout(phone, face, placement);
        var root = (RectTransform)m_Root.transform;
        if (m_Follow == null)
        {
            root.localPosition = layout.LocalPosition;
            root.localRotation = layout.LocalRotation;
            root.localScale = layout.LocalScale;
        }
        else
        {
            // The layout is in phone space; express it in the model's space, relative to the model's rest pose.
            var inFollow = m_FollowRestInPhone.inverse * Matrix4x4.TRS(layout.LocalPosition, layout.LocalRotation, layout.LocalScale);
            root.localPosition = inFollow.GetColumn(3);
            root.localRotation = inFollow.rotation;
            root.localScale = inFollow.lossyScale;
        }
        root.sizeDelta = layout.Size;
        m_Size = layout.Size;
        m_BubblesDirty = true;
    }

    public void Destroy()
    {
        if (m_BedsideNotification != null) Object.Destroy(m_BedsideNotification);
        if (m_Root != null) Object.Destroy(m_Root);
        m_Root = null;
        m_Bubbles.Clear();
        m_Buttons.Clear();
        m_ButtonLabels.Clear();
    }

    /// <summary>Call when a line was added to the chat.</summary>
    public void MarkLinesDirty() => m_BubblesDirty = true;

    /// <summary>
    /// Rotation, in the phone's local space, of the screen on the chosen face: its visible side looks out of the face
    /// and its up runs along the phone length.
    /// </summary>
    public static Quaternion FaceRotation(bool onBack, bool flip)
    {
        Vector3 normal = onBack ? Vector3.down : Vector3.up;

        // The visible side of a canvas looks along its -Z, so -Z must point out of the face.
        Quaternion rotation = Quaternion.LookRotation(-normal, Vector3.forward);
        if (flip) rotation *= Quaternion.Euler(0f, 0f, 180f);
        return rotation;
    }

    /// <summary>Updates the screen for this frame.</summary>
    /// <param name="selected">Reply highlighted for the keyboard, or -1 for none.</param>
    public void Render(PhoneChat chat, bool held, int selected = -1)
    {
        if (m_Root == null || chat == null) return;

        bool pending = chat.CurrentPhase == PhoneChat.Phase.Pending;
        bool showReplies = held && pending;
        float fraction = chat.ReplyFraction;

        if (held && m_BedsideNotification != null) Object.Destroy(m_BedsideNotification);
        m_Lock.SetActive(!held);

        // The screen only takes pointer hits while the phone is held. On the table a ray pointed at the screen
        // would hit the UI instead of the phone and the grab would not start.
        if (m_Raycaster != null && m_Raycaster.enabled != held) m_Raycaster.enabled = held;
        if (m_TrackedRaycaster != null && m_TrackedRaycaster.enabled != held) m_TrackedRaycaster.enabled = held;
        m_LockContent.SetActive(!held && pending);
        bool preview = !held && chat.Invitation != null && chat.Lines.Count == 1;
        m_InvitationPreview.gameObject.SetActive(preview);
        m_Replies.SetActive(showReplies);
        m_Bar.SetActive(pending);

        if (pending)
        {
            SetFill(m_BarFill, m_BarFillImage, fraction);
            SetFill(m_LockBarFill, m_LockBarFillImage, fraction);

            int seconds = Mathf.CeilToInt(chat.ReplyTimeLeft);
            if (seconds != m_ShownSeconds)
            {
                m_ShownSeconds = seconds;
                m_LockCountdown.text = seconds.ToString();
            }
        }

        int mood = Mathf.RoundToInt(chat.Mood);
        if (mood != m_ShownMood)
        {
            m_ShownMood = mood;
            m_Mood.text = $"Mood {mood}%";
        }

        if (!m_ShownAnyMessage || !ReferenceEquals(chat.Current, m_ShownMessage))
        {
            m_ShownAnyMessage = true;
            m_ShownMessage = chat.Current;
            SetReplies(chat.Current);
            m_ShownSelected = -2;
        }

        if (selected != m_ShownSelected)
        {
            m_ShownSelected = selected;
            for (int i = 0; i < m_Buttons.Count; i++)
            {
                bool on = i == selected;
                ((Image)m_Buttons[i].targetGraphic).color = on ? k_ButtonSelected : k_Button;
                m_ButtonLabels[i].color = on ? k_ButtonSelectedText : Color.white;
            }
        }

        // The chat shrinks while the reply buttons are shown, so the newest message stays visible above them.
        float bottom = showReplies ? RepliesHeight + 2f * Pad : Pad;
        if (!Mathf.Approximately(bottom, m_ChatBottom))
        {
            m_ChatBottom = bottom;
            m_Chat.offsetMin = new Vector2(Pad, bottom);
            m_BubblesDirty = true;
        }

        if (m_BubblesDirty)
        {
            m_BubblesDirty = false;
            if (chat.Invitation != null)
                m_InvitationPreview.text = $"{m_ContactName}\n\n{chat.Invitation}";
            RebuildBubbles(chat.Lines);
        }

        m_Hint.gameObject.SetActive(chat.Lines.Count == 0);
    }

    // The phone is below the standing player's field of view. Also show the incoming
    // message at eye level, fixed in the room so the player can turn away freely.
    public void ShowBedsideNotification(Transform head, string invitation)
    {
        m_BedsideNotification = new GameObject("Bedside notification", typeof(RectTransform), typeof(Canvas));
        m_BedsideNotification.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        var card = (RectTransform)m_BedsideNotification.transform;
        card.SetPositionAndRotation(head.position + head.forward * 0.85f - head.up * 0.08f, head.rotation);
        card.sizeDelta = new Vector2(560f, 228f);
        card.localScale = Vector3.one * 0.001f;
        Stretch(NewImage("Background", card, k_Header).rectTransform);

        var sender = NewText("Sender", card, 28f, TextAlignmentOptions.MidlineLeft, k_Warning, FontStyles.Bold);
        SetRect(sender.rectTransform, Vector2.up, Vector2.one, new Vector2(28f, -60f), new Vector2(-28f, -12f));
        sender.text = m_ContactName;
        var message = NewText("Message", card, 27f, TextAlignmentOptions.TopLeft, Color.white, FontStyles.Normal);
        SetRect(message.rectTransform, Vector2.zero, Vector2.one, new Vector2(28f, 16f), new Vector2(-28f, -64f));
        message.text = invitation;
        Object.Destroy(m_BedsideNotification, 8f);
    }

    // ---- Placement ----

    /// <summary>
    /// Box of the phone body in the phone's local space, measured from the meshes under <paramref name="visual"/>
    /// (the model). Falls back to the BoxCollider of the phone, then to a unit cube.
    /// </summary>
    public static Bounds MeasureBody(Transform phone, Transform visual)
    {
        bool found = false;
        var bounds = new Bounds();

        if (visual != null)
        {
            var toPhone = phone.worldToLocalMatrix;
            foreach (var filter in visual.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                if (mesh == null) continue;

                var matrix = toPhone * filter.transform.localToWorldMatrix;
                var meshBounds = mesh.bounds;
                for (int c = 0; c < 8; c++)
                {
                    var corner = meshBounds.center + Vector3.Scale(meshBounds.extents,
                        new Vector3((c & 1) == 0 ? -1f : 1f, (c & 2) == 0 ? -1f : 1f, (c & 4) == 0 ? -1f : 1f));
                    var point = matrix.MultiplyPoint3x4(corner);
                    if (!found) { bounds = new Bounds(point, Vector3.zero); found = true; }
                    else bounds.Encapsulate(point);
                }
            }
        }
        if (found) return bounds;

        var box = phone.GetComponent<BoxCollider>();
        return box != null ? new Bounds(box.center, box.size) : new Bounds(Vector3.zero, Vector3.one);
    }

    /// <summary>Where the screen goes on the face of <paramref name="face"/>, in the phone's local space.</summary>
    public static Layout ComputeLayout(Transform phone, Bounds face, Placement placement)
    {
        Vector3 center = face.center;
        Vector3 size = face.size;

        Vector3 normal = placement.OnBack ? Vector3.down : Vector3.up;
        Quaternion rotation = FaceRotation(placement.OnBack, placement.Flip);

        Vector3 right = rotation * Vector3.right;
        Vector3 up = rotation * Vector3.up;
        float metersPerLocalNormal = Mathf.Max(phone.TransformVector(normal).magnitude, 1e-6f);
        float metersPerLocalRight = Mathf.Max(phone.TransformVector(right).magnitude, 1e-6f);
        float metersPerLocalUp = Mathf.Max(phone.TransformVector(up).magnitude, 1e-6f);

        Vector3 position = center
                           + normal * (size.y * 0.5f + placement.Lift / metersPerLocalNormal)
                           + right * (placement.Offset.x / metersPerLocalRight)
                           + up * (placement.Offset.y / metersPerLocalUp);

        // The phone is scaled unevenly (it is a stretched cube), so each canvas axis gets its own compensation
        // to end up with square canvas units of 1 / UnitsPerMeter meters.
        float metersPerUnit = 1f / Mathf.Max(placement.UnitsPerMeter, 1f);
        var scale = new Vector3(
            metersPerUnit / metersPerLocalRight,
            metersPerUnit / metersPerLocalUp,
            metersPerUnit / Mathf.Max(phone.TransformVector(rotation * Vector3.forward).magnitude, 1e-6f));

        float widthMeters = phone.TransformVector(Vector3.right * size.x).magnitude;
        float lengthMeters = phone.TransformVector(Vector3.forward * size.z).magnitude;
        float keep = Mathf.Clamp01(1f - 2f * placement.Margin) * Mathf.Max(0.05f, placement.SizeScale);

        return new Layout
        {
            LocalPosition = position,
            LocalRotation = rotation,
            LocalScale = scale,
            Size = new Vector2(widthMeters, lengthMeters) * keep / metersPerUnit,
        };
    }

    // ---- Chat view (shown while held) ----

    void BuildChatView(RectTransform root, string contactName)
    {
        Stretch(NewImage("Background", root, k_Background).rectTransform);

        var header = NewImage("Header", root, k_Header).rectTransform;
        SetRect(header, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -HeaderHeight), Vector2.zero);

        var name = NewText("Contact", header, 26f, TextAlignmentOptions.MidlineLeft, Color.white, FontStyles.Bold);
        name.text = contactName;
        SetRect(name.rectTransform, Vector2.zero, Vector2.one, new Vector2(Pad, 0f), new Vector2(-120f, 0f));

        m_Mood = NewText("Mood", header, 18f, TextAlignmentOptions.MidlineRight, k_Dim, FontStyles.Normal);
        SetRect(m_Mood.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-120f, 0f), new Vector2(-Pad, 0f));

        var bar = NewImage("ReplyTimer", root, k_BarBack).rectTransform;
        SetRect(bar, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -(HeaderHeight + BarHeight)), new Vector2(0f, -HeaderHeight));
        m_Bar = bar.gameObject;
        m_BarFillImage = NewImage("Fill", bar, k_Calm);
        m_BarFill = m_BarFillImage.rectTransform;
        SetRect(m_BarFill, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        var chat = new GameObject("Chat", typeof(RectTransform), typeof(RectMask2D));
        m_Chat = (RectTransform)chat.transform;
        m_Chat.SetParent(root, false);
        SetRect(m_Chat, Vector2.zero, Vector2.one, new Vector2(Pad, Pad), new Vector2(-Pad, -(HeaderHeight + BarHeight + Pad)));

        m_Hint = NewText("Hint", m_Chat, 20f, TextAlignmentOptions.Center, k_Dim, FontStyles.Italic);
        m_Hint.text = "No messages yet";
        Stretch(m_Hint.rectTransform);

        var replies = new GameObject("Replies", typeof(RectTransform));
        var repliesRect = (RectTransform)replies.transform;
        repliesRect.SetParent(root, false);
        SetRect(repliesRect, Vector2.zero, new Vector2(1f, 0f), new Vector2(Pad, Pad), new Vector2(-Pad, Pad + RepliesHeight));
        m_Replies = replies;

        for (int i = 0; i < MaxButtons; i++)
        {
            var image = NewImage($"Reply{i + 1}", repliesRect, k_Button);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors = button.colors;
            colors.highlightedColor = new Color(0.85f, 0.90f, 1f);
            colors.pressedColor = new Color(0.65f, 0.70f, 0.80f);
            button.colors = colors;

            int index = i;
            button.onClick.AddListener(() => ReplyClicked?.Invoke(index));

            var label = NewText("Label", image.rectTransform, 21f, TextAlignmentOptions.Center, Color.white, FontStyles.Bold);
            SetRect(label.rectTransform, Vector2.zero, Vector2.one, new Vector2(8f, 0f), new Vector2(-8f, 0f));

            m_Buttons.Add(button);
            m_ButtonLabels.Add(label);
        }
    }

    // ---- Lock view (shown while on the table) ----

    void BuildLockView(RectTransform root, string contactName)
    {
        var lockImage = NewImage("Lock", root, k_Off);
        Stretch(lockImage.rectTransform);
        m_Lock = lockImage.gameObject;

        m_InvitationPreview = NewText("Invitation", lockImage.rectTransform, 26f,
            TextAlignmentOptions.MidlineLeft, Color.white, FontStyles.Normal);
        SetRect(m_InvitationPreview.rectTransform, Vector2.zero, Vector2.one,
            new Vector2(Pad, Pad), new Vector2(-Pad, -Pad));
        m_InvitationPreview.gameObject.SetActive(false);

        var content = new GameObject("Notification", typeof(RectTransform));
        var contentRect = (RectTransform)content.transform;
        contentRect.SetParent(lockImage.rectTransform, false);
        Stretch(contentRect);
        m_LockContent = content;

        var title = NewText("Title", contentRect, 30f, TextAlignmentOptions.Center, Color.white, FontStyles.Bold);
        title.text = "New message";
        SetRect(title.rectTransform, new Vector2(0f, 0.62f), new Vector2(1f, 0.70f), Vector2.zero, Vector2.zero);

        var from = NewText("From", contentRect, 24f, TextAlignmentOptions.Center, k_Dim, FontStyles.Normal);
        from.text = contactName;
        SetRect(from.rectTransform, new Vector2(0f, 0.55f), new Vector2(1f, 0.62f), Vector2.zero, Vector2.zero);

        m_LockCountdown = NewText("Countdown", contentRect, 64f, TextAlignmentOptions.Center, Color.white, FontStyles.Bold);
        SetRect(m_LockCountdown.rectTransform, new Vector2(0f, 0.40f), new Vector2(1f, 0.53f), Vector2.zero, Vector2.zero);

        var bar = NewImage("ReplyTimer", contentRect, k_BarBack).rectTransform;
        SetRect(bar, new Vector2(0.12f, 0.36f), new Vector2(0.88f, 0.375f), Vector2.zero, Vector2.zero);
        m_LockBarFillImage = NewImage("Fill", bar, k_Calm);
        m_LockBarFill = m_LockBarFillImage.rectTransform;
        SetRect(m_LockBarFill, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        var hint = NewText("Hint", contentRect, 20f, TextAlignmentOptions.Center, k_Warning, FontStyles.Bold);
        hint.text = "Pick up the phone to reply!";
        SetRect(hint.rectTransform, new Vector2(0f, 0.25f), new Vector2(1f, 0.32f), new Vector2(Pad, 0f), new Vector2(-Pad, 0f));
    }

    // ---- Dynamic parts ----

    void SetReplies(PhoneConversation.Message message)
    {
        var replies = message != null ? PhoneChat.RepliesOf(message) : Array.Empty<string>();
        int count = Mathf.Min(replies.Count, MaxButtons);

        for (int i = 0; i < m_Buttons.Count; i++)
        {
            bool used = i < count;
            m_Buttons[i].gameObject.SetActive(used);
            if (!used) continue;

            m_ButtonLabels[i].text = replies[i];

            // Stack the used buttons at the bottom of the reply area, first reply on top.
            var rect = (RectTransform)m_Buttons[i].transform;
            float bottom = (count - 1 - i) * (ButtonHeight + ButtonGap);
            SetRect(rect, Vector2.zero, new Vector2(1f, 0f), new Vector2(0f, bottom), new Vector2(0f, bottom + ButtonHeight));
        }
    }

    // Newest line at the bottom; older lines go up until the chat area is full.
    void RebuildBubbles(IReadOnlyList<PhoneChat.Line> lines)
    {
        foreach (var bubble in m_Bubbles)
        {
            if (bubble != null) Object.Destroy(bubble);
        }
        m_Bubbles.Clear();

        var area = m_Chat.rect;
        float maxTextWidth = Mathf.Max(20f, area.width * BubbleWidthFraction - 2f * BubblePad);
        float y = 0f;

        for (int i = lines.Count - 1; i >= 0; i--)
        {
            var line = lines[i];
            bool mine = line.From == PhoneChat.Sender.Me;

            var bubble = NewImage(mine ? "Me" : "Her", m_Chat, mine ? k_MyBubble : k_HerBubble);
            var text = NewText("Text", bubble.rectTransform, ChatFontSize, TextAlignmentOptions.TopLeft, Color.white, FontStyles.Normal);
            text.text = line.Text;

            Vector2 preferred = text.GetPreferredValues(line.Text, maxTextWidth, 10000f);
            float width = Mathf.Min(preferred.x, maxTextWidth) + 2f * BubblePad;
            float height = preferred.y + 2f * BubblePad;

            if (y + height > area.height && m_Bubbles.Count > 0)
            {
                Object.Destroy(bubble.gameObject);
                break;
            }

            var rect = bubble.rectTransform;
            float side = mine ? 1f : 0f;
            rect.anchorMin = rect.anchorMax = new Vector2(side, 0f);
            rect.pivot = new Vector2(side, 0f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(0f, y);
            SetRect(text.rectTransform, Vector2.zero, Vector2.one, new Vector2(BubblePad, BubblePad), new Vector2(-BubblePad, -BubblePad));

            m_Bubbles.Add(bubble.gameObject);
            y += height + BubbleGap;
        }
    }

    static void SetFill(RectTransform fill, Image image, float fraction)
    {
        fraction = Mathf.Clamp01(fraction);
        fill.anchorMax = new Vector2(fraction, 1f);
        image.color = Color.Lerp(k_Urgent, k_Calm, fraction);
    }

    // ---- UI helpers ----

    static Image NewImage(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    static TextMeshProUGUI NewText(string name, Transform parent, float size, TextAlignmentOptions alignment, Color color, FontStyles style)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<TextMeshProUGUI>();
        text.fontSize = size;
        text.alignment = alignment;
        text.color = color;
        text.fontStyle = style;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.raycastTarget = false;
        return text;
    }

    static void Stretch(RectTransform rect) => SetRect(rect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

    static void SetRect(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
    }
}
