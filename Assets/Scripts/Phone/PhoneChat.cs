using System;
using System.Collections.Generic;

/// <summary>
/// Conversation logic of the phone. It has no Unity objects, so it only moves forward when <see cref="Tick"/> is called.
///
/// When the chat is created, every message gets a random arrival time inside the round (RoundDuration, 10 minutes
/// by default): the first one no earlier than FirstDelay, two messages at least MinGap seconds apart (the gaps are
/// random and often longer), and the last one early enough to be answered before the round ends. Messages that do
/// not fit are dropped from the end.
/// The player has ReplyWindow seconds to pick a reply, and any reply is accepted. When the time runs out the message
/// counts as ignored: she sends a follow-up (for example "??") and her mood drops by IgnorePenalty.
/// After the last message, or after <see cref="Stop"/>, the chat stays in <see cref="Phase.Finished"/>.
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
        /// <summary>All messages were sent, or the chat was stopped.</summary>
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
        /// <summary>Length of the round in seconds. All messages arrive and can be answered inside it.</summary>
        public float RoundDuration;
        /// <summary>Earliest arrival of the first message, in seconds from the start.</summary>
        public float FirstDelay;
        /// <summary>Shortest time between two messages arriving.</summary>
        public float MinGap;
        /// <summary>Seconds the player has to reply.</summary>
        public float ReplyWindow;
        public float StartMood;
        public float IgnorePenalty;

        public static Settings Default => new Settings
        {
            RoundDuration = 600f, FirstDelay = 10f, MinGap = 30f, ReplyWindow = 15f, StartMood = 100f, IgnorePenalty = 15f
        };
    }

    static readonly string[] k_FallbackReplies = { "Ok" };
    static readonly string[] k_FallbackFollowUps = { "??" };

    readonly List<PhoneConversation.Message> m_Messages = new List<PhoneConversation.Message>();
    readonly float[] m_ArrivalTimes;
    readonly IReadOnlyList<string> m_FollowUps;
    readonly Settings m_Settings;
    readonly Random m_Random;
    readonly List<Line> m_Lines = new List<Line>();

    int m_NextIndex;
    float m_Elapsed;
    float m_ReplyDeadline;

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

    /// <summary>Seconds since the chat started.</summary>
    public float Elapsed => m_Elapsed;

    /// <summary>Number of messages that fit in the round and will be sent.</summary>
    public int ScheduledCount => m_Messages.Count;

    /// <summary>Arrival time of message <paramref name="index"/>, in seconds from the start.</summary>
    public float ArrivalTime(int index) => m_ArrivalTimes[index];

    /// <summary>Seconds left to answer the current message, 0 when none is waiting.</summary>
    public float ReplyTimeLeft => CurrentPhase == Phase.Pending ? Math.Max(0f, m_ReplyDeadline - m_Elapsed) : 0f;

    /// <summary>ReplyTimeLeft divided by ReplyWindow: 1 when the message just arrived, 0 when time is up.</summary>
    public float ReplyFraction => ReplyTimeLeft / m_Settings.ReplyWindow;

    /// <summary>Seconds until the next message arrives, 0 when not waiting.</summary>
    public float TimeUntilNextMessage =>
        CurrentPhase == Phase.Waiting ? Math.Max(0f, m_ArrivalTimes[m_NextIndex] - m_Elapsed) : 0f;

    /// <param name="seed">Seed for the random times and follow-ups. 0 picks a new seed every time.</param>
    public PhoneChat(IReadOnlyList<PhoneConversation.Message> messages, IReadOnlyList<string> followUps, Settings settings, int seed = 0)
    {
        m_FollowUps = followUps != null && followUps.Count > 0 ? followUps : k_FallbackFollowUps;

        settings.ReplyWindow = Math.Max(0.1f, settings.ReplyWindow);
        settings.MinGap = Math.Max(settings.ReplyWindow, settings.MinGap); // never two messages waiting at once
        settings.FirstDelay = Math.Max(0f, settings.FirstDelay);
        settings.RoundDuration = Math.Max(settings.FirstDelay + settings.ReplyWindow, settings.RoundDuration);
        settings.IgnorePenalty = Math.Max(0f, settings.IgnorePenalty);
        m_Settings = settings;

        m_Random = seed == 0 ? new Random() : new Random(seed);
        Mood = settings.StartMood;

        if (messages != null)
        {
            for (int i = 0; i < messages.Count; i++)
            {
                if (IsUsable(messages[i])) m_Messages.Add(messages[i]);
            }
        }

        m_ArrivalTimes = Schedule(m_Messages.Count, settings, m_Random, out int fitting);
        if (fitting < m_Messages.Count) m_Messages.RemoveRange(fitting, m_Messages.Count - fitting);

        CurrentPhase = m_Messages.Count > 0 ? Phase.Waiting : Phase.Finished;
    }

    /// <summary>
    /// Random arrival times for <paramref name="count"/> messages: sorted, the first at or after FirstDelay, at least
    /// MinGap apart, and the last one at most RoundDuration - ReplyWindow. <paramref name="fitting"/> is how many fit.
    /// </summary>
    public static float[] Schedule(int count, Settings settings, Random random, out int fitting)
    {
        float latest = settings.RoundDuration - settings.ReplyWindow;
        float span = latest - settings.FirstDelay;
        fitting = span < 0f ? 0 : Math.Min(count, (int)(span / settings.MinGap) + 1);

        var times = new float[fitting];
        if (fitting == 0) return times;

        // Spread the free time (what is left after the minimum gaps) at random between the messages.
        float slack = span - (fitting - 1) * settings.MinGap;
        var shifts = new float[fitting];
        for (int i = 0; i < fitting; i++) shifts[i] = (float)random.NextDouble() * slack;
        Array.Sort(shifts);

        for (int i = 0; i < fitting; i++) times[i] = settings.FirstDelay + i * settings.MinGap + shifts[i];
        return times;
    }

    /// <summary>The reply options of a message. Never empty.</summary>
    public static IReadOnlyList<string> RepliesOf(PhoneConversation.Message message) =>
        message != null && message.replies != null && message.replies.Length > 0 ? message.replies : k_FallbackReplies;

    /// <summary>Advances the chat by dt seconds. At most one message arrives or expires per call.</summary>
    public void Tick(float dt)
    {
        if (dt <= 0f || CurrentPhase == Phase.Finished) return;

        m_Elapsed += dt;

        if (CurrentPhase == Phase.Pending)
        {
            if (m_Elapsed >= m_ReplyDeadline) Ignore();
        }
        else if (m_Elapsed >= m_ArrivalTimes[m_NextIndex])
        {
            Arrive();
        }
    }

    /// <summary>Ends the chat now (for example when the round ends). A waiting message is dropped silently.</summary>
    public void Stop()
    {
        CurrentPhase = Phase.Finished;
        Current = null;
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
        WaitForNext();
        Answered?.Invoke(option, text);
        return true;
    }

    void Arrive()
    {
        var message = m_Messages[m_NextIndex++];
        Current = message;
        CurrentPhase = Phase.Pending;
        m_ReplyDeadline = m_Elapsed + m_Settings.ReplyWindow;
        Add(Sender.Her, message.text);
        MessageArrived?.Invoke(message);
    }

    void Ignore()
    {
        string followUp = m_FollowUps[m_Random.Next(m_FollowUps.Count)];
        IgnoredCount++;
        Mood = Math.Max(0f, Mood - m_Settings.IgnorePenalty);
        Current = null;
        Add(Sender.Her, followUp);
        WaitForNext();
        Ignored?.Invoke(followUp);
    }

    void WaitForNext()
    {
        CurrentPhase = m_NextIndex < m_Messages.Count ? Phase.Waiting : Phase.Finished;
    }

    static bool IsUsable(PhoneConversation.Message message) => message != null && !string.IsNullOrWhiteSpace(message.text);

    void Add(Sender from, string text)
    {
        m_Lines.Add(new Line(from, text));
        LinesChanged?.Invoke();
    }
}
