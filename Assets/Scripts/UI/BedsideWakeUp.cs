using System;
using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.UI;

[Serializable]
public sealed class BedsideWakeUp
{
    [SerializeField] BoxCollider mattress;
    [SerializeField] PhoneMessenger phone;
    public PhoneMessenger Phone => phone;

    public IEnumerator Play()
    {
        phone.WaitForWakeUp();
        var rig = Camera.main.GetComponentInParent<XROrigin>();
        var head = rig.Camera;
        var bed = mattress.transform;
        Vector3 edge = bed.TransformPoint(mattress.center +
            new Vector3(0f, mattress.size.y * 0.5f, -mattress.size.z * 0.5f));
        Vector3 towardsBed = Vector3.ProjectOnPlane(bed.forward, Vector3.up).normalized;
        Vector3 bedside = edge - towardsBed * 0.45f;
        bedside.y = head.transform.position.y;
        rig.MatchOriginUpCameraForward(Vector3.up, towardsBed);
        rig.MoveCameraToWorldLocation(bedside);
        if (rig.TryGetComponent<PlayerBodyCollision>(out var collision)) collision.SyncInitialPosition();

        var phoneBody = phone.GetComponent<Rigidbody>();
        phoneBody.rotation = Quaternion.LookRotation(towardsBed);
        phoneBody.position = edge + towardsBed * 0.14f +
            Vector3.up * (phone.GetComponent<BoxCollider>().bounds.extents.y + 0.002f);

        // A world-space UI surface covers both eyes without rotating the tracked camera.
        var veil = new GameObject("Wake-up fade", typeof(RectTransform), typeof(Canvas), typeof(Image));
        veil.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        var rect = (RectTransform)veil.transform;
        rect.SetParent(head.transform, false);
        float distance = head.nearClipPlane + 0.02f;
        rect.localPosition = Vector3.forward * distance;
        rect.sizeDelta = Vector2.one * (0.4f + distance * 10f);
        var image = veil.GetComponent<Image>();
        image.raycastTarget = false;
        image.color = Color.black;
        const float fadeSeconds = 1.25f;
        double started = Time.timeAsDouble;
        while (Time.timeAsDouble - started < fadeSeconds)
        {
            float progress = (float)(Time.timeAsDouble - started) / fadeSeconds;
            image.color = new Color(0f, 0f, 0f, 1f - Mathf.SmoothStep(0f, 1f, progress));
            yield return null;
        }
        veil.SetActive(false);
        UnityEngine.Object.Destroy(veil);
        phone.DeliverWakeUpInvitation();
    }
}
