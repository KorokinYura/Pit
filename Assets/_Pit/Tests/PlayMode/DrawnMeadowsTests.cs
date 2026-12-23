using System.Collections.Generic;
using NUnit.Framework;
using Pit.ContentAssets;
using UnityEngine;

namespace Pit.Tests.PlayMode
{
    /// <summary>What the timed tests print of the meadows on the screen.</summary>
    public sealed class DrawnMeadowsTests
    {
        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void DestroyObjects()
        {
            _created.ForEach(Object.Destroy);
            _created.Clear();
        }

        /// <summary>The strips of the other zoom hang switched off beside the shown ones; a hidden meadow shows none.</summary>
        [Test]
        public void CountStripsSeen_OnlyWhatIsShown()
        {
            var camera = Track(new GameObject("Camera")).AddComponent<Camera>();
            camera.orthographic = true;
            camera.enabled = false;
            var map = Track(new GameObject("Map")).AddComponent<LocationMap>();
            map.transform.position = new Vector3(0f, 0f, 10f);
            var root = CreateChild("Meadows", map.transform);
            var near = CreateChild("Near", root);
            var wide = CreateChild("Wide", root);
            CreateStrip(near);
            CreateStrip(near);
            CreateStrip(wide);
            wide.gameObject.SetActive(false);
            var meadows = new DrawnMeadows(map);
            Assert.That(meadows.CountStripsSeen(camera), Is.EqualTo(2));

            meadows.Show(false);
            Assert.That(meadows.CountStripsSeen(camera), Is.Zero, "hidden");

            meadows.Show(true);
            Assert.That(meadows.CountStripsSeen(camera), Is.EqualTo(2), "shown again");
        }

        private Transform CreateChild(string name, Transform parent)
        {
            var created = new GameObject(name).transform;
            created.SetParent(parent, false);
            return created;
        }

        private void CreateStrip(Transform parent)
        {
            var mesh = Track(new Mesh());
            mesh.vertices = new[] { Vector3.zero, Vector3.up, Vector3.right };
            mesh.triangles = new[] { 0, 1, 2 };
            var strip = CreateChild("Strip", parent).gameObject;
            strip.AddComponent<MeshFilter>().sharedMesh = mesh;
            strip.AddComponent<MeshRenderer>();
        }

        private T Track<T>(T created)
            where T : Object
        {
            _created.Add(created);
            return created;
        }
    }
}
