using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What she writes on the phone: the messages in order, the reply buttons for each one and the follow-ups she sends
/// when a message is ignored. Edit the asset (Assets/Data/PhoneConversation_Default.asset) to change the text.
/// Any reply is accepted; the replies only exist so the player has to pick up the phone and press one.
/// </summary>
[CreateAssetMenu(fileName = "PhoneConversation", menuName = "Love at First Bite/Phone Conversation")]
public class PhoneConversation : ScriptableObject
{
    [Serializable]
    public class Message
    {
        [TextArea(1, 3)] public string text;

        [Tooltip("Up to 3 reply buttons. Empty shows a single 'Ok'.")]
        public string[] replies;

        public Message() { }

        public Message(string text, params string[] replies)
        {
            this.text = text;
            this.replies = replies;
        }
    }

    const string k_DefaultContactName = "Emma";
    const string DefaultInvitation = "Hey, sleepyhead! I'll be there in ten minutes. Can't wait for that steak and mushrooms!";

    [Tooltip("Name shown at the top of the chat and on the notification.")]
    [SerializeField] string m_ContactName = k_DefaultContactName;

    [SerializeField, TextArea] string m_Invitation = DefaultInvitation;
    public string Invitation => string.IsNullOrWhiteSpace(m_Invitation) ? DefaultInvitation : m_Invitation;

    [Tooltip("Messages she sends, one at a time, in this order.")]
    [SerializeField] List<Message> m_Messages = new List<Message>();

    [Tooltip("She sends one of these, picked at random, when a message gets no reply in time.")]
    [SerializeField] string[] m_IgnoredFollowUps = Array.Empty<string>();

    public string ContactName => string.IsNullOrWhiteSpace(m_ContactName) ? k_DefaultContactName : m_ContactName;
    public IReadOnlyList<Message> Messages => m_Messages;
    public IReadOnlyList<string> IgnoredFollowUps => m_IgnoredFollowUps;

    /// <summary>A conversation filled with the default text. Used when no asset is assigned.</summary>
    public static PhoneConversation CreateDefault()
    {
        var conversation = CreateInstance<PhoneConversation>();
        conversation.name = "PhoneConversation (default)";
        conversation.ResetToDefaults();
        return conversation;
    }

    public void ResetToDefaults()
    {
        m_ContactName = k_DefaultContactName;
        m_Invitation = DefaultInvitation;
        m_Messages = DefaultMessages();
        m_IgnoredFollowUps = new[] { "??", "Hello??", "Ok... I guess you're busy", "Are you ignoring me?" };
    }

    // Called by Unity when the asset is created from the menu, so a new asset starts with the default text.
    void Reset() => ResetToDefaults();

    static List<Message> DefaultMessages() => new List<Message>
    {
        new Message("I'm picking up dessert. Chocolate or vanilla?", "Chocolate!", "Vanilla!", "Surprise me"),
        new Message("Wait, which dorm are you in again?", "Dorm 1", "Dorm 3", "The one next to the gym"),
        new Message("What floor?", "Ground floor", "2nd floor", "4th floor"),
        new Message("And the room number?", "Room 12", "Room 204", "Room 317"),
        new Message("How's dinner coming along?", "Just getting started", "Looking good!", "It's a surprise"),
        new Message("Should I bring something to drink?", "Wine would be great", "Just bring yourself", "Some juice?"),
        new Message("Is there an elevator or do I take the stairs?", "The elevator works", "Stairs, sorry", "Elevator, most days"),
        new Message("Do you have a roommate?", "He's out tonight", "No, just me", "He promised to disappear"),
        new Message("Are you a good cook? Be honest", "Chef level", "We'll find out", "Pray for me"),
        new Message("Do I need to dress up?", "Casual is fine", "Dress to impress", "Whatever you like"),
        new Message("Is it ok if I come a bit early?", "Sure!", "Give me a few more minutes", "Perfect"),
        new Message("I'll text you when I'm downstairs!", "See you!", "Can't wait", "Sounds good"),
    };
}
