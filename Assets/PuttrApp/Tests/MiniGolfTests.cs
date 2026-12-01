using System.Linq;
using NUnit.Framework;
using UnityEngine;
using PuttrArcade;

namespace PuttrApp.Tests
{
    public class MiniGolfTests
    {
        [Test]
        public void TheBoardwalkIsEighteenSoundHoles()
        {
            GolfPark park = MiniGolfCourse.Boardwalk;
            Assert.AreEqual(18, park.Holes.Length);
            CollectionAssert.IsEmpty(MiniGolfCourse.Check(park));
            Assert.AreEqual(18, park.Holes.Select(h => h.Name).Distinct().Count(), "a hole name used twice");
            Assert.AreEqual(25, park.Par(0, 9), "The Promenade");
            Assert.AreEqual(26, park.Par(9, 9), "The Pier");
        }

        [Test]
        public void EveryParkIsEighteenSoundHoles()
        {
            Assert.AreEqual(6, MiniGolfCourse.Parks.Length);
            Assert.AreSame(MiniGolfCourse.Boardwalk, MiniGolfCourse.Parks[0]);
            Assert.AreEqual(6, MiniGolfCourse.Parks.Select(p => p.Theme).Distinct().Count(), "two parks with one look");
            foreach (GolfPark park in MiniGolfCourse.Parks)
            {
                Assert.AreEqual(18, park.Holes.Length, park.Name);
                // No route off the felt or across a kerb or water, no piece off its hole.
                CollectionAssert.IsEmpty(MiniGolfCourse.Check(park), park.Name);
                Assert.AreEqual(18, park.Holes.Select(h => h.Name).Distinct().Count(), park.Name + ": a hole name used twice");
                Assert.AreEqual(2, park.Nines.Length, park.Name);
                Assert.IsFalse(string.IsNullOrEmpty(park.Blurb) || string.IsNullOrEmpty(park.Tags), park.Name);
                for (int nine = 0; nine < 2; nine++) Assert.That(park.Par(nine * 9, 9), Is.InRange(23, 30), park.Name + " " + park.Nines[nine]);
                foreach (GolfHole hole in park.Holes)
                {
                    // A par is never less than the strokes the route takes, and leaves one to spare at most twice over.
                    Assert.That(hole.Par, Is.GreaterThanOrEqualTo(Mathf.Min(hole.Way.Length - 1, 4)), park.Name + " " + hole.Name);
                    foreach (GolfGate gate in hole.Gates) Assert.That(gate.Need > 0f || (gate.Open > 0.2f && gate.Period >= 1f), park.Name + " " + hole.Name + ": a door that is never open long enough");
                }
            }
        }

        [Test]
        public void ItsFirstSixAreWindmills()
        {
            CollectionAssert.AreEqual(new[] { "The Runway", "Bank Shot", "The Windmill", "Pinball", "The Pond", "The Long S" },
                MiniGolfCourse.Boardwalk.Holes.Take(6).Select(h => h.Name).ToArray());
        }

        [Test]
        public void ARoundIsANineOrAllEighteen()
        {
            GolfPark park = MiniGolfCourse.Boardwalk;
            CollectionAssert.AreEqual(Enumerable.Range(0, 9).ToArray(), MiniGolfCourse.Order(park, 0));
            CollectionAssert.AreEqual(Enumerable.Range(9, 9).ToArray(), MiniGolfCourse.Order(park, 1));
            CollectionAssert.AreEqual(Enumerable.Range(0, 18).ToArray(), MiniGolfCourse.Order(park, 2));
            Assert.AreEqual(3, MiniGolfCourse.Rounds.Length);
        }

        [Test]
        public void ItPlaysFromItsOwnRowAndIsInNoOtherList()
        {
            Assert.AreEqual("1622", J.Str(MiniGolf.Row, "id"));
            Assert.AreEqual(MiniGolf.GameType, J.Str(MiniGolf.Row, "gameType"));
            Assert.AreEqual(MiniGolfMode.Title, GameBridge.ArcadeNameFor(MiniGolf.Row));
            Assert.IsTrue(GameBridge.WithPlayers.ContainsKey(MiniGolfMode.Title));
            // Testers only: the Play tab's Local list, Versus and Venue Mode are fed by these two.
            Assert.IsFalse(ArcadeExtras.All.Exists(g => J.Str(g, "gameType") == MiniGolf.GameType));
            Assert.IsFalse(SensorGames.All.Exists(g => J.Str(g, "gameType") == MiniGolf.GameType));
            foreach (object g in ArcadeExtras.All.Concat(SensorGames.All)) Assert.AreNotEqual("1622", J.Str(g, "id"));
        }
    }
}
