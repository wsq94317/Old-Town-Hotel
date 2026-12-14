#if UNITY_EDITOR
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace OldTownHotel.Tests.EditMode
{
    public class HotelHouseEventCastTest
    {
        private Transform _host;

        [SetUp]
        public void SetUp() => _host = new GameObject("HouseEventTest").transform;

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_host.gameObject);

        [TestCase(1)]
        [TestCase(2)]
        public void ReusesCastAcrossChangesInAttendance_WithoutAgentsOrObstacles(int kind)
        {
            _host.gameObject.SetActive(false);
            HotelHouseEventCast.Configure(_host, kind, 99);
            _host.gameObject.SetActive(true);
            var company = _host.GetChild(0);
            Assert.That(company.childCount, Is.EqualTo(9));
            Assert.That(_host.GetComponentsInChildren<Collider>(true), Is.Empty);
            Assert.That(_host.GetComponentsInChildren<GuestAgent>(true), Is.Empty);
            Assert.That(_host.GetComponentsInChildren<StaffAgent>(true), Is.Empty);
            Assert.That(_host.GetComponentsInChildren<HotelCharacterArt>(true), Is.Empty);
            Assert.That(_host.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>(true), Is.Empty);
            var last = company.GetChild(8);
            HotelHouseEventCast.Configure(_host, kind, -1);
            for (int i = 0; i < 9; i++)
                Assert.That(company.GetChild(i).gameObject.activeSelf, Is.EqualTo(i == 0));
            HotelHouseEventCast.Configure(_host, kind, 8);
            Assert.That(_host.GetChild(0).GetChild(8), Is.SameAs(last));
            Assert.That(last.gameObject.activeSelf, Is.True);
            HotelHouseEventCast.Configure(_host, 0, 8);
            Assert.That(_host.childCount, Is.Zero);
        }

        [Test]
        public void SwitchingEvents_ReplacesTheTeaServiceWithASeatedPianist()
        {
            HotelHouseEventCast.Configure(_host, 1, 3);
            Assert.That(_host.Find("GardenTeaCompany/TeaSteward/SilverService"), Is.Not.Null);
            var cup = _host.Find("GardenTeaCompany/SalonInvitee_1/PorcelainCup");
            float low = cup.position.y;
            Pose(1, 1.87f);
            Assert.That(cup.position.y, Is.GreaterThan(low + .2f));

            HotelHouseEventCast.Configure(_host, 2, 3);
            Assert.That(_host.childCount, Is.EqualTo(1));
            var artist = _host.Find("VisitingRecital/GuestPianist");
            Assert.That(artist.Find("LeftLeg/Calf"), Is.Not.Null);
            Assert.That(artist.Find("Body/RightForearm"), Is.Not.Null);
            var hand = artist.Find("RightHand");
            Vector3 start = hand.localPosition;
            Assert.That(hand.position.y, Is.EqualTo(.997f).Within(.002f));
            Assert.That(start.z, Is.InRange(.53f, .63f));
            Pose(0, .34f);
            Assert.That(hand.localPosition.x, Is.GreaterThan(start.x + .04f));
            Assert.That(hand.position.y, Is.EqualTo(.997f).Within(.002f));
        }

        private void Pose(int slot, float time)
        {
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var cast = _host.GetComponent<HotelHouseEventCast>();
            var company = (System.Array)typeof(HotelHouseEventCast).GetField("_company", flags).GetValue(cast);
            var player = company.GetValue(slot);
            player.GetType().GetMethod("Perform", flags).Invoke(player, new object[] { time });
        }
    }
}
#endif
