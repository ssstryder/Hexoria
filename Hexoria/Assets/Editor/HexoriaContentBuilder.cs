using System;
using System.Collections.Generic;
using System.IO;
using Hexoria.Core.Generation;
using Hexoria.Data;
using Hexoria.Core.Match;
using Hexoria.Presentation.Board;
using Hexoria.Presentation.Match;
using TMPro;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Hexoria.Editor
{
    /// <summary>
    /// Creates materials, prefabs and data assets from the Blender exports. Only missing assets are created, so tuning done
    /// in the Inspector is never overwritten. Delete an asset and run this again to regenerate it.
    /// </summary>
    public static class HexoriaContentBuilder
    {
        public const string DataRoot = "Assets/ScriptableObjects";
        public const string Prefabs = "Assets/Prefabs";
        public const string Materials = "Assets/Art/Materials";
        private const string Models = "Assets/Art/Models";
        private const string Fonts = "Assets/Art/Fonts";

        private static readonly string[] ModelFolders = { "Terrain", "Buildings", "Environment", "Props", "Resources", "Pieces" };

        /// <summary>Chosen to differ in lightness as well as hue, for players who see colours differently.</summary>
        private static readonly (string name, Color color)[] Teams =
        {
            ("Crimson", new Color(0.76f, 0.17f, 0.15f)), ("Azure", new Color(0.16f, 0.42f, 0.78f)), ("Saffron", new Color(0.96f, 0.66f, 0.10f)),
            ("Ivory", new Color(0.95f, 0.92f, 0.84f)), ("Violet", new Color(0.45f, 0.22f, 0.62f)), ("Teal", new Color(0.10f, 0.60f, 0.56f))
        };

        [MenuItem("Hexoria/Create Missing Content")]
        public static void CreateMissingContent()
        {
            Material palette = PaletteMaterial("MAT_HexoriaPalette", 0.12f);
            Material terrain = ShaderMaterial("MAT_HexoriaTerrain", "Hexoria/Terrain");
            terrain.SetTexture("_BaseMap", palette.GetTexture("_BaseMap"));
            ShaderMaterial("MAT_Sea", "Hexoria/Ocean");
            FlatMaterial("MAT_FrameHover", new Color(0.98f, 0.94f, 0.84f), 0.35f);
            FlatMaterial("MAT_FrameSelected", new Color(1f, 0.66f, 0.24f), 1.1f);
            FlatMaterial("MAT_Marker", new Color(0.98f, 0.94f, 0.84f), 0.75f);
            foreach ((string name, Color color) in Teams) TeamMaterial(name, color);

            foreach (string folder in ModelFolders)
                foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { $"{Models}/{folder}" }))
                {
                    var model = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                    CreateModelPrefab(model, folder, folder == "Terrain" ? terrain : palette);
                }

            TMP_FontAsset display = FontAsset("IBMPlexSerif-Bold", "0123456789:");
            TMP_FontAsset dots = FontAsset("InstrumentSans-Bold", "•");
            AddTokenText(display, dots);
            AddPlaqueText(display);
            HexoriaLifeBuilder.AddLife(terrain);
            HexoriaEffectsBuilder.CreateMissing();
            HexoriaSoundBuilder.CreateMissing();
            CreateData();
            AssetDatabase.SaveAssets();
            Debug.Log("[Hexoria] Content is complete.");
        }

        // --- materials and prefabs -----------------------------------------------------------------------------------

        private static Material PaletteMaterial(string name, float smoothness) => CreateAsset($"{Materials}/{name}.mat", () =>
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetTexture("_BaseMap", Load<Texture2D>("Assets/Art/Textures/TEX_HexoriaPalette.png"));
            material.SetFloat("_Smoothness", smoothness);
            material.enableInstancing = true;
            return material;
        });

        public static Material ShaderMaterial(string name, string shader) => CreateAsset($"{Materials}/{name}.mat", () =>
        {
            Shader found = Shader.Find(shader);
            if (!found) throw new InvalidOperationException($"Shader {shader} is missing or does not compile.");
            return new Material(found) { enableInstancing = true };
        });

        /// <summary>The palette texture has a grey "team" column. Tinting it colours a piece and keeps its shading.</summary>
        private static Material TeamMaterial(string name, Color color)
        {
            Material material = PaletteMaterial("MAT_Team" + name, 0.22f);
            if (material.GetColor("_BaseColor") != Color.white) return material;
            material.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void FlatMaterial(string name, Color color, float glow) => CreateAsset($"{Materials}/{name}.mat", () =>
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.3f);
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            material.SetColor("_EmissionColor", color.linear * glow);
            return material;
        });

        private static void CreateModelPrefab(GameObject model, string folder, Material material)
        {
            string path = PrefabPath(folder, model.name);
            if (File.Exists(path)) return;
            EnsureFolder(path);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            // The FBX exporter leaves an axis rotation on the root. The mesh itself is already right for Unity.
            instance.transform.localRotation = Quaternion.identity;
            foreach (MeshRenderer renderer in instance.GetComponentsInChildren<MeshRenderer>())
            {
                if (folder != "Pieces")
                {
                    renderer.sharedMaterial = material;
                    continue;
                }
                // Blender writes the neutral faces first and the owner's colour second.
                int parts = renderer.GetComponent<MeshFilter>().sharedMesh.subMeshCount;
                if (parts != 2) throw new InvalidOperationException($"{model.name} has {parts} material parts instead of 2.");
                renderer.sharedMaterials = new[] { material, TeamMaterial(Teams[0].name, Teams[0].color) };
                Set(instance.AddComponent<TeamPiece>(), ("body", renderer));
            }
            // Only land can be picked, so only land gets a collider.
            if (folder == "Terrain")
                foreach (MeshFilter filter in instance.GetComponentsInChildren<MeshFilter>())
                    filter.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
            PrefabUtility.SaveAsPrefabAsset(instance, path);
            Object.DestroyImmediate(instance);
        }

        private static TMP_FontAsset FontAsset(string font, string characters)
        {
            string path = $"{Fonts}/{font} SDF.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (existing) return existing;

            TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(Load<Font>($"{Fonts}/{font}.ttf"));
            if (!asset.TryAddCharacters(characters, out string missing))
                throw new InvalidOperationException($"{font} has no glyph for '{missing}'.");
            AssetDatabase.CreateAsset(asset, path);
            asset.material.name = font + " Material";
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            foreach (Texture2D atlas in asset.atlasTextures)
            {
                atlas.name = font + " Atlas";
                AssetDatabase.AddObjectToAsset(atlas, asset);
            }
            return asset;
        }

        private static void AddTokenText(TMP_FontAsset display, TMP_FontAsset dots) =>
            EditPrefab<NumberTokenView>("Props", "OBJ_NumberToken_01", (root, view) =>
            {
                TextMeshPro number = Label(root, "Number", display, 2.55f, 0.048f, 0.028f);
                TextMeshPro pips = Label(root, "Pips", dots, 1.7f, 0.048f, -0.122f);
                Set(view, ("number", number), ("pips", pips));
            });

        private static void AddPlaqueText(TMP_FontAsset display) =>
            EditPrefab<HarborPlaqueView>("Props", "OBJ_HarborPlaque_01", (root, view) =>
            {
                TextMeshPro ratio = Label(root, "Ratio", display, 1.75f, 0.048f, 0f);
                ratio.color = new Color(0.13f, 0.15f, 0.17f);
                var anchor = new GameObject("Symbol").transform;
                anchor.SetParent(root.transform, false);
                anchor.localPosition = new Vector3(0f, 0.046f, 0.075f);
                anchor.localScale = Vector3.one * 1.35f;
                Set(view, ("ratio", ratio), ("symbolAnchor", anchor));
            });

        private static void EditPrefab<TView>(string folder, string name, Action<GameObject, TView> edit) where TView : Component
        {
            string path = PrefabPath(folder, name);
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (root.GetComponent<TView>()) return;
                edit(root, root.AddComponent<TView>());
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static TextMeshPro Label(GameObject root, string name, TMP_FontAsset font, float size, float height, float forward)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            var text = go.AddComponent<TextMeshPro>();
            text.font = font;
            text.fontSize = size;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.rectTransform.sizeDelta = new Vector2(0.4f, 0.2f);
            text.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.transform.localPosition = new Vector3(0f, height, forward);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // lies flat, readable from above
            return text;
        }

        // --- data ----------------------------------------------------------------------------------------------------

        private static void CreateData()
        {
            ResourceDefinition timber = Resource("Timber", "timber", new Color(0.33f, 0.52f, 0.30f));
            ResourceDefinition clay = Resource("Clay", "clay", new Color(0.79f, 0.44f, 0.28f));
            ResourceDefinition grain = Resource("Grain", "grain", new Color(0.92f, 0.73f, 0.31f));
            ResourceDefinition wool = Resource("Wool", "wool", new Color(0.70f, 0.80f, 0.55f));
            ResourceDefinition ore = Resource("Ore", "ore", new Color(0.55f, 0.63f, 0.76f));

            TerrainDefinition forest = Terrain("Forest", "forest", "Stone pines shade the timber stacks along the coast.", timber, 2);
            TerrainDefinition farmland = Terrain("Farmland", "farmland", "The sails turn above the wheat fields of the Alentejo.", grain, 2);
            TerrainDefinition pasture = Terrain("Pasture", "pasture", "Sheep graze between the dry stone walls of the Beiras.", wool, 2);
            TerrainDefinition mountain = Terrain("Mountain", "mountain", "Stone cairns mark the trail to the ore veins of Serra da Estrela.", ore, 2);
            TerrainDefinition quarry = Terrain("Quarry", "quarry", "The potters of Corval fire jars from the local red clay.", clay, 2);
            TerrainDefinition desert = Terrain("Desert", "desert", "Wind sculpts the dunes of the Algarve. Nothing grows here for harvest.", null, 1);

            MapRules rules = CreateScriptable<MapRules>($"{DataRoot}/GameModes/RULES_Standard.asset", so =>
            {
                (TerrainDefinition terrain, int weight)[] mix = { (forest, 4), (farmland, 4), (pasture, 4), (mountain, 3), (quarry, 3) };
                SerializedProperty list = so.FindProperty("producingTerrain");
                list.arraySize = mix.Length;
                for (int i = 0; i < mix.Length; i++)
                {
                    SerializedProperty entry = list.GetArrayElementAtIndex(i);
                    entry.FindPropertyRelative("Terrain").objectReferenceValue = mix[i].terrain;
                    entry.FindPropertyRelative("Weight").intValue = mix[i].weight;
                }
                so.FindProperty("barrenTerrain").objectReferenceValue = desert;
            });

            // Wide rather than tall, so larger tables still fill a widescreen view.
            BoardPreset[] presets =
            {
                Preset(2, "Twin Shores", 1, 6, new HexRow(-1, -1, 4), new HexRow(0, -2, 5), new HexRow(1, -2, 4)),
                Preset(3, "Three Bays", 1, 7, new HexRow(-2, 0, 3), new HexRow(-1, -1, 4), new HexRow(0, -2, 5), new HexRow(1, -2, 4)),
                Preset(4, "Heartland", 1, 9, new HexRow(-2, 0, 3), new HexRow(-1, -1, 4), new HexRow(0, -2, 5), new HexRow(1, -2, 4),
                    new HexRow(2, -2, 3)),
                Preset(5, "Broad Reach", 1, 10, new HexRow(-2, 0, 4), new HexRow(-1, -1, 5), new HexRow(0, -2, 6), new HexRow(1, -2, 5),
                    new HexRow(2, -2, 4)),
                Preset(6, "Great Continent", 2, 11, new HexRow(-2, -1, 5), new HexRow(-1, -2, 6), new HexRow(0, -3, 7), new HexRow(1, -3, 6),
                    new HexRow(2, -3, 5))
            };

            MatchRulesDefinition matchRules = CreateMatchRules(timber, clay, grain, wool, ore);
            ContentCatalog catalog = CreateScriptable<ContentCatalog>($"{DataRoot}/CAT_BaseGame.asset", so =>
            {
                SetArray(so, "resources", timber, clay, grain, wool, ore);
                SetArray(so, "terrains", forest, farmland, pasture, mountain, quarry, desert);
                SetArray(so, "boardPresets", presets);
                so.FindProperty("mapRules").objectReferenceValue = rules;
            });

            if (!catalog.MatchRules) Set(catalog, ("matchRules", matchRules)); // catalogues from before Phase 2
            CreateMatchTheme();
            FillPictures(new[] { timber, clay, grain, wool, ore });

            BoardTheme theme = CreateScriptable<BoardTheme>($"{DataRoot}/THEME_Default.asset", so =>
            {
                so.FindProperty("numberToken").objectReferenceValue = Prefab("Props", "OBJ_NumberToken_01");
                so.FindProperty("harbor").objectReferenceValue = Prefab("Buildings", "BLD_Harbor_01");
                so.FindProperty("harborPlaque").objectReferenceValue = Prefab("Props", "OBJ_HarborPlaque_01");
                so.FindProperty("hexFrame").objectReferenceValue = Prefab("Props", "OBJ_HexFrame_01");
            });
            Edit(theme, so => // fills only what is empty
            {
                Fill(so.FindProperty("sea.Water"), $"{Materials}/MAT_Sea.mat");
                Fill(so.FindProperty("sea.Beach"), $"{Materials}/MAT_HexoriaPalette.mat");
                if (theme.Reefs.Count == 0) SetArray(so, "reefs", Prefab("Environment", "ENV_Reef_01"));
            });
        }

        /// <summary>Gives cards and symbols the pictures from Blender/scripts/card_art.py, where none was chosen yet.</summary>
        private static void FillPictures(ResourceDefinition[] resources)
        {
            foreach (ResourceDefinition r in resources)
                Edit(r, so =>
                {
                    FillPicture(so, "cardArt", "CARD_" + r.DisplayName);
                    FillPicture(so, "icon", "ICO_" + r.DisplayName);
                });
            foreach (string card in new[] { "Patrol", "Landmark", "RoadCrew", "Windfall", "Levy" })
                Edit(Load<CardDefinition>($"{DataRoot}/Cards/CARD_{card}.asset"), so => FillPicture(so, "art", "CARD_" + card));
            Edit(Load<MatchTheme>($"{DataRoot}/MATCHTHEME_Default.asset"), so =>
            {
                FillPicture(so, "resourceBack", "CARD_Back");
                FillPicture(so, "developmentBack", "CARD_BackDevelopment");
                FillPicture(so, "roadIcon", "ICO_Road");
                FillPicture(so, "settlementIcon", "ICO_Settlement");
                FillPicture(so, "cityIcon", "ICO_City");
                for (int i = 0; i < so.FindProperty("teams").arraySize; i++) FillPicture(so, $"teams.Array.data[{i}].Picture", "ICO_Team_" + i);
            });
        }

        private static void FillPicture(SerializedObject target, string field, string picture)
        {
            SerializedProperty property = target.FindProperty(field);
            if (!property.objectReferenceValue) property.objectReferenceValue = Load<Texture2D>($"Assets/Art/Cards/{picture}.png");
        }

        private static void Fill(SerializedProperty material, string path)
        {
            if (!material.objectReferenceValue) material.objectReferenceValue = Load<Material>(path);
        }

        private static MatchRulesDefinition CreateMatchRules(ResourceDefinition timber, ResourceDefinition clay, ResourceDefinition grain,
            ResourceDefinition wool, ResourceDefinition ore)
        {
            Object[] cards =
            {
                Card("Patrol", "patrol", "Move the raiders and rob a player beside them. Three patrols earn the Night Watch.",
                    CardEffect.MoveRaider, 1, true, 14, 19),
                Card("Landmark", "landmark", "Worth a victory point. It stays secret until you win.", CardEffect.VictoryPoints, 1, false, 5, 6),
                Card("RoadCrew", "road-crew", "Build two roads for free.", CardEffect.FreeRoads, 2, true, 2, 3),
                Card("Windfall", "windfall", "Take any two resources from the bank.", CardEffect.TakeFromBank, 2, true, 2, 3),
                Card("Levy", "levy", "Name a resource. Every other player gives you up to two of it.", CardEffect.LevyResource, 2, true, 2, 3)
            };
            return CreateScriptable<MatchRulesDefinition>($"{DataRoot}/GameModes/MATCH_Standard.asset", so =>
            {
                Cost(so, "road", (timber, 1), (clay, 1));
                Cost(so, "settlement", (timber, 1), (clay, 1), (grain, 1), (wool, 1));
                Cost(so, "city", (grain, 2), (ore, 3));
                Cost(so, "card", (grain, 1), (wool, 1), (ore, 1));
                SetArray(so, "cards", cards);
            });
        }

        private static void Cost(SerializedObject so, string field, params (ResourceDefinition resource, int count)[] amounts)
        {
            SerializedProperty list = so.FindProperty(field);
            list.arraySize = amounts.Length;
            for (int i = 0; i < amounts.Length; i++)
            {
                list.GetArrayElementAtIndex(i).FindPropertyRelative("Resource").objectReferenceValue = amounts[i].resource;
                list.GetArrayElementAtIndex(i).FindPropertyRelative("Count").intValue = amounts[i].count;
            }
        }

        private static CardDefinition Card(string file, string id, string description, CardEffect effect, int amount, bool beforeRoll,
            int copies, int copiesLargeTable) =>
            CreateScriptable<CardDefinition>($"{DataRoot}/Cards/CARD_{file}.asset", so =>
            {
                so.FindProperty("id").stringValue = id;
                so.FindProperty("displayName").stringValue = file == "RoadCrew" ? "Road Crew" : file;
                so.FindProperty("description").stringValue = description;
                so.FindProperty("effect").intValue = (int)effect;
                so.FindProperty("amount").intValue = amount;
                so.FindProperty("playableBeforeRoll").boolValue = beforeRoll;
                so.FindProperty("copies").intValue = copies;
                so.FindProperty("copiesLargeTable").intValue = copiesLargeTable;
            });

        private static void CreateMatchTheme() => CreateScriptable<MatchTheme>($"{DataRoot}/MATCHTHEME_Default.asset", so =>
        {
            SerializedProperty list = so.FindProperty("teams");
            list.arraySize = Teams.Length;
            for (int i = 0; i < Teams.Length; i++)
            {
                SerializedProperty team = list.GetArrayElementAtIndex(i);
                team.FindPropertyRelative("Name").stringValue = Teams[i].name;
                team.FindPropertyRelative("Color").colorValue = Teams[i].color;
                team.FindPropertyRelative("Material").objectReferenceValue = TeamMaterial(Teams[i].name, Teams[i].color);
            }
            so.FindProperty("road").objectReferenceValue = Prefab("Pieces", "PCE_Road_01");
            so.FindProperty("settlement").objectReferenceValue = Prefab("Pieces", "PCE_Settlement_01");
            so.FindProperty("city").objectReferenceValue = Prefab("Pieces", "PCE_City_01");
            so.FindProperty("raider").objectReferenceValue = Prefab("Props", "OBJ_Raider_01");
            so.FindProperty("die").objectReferenceValue = Prefab("Props", "OBJ_Die_01");
            so.FindProperty("diceTray").objectReferenceValue = Prefab("Props", "OBJ_DiceTray_01");
            so.FindProperty("siteMarker").objectReferenceValue = Prefab("Props", "OBJ_SiteMarker_01");
            so.FindProperty("roadMarker").objectReferenceValue = Prefab("Props", "OBJ_RoadMarker_01");
            so.FindProperty("markerMaterial").objectReferenceValue = Load<Material>($"{Materials}/MAT_Marker.mat");
            so.FindProperty("markerHoverMaterial").objectReferenceValue = Load<Material>($"{Materials}/MAT_FrameSelected.mat");
        });

        private static ResourceDefinition Resource(string name, string id, Color color) =>
            CreateScriptable<ResourceDefinition>($"{DataRoot}/Resources/RES_{name}.asset", so =>
            {
                so.FindProperty("id").stringValue = id;
                so.FindProperty("displayName").stringValue = name;
                so.FindProperty("color").colorValue = color;
                so.FindProperty("symbolPrefab").objectReferenceValue = Prefab("Resources", $"RES_{name}_01");
            });

        private static TerrainDefinition Terrain(string name, string id, string description, ResourceDefinition resource, int variants) =>
            CreateScriptable<TerrainDefinition>($"{DataRoot}/Terrain/TER_{name}.asset", so =>
            {
                so.FindProperty("id").stringValue = id;
                so.FindProperty("displayName").stringValue = name;
                so.FindProperty("description").stringValue = description;
                so.FindProperty("resource").objectReferenceValue = resource;
                var tiles = new Object[variants];
                for (int i = 0; i < variants; i++) tiles[i] = Prefab("Terrain", $"HEX_{name}_{i + 1:00}");
                SetArray(so, "tilePrefabs", tiles);
            });

        private static BoardPreset Preset(int players, string name, int barren, int harbors, params HexRow[] rows) =>
            CreateScriptable<BoardPreset>($"{DataRoot}/Maps/MAP_{players}P_{name.Replace(" ", "")}.asset", so =>
            {
                so.FindProperty("displayName").stringValue = name;
                so.FindProperty("playerCount").intValue = players;
                so.FindProperty("barrenCount").intValue = barren;
                so.FindProperty("harborCount").intValue = harbors;
                SerializedProperty list = so.FindProperty("rows");
                list.arraySize = rows.Length;
                for (int i = 0; i < rows.Length; i++)
                {
                    SerializedProperty row = list.GetArrayElementAtIndex(i);
                    row.FindPropertyRelative("R").intValue = rows[i].R;
                    row.FindPropertyRelative("QStart").intValue = rows[i].QStart;
                    row.FindPropertyRelative("Count").intValue = rows[i].Count;
                }
            });

        // --- helpers ---------------------------------------------------------------------------------------------------

        public static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!asset) throw new FileNotFoundException($"Missing {typeof(T).Name} at {path}. Run the Blender export first.");
            return asset;
        }

        public static void Set(Object target, params (string field, Object value)[] values)
        {
            var so = new SerializedObject(target);
            foreach ((string field, Object value) in values)
            {
                SerializedProperty property = so.FindProperty(field);
                if (property == null) throw new ArgumentException($"{target.GetType().Name} has no field '{field}'.");
                if (!value) throw new ArgumentException($"No value for {target.GetType().Name}.{field}.");
                property.objectReferenceValue = value;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static T CreateAsset<T>(string path, Func<T> create) where T : Object
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing) return existing;
            EnsureFolder(path);
            T asset = create();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static T CreateScriptable<T>(string path, Action<SerializedObject> fill) where T : ScriptableObject =>
            CreateAsset(path, () =>
            {
                var asset = ScriptableObject.CreateInstance<T>();
                var so = new SerializedObject(asset);
                fill(so);
                so.ApplyModifiedPropertiesWithoutUndo();
                return asset;
            });

        private static void Edit(Object target, Action<SerializedObject> change)
        {
            var so = new SerializedObject(target);
            change(so);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetArray(SerializedObject so, string field, params Object[] values)
        {
            SerializedProperty list = so.FindProperty(field);
            list.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        public static string PrefabPath(string folder, string name) => $"{Prefabs}/{folder}/{name}.prefab";
        public static GameObject Prefab(string folder, string name) => Load<GameObject>(PrefabPath(folder, name));

        public static void EnsureFolder(string assetPath)
        {
            string folder = Path.GetDirectoryName(assetPath);
            if (Directory.Exists(folder)) return;
            Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
        }
    }
}
