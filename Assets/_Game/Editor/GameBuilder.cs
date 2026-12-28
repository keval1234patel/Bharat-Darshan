using System;
using System.Collections.Generic;
using System.IO;
using InfiniteRoad.CameraSystem;
using InfiniteRoad.Core;
using InfiniteRoad.Input;
using InfiniteRoad.Player;
using InfiniteRoad.UI;
using InfiniteRoad.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace InfiniteRoad.EditorTools
{
    // GameBuilder sets up the whole game with one click (menu: Bharat Darshan > Build Game).
    // It creates:
    //   1. all textures (see TextureGenerator)
    //   2. realistic materials for the highway, Indian towns, obstacles and the runner
    //   3. the Universal Render Pipeline with soft shadows, HDR and anti-aliasing
    //   4. post-processing: filmic tone mapping, bloom, colour grading and vignette
    //   5. golden-hour lighting: low warm sun, HDR sky, reflections, distance haze
    //   6. the game scene with every object wired together
    // It runs automatically the first time the project is opened, so the game is ready to press Play.
    [InitializeOnLoad]
    public static class GameBuilder
    {
        // ---------- Where things are saved ----------
        private const string GameFolder = "Assets/_Game";
        private const string MaterialsFolder = GameFolder + "/Art/Materials";
        private const string SettingsFolder = GameFolder + "/Settings";
        private const string ScenesFolder = GameFolder + "/Scenes";
        public const string ScenePath = ScenesFolder + "/Main.unity";

        // Folder for preview screenshots (outside Assets so Unity does not import them)
        private const string PreviewFolder = "Previews";

        // Remembers that the automatic first-time build already ran in this editor session
        private const string AutoBuildSessionKey = "InfiniteRoad.AutoBuildDone";

        // Static constructor: runs when Unity loads the editor scripts
        static GameBuilder()
        {
            // Never auto-build in command-line (batch) mode; that is handled explicitly
            if (Application.isBatchMode) return;

            // Build once if the game scene does not exist yet (first time the project is opened)
            if (!File.Exists(ScenePath) && !SessionState.GetBool(AutoBuildSessionKey, false))
            {
                SessionState.SetBool(AutoBuildSessionKey, true);
                // Wait until the editor has finished loading before building
                EditorApplication.delayCall += () =>
                {
                    BuildEverything();
                    EditorSceneManager.OpenScene(ScenePath);
                };
            }
        }

        // ------------------------------------------------------------------
        // Entry points
        // ------------------------------------------------------------------

        // Menu item: builds (or rebuilds) everything
        [MenuItem("Bharat Darshan/Build Game (textures, materials, lighting, scene)", priority = 1)]
        public static void BuildEverythingMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return; // user cancelled
            BuildEverything();
            EditorSceneManager.OpenScene(ScenePath);
        }

        // Menu item: renders preview screenshots into the "Previews" folder next to Assets
        [MenuItem("Bharat Darshan/Capture Preview Screenshots", priority = 2)]
        public static void CapturePreviewsMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            CapturePreviews();
            EditorUtility.RevealInFinder(Path.GetFullPath(PreviewFolder));
        }

        // Used from the command line: builds everything, captures previews, then closes Unity
        public static void BuildFromCommandLine()
        {
            try
            {
                BuildEverything();
                CapturePreviews();
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                // Anything unexpected (missing package, disk full...) is logged, and Unity exits with an error code
                Debug.LogException(exception);
                EditorApplication.Exit(1);
            }
        }

        // Used from the command line: only renders the preview screenshots, then closes Unity
        public static void CaptureFromCommandLine()
        {
            try
            {
                CapturePreviews();
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                // Log what went wrong so it shows up in the log file
                Debug.LogException(exception);
                EditorApplication.Exit(1);
            }
        }

        // Writes a progress line to the log (helps find where a command-line run stopped)
        private static void Step(string message)
        {
            Debug.Log("Infinite World preview: " + message);
        }

        // Builds every asset and the scene
        public static void BuildEverything()
        {
            try
            {
                EditorUtility.DisplayProgressBar("Bharat Darshan", "Creating folders...", 0.05f);
                CreateFolders();

                EditorUtility.DisplayProgressBar("Bharat Darshan", "Painting textures (this takes a moment)...", 0.15f);
                TextureGenerator.Results textures = TextureGenerator.GenerateAll();

                EditorUtility.DisplayProgressBar("Bharat Darshan", "Creating materials...", 0.55f);
                WorldTheme theme = CreateTheme(textures);

                EditorUtility.DisplayProgressBar("Bharat Darshan", "Setting up rendering...", 0.7f);
                SetupRenderPipeline();
                VolumeProfile profile = CreatePostProcessing();
                Material skybox = CreateSkybox(textures.sky);
                LightingSettings lighting = CreateLightingSettings();

                EditorUtility.DisplayProgressBar("Bharat Darshan", "Building the scene...", 0.85f);
                BuildScene(theme, profile, skybox, textures.sky, lighting);
                ConfigurePlayerSettings();

                AssetDatabase.SaveAssets();
                Debug.Log("Bharat Darshan: game built successfully. Open " + ScenePath + " and press Play.");
            }
            finally
            {
                // Always hide the progress bar, even if something failed
                EditorUtility.ClearProgressBar();
            }
        }

        // Makes sure every folder exists
        private static void CreateFolders()
        {
            Directory.CreateDirectory(MaterialsFolder);
            Directory.CreateDirectory(SettingsFolder);
            Directory.CreateDirectory(ScenesFolder);
            AssetDatabase.Refresh();
        }

        // ------------------------------------------------------------------
        // Materials
        // ------------------------------------------------------------------

        // Creates every material and stores them in the WorldTheme asset
        private static WorldTheme CreateTheme(TextureGenerator.Results t)
        {
            string themePath = SettingsFolder + "/WorldTheme.asset";
            WorldTheme theme = AssetDatabase.LoadAssetAtPath<WorldTheme>(themePath);
            if (theme == null)
            {
                theme = ScriptableObject.CreateInstance<WorldTheme>();
                AssetDatabase.CreateAsset(theme, themePath);
            }

            Color white = Color.white;

            // ---------- Highway ----------
            theme.asphalt = Lit("Asphalt", white, 1f, 0f, t.asphalt);
            theme.roadPatch = Lit("AsphaltPatch", new Color(0.62f, 0.62f, 0.64f), 1.1f, 0f, t.asphalt);
            theme.lanePaint = Lit("LanePaint", new Color(0.86f, 0.86f, 0.83f), 0.35f);
            theme.shoulder = Lit("Shoulder", white, 1f, 0f, t.soil);

            // ---------- Countryside ----------
            theme.grassVerge = Lit("GrassVerge", white, 1f, 0f, t.grass);
            theme.fieldGreen = Lit("FieldGreen", white, 1f, 0f, t.fieldGreen);
            theme.fieldDry = Lit("FieldDry", white, 1f, 0f, t.fieldDry);
            theme.fieldPloughed = Lit("FieldPloughed", white, 1f, 0f, t.ploughed);
            theme.bark = Lit("Bark", white, 1f, 0f, t.bark);
            theme.leavesDark = Lit("LeavesDark", new Color(0.78f, 0.86f, 0.72f), 1f, 0f, t.leaves);
            theme.leavesLight = Lit("LeavesLight", new Color(1f, 1f, 0.82f), 1f, 0f, t.leaves);
            theme.leafCards = LeafCardMaterial("LeafCards", new Color(0.95f, 1f, 0.88f), t.leafCard);
            theme.trunkPaintRed = Lit("TrunkPaintRed", new Color(0.7f, 0.08f, 0.06f), 0.15f);

            // ---------- Indian buildings ----------
            // The wall texture is nearly white plaster, so each material paints it a typical Indian house colour
            theme.houseWalls = new[]
            {
                Lit("WallPink", new Color(0.98f, 0.72f, 0.78f), 1f, 0f, t.houseWall),
                Lit("WallTurquoise", new Color(0.55f, 0.85f, 0.85f), 1f, 0f, t.houseWall),
                Lit("WallYellow", new Color(1f, 0.88f, 0.5f), 1f, 0f, t.houseWall),
                Lit("WallSaffron", new Color(1f, 0.7f, 0.42f), 1f, 0f, t.houseWall),
                Lit("WallMint", new Color(0.7f, 0.92f, 0.7f), 1f, 0f, t.houseWall),
                Lit("WallWhite", new Color(0.97f, 0.96f, 0.94f), 1f, 0f, t.houseWall),
                Lit("WallSkyBlue", new Color(0.68f, 0.8f, 0.97f), 1f, 0f, t.houseWall),
                Lit("WallPeach", new Color(1f, 0.82f, 0.68f), 1f, 0f, t.houseWall)
            };
            theme.rawBrick = Lit("RawBrick", white, 1f, 0f, t.rawBrick);
            theme.shutter = Lit("Shutter", white, 1f, 0f, t.shutter);
            theme.shopOpen = Lit("ShopOpen", white, 1f, 0f, t.shopOpen);
            // Sign boards: the sign texture is a white board with dark lettering, tinted per material
            theme.shopSigns = new[]
            {
                Lit("SignYellow", new Color(1f, 0.85f, 0.2f), 0.4f, 0f, null, t.shopSign),
                Lit("SignRed", new Color(0.92f, 0.22f, 0.16f), 0.4f, 0f, null, t.shopSign),
                Lit("SignBlue", new Color(0.3f, 0.55f, 0.97f), 0.4f, 0f, null, t.shopSign),
                Lit("SignGreen", new Color(0.35f, 0.78f, 0.38f), 0.4f, 0f, null, t.shopSign),
                Lit("SignWhite", white, 0.4f, 0f, null, t.shopSign),
                Lit("SignOrange", new Color(1f, 0.58f, 0.15f), 0.4f, 0f, null, t.shopSign)
            };
            theme.trim = Lit("Trim", new Color(0.9f, 0.88f, 0.84f), 1f, 0f, t.concrete);
            theme.roof = Lit("Roof", new Color(0.55f, 0.53f, 0.5f), 1f, 0f, t.concrete);
            theme.waterTank = Lit("WaterTank", new Color(0.06f, 0.06f, 0.065f), 0.45f);
            theme.corrugatedSheet = Lit("TinSheet", white, 1f, 0f, t.corrugated);
            theme.saffronFlag = Lit("SaffronFlag", new Color(1f, 0.5f, 0.08f), 0.2f);
            theme.rope = Lit("CharpaiRope", new Color(0.78f, 0.66f, 0.45f), 0.1f);

            // ---------- Road signs ----------
            // Highway-green boards for towns and distances, tourist-brown boards for famous places
            theme.signGreen = Lit("SignGreen", new Color(0.0f, 0.40f, 0.20f), 0.35f);
            theme.signBrown = Lit("SignBrown", new Color(0.40f, 0.22f, 0.10f), 0.35f);
            theme.signText = TextMaterial("SignText");

            // ---------- Roadside ----------
            theme.darkMetal = Lit("DarkMetal", new Color(0.12f, 0.13f, 0.14f), 0.45f, 0.6f);
            theme.wood = Lit("Wood", new Color(0.42f, 0.28f, 0.17f), 0.25f);

            // ---------- Obstacles ----------
            theme.concrete = Lit("BarrierConcrete", new Color(0.95f, 0.94f, 0.9f), 1f, 0f, t.concrete);
            theme.plasticRed = Lit("PlasticRed", new Color(0.8f, 0.08f, 0.06f), 0.6f);
            theme.plasticWhite = Lit("PlasticWhite", new Color(0.9f, 0.9f, 0.88f), 0.6f);
            theme.stripesRedWhite = Lit("StripesRedWhite", white, 0.5f, 0f, null, t.stripesRedWhite);
            theme.hazardStripes = Lit("HazardStripes", white, 0.45f, 0f, null, t.hazardStripes);
            theme.galvanized = Lit("Galvanized", new Color(0.62f, 0.63f, 0.64f), 0.5f, 0.85f);
            theme.bamboo = Lit("Bamboo", new Color(0.72f, 0.6f, 0.35f), 0.3f);
            theme.bannerCloth = Lit("BannerCloth", white, 0.2f, 0f, null, t.shopSign); // printed festival cloth
            theme.reflector = Lit("Reflector", new Color(1f, 0.45f, 0.05f), 0.8f, 0f, null, null, new Color(1f, 0.4f, 0.05f) * 0.8f);
            // Glass gets a (black) glow so the day/night cycle can light the windows at night just by changing its colour
            theme.glass = Lit("Glass", new Color(0.06f, 0.08f, 0.1f), 0.95f, 0.2f, null, null, Color.black);
            theme.rubber = Lit("Rubber", new Color(0.045f, 0.045f, 0.05f), 0.25f);
            theme.tailLight = Lit("TailLight", new Color(0.6f, 0.04f, 0.03f), 0.85f, 0f, null, null, new Color(1f, 0.05f, 0.02f) * 1.5f);

            // ---------- Indian vehicles ----------
            theme.vehiclePaint = Lit("VehiclePaint", white, 0.6f, 0.1f); // white: each vehicle tints it its own colour
            theme.autoCanopy = Lit("AutoCanopy", new Color(0.98f, 0.76f, 0.1f), 0.45f);
            theme.tarpaulin = Lit("Tarpaulin", new Color(0.1f, 0.32f, 0.68f), 0.4f);
            theme.numberPlate = Lit("NumberPlate", new Color(0.96f, 0.82f, 0.15f), 0.5f);

            // ---------- Sudden obstacle lamps ----------
            // They all glow (emission switched on); the obstacle scripts change the brightness
            // every frame to make them flash as a warning.
            theme.headlight = Lit("Headlight", new Color(0.95f, 0.95f, 0.92f), 0.9f, 0f, null, null, new Color(1f, 0.96f, 0.88f) * 2.5f);
            // Warning red is matte: a shiny road marker would mirror the bright sky and look pink
            theme.warningRed = Lit("WarningRed", new Color(0.8f, 0.02f, 0.01f), 0.1f, 0f, null, null, new Color(1f, 0.02f, 0f) * 1.5f);
            theme.warningAmber = Lit("WarningAmber", new Color(0.9f, 0.45f, 0.03f), 0.8f, 0f, null, null, new Color(1f, 0.55f, 0.05f) * 0.3f);

            // ---------- Coins and everyday details ----------
            // Gold coins: shiny and slightly glowing, so they stand out from the road even in the haze
            theme.coinGold = Lit("CoinGold", new Color(1f, 0.78f, 0.18f), 0.85f, 0.9f, null, null, new Color(1f, 0.7f, 0.1f) * 0.35f);
            // Mud-splashed plaster along the bottom of walls
            theme.grime = Lit("WallGrime", new Color(0.42f, 0.38f, 0.33f), 1f, 0f, t.concrete);
            // A light blue checked shirt for the motorbike rider
            theme.riderShirt = Lit("RiderShirt", new Color(0.62f, 0.74f, 0.9f), 0.15f);
            theme.water = Lit("RiverWater", Color.white, 1f, 0f, t.water); // glossy, rippled river water
            theme.sand = Lit("DesertSand", Color.white, 1f, 0f, t.sand);
            theme.rock = Lit("GraniteRock", Color.white, 1f, 0f, t.rock);
            theme.mustard = Lit("FieldMustard", Color.white, 1f, 0f, t.mustard);
            theme.landmarkStone = Lit("MonumentStone", Color.white, 1f, 0f, t.stone);
            theme.animalFur = Lit("AnimalFur", Color.white, 0.15f); // matte: fur and feathers do not shine

            // ---------- Runner ----------
            theme.skin = Lit("RunnerSkin", new Color(0.64f, 0.45f, 0.35f), 0.28f);
            theme.shirt = Lit("RunnerVest", new Color(0.86f, 0.22f, 0.18f), 0.18f);     // Google Red
            theme.shorts = Lit("RunnerShorts", new Color(0.09f, 0.11f, 0.17f), 0.14f);
            theme.shoe = Lit("RunnerShoe", new Color(0.9f, 0.9f, 0.92f), 0.3f);
            theme.sole = Lit("RunnerSole", new Color(0.1f, 0.45f, 0.91f), 0.25f);       // Google Blue
            theme.hair = Lit("RunnerHair", new Color(0.06f, 0.045f, 0.035f), 0.22f);
            theme.sock = Lit("RunnerSock", new Color(0.95f, 0.95f, 0.95f), 0.2f);

            EditorUtility.SetDirty(theme);
            return theme;
        }

        // Creates (or updates) one URP Lit material.
        //   color      - base colour (multiplies the texture)
        //   smoothness - 0 = matte, 1 = mirror (with a mask map this multiplies the map)
        //   maps       - optional albedo + normal + mask maps
        //   albedo     - optional colour texture without normal/mask maps
        //   emission   - optional glow colour (values above 1 glow brightly with bloom)
        // Name of the bending copy of URP Lit (made by Tools/Shaders/make_curved_shader.py)
        private const string CurvedLitShaderName = "Infinite World/Curved Lit";

        // Name of the bending text shader used for the lettering on roadside boards
        private const string CurvedTextShaderName = "Infinite World/Curved Text";

        // Creates (or updates) the material for board lettering. The font texture is plugged in at run time.
        private static Material TextMaterial(string name)
        {
            string path = MaterialsFolder + "/" + name + ".mat";
            Shader textShader = Shader.Find(CurvedTextShaderName);
            if (textShader == null)
            {
                // Without it the boards would have no letters; make the problem loud
                throw new InvalidOperationException("Shader '" + CurvedTextShaderName + "' not found.");
            }

            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(textShader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = textShader;
            material.SetColor("_Color", Color.white); // white letters
            EditorUtility.SetDirty(material);
            AndroidBuilder.EnsureShaderAlwaysIncluded(CurvedTextShaderName); // created at run time, so force it into builds
            return material;
        }

        // Leaf cards are matt (leaves are not shiny)
        private const float LeafCardSmoothness = 0.08f;

        // A see-through material for leaf cards: pixels whose alpha is below the cut-off are not drawn at all
        // (alpha clipping, cheap on phones), and both sides of each card are drawn, so a crown looks full from
        // every angle. Its shadows have the leaf shapes too.
        private static Material LeafCardMaterial(string name, Color color, Texture2D picture)
        {
            Material material = Lit(name, color, LeafCardSmoothness, 0f, null, picture);
            material.SetFloat("_AlphaClip", 1f);
            material.SetFloat("_Cutoff", TextureGenerator.LeafCardCutoff);
            material.EnableKeyword("_ALPHATEST_ON");
            material.SetFloat("_Cull", (float)CullMode.Off); // draw both sides of the card
            material.SetOverrideTag("RenderType", "TransparentCutout");
            material.renderQueue = (int)RenderQueue.AlphaTest;
            EditorUtility.SetDirty(material);
            return material;
        }

        // Makes (or updates) a lit material asset in the curved-world shader, with an optional texture set
        private static Material Lit(string name, Color color, float smoothness, float metallic = 0f,
            TextureGenerator.SurfaceMaps maps = null, Texture2D albedo = null, Color? emission = null)
        {
            string path = MaterialsFolder + "/" + name + ".mat";
            // Our copy of URP Lit that also bends with the curved world; plain URP Lit if it is missing
            Shader litShader = Shader.Find(CurvedLitShaderName);
            if (litShader == null)
            {
                Debug.LogWarning("Bharat Darshan: Curved Lit shader not found, using URP Lit (the road will not bend).");
                litShader = Shader.Find("Universal Render Pipeline/Lit");
            }
            if (litShader == null)
            {
                // This only happens if the Universal Render Pipeline package failed to install
                throw new InvalidOperationException("URP Lit shader not found. Is the Universal RP package installed?");
            }

            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(litShader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = litShader;
            material.shaderKeywords = new string[0]; // start clean when rebuilding

            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);

            Texture2D colorMap = maps != null ? maps.albedo : albedo;
            if (colorMap != null) material.SetTexture("_BaseMap", colorMap);

            if (maps != null && maps.normal != null)
            {
                material.SetTexture("_BumpMap", maps.normal);
                material.SetFloat("_BumpScale", 1f);
                material.EnableKeyword("_NORMALMAP");
            }

            if (maps != null && maps.mask != null)
            {
                // Red channel = metal, alpha channel = smoothness
                material.SetTexture("_MetallicGlossMap", maps.mask);
                material.SetFloat("_SmoothnessTextureChannel", 0f);
                material.EnableKeyword("_METALLICSPECGLOSSMAP");
            }

            if (emission.HasValue)
            {
                material.SetColor("_EmissionColor", emission.Value);
                material.EnableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else
            {
                material.SetColor("_EmissionColor", Color.black);
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        // ------------------------------------------------------------------
        // Rendering
        // ------------------------------------------------------------------

        // Creates the Universal Render Pipeline asset and makes the project use it
        private static void SetupRenderPipeline()
        {
            string rendererPath = SettingsFolder + "/URP_Renderer.asset";
            string pipelinePath = SettingsFolder + "/URP_Pipeline.asset";

            UniversalRenderPipelineAsset pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
            if (pipeline == null)
            {
                UniversalRendererData rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rendererData, rendererPath);

                // Post-processing needs its shader resources; assign URP's default set
                if (rendererData.postProcessData == null)
                {
                    rendererData.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(
                        "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
                }
                EditorUtility.SetDirty(rendererData);

                pipeline = UniversalRenderPipelineAsset.Create(rendererData);
                AssetDatabase.CreateAsset(pipeline, pipelinePath);
            }

            // Quality settings chosen for a good look that still runs smoothly on phones
            pipeline.supportsHDR = true;                 // needed for bright sun and bloom
            pipeline.msaaSampleCount = 4;                // smooth edges
            pipeline.renderScale = 1f;
            pipeline.shadowDistance = 75f;               // shadows up to 75 m away
            pipeline.shadowCascadeCount = 2;             // sharper shadows close to the camera
            pipeline.mainLightShadowmapResolution = 2048;
            pipeline.supportsCameraDepthTexture = false;
            pipeline.supportsCameraOpaqueTexture = false;

            // Soft shadows have no public setter, so set the saved value directly
            SerializedObject serialized = new SerializedObject(pipeline);
            SerializedProperty softShadows = serialized.FindProperty("m_SoftShadowsSupported");
            if (softShadows != null) softShadows.boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);

            // Use this pipeline everywhere (all quality levels)
            GraphicsSettings.defaultRenderPipeline = pipeline;
            int currentLevel = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = pipeline;
            }
            QualitySettings.SetQualityLevel(currentLevel, false);
        }

        // Creates the post-processing look: filmic colours, glow on bright lights, soft dark corners
        private static VolumeProfile CreatePostProcessing()
        {
            string path = SettingsFolder + "/PostProcessing.asset";
            AssetDatabase.DeleteAsset(path); // rebuild from scratch so settings are always the same
            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            // Filmic tone mapping (ACES): natural highlights, like a movie camera
            Tonemapping tonemapping = AddOverride<Tonemapping>(profile);
            tonemapping.mode.Override(TonemappingMode.ACES);

            // Bloom: bright things (sun, lamps, tail lights) softly glow
            Bloom bloom = AddOverride<Bloom>(profile);
            bloom.threshold.Override(1.0f);
            bloom.intensity.Override(0.55f);
            bloom.scatter.Override(0.65f);
            bloom.tint.Override(new Color(1f, 0.92f, 0.82f));

            // Colour grading: a little brighter, more contrast and a touch more colour
            ColorAdjustments color = AddOverride<ColorAdjustments>(profile);
            color.postExposure.Override(0.35f);
            color.contrast.Override(14f);
            color.saturation.Override(10f);
            color.colorFilter.Override(new Color(1f, 0.97f, 0.93f));

            // Warm golden-hour white balance
            WhiteBalance whiteBalance = AddOverride<WhiteBalance>(profile);
            whiteBalance.temperature.Override(6f);

            // Slightly darker corners pull the eye to the centre of the road
            Vignette vignette = AddOverride<Vignette>(profile);
            vignette.intensity.Override(0.24f);
            vignette.smoothness.Override(0.45f);

            EditorUtility.SetDirty(profile);
            return profile;
        }

        // Adds one effect to a post-processing profile and saves it inside the profile asset
        private static T AddOverride<T>(VolumeProfile profile) where T : VolumeComponent
        {
            T component = profile.Add<T>(true);
            component.name = typeof(T).Name;
            component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }

        // A skybox material that shows the painted HDR sky
        private static Material CreateSkybox(Cubemap sky)
        {
            string path = MaterialsFolder + "/Sky.mat";
            Shader shader = Shader.Find("Skybox/Cubemap");
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.SetTexture("_Tex", sky);
            material.SetFloat("_Exposure", 1f);
            material.SetFloat("_Rotation", 0f);
            material.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f)); // 0.5 = no tint for this shader
            EditorUtility.SetDirty(material);
            return material;
        }

        // Lighting settings: everything is real-time (the road is generated while playing, so nothing can be baked)
        private static LightingSettings CreateLightingSettings()
        {
            string path = SettingsFolder + "/Lighting.lighting";
            LightingSettings settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(path);
            if (settings == null)
            {
                settings = new LightingSettings();
                AssetDatabase.CreateAsset(settings, path);
            }
            settings.bakedGI = false;
            settings.realtimeGI = false;
            settings.autoGenerate = false;
            EditorUtility.SetDirty(settings);
            return settings;
        }

        // ------------------------------------------------------------------
        // Scene
        // ------------------------------------------------------------------

        // Builds the game scene and wires every component together
        private static void BuildScene(WorldTheme theme, VolumeProfile profile, Material skybox, Cubemap sky, LightingSettings lighting)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Lightmapping.lightingSettings = lighting;

            // ---------- Environment lighting ----------
            RenderSettings.skybox = skybox;
            RenderSettings.ambientMode = AmbientMode.Trilight;              // sky / horizon / ground colours
            RenderSettings.ambientSkyColor = new Color(0.52f, 0.6f, 0.78f);  // cool blue from above
            RenderSettings.ambientEquatorColor = new Color(0.78f, 0.66f, 0.55f); // warm haze from the sides
            RenderSettings.ambientGroundColor = new Color(0.33f, 0.29f, 0.26f);  // bounce light from the ground
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = sky;                   // glass and metal reflect the sky
            RenderSettings.reflectionIntensity = 1f;

            // Distance haze: hides where the road is still being built and adds depth
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.86f, 0.74f, 0.64f);
            RenderSettings.fogStartDistance = 45f;
            RenderSettings.fogEndDistance = 235f;

            // ---------- Sun ----------
            GameObject sunObject = new GameObject("Sun");
            Light sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.8f, 0.6f);       // warm low sun
            sun.intensity = 2.1f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.88f;
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.3f;
            sunObject.transform.rotation = Quaternion.LookRotation(-TextureGenerator.SunDirection); // shine away from the sun's position
            RenderSettings.sun = sun;

            // ---------- Day and night ----------
            // The light above is the "day" look; this turns it to evening, night (lit windows, stars, moon) and dawn while running
            GameObject dayNightObject = new GameObject("Day Night Cycle");
            DayNightCycle dayNight = dayNightObject.AddComponent<DayNightCycle>();
            SetField(dayNight, "theme", theme);

            // ---------- Post-processing ----------
            GameObject volumeObject = new GameObject("Post Processing");
            Volume volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;

            // ---------- Game manager ----------
            GameObject gameObject = new GameObject("Game");
            gameObject.AddComponent<GameManager>();
            gameObject.AddComponent<InfiniteRoad.Journey.JourneyManager>(); // turns meters into a journey across India
            CurvedWorld curvedWorld = gameObject.AddComponent<CurvedWorld>(); // bends the far road into turns

            // ---------- Player ----------
            GameObject playerObject = new GameObject("Player");
            PlayerInputReader inputReader = playerObject.AddComponent<PlayerInputReader>();
            PlayerController player = playerObject.AddComponent<PlayerController>();

            GameObject runnerModel = new GameObject("Runner Model");
            runnerModel.transform.SetParent(playerObject.transform, false);
            RunnerRig rig = runnerModel.AddComponent<RunnerRig>();
            SetField(rig, "theme", theme);
            RunnerAnimator animator = runnerModel.AddComponent<RunnerAnimator>();
            SetField(animator, "rig", rig);
            SetField(animator, "player", player);
            SetField(curvedWorld, "runner", playerObject.transform);

            // ---------- Track ----------
            GameObject trackObject = new GameObject("Track");
            ObstacleSpawner spawner = trackObject.AddComponent<ObstacleSpawner>();
            TrackManager track = trackObject.AddComponent<TrackManager>();
            SetField(track, "theme", theme);
            SetField(track, "player", playerObject.transform);
            SetField(track, "obstacleSpawner", spawner);

            // ---------- Camera ----------
            GameObject cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 260f;   // a little beyond the fog, so the far end is fully hazed
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.fieldOfView = 60f;
            cameraObject.AddComponent<AudioListener>();
            UniversalAdditionalCameraData cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = true;
            cameraData.antialiasing = AntialiasingMode.None; // MSAA from the pipeline already smooths edges
            CameraRig cameraRig = cameraObject.AddComponent<CameraRig>();
            SetField(cameraRig, "target", player);
            cameraObject.transform.position = new Vector3(2.3f, 1.45f, 3.4f);
            cameraObject.transform.LookAt(new Vector3(0.2f, 1.1f, 0f));

            // ---------- UI ----------
            GameObject uiObject = new GameObject("UI");
            GameUI ui = uiObject.AddComponent<GameUI>();
            SetField(ui, "input", inputReader);

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenePath);

            // Make this the scene that starts when the game is built
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        // Sets a private [SerializeField] field on a component (so the scene saves the connection)
        private static void SetField(Object target, string fieldName, Object value)
        {
            SerializedObject serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(fieldName);
            if (property == null)
            {
                // A renamed field would silently break the game, so make it loud
                throw new InvalidOperationException("Field '" + fieldName + "' not found on " + target.GetType().Name);
            }
            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        // Project-wide player settings
        private static void ConfigurePlayerSettings()
        {
            PlayerSettings.productName = AndroidBuilder.AppName; // "Bharat Darshan", the name shown on phones and in the window title
            IconGenerator.Apply(); // and its icon
            PlayerSettings.colorSpace = ColorSpace.Linear;  // physically correct lighting
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait; // phones: hold upright
            AndroidBuilder.EnsureShaderAlwaysIncluded("UI/Default"); // the code-built UI needs this shader in every build
        }

        // ------------------------------------------------------------------
        // Preview screenshots
        // ------------------------------------------------------------------

        // Opens the scene, generates a street and the runner, and renders a few screenshots
        public static void CapturePreviews()
        {
            Step("opening scene");
            // Compile shaders fully before drawing, otherwise the first image can show placeholder colours
            bool previousAsync = EditorSettings.asyncShaderCompilation;
            EditorSettings.asyncShaderCompilation = false;
            Directory.CreateDirectory(PreviewFolder);
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            PlayerController player = Object.FindFirstObjectByType<PlayerController>();
            RunnerRig rig = Object.FindFirstObjectByType<RunnerRig>();
            RunnerAnimator animator = Object.FindFirstObjectByType<RunnerAnimator>();
            TrackManager track = Object.FindFirstObjectByType<TrackManager>();
            CameraRig cameraRig = Object.FindFirstObjectByType<CameraRig>();
            Camera camera = cameraRig.GetComponent<Camera>();

            // Place the runner a little way into the street so obstacles are visible ahead
            player.transform.position = new Vector3(0f, 0f, 62f);
            Step("building runner");
            rig.Build();

            // For the screenshots only: let obstacles start close to the runner so they are in view
            ObstacleSpawner spawner = Object.FindFirstObjectByType<ObstacleSpawner>();
            SerializedObject spawnerSettings = new SerializedObject(spawner);
            spawnerSettings.FindProperty("safeStartDistance").floatValue = 16f;
            spawnerSettings.ApplyModifiedPropertiesWithoutUndo();
            Step("generating street");
            track.GenerateInitialTrack();
            PlacePreviewBoards(track, player.transform.position.z);
            // Bend the far road a little to the right, like an upcoming turn, so the screenshots show it
            CurvedWorld.Apply(player.transform.position.z, PreviewBend);
            Step("rendering");

            // 1) Start-screen close-up of the runner, mid-stride
            animator.PreviewRunPose(0.15f, 14f);
            camera.aspect = 1280f / 720f;
            cameraRig.SnapToIntroView();
            Render(camera, 320, 180, "00_warmup.png"); // a throw-away first frame lets every shader finish loading
            Render(camera, 1280, 720, "01_runner_closeup.png");

            // 2) Chase view, landscape (PC)
            animator.PreviewRunPose(0.4f, 14f);
            camera.aspect = 1280f / 720f;
            cameraRig.SnapToChaseView();
            Render(camera, 1280, 720, "02_chase_landscape.png");

            // 3) Chase view, portrait (phone)
            camera.aspect = 720f / 1280f;
            cameraRig.SnapToChaseView();
            Render(camera, 720, 1280, "03_chase_portrait.png");

            // 4) A side view of the runner, to check the running pose
            camera.transform.position = player.transform.position + new Vector3(3.2f, 1.1f, 0.3f);
            camera.transform.LookAt(player.transform.position + new Vector3(0f, 0.95f, 0f));
            camera.fieldOfView = 40f;
            animator.PreviewRunPose(0.1f, 16f);
            Render(camera, 1024, 1024, "04_runner_side_a.png");
            animator.PreviewRunPose(0.35f, 16f);
            Render(camera, 1024, 1024, "05_runner_side_b.png");

            // 5b) The roadside town (houses, shops, signs) seen from the edge of the road, to check the buildings
            camera.transform.position = player.transform.position + new Vector3(-3.5f, 1.7f, -2f);
            camera.transform.LookAt(player.transform.position + new Vector3(10f, 3.2f, 14f));
            camera.fieldOfView = 55f;
            camera.aspect = 1280f / 720f;
            Render(camera, 1280, 720, "05c_town_closeup.png");

            // 5c) A riding motorbike and a line of coins ahead of the runner (removed again afterwards)
            // The theme holds the materials; the runner's distance tells us where "ahead" is
            WorldTheme previewTheme = (WorldTheme)new SerializedObject(track).FindProperty("theme").objectReferenceValue;
            float runnerZ = player.transform.position.z;
            if (previewTheme != null)
            {
                Step("placing bike and coins");
                WorldTheme theme = previewTheme; // short name used by the lines below
                System.Collections.Generic.List<GameObject> temporary = new System.Collections.Generic.List<GameObject>();
                Obstacle bike = ObstacleFactory.Create(ObstacleKind.RidingBike, theme,
                    new Vector3(StreetLayout.LaneToX(2), 0f, runnerZ + PreviewBikeAhead), track.transform, new System.Random(3));
                temporary.Add(bike.gameObject);
                for (int i = 0; i < PreviewCoinCount; i++)
                {
                    Vector3 coinPosition = new Vector3(StreetLayout.LaneToX(0), PreviewCoinHeight, runnerZ + PreviewCoinStart + i * PreviewCoinSpacing);
                    temporary.Add(Coin.Create(theme, coinPosition, track.transform).gameObject);
                }
                animator.PreviewRunPose(0.4f, 14f);
                camera.aspect = 720f / 1280f;
                cameraRig.SnapToChaseView();
                Render(camera, 720, 1280, "05d_bike_coins.png");
                foreach (GameObject item in temporary) Object.DestroyImmediate(item);

                // 5e) A bridge over a river ahead (removed again afterwards)
                Step("placing river bridge");
                RenderBridgePreview(track, theme, animator, cameraRig, camera, runnerZ);

                // 5f) Every state's treasure, close up (removed again afterwards)
                Step("rendering treasures");
                RenderTreasurePreview(track, theme, camera, runnerZ);
            }

            // 6) Sudden obstacles, frozen mid-action in the same chase view
            Step("placing sudden obstacles");
            PlaceSuddenPreviewObstacles(track, player.transform.position.z);
            animator.PreviewRunPose(0.4f, 14f);
            cameraRig.SnapToChaseView();
            Render(camera, 1280, 720, "06_sudden_obstacles.png");

            // 6b) A road split (junction) ahead: the gantry sign, the divider and the two roads
            Step("placing road split");
            PlaceForkPreview(track, player.transform.position.z);
            animator.PreviewRunPose(0.4f, 14f);
            cameraRig.SnapToChaseView();
            Render(camera, 1280, 720, "09_fork.png");
            // ... and from high above, to check the shape of the two roads
            camera.transform.position = player.transform.position + new Vector3(0f, 38f, 20f);
            camera.transform.LookAt(player.transform.position + new Vector3(0f, 0f, 110f));
            Render(camera, 1280, 720, "09b_fork_above.png");

            // 6c) Halfway round the bend onto the left road: the runner must still be in its lane
            Step("rendering road turn");
            RenderTurnPreview(track, player, animator, cameraRig, camera);

            // 6d) Famous monuments (each model close up, and one beside the road) and the regional countryside
            Step("rendering monuments and regions");
            RenderMonumentPreviews(track, previewTheme, player, animator, cameraRig, camera);
            RenderRegionPreviews(track, animator, cameraRig, camera);

            // 6e) Animals by the road and close up, then the town at evening and at night
            Step("rendering animals and night");
            RenderAnimalPreviews(track, previewTheme, player, animator, cameraRig, camera);
            RenderShowcasePreviews(track, previewTheme, player, animator, cameraRig, camera);
            RenderDayNightPreviews(animator, cameraRig, camera);

            // 7) Start screen with the difficulty selector, landscape and portrait
            Step("building start screen");
            GameUI gameUI = Object.FindAnyObjectByType<GameUI>();
            if (gameUI != null)
            {
                gameUI.BuildPreview(camera);
                animator.PreviewRunPose(0.15f, 14f);
                gameUI.PreviewLayout(true);
                cameraRig.SnapToIntroView();
                Render(camera, 1280, 720, "07_start_screen_landscape.png");
                gameUI.PreviewLayout(false);
                cameraRig.SnapToIntroView();
                Render(camera, 720, 1280, "08_start_screen_portrait.png");

                // The starting city dropdown, open
                gameUI.PreviewCityList();
                Render(camera, 720, 1280, "10_city_dropdown.png");

                // The running HUD with the big "WELCOME TO" city card and points
                gameUI.PreviewCityCard();
                cameraRig.SnapToChaseView();
                Render(camera, 720, 1280, "11_city_card.png");

                // A famous place card with its fact
                gameUI.PreviewFamousCard();
                Render(camera, 720, 1280, "12_famous_place.png");

                // The shop, open over the start screen
                gameUI.PreviewShop();
                cameraRig.SnapToIntroView();
                Render(camera, 720, 1280, "13_shop.png");

                // Learning about India: the state card and the road quiz (running view)
                cameraRig.SnapToChaseView();
                gameUI.PreviewStateCard("Gujarat");
                Render(camera, 720, 1280, "14_state_card.png");
                gameUI.PreviewQuiz();
                Render(camera, 720, 1280, "15_quiz.png");

                // The MY INDIA book: map, passport and postcards (a few sample discoveries are added first)
                IndiaProgress.AddCity("nagpur");
                IndiaProgress.AddCity("hyderabad");
                IndiaProgress.AddCity("agra");
                IndiaProgress.AddState("Maharashtra");
                IndiaProgress.AddState("Telangana");
                IndiaProgress.AddState("Uttar Pradesh");
                IndiaProgress.AddPlace("Taj Mahal");
                IndiaProgress.AddPlace("Charminar");
                cameraRig.SnapToIntroView();
                gameUI.PreviewIndia(0);
                Render(camera, 720, 1280, "16_my_india_map.png");
                gameUI.PreviewIndia(1);
                Render(camera, 720, 1280, "17_passport.png");
                gameUI.PreviewIndia(2);
                Render(camera, 720, 1280, "18_postcards.png");

                // Treasures: the TREASURES page (two found), the missions card, and a new treasure's card in a run
                IndiaProgress.AddTreasure("kite");
                IndiaProgress.AddTreasure("pearls");
                gameUI.PreviewIndia(3);
                Render(camera, 720, 1280, "19_treasures_page.png");
                gameUI.PreviewMissions();
                Render(camera, 720, 1280, "20_missions.png");
                cameraRig.SnapToChaseView();
                gameUI.PreviewTreasureCard("bluepot");
                Render(camera, 720, 1280, "21_treasure_card.png");
                gameUI.PreviewRiverCard("Narmada River");
                Render(camera, 720, 1280, "25_river_card.png");
                gameUI.PreviewPause();
                Render(camera, 720, 1280, "26_pause.png");

                // Animals and badges: an animal's card in a run, and the BADGES page (some sample counts first)
                gameUI.PreviewAnimalCard(AnimalKind.Peacock);
                Render(camera, 720, 1280, "30_animal_card.png");
                IndiaProgress.AddAnimal("cow");
                IndiaProgress.AddAnimal("peacock");
                IndiaProgress.AddCount(Badges.BridgesCounter, 2);
                Badges.CheckAll(true);
                cameraRig.SnapToIntroView();
                gameUI.PreviewIndia(4);
                Render(camera, 720, 1280, "31_badges_page.png");

                // The big MY ROUTES map (opened by tapping the mini-map), with a few roads covered.
                // Outside play mode the journey has not loaded its road network (its Awake has not run), so run it here.
                InfiniteRoad.Journey.JourneyManager journey = Object.FindAnyObjectByType<InfiniteRoad.Journey.JourneyManager>();
                if (journey != null && InfiniteRoad.Journey.JourneyManager.Instance == null)
                {
                    typeof(InfiniteRoad.Journey.JourneyManager)
                        .GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                        ?.Invoke(journey, null);
                }
                cameraRig.SnapToChaseView();
                gameUI.PreviewMapPopup();
                Render(camera, 720, 1280, "32_route_map.png");
            }
            else
            {
                // The scene should always have the UI; if not, skip these screenshots instead of failing the build
                Debug.LogWarning("Bharat Darshan: no GameUI in the scene, start screen preview skipped.");
            }

            CurvedWorld.Apply(0f, 0f); // straighten again so the editor views are not bent
            EditorSettings.asyncShaderCompilation = previousAsync;

            // Throw away the preview objects without saving them into the scene
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Debug.Log("Bharat Darshan: previews saved to " + Path.GetFullPath(PreviewFolder));
        }

        // The bike-and-coins preview: how far ahead the bike is, and the coin line (meters)
        private const float PreviewBikeAhead = 11f;
        private const int PreviewCoinCount = 7;
        private const float PreviewCoinHeight = 0.9f;
        private const float PreviewCoinStart = 4f;
        private const float PreviewCoinSpacing = 2.5f;

        // How much the preview screenshots bend the road (same units as CurvedWorld; positive = right turn)
        private const float PreviewBend = 0.0012f;

        // Puts a sample town board and a sample tourist board beside the road, so the screenshots
        // show the lettering (in the editor there is no running journey to place real ones)
        private static void PlacePreviewBoards(TrackManager track, float runnerZ)
        {
            WorldTheme theme = (WorldTheme)new SerializedObject(track).FindProperty("theme").objectReferenceValue;
            if (theme == null) return; // no materials, no boards (the warning is logged elsewhere)

            const float townBoardAhead = 24f;     // meters ahead of the runner
            const float landmarkBoardAhead = 46f; // meters ahead of the runner
            RoadsideSigns.Create(track.transform, theme,
                new InfiniteRoad.Journey.RoadSign(InfiniteRoad.Journey.RoadSignKind.Town, "BUTIBORI", "WELCOME · MAHARASHTRA", 0f, false),
                runnerZ + townBoardAhead);
            RoadsideSigns.Create(track.transform, theme,
                new InfiniteRoad.Journey.RoadSign(InfiniteRoad.Journey.RoadSignKind.Landmark, "Dragon Palace Temple", "TEMPLE · 3 km →", 0f, true),
                runnerZ + landmarkBoardAhead);
        }

        // How far ahead of the runner the preview road split starts (meters, at least)
        private const float PreviewForkAhead = 50f;

        // How far past the split the runner is in the "turning" screenshot (metres along the bend)
        private const float PreviewTurnAlong = 22f;

        // How far ahead of the runner the preview gantry sign stands (meters)
        private const float PreviewGantryAhead = 22f;

        // How far before the split the divider's middle sits (meters, as in the game)
        private const float PreviewDividerBeforeSplit = 1.7f;

        // Distance from the runner to the first chunk boundary where the preview bridge may start (metres).
        // Negative = the bridge may start a little behind the runner, so the picture shows the runner on the bridge.
        private const float PreviewBridgeAhead = -20f;

        // Builds a 3-chunk bridge (bank, river, bank) where the road ahead starts, renders it from the chase
        // camera and from the side, then removes it and brings the normal road back
        private static void RenderBridgePreview(TrackManager track, WorldTheme theme, RunnerAnimator animator,
            CameraRig cameraRig, Camera camera, float runnerZ)
        {
            const int bridgeChunks = 3;
            TrackChunk[] chunks = track.GetComponentsInChildren<TrackChunk>();
            if (chunks.Length == 0) return;
            float chunkLength = chunks[0].Length;

            // Start at the first chunk boundary a little ahead, and hide the normal chunks the bridge replaces
            float startZ = float.MaxValue;
            foreach (TrackChunk chunk in chunks)
            {
                float z = chunk.transform.position.z;
                if (z >= runnerZ + PreviewBridgeAhead && z < startZ) startZ = z;
            }
            if (startZ == float.MaxValue) return;
            System.Collections.Generic.List<GameObject> hidden = new System.Collections.Generic.List<GameObject>();
            foreach (TrackChunk chunk in chunks)
            {
                float z = chunk.transform.position.z;
                if (z >= startZ - 0.01f && z < startZ + bridgeChunks * chunkLength - 0.01f)
                {
                    chunk.gameObject.SetActive(false);
                    hidden.Add(chunk.gameObject);
                }
            }

            // The bridge
            System.Collections.Generic.List<GameObject> built = new System.Collections.Generic.List<GameObject>();
            for (int i = 0; i < bridgeChunks; i++)
            {
                GameObject bridgeObject = new GameObject("Preview bridge " + i);
                bridgeObject.transform.SetParent(track.transform, false);
                bridgeObject.transform.position = new Vector3(0f, 0f, startZ + i * chunkLength);
                BridgePart part = i == 0 ? BridgePart.Start : i == bridgeChunks - 1 ? BridgePart.End : BridgePart.Middle;
                bridgeObject.AddComponent<TrackChunk>().BuildBridge(theme, chunkLength, 11 + i, part, i == 0 ? "Narmada River" : null);
                built.Add(bridgeObject);
            }

            animator.PreviewRunPose(0.4f, 14f);
            camera.aspect = 720f / 1280f;
            cameraRig.SnapToChaseView();
            Render(camera, 720, 1280, "05e_bridge.png");

            // From the river bank, to see the piers, the water and the boats
            float middleZ = startZ + bridgeChunks * chunkLength * 0.5f;
            camera.transform.position = new Vector3(-26f, 1.5f, middleZ - 30f);
            camera.transform.LookAt(new Vector3(0f, -2f, middleZ));
            camera.fieldOfView = 55f;
            camera.aspect = 1280f / 720f;
            Render(camera, 1280, 720, "05f_bridge_side.png");

            foreach (GameObject item in built) Object.DestroyImmediate(item);
            foreach (GameObject item in hidden) item.SetActive(true);
        }

        // Monument close-ups are built this far ahead of the runner, out past the road, so nothing hides them (meters)
        private const float PreviewMonumentAhead = 600f;

        // Renders every monument model close up (in sample colours), then the Taj Mahal beside the road in the chase view
        private static void RenderMonumentPreviews(TrackManager track, WorldTheme theme, PlayerController player, RunnerAnimator animator,
            CameraRig cameraRig, Camera camera)
        {
            if (theme == null) return;
            float runnerZ = player.transform.position.z;
            CurvedWorld.Apply(runnerZ, 0f); // close-ups without the bend

            foreach (string model in LandmarkBuilder.ModelNames)
            {
                InfiniteRoad.Journey.FamousPlace place = SamplePlace(model);
                Vector3 spot = new Vector3(0f, 0f, runnerZ + PreviewMonumentAhead);
                GameObject monument = LandmarkBuilder.Create(track.transform, theme, place, spot, 30f, 1f);
                if (monument == null) continue;

                // Frame the whole monument: step back in proportion to its size.
                // The mesh's own bounds are padded for the curved world, so measure the real vertices instead.
                Bounds bounds = VertexBounds(monument);
                float distance = bounds.extents.magnitude * 1.9f;
                camera.transform.position = bounds.center + new Vector3(-0.45f, 0.25f, -0.85f).normalized * distance;
                camera.transform.LookAt(bounds.center);
                camera.fieldOfView = 50f;
                Render(camera, 640, 400, "22_monument_" + model.ToLowerInvariant() + ".png");
                Object.DestroyImmediate(monument);
            }

            // The Taj Mahal beside the road, placed the way the game places it (right side, turned to face the runner).
            // The journey starts inside a city, so rebuild the road as open fields first, or the houses hide it.
            CurvedWorld.Apply(runnerZ, PreviewBend);
            TrackManager.PreviewSettlementOverride = 0f;
            track.RebuildChunksForPreview();
            GameObject taj = LandmarkBuilder.Create(track.transform, theme, SamplePlace("Taj"), new Vector3(60f, -0.12f, runnerZ + 75f), 45f, 1f);
            animator.PreviewRunPose(0.4f, 14f);
            cameraRig.SnapToChaseView();
            Render(camera, 1280, 720, "23_monument_road.png");
            if (taj != null) Object.DestroyImmediate(taj);
        }

        // The true world-space box around a built object's vertices (its mesh bounds are padded, so they are no use for framing)
        private static Bounds VertexBounds(GameObject built)
        {
            Mesh mesh = built.GetComponent<MeshFilter>().sharedMesh;
            Vector3[] vertices = mesh.vertices;
            Bounds bounds = new Bounds(built.transform.TransformPoint(vertices.Length > 0 ? vertices[0] : Vector3.zero), Vector3.zero);
            foreach (Vector3 vertex in vertices) bounds.Encapsulate(built.transform.TransformPoint(vertex));
            return bounds;
        }

        // The first famous place that uses a model (for its real colours), or a stand-in in sandstone colours
        private static InfiniteRoad.Journey.FamousPlace SamplePlace(string model)
        {
            foreach (InfiniteRoad.Journey.FamousPlace place in InfiniteRoad.Journey.FamousPlaces.All)
            {
                if (place.model == model) return place;
            }
            return new InfiniteRoad.Journey.FamousPlace { title = model, model = model, color = "D8C4A0", accent = "F4F1EA" };
        }

        // Animals stand this far ahead of the runner for the close-up row, and this far apart (meters)
        private const float PreviewAnimalAhead = 600f;
        private const float PreviewAnimalSpacing = 4f;

        // States whose famous thing is shown in the showcase screenshots (a building, a golden temple and an animal)
        private static readonly string[] PreviewShowcaseStates = { "Uttar Pradesh", "Punjab", "Assam", "Ladakh", "Mizoram" };
        // Famous places whose fly-in is shown too (a waterfall, a statue, a desert fort, a rhino park and a tomb)
        private static readonly string[] PreviewShowcasePlaces = { "Sissu Waterfall", "Statue of Unity", "Jaisalmer Fort", "Kaziranga National Park", "Bibi ka Maqbara" };
        // Moments of the show captured for each state: half-way down, and floating in front of the runner (seconds)
        private static readonly float[] PreviewShowcaseTimes = { 1.2f, 3.8f };

        // Renders the state showcase (a famous thing flying down to the runner) in the chase view
        private static void RenderShowcasePreviews(TrackManager track, WorldTheme theme, PlayerController player, RunnerAnimator animator,
            CameraRig cameraRig, Camera camera)
        {
            if (theme == null) return;
            animator.PreviewRunPose(0.4f, 14f);
            camera.aspect = 720f / 1280f;
            cameraRig.SnapToChaseView();
            Vector3 anchor = new Vector3(player.transform.position.x * 0.75f, 0f, player.transform.position.z);
            List<KeyValuePair<string, StateShowcaseEntry>> shows = new List<KeyValuePair<string, StateShowcaseEntry>>();
            foreach (string state in PreviewShowcaseStates) shows.Add(new KeyValuePair<string, StateShowcaseEntry>(state, StateShowcase.For(state)));
            foreach (InfiniteRoad.Journey.FamousPlace place in InfiniteRoad.Journey.FamousPlaces.All)
            {
                if (System.Array.IndexOf(PreviewShowcasePlaces, place.title) >= 0)
                {
                    shows.Add(new KeyValuePair<string, StateShowcaseEntry>(place.title, StateShowcase.EntryFor(place)));
                }
            }
            foreach (KeyValuePair<string, StateShowcaseEntry> show in shows)
            {
                string state = show.Key;
                StateShowcaseEntry entry = show.Value;
                GameObject model = StateShowcase.BuildModel(track.transform, theme, entry, out float fitScale, out float yaw);
                if (model == null)
                {
                    Debug.LogWarning("Showcase preview: nothing to build for " + state);
                    continue;
                }
                for (int i = 0; i < PreviewShowcaseTimes.Length; i++)
                {
                    StateShowcase.Pose(model.transform, anchor, PreviewShowcaseTimes[i], fitScale, yaw);
                    string file = "33_showcase_" + state.ToLowerInvariant().Replace(' ', '_') + "_" + i + ".png";
                    Render(camera, 720, 1280, file);
                }
                Object.DestroyImmediate(model);
            }
        }

        // Renders the animals beside a country road in the chase view, then all six in a row close up
        private static void RenderAnimalPreviews(TrackManager track, WorldTheme theme, PlayerController player, RunnerAnimator animator,
            CameraRig cameraRig, Camera camera)
        {
            if (theme == null) return;
            float runnerZ = player.transform.position.z;
            AnimalKind[] kinds = Animals.All;
            System.Collections.Generic.List<GameObject> built = new System.Collections.Generic.List<GameObject>();

            // Beside the road, where the game puts them (both sides, in the fields), facing different ways
            TrackManager.PreviewSettlementOverride = 0f;
            track.RebuildChunksForPreview();
            for (int i = 0; i < kinds.Length; i++)
            {
                float side = i % 2 == 0 ? 1f : -1f;
                Vector3 spot = new Vector3(side * (12f + (i % 3) * 2f), -0.12f, runnerZ + 16f + i * 7f);
                built.Add(AnimalBuilder.Create(track.transform, theme, kinds[i], spot, -side * 90f + 20f * i, 1.25f));
            }
            animator.PreviewRunPose(0.4f, 14f);
            camera.aspect = 720f / 1280f;
            cameraRig.SnapToChaseView();
            Render(camera, 720, 1280, "29_animals_road.png");
            foreach (GameObject item in built) Object.DestroyImmediate(item);
            built.Clear();

            // All six in a row, turned three-quarters to the camera, far out past the road
            CurvedWorld.Apply(runnerZ, 0f);
            float rowStart = -(kinds.Length - 1) * PreviewAnimalSpacing * 0.5f;
            Bounds row = new Bounds();
            for (int i = 0; i < kinds.Length; i++)
            {
                Vector3 spot = new Vector3(rowStart + i * PreviewAnimalSpacing, 0f, runnerZ + PreviewAnimalAhead);
                GameObject animal = AnimalBuilder.Create(track.transform, theme, kinds[i], spot, 210f, 1f);
                built.Add(animal);
                Bounds bounds = VertexBounds(animal);
                if (i == 0) row = bounds;
                else row.Encapsulate(bounds);
            }
            camera.transform.position = row.center + new Vector3(0f, 0.3f, -1f).normalized * row.extents.x * 1.75f; // close enough to see each animal well
            camera.transform.LookAt(row.center);
            camera.fieldOfView = 40f;
            camera.aspect = 1280f / 720f;
            Render(camera, 1280, 720, "29_animals_closeup.png");
            foreach (GameObject item in built) Object.DestroyImmediate(item);

            CurvedWorld.Apply(runnerZ, PreviewBend);
            TrackManager.PreviewSettlementOverride = null;
            track.RebuildChunksForPreview();
        }

        // Renders the starting town in the evening and at night (glowing windows, stars, moon), then gives the day back
        private static void RenderDayNightPreviews(RunnerAnimator animator, CameraRig cameraRig, Camera camera)
        {
            DayNightCycle cycle = Object.FindAnyObjectByType<DayNightCycle>();
            if (cycle == null)
            {
                Debug.LogWarning("Bharat Darshan: no day-night cycle in the scene, night previews skipped.");
                return;
            }
            animator.PreviewRunPose(0.4f, 14f);
            camera.aspect = 720f / 1280f;
            cameraRig.SnapToChaseView();
            cycle.PreviewLook(1);
            Render(camera, 720, 1280, "28_evening.png");
            cycle.PreviewLook(2);
            Render(camera, 720, 1280, "28_night.png");
            camera.aspect = 1280f / 720f;
            cameraRig.SnapToChaseView();
            Render(camera, 1280, 720, "28_night_landscape.png");
            cycle.Restore(); // the window glass is a saved material: it must not keep glowing
        }

        // Builds the road again in each kind of countryside and renders it from the chase camera, then puts it back
        private static void RenderRegionPreviews(TrackManager track, RunnerAnimator animator, CameraRig cameraRig, Camera camera)
        {
            TrackManager.PreviewSettlementOverride = 0f; // open countryside, where the regions show
            foreach (ScenicRegion region in (ScenicRegion[])Enum.GetValues(typeof(ScenicRegion)))
            {
                ScenicRegions.PreviewOverride = region;
                track.RebuildChunksForPreview();
                animator.PreviewRunPose(0.4f, 14f);
                cameraRig.SnapToChaseView();
                Render(camera, 1280, 720, "24_region_" + region.ToString().ToLowerInvariant() + ".png");
            }

            // The hills again as they look in Jammu and Kashmir and Ladakh: snow and ice
            ScenicRegions.PreviewSnowOverride = true;
            foreach (ScenicRegion region in new[] { ScenicRegion.Mountain, ScenicRegion.ColdDesert })
            {
                ScenicRegions.PreviewOverride = region;
                track.RebuildChunksForPreview();
                animator.PreviewRunPose(0.4f, 14f);
                cameraRig.SnapToChaseView();
                Render(camera, 1280, 720, "24_region_" + region.ToString().ToLowerInvariant() + "_snow.png");
            }
            ScenicRegions.PreviewSnowOverride = null;
            ScenicRegions.PreviewOverride = null;
            TrackManager.PreviewSettlementOverride = null;
            track.RebuildChunksForPreview();
        }

        // Distance from the camera to the wall of treasures, and the space between them (meters)
        private const float PreviewTreasureDistance = 4.2f;
        private const float PreviewTreasureSpacing = 1.25f;
        private const int PreviewTreasureColumns = 4;

        // Lines up every state's treasure in a 4 x 4 wall high above the road, renders them close up, then removes them
        private static void RenderTreasurePreview(TrackManager track, WorldTheme theme, Camera camera, float runnerZ)
        {
            System.Collections.Generic.IReadOnlyList<InfiniteRoad.Journey.TreasureInfo> treasures = InfiniteRoad.Journey.Treasures.All;
            if (treasures.Count == 0) return;

            Vector3 wallCentre = new Vector3(0f, 12f, runnerZ + 20f); // above everything, so nothing hides them
            int rows = (treasures.Count + PreviewTreasureColumns - 1) / PreviewTreasureColumns;
            System.Collections.Generic.List<GameObject> built = new System.Collections.Generic.List<GameObject>();
            for (int i = 0; i < treasures.Count; i++)
            {
                int column = i % PreviewTreasureColumns, row = i / PreviewTreasureColumns;
                Vector3 position = wallCentre + new Vector3(
                    (column - (PreviewTreasureColumns - 1) * 0.5f) * PreviewTreasureSpacing,
                    ((rows - 1) * 0.5f - row) * PreviewTreasureSpacing, 0f);
                Treasure treasure = Treasure.Create(treasures[i], theme, position, track.transform);
                treasure.transform.rotation = Quaternion.Euler(0f, 20f, 0f); // a little turned, to see their depth
                built.Add(treasure.gameObject);
            }

            camera.transform.position = wallCentre - new Vector3(0f, 0f, PreviewTreasureDistance);
            camera.transform.rotation = Quaternion.identity;
            camera.fieldOfView = 60f;
            camera.aspect = 1f;
            Render(camera, 900, 900, "05g_treasures.png");

            foreach (GameObject item in built) Object.DestroyImmediate(item);
        }

        // Shows the runner partway round the bend onto the left branch of the preview split, placed exactly
        // the way TrackManager does it in the game (the world turns so the road under the runner points ahead),
        // then puts everything back for the following screenshots
        private static void RenderTurnPreview(TrackManager track, PlayerController player, RunnerAnimator animator,
            CameraRig cameraRig, Camera camera)
        {
            GameObject split = GameObject.Find("Preview road split");
            if (split == null) return; // the split screenshot was skipped (no theme)

            float splitZ = split.transform.position.z;
            Vector3 runnerStart = player.transform.position;
            const float side = -1f; // the left road (the runner is in the left lane)

            // Hang everything of the track under a pivot at the split, like the game does
            Transform pivot = new GameObject("Preview turn").transform;
            pivot.position = new Vector3(0f, 0f, splitZ);
            System.Collections.Generic.List<Transform> moved = new System.Collections.Generic.List<Transform>();
            foreach (Transform child in track.transform) moved.Add(child);
            foreach (Transform child in moved) child.SetParent(pivot, true);

            // The runner partway along the bend, and the world turned to match
            float runnerZ = splitZ + PreviewTurnAlong;
            player.transform.position = new Vector3(StreetLayout.LaneToX(0), runnerStart.y, runnerZ);
            ForkScenery.BranchFrame(side, PreviewTurnAlong, out Vector3 roadPoint, out float heading);
            Quaternion turn = Quaternion.Euler(0f, -heading, 0f);
            pivot.SetPositionAndRotation(new Vector3(0f, 0f, runnerZ) - turn * roadPoint, turn);
            CurvedWorld.Apply(runnerZ, 0f);

            animator.PreviewRunPose(0.4f, 14f);
            camera.aspect = 1280f / 720f;
            cameraRig.SnapToChaseView();
            Render(camera, 1280, 720, "09c_fork_turning.png");

            // From above, to see the runner's lane on the bending road
            camera.transform.position = player.transform.position + new Vector3(0f, 32f, -4f);
            camera.transform.LookAt(player.transform.position + new Vector3(0f, 0f, 12f));
            Render(camera, 1280, 720, "09d_fork_turning_above.png");

            // Put everything back as it was
            pivot.SetPositionAndRotation(new Vector3(0f, 0f, splitZ), Quaternion.identity);
            foreach (Transform child in moved) child.SetParent(track.transform, true);
            Object.DestroyImmediate(pivot.gameObject);
            player.transform.position = runnerStart;
            CurvedWorld.Apply(runnerStart.z, PreviewBend);
        }

        // Replaces the road beyond a point with a road split, like the game does at a junction,
        // so a screenshot shows the gantry, the divider and the two roads
        private static void PlaceForkPreview(TrackManager track, float runnerZ)
        {
            WorldTheme theme = (WorldTheme)new SerializedObject(track).FindProperty("theme").objectReferenceValue;
            if (theme == null)
            {
                // No materials: nothing can be drawn, skip this screenshot's split
                Debug.LogWarning("Bharat Darshan: no WorldTheme on the TrackManager, road split preview skipped.");
                return;
            }

            // The split starts at the first chunk boundary far enough ahead; hide every chunk from there on
            float splitZ = float.MaxValue;
            foreach (TrackChunk chunk in track.GetComponentsInChildren<TrackChunk>())
            {
                float z = chunk.transform.position.z;
                if (z >= runnerZ + PreviewForkAhead && z < splitZ) splitZ = z;
            }
            if (splitZ == float.MaxValue) return; // the street is too short (should not happen)
            foreach (TrackChunk chunk in track.GetComponentsInChildren<TrackChunk>())
            {
                if (chunk.transform.position.z >= splitZ - 0.01f) chunk.gameObject.SetActive(false);
            }
            // Also hide the obstacles left from the sudden-obstacle screenshot (the game keeps junctions quiet)
            foreach (Obstacle obstacle in Object.FindObjectsByType<Obstacle>())
            {
                Object.DestroyImmediate(obstacle.gameObject);
            }

            // The two roads
            GameObject splitObject = new GameObject("Preview road split");
            splitObject.transform.SetParent(track.transform, false);
            splitObject.transform.position = new Vector3(0f, 0f, splitZ);
            TrackChunk splitChunk = splitObject.AddComponent<TrackChunk>();
            ForkScenery.BuildSplit(splitChunk, theme, new System.Random(3));

            // The gantry sign and the divider, placed in a holder at the world origin
            GameObject holder = new GameObject("Preview split signs");
            holder.transform.SetParent(track.transform, false);
            holder.transform.position = Vector3.zero;
            System.Collections.Generic.List<Mesh> meshes = new System.Collections.Generic.List<Mesh>();
            ForkScenery.CreateGantry(holder.transform, theme, runnerZ + PreviewGantryAhead,
                "← BHOPAL", "NH46 · 350 km", "NAGPUR →", "NH44 · 590 km", meshes);
            ForkScenery.CreateDivider(holder.transform, theme, splitZ - PreviewDividerBeforeSplit, meshes);
        }

        // Removes the random obstacles and places one of each sudden obstacle in front of the runner,
        // each frozen at an interesting moment, so the screenshot shows them all clearly
        private static void PlaceSuddenPreviewObstacles(TrackManager track, float runnerZ)
        {
            // Clear the normal obstacles so they do not hide the sudden ones
            foreach (Obstacle obstacle in Object.FindObjectsByType<Obstacle>())
            {
                Object.DestroyImmediate(obstacle.gameObject);
            }

            WorldTheme theme = (WorldTheme)new SerializedObject(track).FindProperty("theme").objectReferenceValue;
            if (theme == null)
            {
                // Without the theme there are no materials to draw with; skip this screenshot's obstacles
                Debug.LogWarning("Bharat Darshan: no WorldTheme on the TrackManager, sudden preview skipped.");
                return;
            }

            SuddenTimings timings = new SuddenTimings();
            System.Random random = new System.Random(7);

            // Each entry: kind, lane, meters ahead of the runner, and the "seconds until arrival" to show
            PlaceSuddenPreview(ObstacleKind.PopUpBlocker, 1, runnerZ + 13f, 1.15f, theme, timings, random, track.transform); // rising
            PlaceSuddenPreview(ObstacleKind.SwingGate, 2, runnerZ + 17f, 1.35f, theme, timings, random, track.transform);    // swinging down
            PlaceSuddenPreview(ObstacleKind.OncomingVehicle, 1, runnerZ + 30f, 1.8f, theme, timings, random, track.transform);   // auto driving in, headlight flashing
        }

        // Builds one sudden obstacle and freezes it at the chosen moment
        private static void PlaceSuddenPreview(ObstacleKind kind, int lane, float z, float secondsUntilArrival,
            WorldTheme theme, SuddenTimings timings, System.Random random, Transform parent)
        {
            Vector3 position = new Vector3(StreetLayout.LaneToX(lane), 0f, z);
            Obstacle obstacle = SuddenObstacleFactory.Create(kind, theme, position, parent, lane, timings, random);
            obstacle.GetComponent<SuddenObstacle>().PreviewAt(secondsUntilArrival);
        }

        // Renders one camera image into a PNG file
        private static void Render(Camera camera, int width, int height, string fileName)
        {
            RenderTexture target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            target.antiAliasing = 4;
            RenderTexture previousTarget = camera.targetTexture;
            RenderTexture previousActive = RenderTexture.active;

            camera.aspect = width / (float)height;
            camera.targetTexture = target;
            camera.Render();
            Step("rendered " + fileName);

            RenderTexture.active = target;
            Texture2D image = new Texture2D(width, height, TextureFormat.RGB24, false, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            image.Apply();
            File.WriteAllBytes(Path.Combine(PreviewFolder, fileName), image.EncodeToPNG());

            camera.targetTexture = previousTarget;
            camera.ResetAspect();
            RenderTexture.active = previousActive;
            Object.DestroyImmediate(image);
            target.Release();
            Object.DestroyImmediate(target);
        }
    }
}
