using System;
using System.IO;
using System.Linq;
using Hexoria.Presentation.Life;
using UnityEditor;
using UnityEngine;
using static Hexoria.Editor.HexoriaContentBuilder;
using Object = UnityEngine.Object;

namespace Hexoria.Editor
{
    /// <summary>
    /// Creates the prefabs of everything that moves, once, so they can be tuned in the Inspector. Then places them on the tiles
    /// and harbours as Blender says in life.json. Those places are redone on every run, because routes belong to the models.
    /// </summary>
    internal static class HexoriaLifeBuilder
    {
        public const string Folder = Prefabs + "/Life";
        private const string Places = "Assets/Art/Models/life.json";
        private const string Root = "Life";

        [Serializable]
        private sealed class Library
        {
            public Model[] models;
        }

        [Serializable]
        private sealed class Model
        {
            public string name;
            public Part[] parts;
        }

        [Serializable]
        private sealed class Part
        {
            public string model;
            public Vector3 at;
            public Vector3[] route;
            public int steps;
            public float turn, scale, radius, speed;
        }

        public static void AddLife(Material terrain)
        {
            CreatePrefabs();
            var library = JsonUtility.FromJson<Library>(File.ReadAllText(Places));
            foreach (Model model in library.models)
                Populate(PrefabPath(model.name.StartsWith("HEX_") ? "Terrain" : "Buildings", model.name), model);
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { $"{Prefabs}/Terrain" }))
                UseMaterial(AssetDatabase.GUIDToAssetPath(guid), terrain);
        }

        // --- prefabs -------------------------------------------------------------------------------------------------

        private static void CreatePrefabs()
        {
            Create("Sheep", root =>
            {
                Child(root, "ENV_Sheep_01");
                Transform head = Child(root, "ENV_SheepHead_01");
                head.localPosition = new Vector3(0f, 0.070f, 0.040f); // SHEEP_NECK in props.py
                Add<Wanderer>(root, so =>
                {
                    so.FindProperty("head").objectReferenceValue = head;
                    so.FindProperty("speed").floatValue = 0.055f;
                    so.FindProperty("rest").vector2Value = new Vector2(4f, 11f);
                    so.FindProperty("hopHeight").floatValue = 0.014f;
                    so.FindProperty("hopLength").floatValue = 0.042f;
                });
            });
            Create("Cart", root =>
            {
                Child(root, "ENV_Cart_01");
                Add<Wanderer>(root, so =>
                {
                    so.FindProperty("speed").floatValue = 0.09f;
                    so.FindProperty("rest").vector2Value = new Vector2(1.5f, 4f);
                    so.FindProperty("ease").boolValue = true;
                    so.FindProperty("fixedHeading").boolValue = true;
                });
            });
            Create("Tumbleweed", root =>
            {
                Transform ball = Child(root, "ENV_Tumbleweed_01");
                Add<Wanderer>(root, so =>
                {
                    so.FindProperty("ball").objectReferenceValue = ball;
                    so.FindProperty("ballRadius").floatValue = 0.042f; // TUMBLEWEED_RADIUS in props.py
                    so.FindProperty("speed").floatValue = 0.17f;
                    so.FindProperty("rest").vector2Value = new Vector2(0.8f, 3f);
                    so.FindProperty("ease").boolValue = true;
                    so.FindProperty("hopHeight").floatValue = 0.022f;
                    so.FindProperty("hopLength").floatValue = 0.11f;
                });
            });
            Bird("Songbird", 0.55f, 5.5f, 0.6f, 0.04f);
            Bird("Eagle", 1.1f, 1.6f, 0.25f, 0.05f);
            Bird("Gull", 1.15f, 2.6f, 0.4f, 0.10f);
            Create("Cloud", root =>
            {
                Child(root, "ENV_Cloud_01");
                Add<Drifter>(root, null);
            });
            Create("MillSails", root =>
            {
                Child(root, "ENV_MillSails_01");
                Add<Spinner>(root, null);
            });
            Create("Boat", root =>
            {
                Child(root, "ENV_Boat_01");
                Add<Floater>(root, null);
            });
            Create("SailingBoat", root =>
            {
                Child(root, "ENV_Boat_01").localScale = Vector3.one * 1.5f;
                Add<Floater>(root, so => so.FindProperty("speed").floatValue = 0.11f);
            });
        }

        private static void Bird(string name, float size, float beats, float effort, float climb) => Create(name, root =>
        {
            Transform body = Child(root, $"ENV_{name}_01");
            body.localScale = Vector3.one * size;
            Transform right = Child(root, $"ENV_{name}Wing_01"), left = Child(root, $"ENV_{name}Wing_01");
            right.localScale = Vector3.one * size;
            left.localScale = new Vector3(-size, size, size);
            right.localPosition = new Vector3(0.010f, 0.005f, 0.005f) * size;
            left.localPosition = new Vector3(-0.010f, 0.005f, 0.005f) * size;
            Add<Flyer>(root, so =>
            {
                so.FindProperty("leftWing").objectReferenceValue = left;
                so.FindProperty("rightWing").objectReferenceValue = right;
                so.FindProperty("beatsPerSecond").floatValue = beats;
                so.FindProperty("effort").floatValue = effort;
                so.FindProperty("climb").floatValue = climb;
            });
        });

        private static void Create(string name, Action<GameObject> build)
        {
            string path = $"{Folder}/LIFE_{name}.prefab";
            if (File.Exists(path)) return;
            EnsureFolder(path);
            var root = new GameObject($"LIFE_{name}");
            try
            {
                build(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static Transform Child(GameObject root, string model)
        {
            var child = (GameObject)PrefabUtility.InstantiatePrefab(Prefab("Environment", model), root.transform);
            return child.transform;
        }

        private static void Add<T>(GameObject root, Action<SerializedObject> tune) where T : LifePart
        {
            var so = new SerializedObject(root.AddComponent<T>());
            tune?.Invoke(so);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // --- places --------------------------------------------------------------------------------------------------

        private static void Populate(string path, Model model)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Transform old = root.transform.Find(Root);
                if (old) Object.DestroyImmediate(old.gameObject);
                var life = new GameObject(Root).transform;
                life.SetParent(root.transform, false);
                foreach (Part part in model.parts)
                {
                    var prefab = Load<GameObject>($"{Folder}/LIFE_{part.model}.prefab");
                    var thing = (GameObject)PrefabUtility.InstantiatePrefab(prefab, life);
                    thing.transform.localPosition = ToUnity(part.at);
                    thing.transform.localRotation = Quaternion.Euler(0f, -part.turn * Mathf.Rad2Deg, 0f);
                    if (part.scale > 0f) thing.transform.localScale = Vector3.one * part.scale;
                    var so = new SerializedObject(thing.GetComponent<LifePart>());
                    if (part.route.Length > 0)
                    {
                        SerializedProperty route = so.FindProperty("route");
                        route.arraySize = part.route.Length;
                        for (int i = 0; i < part.route.Length; i++) route.GetArrayElementAtIndex(i).vector3Value = ToUnity(part.route[i]);
                        so.FindProperty("stepsPerLeg").intValue = part.steps;
                    }
                    if (part.radius > 0f) so.FindProperty("radius").floatValue = part.radius;
                    if (part.speed > 0f) so.FindProperty("speed").floatValue = part.speed;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Blender has Z up and the exporter turns Y forward.</summary>
        private static Vector3 ToUnity(Vector3 p) => new Vector3(p.x, p.z, p.y);

        /// <summary>Only tiles that still have the plain palette. A material chosen by hand stays.</summary>
        private static void UseMaterial(string path, Material material)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                MeshRenderer[] ground = root.GetComponentsInChildren<MeshRenderer>()
                    .Where(r => r.GetComponent<MeshCollider>() && (!r.sharedMaterial || r.sharedMaterial.name == "MAT_HexoriaPalette")).ToArray();
                if (ground.Length == 0) return;
                foreach (MeshRenderer renderer in ground) renderer.sharedMaterial = material;
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
