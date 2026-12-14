using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

namespace OldTownHotel.Tests.PlayMode
{
    public class HotelHouseEventArtPlayTest
    {
        private Transform _host;

        [SetUp]
        public void CreateHost()
        {
            _host = new GameObject("HouseEventTest").transform;
        }

        [UnityTearDown]
        public IEnumerator RemoveHost()
        {
            if (_host != null) Object.Destroy(_host.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator BookingAndPerformanceShareGeometryAndRestoreTheHost()
        {
            var unrelated = new GameObject("Actors").transform;
            unrelated.SetParent(_host, false);
            var emission = Shader.PropertyToID("_EmissionColor");
            var block = new MaterialPropertyBlock();
            foreach (int kind in new[] { 1, 2 })
            {
                _host.gameObject.SetActive(false);
                HotelHouseEventArt.Configure(_host, kind, false, 8);
                var layer = _host.Find("HouseEventAtelier");
                Assert.That(layer.gameObject.activeInHierarchy, Is.False);
                Assert.That(layer.GetComponentsInChildren<Collider>(true), Is.Empty);
                Assert.That(layer.GetComponentsInChildren<Light>(true), Is.Empty);
                Assert.That(layer.GetComponentsInChildren<NavMeshObstacle>(true), Is.Empty);
                var meshes = layer.GetComponentsInChildren<MeshFilter>(true);
                Assert.That(meshes.Length, Is.InRange(4, 6));
                foreach (var part in meshes)
                {
                    Assert.That(part.gameObject.layer, Is.EqualTo(2));
                    Assert.That(part.sharedMesh.vertexCount, Is.InRange(3, 30000));
                    Assert.That(part.sharedMesh.subMeshCount, Is.EqualTo(part.GetComponent<MeshRenderer>().sharedMaterials.Length));
                }
                var buffers = meshes.Select(f => f.sharedMesh).ToArray();
                var light = layer.Find("OpalLanterns").GetComponent<MeshRenderer>();
                var service = layer.Find(kind == 1 ? "TeaService" : "RecitalService");
                Assert.That(service.gameObject.activeSelf, Is.False);
                light.GetPropertyBlock(block);
                Assert.That(block.GetColor(emission).maxColorComponent, Is.Zero);
                _host.gameObject.SetActive(true);
                HotelHouseEventArt.Configure(_host, kind, true, 8);
                HotelHouseEventArt.Configure(_host, kind, true, 8);
                Assert.That(service.gameObject.activeInHierarchy, Is.True);
                light.GetPropertyBlock(block);
                Assert.That(block.GetColor(emission).maxColorComponent, Is.GreaterThan(1));
                Assert.That(_host.childCount, Is.EqualTo(2));
                CollectionAssert.AreEqual(buffers,
                    layer.GetComponentsInChildren<MeshFilter>(true).Select(f => f.sharedMesh).ToArray());
                HotelHouseEventArt.Configure(_host, kind, false, 8);
                Assert.That(service.gameObject.activeSelf, Is.False);
                HotelHouseEventArt.Configure(_host, 0, false, 0);
                Assert.That(_host.childCount, Is.EqualTo(1));
                Assert.That(unrelated.parent, Is.EqualTo(_host));
                yield return null;
                yield return null;
                Assert.That(buffers.All(mesh => mesh == null), Is.True);
            }
        }

        [UnityTest]
        public IEnumerator ChangingVenuesInOneFramePreservesSeatsAndPianoClearance()
        {
            HotelHouseEventArt.Configure(_host, 1, true, 4);
            var garden = _host.Find("HouseEventAtelier");
            var table = garden.Find("GardenPatisserie").GetComponent<MeshFilter>();
            foreach (float x in new[] { 24.72f, 26.72f })
            {
                var points = table.sharedMesh.vertices.Select(p => table.transform.TransformPoint(p));
                Assert.That(points.Any(p => Mathf.Abs(p.x - x) < .36f && Mathf.Abs(p.z - .03f) < .36f &&
                    Mathf.Abs(p.y - .58f) < .025f), Is.True);
            }
            HotelHouseEventArt.Configure(_host, 2, true, 8);
            HotelHouseEventArt.Configure(_host, 2, true, 3);
            Assert.That(_host.childCount, Is.EqualTo(1));
            var piano = _host.Find("HouseEventAtelier");
            Assert.That(piano.Find("VelvetAndLyre"), Is.Not.Null);
            var bench = new Bounds(new Vector3(.904f, 1.18f, 14.893f), new Vector3(1.12f, 2.3f, 1.26f));
            foreach (var part in piano.GetComponentsInChildren<MeshFilter>(true))
                Assert.That(part.sharedMesh.vertices.Any(v => bench.Contains(part.transform.TransformPoint(v))), Is.False);
            HotelHouseEventArt.Configure(_host, 0, false, 0);
            HotelHouseEventArt.Configure(_host, 0, false, 0);
            Assert.That(_host.childCount, Is.Zero);
            yield return null;
        }
    }
}
