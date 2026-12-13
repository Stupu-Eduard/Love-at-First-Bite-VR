using System;
using System.Collections.Generic;

/// <summary>
/// Conversation logic of the phone. It has no Unity objects, so it only moves forward when <see cref="Tick"/> is called.
///
/// Messages arrive one at a time. The first one comes after FirstDelay seconds. The next one comes a random
/// MinGap..MaxGap seconds after the previous one was answered or ignored, so a new message never arrives while
/// another one is waiting for a reply.
/// The player has ReplyWindow seconds to pick a reply, and any reply is accepted. When the time runs out the message
/// counts as ignored: she sends a follow-up (for example "??") and her mood drops by IgnorePenalty.
/// After the last message the chat stays in <see cref="Phase.Finished"/>.
/// </summary>
public class PhoneChat
{
    public enum Sender { Her, Me }

    public enum Phase
    {
        /// <summary>Counting down to the next message.</summary>
        Waiting,
        /// <summary>A message is waiting for a reply.</summary>
        Pending,
        /// <summary>All messages were sent.</summary>
        Finished
    }

    public readonly struct Line
    {
        public readonly Sender From;
        public readonly string Text;

        public Line(Sender from, string text)
        {
            From = from;
            Text = text;
        }
    }

    public struct Settings
    {
        public float FirstDelay;
        public float MinGap;
        public float MaxGap;
        public float ReplyWindow;
        public float StartMood;
        public float IgnorePenalty;

        public static Settings Default => new Settings
        {
            FirstDelay = 30f, MinGap = 40f, MaxGap = 70f, ReplyWindow = 10f, StartMood = 100f, IgnorePenalty = 15f
        };
    }

    static readonly string[] k_FallbackReplies = { "Ok" };
    static readonly string[] k_FallbackFollowUps = { "??" };

    readonly IReadOnlyList<PhoneConversation.Message> m_Messages;
    readonly IReadOnlyList<string> m_FollowUps;
    readonly Settings m_Settings;
    readonly Random m_Random;
    readonly List<Line> m_Lines = new List<Line>();

    int m_NextIndex;
    float m_Timer;

    /// <summary>A new message arrived and waits for a reply.</summary>
    public event Action<PhoneConversation.Message> MessageArrived;

    /// <summary>The player answered in time, with the index and text of the reply.</summary>
    public event Action<int, string> Answered;

    /// <summary>The reply time ran out, with the follow-up she sent.</summary>
    public event Action<string> Ignored;

    /// <summary>A line was added to the chat.</summary>
    public event Action LinesChanged;

    public Phase CurrentPhase { get; private set; }

    /// <summary>The message waiting for a reply, null when none.</summary>
    public PhoneConversation.Message Current { get; private set; }

    /// <summary>How happy she is, from 0 to the start value. Only ignored messages lower it.</summary>
    public float Mood { get; private set; }

    public int AnsweredCount { get; private set; }
    public int IgnoredCount { get; private set; }
    public IReadOnlyList<Line> Lines => m_Lines;
    public string Invitation { get; private set; }

    // Informational only: keep it in history, outside the timed reply/mood state machine.
    public bool DeliverInvitation(string text)
    {
        if (m_Lines.Count != 0 || string.IsNullOrWhiteSpace(text)) return false;
        Invitation = text;
        Add(Sender.Her, text);
        return true;
    }
    public float ReplyWindow => m_Settings.ReplyWindow;

    /// <summary>Seconds left to answer the current message, 0 when none is waiting.</summary>
    public float ReplyTimeLeft => CurrentPhase == Phase.Pending ? Math.Max(0f, m_Timer) : 0f;

    /// <summary>ReplyTimeLeft divided by ReplyWindow: 1 when the message just arrived, 0 when time is up.</summary>
    public float ReplyFraction => ReplyTimeLeft / m_Settings.ReplyWindow;

    /// <summary>Seconds until the next message arrives, 0 when not waiting.</summary>
    public float TimeUntilNextMessage => CurrentPhase == Phase.Waiting ? Math.Max(0f, m_Timer) : 0f;

