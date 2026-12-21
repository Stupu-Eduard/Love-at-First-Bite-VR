using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public sealed class ServingStationView : MonoBehaviour
{
    const string CheckedBox = "[x]";
    const string EmptyBox = "[  ]";

    [SerializeField] XRSimpleInteractable bell;
    [SerializeField] Button retry, mainMenu;
    [SerializeField] Text suggestion, subtitle;
    [SerializeField] Text clock, steak, mushrooms, headline, details;
    [SerializeField] Image[] stars;
    [SerializeField] RectTransform resultPanel;

    public XRSimpleInteractable Bell => bell;
    public Button Retry => retry;
    public Button MainMenu => mainMenu;

    static string FormatTime(int seconds) => $"{seconds / 60:00}:{seconds % 60:00}";
    public void ShowTime(int seconds) => clock.text = FormatTime(seconds);
    public void ShowWaitingForInvitation() => clock.text = "--:--";

    public void ShowTicket(ServedOrder order)
    {
        UpdateCheckmark(steak, order.SteakReady);
        UpdateCheckmark(mushrooms, order.MushroomsReady);
    }

    static void UpdateCheckmark(Text label, bool isReady)
    {
        string current = label.text ?? string.Empty;
        string checkmark = isReady ? CheckedBox : EmptyBox;
        if (current.StartsWith(checkmark, StringComparison.Ordinal)) return;

        string oldCheckmark = isReady ? EmptyBox : CheckedBox;
        label.text = current.StartsWith(oldCheckmark, StringComparison.Ordinal)
            ? checkmark + current.Substring(oldCheckmark.Length)
            : checkmark + "  " + current;
    }

    public void ShowResult(PlateResult result, int secondsLeft, string line = null)
    {
        var order = result.Order;
        subtitle.text = line ?? string.Empty;
        subtitle.gameObject.SetActive(!string.IsNullOrWhiteSpace(line));
        suggestion.text = order.Suggestion;
        suggestion.gameObject.SetActive(suggestion.text.Length > 0);
        details.rectTransform.anchoredPosition = new Vector2(0, subtitle.gameObject.activeSelf ? -28 : 10);
        headline.text = result.TimedOut ? "Time's up" : "Order served";
        details.text = $"{order.Summary()}\nTime left {FormatTime(secondsLeft)}";
        for (int i = 0; i < stars.Length; i++)
            stars[i].color = i < order.Stars ? new Color(1f, 0.80f, 0.33f) : new Color(0.35f, 0.32f, 0.31f);

        // Place once in front of the player so the panel stays steady while pointing at Retry.
        if (Camera.main != null)
        {
            var head = Camera.main.transform;
            var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
            forward.Normalize();
            resultPanel.SetPositionAndRotation(head.position + forward * 0.85f - Vector3.up * 0.08f,
                Quaternion.LookRotation(forward, Vector3.up));
        }
        resultPanel.gameObject.SetActive(true);
    }
}
