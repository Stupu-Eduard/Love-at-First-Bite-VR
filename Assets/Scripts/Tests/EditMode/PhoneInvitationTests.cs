using NUnit.Framework;

public class PhoneInvitationTests
{
    [Test]
    public void InvitationIsOneUntimedHistoryLineAndKeepsTheNextNormalMessage()
    {
        var question = new PhoneConversation.Message("Chocolate or vanilla?", "Chocolate!");
        // One message and a round just long enough for it: it arrives exactly at FirstDelay (30 s).
        var settings = PhoneChat.Settings.Default;
        settings.FirstDelay = 30f;
        settings.RoundDuration = settings.FirstDelay + settings.ReplyWindow;
        var chat = new PhoneChat(new[] { question }, new[] { "Hello?" }, settings);
        Assert.IsTrue(chat.DeliverInvitation("I'll be there in ten minutes!"));
        Assert.IsFalse(chat.DeliverInvitation("Duplicate"));
        Assert.AreEqual(chat.Invitation, chat.Lines[0].Text);
        Assert.AreEqual(PhoneChat.Sender.Her, chat.Lines[0].From);
        Assert.IsFalse(chat.TryAnswer(0));
        chat.Tick(20f);
        Assert.AreEqual(1, chat.Lines.Count);
        Assert.AreEqual(PhoneChat.Phase.Waiting, chat.CurrentPhase);
        Assert.AreEqual(0, chat.IgnoredCount);
        Assert.AreEqual(100f, chat.Mood);
        chat.Tick(10f);
        Assert.AreSame(question, chat.Current);
        Assert.IsTrue(chat.TryAnswer(0));
        Assert.AreEqual(1, chat.AnsweredCount);
        Assert.AreEqual(0, chat.IgnoredCount);
    }

    [Test]
    public void InvitationStillWorksWhenThereAreNoScheduledQuestions()
    {
        var chat = new PhoneChat(null, null, PhoneChat.Settings.Default);
        Assert.IsTrue(chat.DeliverInvitation("See you soon!"));
        chat.Tick(600f);
        Assert.AreEqual(1, chat.Lines.Count);
        Assert.AreEqual(0, chat.AnsweredCount);
        Assert.AreEqual(0, chat.IgnoredCount);
        Assert.AreEqual(100f, chat.Mood);
    }
}
