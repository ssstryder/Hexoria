using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static Hexoria.Editor.HexoriaContentBuilder;

namespace Hexoria.Editor
{
    /// <summary>
    /// Creates the particle prefabs once. Particles are small solid models, like everything else on the board, so there are no
    /// soft sprites. Changes made in the Inspector stay.
    /// </summary>
    public static class HexoriaEffectsBuilder
    {
        public const string Folder = Prefabs + "/Effects";

        /// <summary>Fields of BoardEffects and the prefab each one gets.</summary>
        public static readonly (string field, string prefab)[] Fields =
        {
            ("dust", "FX_Dust"), ("darkDust", "FX_DarkDust"), ("sparks", "FX_Sparks"), ("smoke", "FX_Smoke"), ("firework", "FX_Firework"), ("confetti", "FX_Confetti")
        };

        public static void CreateMissing()
        {
            Material solid = ShaderMaterial("MAT_ParticleSolid", "Universal Render Pipeline/Particles/Simple Lit");
            Material glow = ShaderMaterial("MAT_ParticleGlow", "Universal Render Pipeline/Particles/Unlit");
            if (glow.GetColor("_BaseColor") == Color.white)
            {
                glow.SetColor("_BaseColor", new Color(1.7f, 1.7f, 1.7f)); // bright enough for the bloom
                EditorUtility.SetDirty(glow);
            }
            Mesh puff = Load<GameObject>("Assets/Art/Models/Environment/ENV_Cloud_01.fbx").GetComponentInChildren<MeshFilter>().sharedMesh;
            Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            float unit = 1f / Mathf.Max(puff.bounds.size.x, puff.bounds.size.z); // sizes below are in metres

            Create("FX_Dust", solid, puff, s =>
            {
                Main(s, 0.5f, 0.9f, 0.35f, 0.8f, 0.09f * unit, 0.19f * unit, 0.12f, 200, new Color(0.93f, 0.84f, 0.66f), new Color(0.98f, 0.92f, 0.79f));
                Shape(s, ParticleSystemShapeType.Circle, 0.2f, new Vector3(-90f, 0f, 0f));
                Slow(s, 3.5f);
                Shrink(s, 0.25f);
            });
            Create("FX_DarkDust", solid, puff, s =>
            {
                Main(s, 0.9f, 1.5f, 0.25f, 0.6f, 0.10f * unit, 0.22f * unit, -0.05f, 60, new Color(0.17f, 0.15f, 0.19f), new Color(0.30f, 0.26f, 0.31f));
                Shape(s, ParticleSystemShapeType.Circle, 0.12f, new Vector3(-90f, 0f, 0f));
                Slow(s, 2.5f);
                Shrink(s, 0.2f);
            });
            Create("FX_Smoke", solid, puff, s =>
            {
                Main(s, 2.0f, 2.8f, 0.07f, 0.10f, 0.045f * unit, 0.075f * unit, 0f, 120, new Color(0.80f, 0.79f, 0.77f), new Color(0.90f, 0.89f, 0.86f));
                Shape(s, ParticleSystemShapeType.Cone, 0.004f, new Vector3(-90f, 0f, 0f));
                ParticleSystem.ShapeModule shape = s.shape;
                shape.angle = 6f;
                ParticleSystem.VelocityOverLifetimeModule wind = s.velocityOverLifetime;
                wind.enabled = true;
                wind.space = ParticleSystemSimulationSpace.World;
                wind.x = Ramp(0.07f);
                wind.y = Ramp(0f);
                wind.z = Ramp(0.035f);
                ParticleSystem.SizeOverLifetimeModule size = s.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(0.55f, 1f), new Keyframe(1f, 0f)));
            });
            Create("FX_Sparks", glow, cube, s =>
            {
                Main(s, 0.7f, 1.2f, 0.8f, 1.6f, 0.014f, 0.034f, 0.35f, 120, new Color(1f, 0.74f, 0.30f), new Color(1f, 0.90f, 0.62f));
                Shape(s, ParticleSystemShapeType.Hemisphere, 0.15f, new Vector3(-90f, 0f, 0f));
                Slow(s, 1.5f);
                Shrink(s, 0.4f);
                Spin(s);
            });
            Create("FX_Firework", glow, cube, s =>
            {
                Main(s, 1.2f, 2.0f, 2.2f, 5.0f, 0.03f, 0.075f, 0.16f, 1200, new Color(1f, 0.80f, 0.42f), new Color(1f, 0.80f, 0.42f));
                Shape(s, ParticleSystemShapeType.Sphere, 0.03f, Vector3.zero);
                Slow(s, 2.6f);
                Shrink(s, 0.45f);
                Spin(s);
            });
            Create("FX_Confetti", solid, cube, s =>
            {
                Main(s, 2.4f, 3.8f, 1.6f, 3.2f, 0.05f, 0.08f, 0.28f, 600, Color.white, Color.white);
                ParticleSystem.MainModule main = s.main;
                main.startSize3D = true;
                main.startSizeX = new ParticleSystem.MinMaxCurve(0.045f, 0.075f);
                main.startSizeY = 0.005f;
                main.startSizeZ = new ParticleSystem.MinMaxCurve(0.06f, 0.10f);
                Shape(s, ParticleSystemShapeType.Cone, 0.1f, new Vector3(-90f, 0f, 0f));
                ParticleSystem.ShapeModule shape = s.shape;
                shape.angle = 28f;
                Slow(s, 1.7f);
                Shrink(s, 0.85f);
                Spin(s);
            });
        }

        private static ParticleSystem.MinMaxCurve Ramp(float to) => new ParticleSystem.MinMaxCurve(to, AnimationCurve.Linear(0f, 0f, 1f, 1f));

        private static void Main(ParticleSystem s, float lifeLow, float lifeHigh, float speedLow, float speedHigh, float sizeLow, float sizeHigh,
            float gravity, int most, Color a, Color b)
        {
            ParticleSystem.MainModule main = s.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeLow, lifeHigh);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedLow, speedHigh);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeLow, sizeHigh);
            main.startRotation3D = true;
            main.startRotationX = main.startRotationZ = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(a, b);
            main.gravityModifier = gravity;
            main.maxParticles = most;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.playOnAwake = true; // it runs without emitting; the game says when and where
            main.loop = true;
        }

        private static void Shape(ParticleSystem s, ParticleSystemShapeType type, float radius, Vector3 turn)
        {
            ParticleSystem.ShapeModule shape = s.shape;
            shape.enabled = true;
            shape.shapeType = type;
            shape.radius = radius;
            shape.rotation = turn;
        }

        private static void Slow(ParticleSystem s, float drag)
        {
            ParticleSystem.LimitVelocityOverLifetimeModule limit = s.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = 100f;
            limit.drag = drag;
            limit.multiplyDragByParticleSize = false;
            limit.multiplyDragByParticleVelocity = false;
        }

        /// <summary>Full size until a share of its life, then down to nothing. Solid things cannot fade.</summary>
        private static void Shrink(ParticleSystem s, float from)
        {
            ParticleSystem.SizeOverLifetimeModule size = s.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(from, 1f), new Keyframe(1f, 0f)));
        }

        private static void Spin(ParticleSystem s)
        {
            ParticleSystem.RotationOverLifetimeModule spin = s.rotationOverLifetime;
            spin.enabled = true;
            spin.separateAxes = true;
            spin.x = new ParticleSystem.MinMaxCurve(-6f, 6f);
            spin.y = new ParticleSystem.MinMaxCurve(-3f, 3f);
            spin.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
        }

        private static void Create(string name, Material material, Mesh mesh, Action<ParticleSystem> fill)
        {
            string path = $"{Folder}/{name}.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path)) return;
            EnsureFolder(path);
            var go = new GameObject(name);
            try
            {
                var system = go.AddComponent<ParticleSystem>();
                ParticleSystem.EmissionModule emission = system.emission;
                emission.enabled = false;
                fill(system);
                var look = go.GetComponent<ParticleSystemRenderer>();
                look.renderMode = ParticleSystemRenderMode.Mesh;
                look.mesh = mesh;
                look.sharedMaterial = material;
                look.alignment = ParticleSystemRenderSpace.World;
                look.shadowCastingMode = ShadowCastingMode.Off;
                look.receiveShadows = false;
                PrefabUtility.SaveAsPrefabAsset(go, path);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
