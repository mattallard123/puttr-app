// Several Puttrs in one room: which one a device connects to (locked to its own, it takes that one or nothing), when
// the WiFi search is allowed, and the station's name and signal bars.
using System.Collections.Generic;
using NUnit.Framework;
using Puttr;

namespace PuttrApp.Tests
{
    public class StationTests
    {
        static List<PuttrBluetooth.Device> Room(params string[] ids)
        {
            var list = new List<PuttrBluetooth.Device>();
            foreach (string id in ids) list.Add(new PuttrBluetooth.Device { Id = id, Name = "puttr", Rssi = -60 });
            return list;
        }

        [Test]
        public void ALockedDeviceTakesItsOwnPuttrOrNothing()
        {
            Assert.AreEqual("b", PuttrConsole.PickBluetooth(Room("a", "b", "c"), "b", "a", "puttr"));
            Assert.IsNull(PuttrConsole.PickBluetooth(Room("a", "c"), "b", "a", "puttr"), "its own Puttr is off: it waits, and never takes a neighbour's");
            Assert.IsNull(PuttrConsole.PickBluetooth(Room(), "b", "", "puttr"));
        }

        [Test]
        public void UnlockedItIsTheLastOneUsedThenTheNameThenTheNearest()
        {
            Assert.AreEqual("c", PuttrConsole.PickBluetooth(Room("a", "b", "c"), "", "c", "nothing"));
            Assert.AreEqual("a", PuttrConsole.PickBluetooth(Room("a", "b"), "", "gone", "nothing"), "nearest first");
            var named = Room("a", "b");
            named[1] = new PuttrBluetooth.Device { Id = "b", Name = " Lounge ", Rssi = -70 };
            Assert.AreEqual("b", PuttrConsole.PickBluetooth(named, "", "", "lounge"));
            Assert.IsNull(PuttrConsole.PickBluetooth(null, "", "", "puttr"));
        }

        [Test]
        public void TheLockIsOnlyOnInHostMode()
        {
            Assert.IsTrue(Station.IsLocked(true, true));
            Assert.IsFalse(Station.IsLocked(true, false), "out of Event and Venue mode the device connects as any other");
            Assert.IsFalse(Station.IsLocked(false, true));
        }

        [Test]
        public void AStationNameIsOneShortLine()
        {
            Assert.AreEqual("Bay 3", Station.CleanName("  Bay 3 \n"));
            Assert.AreEqual("Station", Station.CleanName("   "));
            Assert.AreEqual("Station", Station.CleanName(null));
            Assert.AreEqual(20, Station.CleanName("The Four Seasons Terrace Bar Bay").Length);
        }

        [Test]
        public void SignalBarsAndThePill()
        {
            Assert.AreEqual(4, Station.Bars(-48));
            Assert.AreEqual(3, Station.Bars(-66));
            Assert.AreEqual(2, Station.Bars(-80));
            Assert.AreEqual(1, Station.Bars(-91));
            Assert.AreEqual(1, Station.Bars(0), "unknown");
            Assert.AreEqual("BAY 3   ·   CONNECTED", Station.PillWords("Bay 3", true));
            Assert.AreEqual("BAY 3   ·   LOOKING", Station.PillWords("Bay 3", false));
            Assert.AreEqual("iPad", Station.DeviceWord("iPad13,4"));
            Assert.AreEqual("device", Station.DeviceWord("SM-X200"));
        }
    }
}
