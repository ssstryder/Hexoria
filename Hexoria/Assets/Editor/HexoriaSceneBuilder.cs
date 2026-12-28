using System.Collections.Generic;
using Hexoria.Data;
using Hexoria.Online;
using Hexoria.Online.Phones;
using Hexoria.Presentation.Audio;
using Hexoria.Presentation.Board;
using Hexoria.Presentation.CameraControl;
using Hexoria.Presentation.Input;
using Hexoria.Presentation.Life;
using Hexoria.Presentation.Match;
using Hexoria.Presentation.Settings;
using Hexoria.UI;
using Hexoria.UI.Match;
using Hexoria.UI.Menu;
using Hexoria.UI.Online;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using static Hexoria.Editor.HexoriaContentBuilder;

namespace Hexoria.Editor
{
    /// <summary>Assembles the board scene. Rebuilding replaces the scene file, so the menu asks first.</summary>
    public static class HexoriaSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Game/Board.unity";
        private static readonly Color DeepSea = new Color(0.075f, 0.250f, 0.375f); // behind the sea, which hides it

        [MenuItem("Hexoria/Rebuild Board Scene...")]
        private static void RebuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (EditorUtility.DisplayDialog("Rebuild the board scene?",
                    $"This replaces {ScenePath}. Manual changes to that scene will be lost.", "Rebuild", "Cancel"))
                BuildAll();
        }

        /// <summary>Entry point for batch mode.</summary>
        public static void BuildAll()
        {
            CreateMissingContent();
            BuildScene();
        }

        private static void BuildScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Camera camera = CreateCamera(out CinemachineCamera cinemachine);
            Light sun = CreateLighting();

            var game = new GameObject("Board");
            var session = game.AddComponent<BoardSession>();
            var view = game.AddComponent<BoardView>();
            var input = game.AddComponent<BoardInput>();
            var selector = game.AddComponent<TileSelector>();
            var highlighter = game.AddComponent<TileHighlighter>();
            Set(session, ("catalog", Load<ContentCatalog>($"{DataRoot}/CAT_BaseGame.asset")));
            Set(view, ("session", session), ("theme", Load<BoardTheme>($"{DataRoot}/THEME_Default.asset")));
            Set(input, ("actions", Load<InputActionAsset>("Assets/Settings/Input/HexoriaControls.inputactions")));
            Set(selector, ("session", session), ("view", view), ("input", input), ("worldCamera", camera));
            Set(highlighter, ("selector", selector), ("view", view),
                ("hoverMaterial", Load<Material>($"{Materials}/MAT_FrameHover.mat")),
                ("selectedMaterial", Load<Material>($"{Materials}/MAT_FrameSelected.mat")));

            var lifeObject = new GameObject("Life");
            lifeObject.SetActive(false); // wire references before OnEnable can run
            var life = lifeObject.AddComponent<BoardLife>();
            Set(life, ("view", view),
                ("boat", Load<GameObject>($"{HexoriaLifeBuilder.Folder}/LIFE_SailingBoat.prefab").GetComponent<Floater>()),
                ("gull", Load<GameObject>($"{HexoriaLifeBuilder.Folder}/LIFE_Gull.prefab").GetComponent<Flyer>()));
            lifeObject.SetActive(true);

            var rig = new GameObject("Camera Rig").AddComponent<BoardCamera>();
            Set(rig, ("cinemachineCamera", cinemachine), ("outputCamera", camera), ("input", input), ("view", view), ("selector", selector));
            cinemachine.transform.SetParent(rig.transform);

            var matchObject = new GameObject("Match");
            matchObject.SetActive(false); // wire references before OnEnable can run
            var theme = Load<MatchTheme>($"{DataRoot}/MATCHTHEME_Default.asset");
            var match = matchObject.AddComponent<MatchSession>();
            var dice = CreateChild<DiceView>(matchObject, "Dice");
            var presenter = matchObject.AddComponent<MatchPresenter>();
            var pieces = CreateChild<PieceView>(matchObject, "Pieces");
            var placement = CreateChild<PlacementController>(matchObject, "Placement");
            var effects = CreateChild<ProductionEffects>(matchObject, "Effects");
            Set(match, ("board", session));
            Set(presenter, ("session", match), ("dice", dice), ("assembly", view.GetComponent<BoardAssembly>()));
            Set(dice, ("board", view), ("rig", rig), ("worldCamera", camera), ("theme", theme));
            Set(pieces, ("session", match), ("presenter", presenter), ("board", view), ("theme", theme));
            Set(placement, ("session", match), ("presenter", presenter), ("pieces", pieces), ("board", view), ("selector", selector),
                ("input", input), ("worldCamera", camera));
            Set(effects, ("session", session), ("presenter", presenter), ("board", view),
                ("frameMaterial", Load<Material>($"{Materials}/MAT_FrameSelected.mat")));
            var sparks = CreateChild<BoardEffects>(matchObject, "Particles");
            Set(sparks, ("session", match), ("presenter", presenter), ("pieces", pieces), ("board", view),
                ("assembly", view.GetComponent<BoardAssembly>()), ("rig", rig));
            foreach ((string field, string prefab) in HexoriaEffectsBuilder.Fields)
            {
                var system = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>($"{HexoriaEffectsBuilder.Folder}/{prefab}.prefab"), sparks.transform);
                Set(sparks, (field, system.GetComponent<ParticleSystem>()));
            }
            matchObject.SetActive(true);

            var onlineObject = new GameObject("Online");
            onlineObject.SetActive(false); // wire references before OnEnable can run
            var link = onlineObject.AddComponent<NetcodeLink>();
            var online = onlineObject.AddComponent<OnlineSession>();
            Set(online, ("board", session), ("match", match), ("link", link));
            var phones = onlineObject.AddComponent<PhoneTable>();
            Set(phones, ("board", session), ("match", match), ("presenter", presenter), ("theme", pieces.Theme));
            onlineObject.SetActive(true);

            var settings = new GameObject("Settings").AddComponent<SettingsKeeper>();
            PanelSettings panel = CreatePanel();
            var applierObject = new GameObject("Settings Applier");
            applierObject.SetActive(false); // wire references before OnEnable can run
            applierObject.transform.SetParent(settings.transform);
            Set(applierObject.AddComponent<SettingsApplier>(), ("settings", settings), ("rig", rig), ("assembly", view.GetComponent<BoardAssembly>()),
                ("life", life), ("effects", sparks), ("panel", panel), ("sun", sun));
            applierObject.SetActive(true);

            var audioObject = new GameObject("Audio");
            audioObject.SetActive(false); // wire references before OnEnable can run
            var bank = Load<SoundBank>(HexoriaSoundBuilder.BankPath);
            var player = CreateChild<SoundPlayer>(audioObject, "Effects");
            Set(player, ("bank", bank), ("settings", settings), ("worldCamera", camera));
            Set(CreateChild<MusicPlayer>(audioObject, "Music"), ("bank", bank), ("settings", settings), ("session", match), ("presenter", presenter));
            Set(CreateChild<Ambience>(audioObject, "Ambience"), ("bank", bank), ("settings", settings), ("view", view), ("rig", rig));
            Set(audioObject.AddComponent<BoardSounds>(), ("player", player), ("session", match), ("presenter", presenter),
                ("assembly", view.GetComponent<BoardAssembly>()), ("selector", selector), ("dice", dice), ("pieces", pieces), ("production", effects),
                ("effects", sparks));
            audioObject.SetActive(true);

            CreateHud(panel, session, selector, input, match, presenter, placement, pieces, rig, online, phones, settings, player);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuild();
            Debug.Log($"[Hexoria] Built {ScenePath}.");
        }

        private static T CreateChild<T>(GameObject parent, string name) where T : Component
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent.transform, false);
            return child.AddComponent<T>();
        }

        private static void AddToBuild()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => !System.IO.File.Exists(s.path)); // drops the deleted template scene
            if (!scenes.Exists(s => s.path == ScenePath)) scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static Camera CreateCamera(out CinemachineCamera cinemachine)
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = go.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = DeepSea;
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 450f; // a very narrow window needs a distant camera
            go.AddComponent<AudioListener>();
            go.AddComponent<CinemachineBrain>();
            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.None; // MSAA is set on the pipeline asset

            cinemachine = new GameObject("Board Camera").AddComponent<CinemachineCamera>();
            LensSettings lens = cinemachine.Lens;
            lens.FieldOfView = 30f; // a long lens keeps the miniature look
            lens.NearClipPlane = camera.nearClipPlane;
            lens.FarClipPlane = camera.farClipPlane;
            cinemachine.Lens = lens;
            return camera;
        }

        private static Light CreateLighting()
        {
            var sun = new GameObject("Key Light").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.925f, 0.80f);
            sun.intensity = 1.9f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.82f;
            sun.transform.rotation = Quaternion.Euler(46f, -38f, 0f);

            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.52f, 0.62f, 0.74f);
            RenderSettings.ambientEquatorColor = new Color(0.40f, 0.42f, 0.44f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.20f, 0.17f);
            RenderSettings.skybox = CreateAsset($"{Materials}/MAT_ReflectionSky.mat", () =>
            {
                // Never seen directly: it only gives the water something to reflect.
                var sky = new Material(Shader.Find("Skybox/Procedural"));
                sky.SetFloat("_SunDisk", 0f);
                sky.SetFloat("_AtmosphereThickness", 0.7f);
                sky.SetFloat("_Exposure", 0.9f);
                return sky;
            });
            RenderSettings.fog = false; // the camera always looks down, so no horizon needs hiding

            var probe = new GameObject("Sky Reflection").AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.clearFlags = ReflectionProbeClearFlags.Skybox;
            probe.cullingMask = 0;
            probe.size = Vector3.one * 100f;
            probe.resolution = 64;
            probe.intensity = 0.8f;

            var volume = new GameObject("Post Processing").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = CreateProfile();
            return sun;
        }

        private static VolumeProfile CreateProfile()
        {
            const string path = "Assets/Settings/BoardVolumeProfile.asset";
            var existing = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (existing) return existing;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            Add<Tonemapping>(profile).mode.Override(TonemappingMode.Neutral);
            var grade = Add<ColorAdjustments>(profile);
            grade.postExposure.Override(0.12f);
            grade.contrast.Override(12f);
            grade.saturation.Override(4f);
            var bloom = Add<Bloom>(profile);
            bloom.threshold.Override(1.1f);
            bloom.intensity.Override(0.22f);
            bloom.scatter.Override(0.6f);
            var vignette = Add<Vignette>(profile);
            vignette.intensity.Override(0.24f);
            vignette.smoothness.Override(0.55f);
            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static T Add<T>(VolumeProfile profile) where T : VolumeComponent
        {
            var component = profile.Add<T>();
            component.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }

        private static PanelSettings CreatePanel() => CreateAsset("Assets/UI/HexoriaPanelSettings.asset", () =>
        {
            var settings = ScriptableObject.CreateInstance<PanelSettings>();
            settings.themeStyleSheet = Load<ThemeStyleSheet>("Assets/UI/HexoriaTheme.tss");
            settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            settings.referenceResolution = new Vector2Int(1920, 1080);
            settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            settings.match = 0.5f;
            return settings;
        });

        private static void CreateHud(PanelSettings panel, BoardSession session, TileSelector selector, BoardInput input, MatchSession match,
            MatchPresenter presenter, PlacementController placement, PieceView pieces, BoardCamera rig, OnlineSession online, PhoneTable phones,
            SettingsKeeper settings, SoundPlayer player)
        {
            var go = new GameObject("HUD");
            go.SetActive(false); // wire references before OnEnable can run
            var document = go.AddComponent<UIDocument>();
            document.panelSettings = panel;
            document.visualTreeAsset = Load<VisualTreeAsset>("Assets/UI/BoardHud.uxml");
            Set(go.AddComponent<BoardHud>(), ("session", session), ("selector", selector), ("input", input), ("presenter", presenter),
                ("match", match));
            var matchHud = go.AddComponent<MatchHud>();
            Set(matchHud, ("board", session), ("session", match), ("presenter", presenter), ("placement", placement),
                ("pieces", pieces), ("rig", rig), ("online", online), ("phones", phones), ("sounds", player));
            var onlineHud = go.AddComponent<OnlineHud>();
            Set(onlineHud, ("board", session), ("online", online), ("phones", phones), ("pieces", pieces));
            Set(go.AddComponent<MenuHud>(), ("board", session), ("match", match), ("online", online), ("input", input), ("rig", rig),
                ("settings", settings), ("matchHud", matchHud), ("onlineHud", onlineHud));
            Set(go.AddComponent<UiSounds>(), ("player", player));
            go.SetActive(true);
        }
    }
}
