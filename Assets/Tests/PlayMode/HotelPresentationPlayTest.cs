using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace OldTownHotel.Tests.PlayMode
{
    public sealed class HotelPresentationPlayTest
    {
        [UnitySetUp]
        public IEnumerator Load()
        {
            Time.timeScale=1;SceneManager.LoadScene("Assets/Game/Scenes/Hotel_Manager_25D.unity");yield return null;yield return null;
            var save=Object.FindFirstObjectByType<SaveCoordinator>();
            typeof(SaveCoordinator).GetField("autoSaveOnDayEnd",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(save,false);
        }
        [UnityTearDown]public IEnumerator ResetTime(){Time.timeScale=1;yield return null;}
        [UnityTest]
        public IEnumerator ReturningGuestKeepsHerFaceAndCarriesTheSameCase()
        {
            var create = typeof(GuestAgent).GetMethod("SpawnResident", BindingFlags.Static | BindingFlags.NonPublic);
            GuestAgent SpawnLin() => (GuestAgent)create.Invoke(null, new object[] { HotelFloorPlan.Entrance, "budget", true });
            var ordinary = GuestAgent.Spawn(HotelFloorPlan.Entrance, "budget");
            Assert.That(ordinary.GetComponentInChildren<PostcardGuestArt>(), Is.Null);

            var first = SpawnLin();
            var face = first.transform.Find("Visual/Body/Head/Face").GetComponent<Renderer>().sharedMaterial;
            var portrait = first.transform.Find("Visual/Body/Head/Face");
            // Hair and skin share one batched portrait. Check both materials and the hairstyle geometry.
            var hair = portrait.GetComponent<Renderer>().sharedMaterials[1];
            Assert.That(hair, Is.Not.SameAs(face));
            var mesh = portrait.GetComponent<MeshFilter>().sharedMesh;
            var badge = first.transform.Find("Visual/Body/Head/RibbonSunhat").GetComponent<MeshFilter>().sharedMesh;
            var luggage = first.transform.Find("Visual/Body/RightArm/PostcardValise").GetComponent<MeshFilter>().sharedMesh;
            Assert.That(badge.vertexCount, Is.GreaterThan(0));
            Assert.That(luggage.vertexCount, Is.GreaterThan(0));
            Object.Destroy(first.gameObject);
            Object.Destroy(ordinary.gameObject);
            yield return null;
            yield return null;
            Assert.That(first == null, Is.True);
            Assert.That(Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Count(x => x.sharedMesh == badge || x.sharedMesh == luggage), Is.Zero,
                "No case or sunhat remains in the scene between stays.");

            var returning = SpawnLin();
            yield return null;
            var art = returning.GetComponentInChildren<PostcardGuestArt>();
            Assert.That(art, Is.Not.Null);
            Assert.That(art.transform.Find("Body/Head/Face").GetComponent<Renderer>().sharedMaterial, Is.SameAs(face));
            Assert.That(art.transform.Find("Body/Head/Face").GetComponent<Renderer>().sharedMaterials[1], Is.SameAs(hair));
            Assert.That(art.transform.Find("Body/Head/Face").GetComponent<MeshFilter>().sharedMesh, Is.SameAs(mesh));
            Assert.That(art.transform.Find("Body/Head/RibbonSunhat").GetComponent<MeshFilter>().sharedMesh, Is.SameAs(badge));
            Assert.That(art.transform.Find("Body/RightArm/PostcardValise").GetComponent<MeshFilter>().sharedMesh, Is.SameAs(luggage));
            Assert.That(art.transform.Find("Body/Head/Eyes").gameObject.activeInHierarchy, Is.True);
            Assert.That(art.transform.Find("Body/RightArm/WorkTool").gameObject.activeInHierarchy, Is.False);
            Assert.That(art.transform.Find("Body/RightArm/PostcardValise").GetComponent<Collider>(), Is.Null);
            Assert.That(returning.GetComponentInChildren<HotelCharacterArt>().guest, Is.True);
            Object.Destroy(returning.gameObject);
        }

        [UnityTest]
        public IEnumerator TexturedRoomFurnitureAndFoldedCurtainsSurviveSceneLoading()
        {
            var rig=Object.FindFirstObjectByType<ManagerCameraRig>();rig.FocusOnPoint(HotelFloorPlan.Room(204).Centre,true);
            yield return new WaitForSecondsRealtime(.6f);
            var room=Object.FindObjectsByType<RoomSceneBinder>(FindObjectsSortMode.None).First(x=>x.RoomNumber==204);
            var furniture=room.transform.Find("Furniture").GetComponentsInChildren<MeshRenderer>();
            Assert.That(furniture.Any(r=>r.sharedMaterial.shader.name=="OldTownHotel/Crafted Surface"&&r.sharedMaterial.GetTexture("_BaseMap")!=null),Is.True);
            Assert.That(room.transform.Find("InteriorFixtures/WindowDaylight"),Is.Not.Null);
            Assert.That(room.transform.Find("InteriorFixtures/BedsideWarmLight"),Is.Not.Null);
            var meshes=room.GetComponentsInChildren<MeshFilter>();
            Assert.That(meshes.All(m=>m.sharedMesh!=null),Is.True,"Saved prefab meshes must remain valid after loading.");
            Assert.That(meshes.All(m=>m.sharedMesh.bounds.size.sqrMagnitude>0),Is.True);
        }
        [UnityTest]
        public IEnumerator InteriorLightBudgetFollowsCameraFloor()
        {
            var rig=Object.FindFirstObjectByType<ManagerCameraRig>();rig.FocusOnPoint(new Vector3(0,0,2),true);
            yield return new WaitForSecondsRealtime(.5f);
            var lobbyLights=Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(x=>x.type==LightType.Spot&&x.enabled).ToArray();
            Assert.That(lobbyLights.Length,Is.InRange(1,8));
            rig.FocusOnPoint(HotelFloorPlan.Room(204).Centre,true);yield return new WaitForSecondsRealtime(.5f);
            var floor=GameObject.Find("World/Floor2").transform;
            var roomLights=Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(x=>x.type==LightType.Spot&&x.enabled).ToArray();
            Assert.That(roomLights.Length,Is.InRange(1,8));
            Assert.That(roomLights.All(light=>light.transform.IsChildOf(floor)),Is.True,"Hidden floors must not keep realtime fixture lights active.");
            Assert.That(Object.FindFirstObjectByType<ReflectionProbe>(),Is.Not.Null);
        }
    }
}
