#if UNITY_EDITOR
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace OldTownHotel.Tests.EditMode
{
    public class HotelCharacterArtTest
    {
        private GameObject _root;

        [SetUp]
        public void SetUp() => _root = new GameObject("Character Test");

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_root);

        private HotelCharacterArt Create(StaffRole role, bool guest = false, int variant = 0, bool construction = false)
        {
            var parent = new GameObject("Actor").transform;
            parent.SetParent(_root.transform, false);
            var art = HotelCharacterArt.Create(parent, role, guest, variant, construction);
            if (!guest && !construction) HotelStaffUniform.Dress(art);
            return art;
        }

        [TestCase(StaffRole.Manager)]
        [TestCase(StaffRole.Reception)]
        [TestCase(StaffRole.Inspector)]
        [TestCase(StaffRole.Housekeeper)]
        public void SharedJointMeshes_KeepFloorVisibilityAndPickingIntact(StaffRole role)
        {
            var a = Create(role);
            var b = Create(role);
            HotelStaffUniform.Dress(a);
            a.Build();
            Assert.That(a.transform.Find("Body/Head/Face").GetComponent<MeshRenderer>(), Is.Not.Null);
            Assert.That(a.GetComponentsInChildren<Collider>(true), Is.Empty);
            Assert.That(a.GetComponentsInChildren<HotelStaffUniform>().Length,
                Is.EqualTo(role == StaffRole.Manager ? 0 : 1));
            var first = a.GetComponentsInChildren<MeshFilter>();
            var second = b.GetComponentsInChildren<MeshFilter>();
            Assert.That(first.Length, Is.InRange(10, 14));
            Assert.That(second.Length, Is.EqualTo(first.Length));
            for (int i = 0; i < first.Length; i++)
            {
                var mesh = first[i].sharedMesh;
                Assert.That(mesh, Is.SameAs(second[i].sharedMesh));
                Assert.That(mesh.vertexCount, Is.Positive);
                Assert.That(first[i].gameObject.layer, Is.EqualTo(2));
                Assert.That(first[i].GetComponent<Renderer>().sharedMaterials.Length, Is.EqualTo(mesh.subMeshCount));
            }
        }

        [Test]
        public void PostcardGuest_HasHerOwnHatAndValise_WithoutRecolouringOtherGuests()
        {
            var guest = Create(StaffRole.Manager, true);
            var other = Create(StaffRole.Manager, true);
            var original = other.transform.Find("Body").GetComponent<MeshFilter>().sharedMesh;
            var dress = typeof(PostcardGuestArt).GetMethod("Dress", BindingFlags.NonPublic | BindingFlags.Static);
            dress.Invoke(null, new object[] { guest });
            dress.Invoke(null, new object[] { guest });
            var arm = guest.transform.Find("Body/RightArm");
            Assert.That(guest.transform.Find("Body/Head/RibbonSunhat"), Is.Not.Null);
            Assert.That(arm.Find("WorkTool").gameObject.activeSelf, Is.False);
            Assert.That(arm.Find("Hand").position, Is.EqualTo(arm.Find("PostcardValise").position));
            Assert.That(guest.transform.Find("Body").GetComponent<MeshFilter>().sharedMesh, Is.Not.SameAs(original));
            Assert.That(other.transform.Find("Body").GetComponent<MeshFilter>().sharedMesh, Is.SameAs(original));
            Assert.That(other.transform.Find("Body/RightArm/WorkTool").gameObject.activeSelf, Is.True);
            Assert.That(guest.GetComponents<PostcardGuestArt>().Length, Is.EqualTo(1));
        }

        [Test]
        public void WalkCycle_HasAPlantedFootAndKeepsEquipmentAtTheHand()
        {
            foreach (var art in new[] { Create(StaffRole.Manager, true), Create(StaffRole.Housekeeper),
                                         Create(StaffRole.Manager, construction: true) })
            {
                const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
                var type = typeof(HotelCharacterArt);
                var pose = type.GetMethod("Pose", flags);
                var cycle = type.GetField("_stride", flags);
                type.GetField("_walk", flags).SetValue(art, 1f);
                var left = art.transform.Find("LeftLeg/Shoe");
                var right = art.transform.Find("RightLeg/Shoe");
                var hand = art.transform.Find("Body/RightArm/Hand");
                var tool = art.transform.Find("Body/RightArm/WorkTool");
                for (int i = 0; i < 32; i++)
                {
                    cycle.SetValue(art, i / 32f);
                    pose.Invoke(art, null);
                    Assert.That(Mathf.Min(left.position.y, right.position.y), Is.EqualTo(.1f).Within(.001f));
                    Assert.That(Mathf.Max(left.position.y, right.position.y), Is.LessThan(.19f));
                    Assert.That(Vector3.Distance(tool.position, hand.position), Is.LessThan(.0001f));
                    if (art.guest)
                        Assert.That(tool.GetComponent<Renderer>().bounds.min.y, Is.GreaterThan(0));
                    if (art.role == StaffRole.Housekeeper)
                    {
                        var end = tool.TransformPoint(Vector3.down);
                        Assert.That(Vector3.Distance(end, art.transform.Find("MopPad").position), Is.LessThan(.06f));
                    }
                }
            }
        }
    }
}
#endif
