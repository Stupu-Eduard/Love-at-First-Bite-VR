using UnityEngine;
using UnityEngine.InputSystem;

public class HandAnimation : MonoBehaviour
{
    public InputActionProperty gripAction;
    public InputActionProperty triggerAction;
    public Animator animator;

    [Tooltip("How fast the fingers follow the controller input. Higher = snappier, 0 = no smoothing.")]
    public float smoothSpeed = 20f;

    static readonly int GripId = Animator.StringToHash("Grip");
    static readonly int TriggerId = Animator.StringToHash("Trigger");

    int triggerLayer = -1;
    float grip;
    float trigger;

    void Awake()
    {
        if (animator == null)
            animator = GetComponent<Animator>();
        if (animator != null)
            triggerLayer = animator.GetLayerIndex("Trigger");
    }

    void OnEnable()
    {
        gripAction.action?.Enable();
        triggerAction.action?.Enable();
    }

    void Update()
    {
        if (animator == null)
            return;

        float targetGrip = gripAction.action?.ReadValue<float>() ?? 0f;
        float targetTrigger = triggerAction.action?.ReadValue<float>() ?? 0f;

        if (Keyboard.current != null && Keyboard.current.gKey.isPressed)
            targetGrip = 1f;

        if (Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame)
            Debug.Log("H apasat");

        float t = smoothSpeed > 0f ? 1f - Mathf.Exp(-smoothSpeed * Time.deltaTime) : 1f;
        grip = Mathf.Lerp(grip, targetGrip, t);
        trigger = Mathf.Lerp(trigger, targetTrigger, t);

        animator.SetFloat(GripId, grip);
        animator.SetFloat(TriggerId, trigger);

        // The index finger lives on its own masked layer so Grip and Trigger don't average each other out.
        if (triggerLayer >= 0)
            animator.SetLayerWeight(triggerLayer, trigger);
    }
}
