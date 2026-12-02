// What the admin queue and a ticket say (AdminSupport.cs).
using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace PuttrApp.Tests
{
    public class AdminSupportTests
    {
        [Test]
        public void TheQueuesHeader()
        {
            Assert.AreEqual("Nothing needs a reply", AdminSupportMath.Title("open", 0));
            Assert.AreEqual("1 needs a reply", AdminSupportMath.Title("open", 1));
            Assert.AreEqual("3 need a reply", AdminSupportMath.Title("open", 3));
            // Three views, and no "Mine": a row says who has the ticket.
            Assert.AreEqual(4, AdminSupportMath.Views.Length);
            Assert.AreEqual("Nothing new", AdminSupportMath.Title("feedback", 0));
            Assert.AreEqual("2 to look at", AdminSupportMath.Title("feedback", 2));
            Assert.AreEqual("2 OF 5", AdminSupportMath.Rating(2));
            Assert.AreEqual("NO RATING", AdminSupportMath.Rating(0));
            Assert.AreEqual(0, AdminSupportMath.RatingLevel(1));
            Assert.AreEqual(1, AdminSupportMath.RatingLevel(3));
            Assert.AreEqual(2, AdminSupportMath.RatingLevel(5));
            Assert.AreEqual(2, AdminSupportMath.RatingLevel(0));
            Assert.AreEqual("REPLIED", AdminSupportMath.FeedbackState(J.Parse("{\"ticketId\":7,\"handled\":true}")));
            Assert.AreEqual("DONE", AdminSupportMath.FeedbackState(J.Parse("{\"ticketId\":null,\"handled\":true}")));
            Assert.AreEqual("", AdminSupportMath.FeedbackState(J.Parse("{\"handled\":false}")));
            Assert.IsFalse(System.Array.Exists(AdminSupportMath.Views, v => v.key == "mine"));
            Assert.AreEqual("4 waiting on the Player", AdminSupportMath.Title("waiting", 4));
            Assert.AreEqual("9 solved", AdminSupportMath.Title("solved", 9));
        }

        [Test]
        public void NeedsReplyAndWaitingSayHowManyAreInThem()
        {
            object counts = J.Parse("{\"open\":3,\"waiting\":1,\"mine\":1}");
            Assert.AreEqual(3, AdminSupportMath.ViewCount("open", counts));
            Assert.AreEqual(1, AdminSupportMath.ViewCount("waiting", counts));
            Assert.AreEqual(0, AdminSupportMath.ViewCount("solved", counts));
            Assert.AreEqual(0, AdminSupportMath.ViewCount("open", null));
        }

        [Test]
        public void HowLongSomeoneHasWaited()
        {
            var now = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
            Assert.AreEqual("now", AdminSupportMath.Short(now.AddSeconds(-20), now));
            Assert.AreEqual("12m", AdminSupportMath.Short(now.AddMinutes(-12), now));
            Assert.AreEqual("3h", AdminSupportMath.Short(now.AddHours(-3.5), now));
            Assert.AreEqual("2d", AdminSupportMath.Short(now.AddDays(-2), now));
            Assert.AreEqual("", AdminSupportMath.Short(null, now));
        }

        [Test]
        public void TheFactsOverAThread()
        {
            object context = J.Parse("{\"device\":\"iPhone17,1\",\"appVersion\":\"3.0.1\",\"firmware\":\"1.4.2\"}");
            Assert.AreEqual("Club · iPhone17,1 · App 3.0.1 · FW 1.4.2", AdminSupportMath.Facts(true, false, context));
            Assert.AreEqual("Not Club · Coach", AdminSupportMath.Facts(false, true, null));
        }

        [Test]
        public void TroubleIsABadHoleOrNoPuttr()
        {
            Assert.AreEqual("Hole out of range · x 432 y 96 d 104", AdminSupportMath.Trouble(J.Parse("{\"connected\":true,\"hole\":[432,96,104],\"holeAssumed\":false,\"holeInRange\":false}")));
            Assert.IsNull(AdminSupportMath.Trouble(J.Parse("{\"connected\":true,\"hole\":[320,100,110],\"holeAssumed\":false,\"holeInRange\":true}")));
            // A hole the app assumed is not a reading, so it is not trouble.
            Assert.IsNull(AdminSupportMath.Trouble(J.Parse("{\"connected\":true,\"hole\":[320,100,110],\"holeAssumed\":true,\"holeInRange\":false}")));
            Assert.AreEqual("No Puttr connected when sent", AdminSupportMath.Trouble(J.Parse("{\"connected\":false}")));
            Assert.IsNull(AdminSupportMath.Trouble(null));
            Assert.IsNull(AdminSupportMath.Trouble(J.Parse("{}")));
        }

        [Test]
        public void TheAdminTabSaysHowManyAreWaiting()
        {
            Assert.AreEqual("Admin", AdminSupportMath.TabName(0));
            Assert.AreEqual("Admin (3)", AdminSupportMath.TabName(3));
            Assert.AreEqual("Admin (9+)", AdminSupportMath.TabName(12));
        }

        [Test]
        public void PuttrHealthSaysWhatIsKnownAndNoMore()
        {
            var now = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
            // An app that does not report yet: never "0 failed", which would be a guess.
            object old = J.Parse("{\"reporting\":false,\"holeWarnings7\":0,\"holeWarnings30\":0}");
            Assert.AreEqual("Not reported by their app yet", AdminSupportMath.Bluetooth(old, now));
            Assert.AreEqual("Not reported by their app yet", AdminSupportMath.HoleReads(old));
            object ok = J.Parse("{\"reporting\":true,\"lastConnectAt\":\"2026-12-01T11:48:00.000Z\",\"fails7\":2,\"holeWarnings7\":0,\"holeWarnings30\":2,\"firmware\":\"1.5.0\",\"latestFirmware\":\"1.5.0\",\"firmwareBehind\":false}");
            Assert.AreEqual("Connected 12m ago · 2 failed in 7 days", AdminSupportMath.Bluetooth(ok, now));
            Assert.AreEqual("2 in 30 days", AdminSupportMath.HoleReads(ok));
            Assert.AreEqual("1.5.0 · latest", AdminSupportMath.Firmware(ok));
            object bad = J.Parse("{\"reporting\":true,\"fails7\":6,\"holeWarnings7\":4,\"holeWarnings30\":5,\"firmware\":\"1.4.2\",\"latestFirmware\":\"1.5.0\",\"firmwareBehind\":true}");
            Assert.AreEqual("No connect in 30 days · 6 failed in 7 days", AdminSupportMath.Bluetooth(bad, now));
            Assert.AreEqual("4 in 7 days", AdminSupportMath.HoleReads(bad));
            Assert.AreEqual("1.4.2 · 1.5.0 is out", AdminSupportMath.Firmware(bad));
            Assert.AreEqual("Not known", AdminSupportMath.Firmware(J.Parse("{}")));
            Assert.IsTrue(AdminSupportMath.Bad(J.Parse("{\"level\":\"bad\"}")));
            Assert.IsFalse(AdminSupportMath.Bad(J.Parse("{\"level\":\"watch\"}")));
        }

        [Test]
        public void AFailedConnectIsCountedOnlyWhenThereIsSomethingToSay()
        {
            Assert.AreEqual("not_found", PuttrHealth.Reason(true, Puttr.BluetoothState.Scanning));
            Assert.AreEqual("connect_error", PuttrHealth.Reason(true, Puttr.BluetoothState.Connecting));
            Assert.AreEqual("bluetooth_off", PuttrHealth.Reason(true, Puttr.BluetoothState.Off));
            Assert.AreEqual("no_permission", PuttrHealth.Reason(true, Puttr.BluetoothState.NotAllowed));
            Assert.IsNull(PuttrHealth.Reason(true, Puttr.BluetoothState.Unavailable));
            Assert.AreEqual("not_found", PuttrHealth.Reason(false, Puttr.BluetoothState.Unavailable));
            // Bluetooth off is known at once; "not found" only after half a minute of looking.
            Assert.IsTrue(PuttrHealth.Ready("bluetooth_off", 1f));
            Assert.IsTrue(PuttrHealth.Ready("no_permission", 0f));
            Assert.IsFalse(PuttrHealth.Ready("not_found", 29f));
            Assert.IsTrue(PuttrHealth.Ready("not_found", 30f));
            // At most one a minute.
            Assert.IsFalse(PuttrHealth.Due(100f, 150f));
            Assert.IsTrue(PuttrHealth.Due(100f, 160f));
        }

        [Test]
        public void AnOrderInWords()
        {
            object delivered = J.Parse("{\"number\":\"7777\",\"state\":\"delivered\",\"deliveredAt\":\"2026-11-12T18:00:00.000Z\",\"createdAt\":\"2026-11-06T18:00:00.000Z\",\"total\":{\"amount\":499,\"currency\":\"USD\"},\"items\":[{\"title\":\"Puttr\",\"quantity\":1},{\"title\":\"Mirror\",\"quantity\":2}],\"tracking\":[{\"company\":\"UPS\",\"number\":\"1Z999\"}]}");
            StringAssert.StartsWith("Delivered Nov 1", AdminSupportMath.OrderState(delivered));
            Assert.AreEqual("$499.00", AdminSupportMath.Money(J.Get(delivered, "total")));
            Assert.AreEqual("Puttr · 2 × Mirror", AdminSupportMath.Items(delivered));
            StringAssert.EndsWith("· UPS 1Z999", AdminSupportMath.Shipping(delivered));
            Assert.AreEqual("Not shipped", AdminSupportMath.OrderState(J.Parse("{\"state\":\"not_shipped\"}")));
            Assert.AreEqual("Part shipped", AdminSupportMath.OrderState(J.Parse("{\"state\":\"part_shipped\"}")));
            Assert.AreEqual("Nothing to ship", AdminSupportMath.OrderState(J.Parse("{\"state\":\"no_shipping\"}")));
            Assert.AreEqual("Order #8140 · Not shipped", AdminSupportMath.OrderFact(J.Parse("{\"number\":\"8140\",\"state\":\"not_shipped\"}")));
            Assert.IsNull(AdminSupportMath.OrderFact(null));
            Assert.AreEqual("39.00 CAD", AdminSupportMath.Money(J.Parse("{\"amount\":39,\"currency\":\"CAD\"}")));
            Assert.AreEqual("£39.00", AdminSupportMath.Money(J.Parse("{\"amount\":39,\"currency\":\"GBP\"}")));
            Assert.IsTrue(AdminSupportMath.OrderOpen("in_transit"));
            Assert.IsTrue(AdminSupportMath.OrderOpen("not_shipped"));
            Assert.IsFalse(AdminSupportMath.OrderOpen("delivered"));
            Assert.IsFalse(AdminSupportMath.OrderOpen("shipped"));
        }

        [Test]
        public void OnlyTheTeamsMessagesAreOnTheRight()
        {
            Assert.IsTrue(AdminSupportMath.Ours("admin"));
            Assert.IsFalse(AdminSupportMath.Ours("player"));
            Assert.IsFalse(AdminSupportMath.Ours("caddie"));
            Assert.IsFalse(AdminSupportMath.Ours("system"));
        }

        [Test]
        public void TheMadeUpAnswersHaveWhatTheScreensRead()
        {
            object queue = Fixtures.For("/admin/support/tickets?view=open");
            Assert.AreEqual(3, J.Int(J.Get(queue, "counts"), "open"));
            Assert.AreEqual(3, J.List(J.Get(queue, "tickets")).Count);
            object ticket = Fixtures.For("/admin/support/ticket/1");
            Assert.AreEqual("Sam Rivera", J.Str(J.Get(ticket, "player"), "name"));
            Assert.IsNotNull(AdminSupportMath.Trouble(J.Get(J.Get(ticket, "ticket"), "context")));
            List<object> messages = J.List(J.Get(ticket, "messages"));
            Assert.IsTrue(messages.Exists(m => J.Str(m, "kind") == "note"));
            Assert.IsTrue(messages.Exists(m => J.Str(m, "kind") == "camera_check" && J.Get(J.Get(m, "data"), "analysis") != null));
            Assert.AreEqual(2, J.List(J.Get(Fixtures.For("/admin/support/admins"), "admins")).Count);
        }
    }
}
