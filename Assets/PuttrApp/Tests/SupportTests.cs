// What a Support conversation shows (Support.cs): the header's word, the list's second line, who is speaking,
// where the hand-off card goes, when "Did that fix it?" is asked, and the made-up thread the screens are checked with.
using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace PuttrApp.Tests
{
    public class SupportTests
    {
        [Test]
        public void APlayerIsToldOpenOrSolvedNeverWhoseTurn()
        {
            Assert.AreEqual("OPEN", SupportMath.State("open"));
            Assert.AreEqual("OPEN", SupportMath.State("waiting"));
            Assert.AreEqual("SOLVED", SupportMath.State("solved"));
            Assert.AreEqual("OPEN", SupportMath.State(""));
        }

        [Test]
        public void TheListsSecondLine()
        {
            var now = new DateTime(2026, 12, 1, 14, 0, 0);
            Assert.AreEqual("Matt: can you send a camera check?", SupportMath.Sub("waiting", "Matt: can you send a camera check?", now, now));
            Assert.AreEqual("Sent to Puttr Support", SupportMath.Sub("open", "", now, now));
            Assert.AreEqual("Solved · Today", SupportMath.Sub("solved", "All set", now.AddHours(-3), now));
            Assert.AreEqual("Solved · Yesterday", SupportMath.Sub("solved", "All set", now.AddDays(-1), now));
            Assert.AreEqual("Solved · Nov 12", SupportMath.Sub("solved", "All set", new DateTime(2026, 11, 12), now));
            Assert.AreEqual("Solved · Dec 30, 2025", SupportMath.Sub("solved", "All set", new DateTime(2025, 12, 30), now));
            Assert.AreEqual("Solved", SupportMath.Sub("solved", "All set", null, now));
        }

        [Test]
        public void WhoIsSpeaking()
        {
            Assert.AreEqual("Caddie", SupportMath.Speaker("caddie", null));
            Assert.AreEqual("Matt · Puttr Support", SupportMath.Speaker("admin", "Matt"));
            Assert.AreEqual("Puttr Support", SupportMath.Speaker("admin", ""));
        }

        [Test]
        public void TheHandoffCardGoesWhereTheCaddieHandedOff()
        {
            Assert.IsTrue(SupportMath.IsHandoff("event", "Caddie handed off to Puttr Support"));
            Assert.IsFalse(SupportMath.IsHandoff("event", "Matt took this ticket"));
            Assert.IsFalse(SupportMath.IsHandoff("text", "Caddie handed off to Puttr Support"));
            Assert.IsFalse(SupportMath.IsHandoff("event", null));
        }

        [Test]
        public void DidThatFixItIsAskedOnce()
        {
            Assert.IsTrue(SupportMath.AsksIfFixed("solved", ""));
            Assert.IsTrue(SupportMath.AsksIfFixed("solved", null));
            Assert.IsFalse(SupportMath.AsksIfFixed("solved", "yes"));
            Assert.IsFalse(SupportMath.AsksIfFixed("open", ""));
            Assert.IsFalse(SupportMath.AsksIfFixed("waiting", ""));
        }

        [Test]
        public void ACameraCheckCardKeepsItsButtonUntilOneIsSent()
        {
            Assert.IsTrue(SupportMath.Wanted("request", "camera_check", "asked"));
            Assert.IsFalse(SupportMath.Wanted("request", "camera_check", "done"));
            Assert.IsFalse(SupportMath.Wanted("text", "camera_check", "asked"));
            Assert.IsFalse(SupportMath.Wanted("request", "something_else", "asked"));
        }

        [Test]
        public void ThePollAsksAfterTheNewestMessageItHas()
        {
            var batch = new List<object> { J.Parse("{\"id\":4}"), J.Parse("{\"id\":9}"), J.Parse("{\"id\":7}") };
            Assert.AreEqual(9, SupportMath.Newest(0, batch));
            Assert.AreEqual(12, SupportMath.Newest(12, batch));
            Assert.AreEqual(5, SupportMath.Newest(5, new List<object>()));
        }

        [Test]
        public void TheMadeUpAnswersHaveWhatTheScreensRead()
        {
            object list = Fixtures.For("/support/tickets");
            Assert.AreEqual(2, J.List(J.Get(list, "tickets")).Count);
            Assert.AreEqual(1, J.Int(list, "unread"));
            Assert.AreEqual("1", J.Str(J.Get(list, "ticket"), "id"));   // the same answer serves POST /support/tickets

            object thread = Fixtures.For("/support/ticket/1?after=3");
            List<object> messages = J.List(J.Get(thread, "messages"));
            Assert.IsTrue(messages.Exists(m => SupportMath.IsHandoff(J.Str(m, "kind"), J.Str(m, "body"))));
            Assert.IsTrue(messages.Exists(m => SupportMath.Wanted(J.Str(m, "kind"), J.Str(J.Get(m, "data"), "request"), J.Str(J.Get(m, "data"), "state"))));
            Assert.IsFalse(messages.Exists(m => J.Str(m, "kind") == "note"));

            object solved = Fixtures.For("/support/ticket/2");
            Assert.IsTrue(SupportMath.AsksIfFixed(J.Str(J.Get(solved, "ticket"), "status"), J.Str(J.Get(solved, "ticket"), "solvedAnswer")));
        }

        [Test]
        public void TheCaddieHandsOffOnlyWhenAsked()
        {
            bool was = Fixtures.Handoff;
            try
            {
                Fixtures.Handoff = false;
                Assert.AreEqual("", J.Str(Fixtures.Chat("/v2/caddie/chat"), "ticketId"));
                Fixtures.Handoff = true;
                Assert.AreEqual("1", J.Str(Fixtures.Chat("/v2/caddie/chat"), "ticketId"));
            }
            finally { Fixtures.Handoff = was; }
        }
    }
}