    /// <param name="seed">Seed for the random gaps and follow-ups. 0 picks a new seed every time.</param>
    public PhoneChat(IReadOnlyList<PhoneConversation.Message> messages, IReadOnlyList<string> followUps, Settings settings, int seed = 0)
    {
        m_Messages = messages ?? Array.Empty<PhoneConversation.Message>();
        m_FollowUps = followUps != null && followUps.Count > 0 ? followUps : k_FallbackFollowUps;

        settings.FirstDelay = Math.Max(0f, settings.FirstDelay);
        settings.MinGap = Math.Max(0f, settings.MinGap);
        settings.MaxGap = Math.Max(settings.MinGap, settings.MaxGap);
        settings.ReplyWindow = Math.Max(0.1f, settings.ReplyWindow);
        settings.IgnorePenalty = Math.Max(0f, settings.IgnorePenalty);
        m_Settings = settings;

        m_Random = seed == 0 ? new Random() : new Random(seed);
        Mood = settings.StartMood;
        m_Timer = settings.FirstDelay;
        CurrentPhase = HasMoreMessages() ? Phase.Waiting : Phase.Finished;
    }

    /// <summary>The reply options of a message. Never empty.</summary>
    public static IReadOnlyList<string> RepliesOf(PhoneConversation.Message message) =>
        message != null && message.replies != null && message.replies.Length > 0 ? message.replies : k_FallbackReplies;

    /// <summary>Advances the chat by dt seconds. At most one message arrives or expires per call.</summary>
    public void Tick(float dt)
    {
        if (dt <= 0f || CurrentPhase == Phase.Finished) return;

        m_Timer -= dt;
        if (m_Timer > 0f) return;

        if (CurrentPhase == Phase.Waiting) Arrive();
        else Ignore();
    }

    /// <summary>Answers the current message with reply number <paramref name="option"/>.</summary>
    /// <returns>False when no message is waiting or the option does not exist.</returns>
    public bool TryAnswer(int option)
    {
        if (CurrentPhase != Phase.Pending || Current == null) return false;

        var replies = RepliesOf(Current);
        if (option < 0 || option >= replies.Count) return false;

        string text = replies[option];
        AnsweredCount++;
        Current = null;
        Add(Sender.Me, text);
        ScheduleNext();
        Answered?.Invoke(option, text);
        return true;
    }

    void Arrive()
    {
        while (m_NextIndex < m_Messages.Count)
        {
            var message = m_Messages[m_NextIndex++];
            if (!IsUsable(message)) continue;

            Current = message;
            CurrentPhase = Phase.Pending;
            m_Timer = m_Settings.ReplyWindow;
            Add(Sender.Her, message.text);
            MessageArrived?.Invoke(message);
            return;
        }
        Finish();
    }

    void Ignore()
    {
        string followUp = m_FollowUps[m_Random.Next(m_FollowUps.Count)];
        IgnoredCount++;
        Mood = Math.Max(0f, Mood - m_Settings.IgnorePenalty);
        Current = null;
        Add(Sender.Her, followUp);
        ScheduleNext();
        Ignored?.Invoke(followUp);
    }

    void ScheduleNext()
    {
        if (!HasMoreMessages())
        {
            Finish();
            return;
        }

        CurrentPhase = Phase.Waiting;
        m_Timer = m_Settings.MinGap + (float)m_Random.NextDouble() * (m_Settings.MaxGap - m_Settings.MinGap);
    }

    void Finish()
    {
        CurrentPhase = Phase.Finished;
        Current = null;
        m_Timer = 0f;
    }

    bool HasMoreMessages()
    {
        for (int i = m_NextIndex; i < m_Messages.Count; i++)
        {
            if (IsUsable(m_Messages[i])) return true;
        }
        return false;
    }

    static bool IsUsable(PhoneConversation.Message message) => message != null && !string.IsNullOrWhiteSpace(message.text);

    void Add(Sender from, string text)
    {
        m_Lines.Add(new Line(from, text));
        LinesChanged?.Invoke();
    }
}
