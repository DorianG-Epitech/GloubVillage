using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering.Universal;

namespace Gloub.Village.Editor
{
    /// <summary>
    /// Generates the "Gloub Village" scene: plaza + campfire, a ring of public buildings
    /// (mairie, taverne, marché, grenier, école, infirmerie, atelier, poste de garde),
    /// fields, pond, cemetery, wells, bushes and 36 house plots (14 built). Gloubs spawn at runtime.
    /// </summary>
    public static class VillageBuilder
    {
        public const string ScenePath = "Assets/Scenes/GloubVillage.unity";
        public const string PrefabPath = "Assets/Gloub/Gloub.prefab";
        const string MatDir = "Assets/Gloub/Village/Materials";

        static Material _wood, _roof, _stone, _dirt, _textMat, _darkWood;
        static Font _font;

        [MenuItem("Gloub/Build Village Scene")]
        public static void Build()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null) { Debug.LogError("Missing Gloub prefab at " + PrefabPath); return; }
            if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/Gloub/Village", "Materials");
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _textMat = _font.material;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.82f, 0.88f, 0.95f);
            RenderSettings.ambientEquatorColor = new Color(0.58f, 0.60f, 0.52f);
            RenderSettings.ambientGroundColor = new Color(0.36f, 0.33f, 0.28f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 70f;
            RenderSettings.fogEndDistance = 170f;
            RenderSettings.fogColor = new Color(0.70f, 0.84f, 0.92f);
            RenderSettings.skybox = null;

            var grass = Lit("Grass", new Color(0.46f, 0.62f, 0.40f), 0.15f);
            _dirt = Lit("Dirt", new Color(0.62f, 0.52f, 0.38f), 0.2f);
            _stone = Lit("Stone", new Color(0.62f, 0.62f, 0.64f), 0.28f);
            var water = Lit("Water", new Color(0.28f, 0.52f, 0.78f), 0.9f);
            _wood = Lit("Wood", new Color(0.45f, 0.30f, 0.18f), 0.22f);
            _darkWood = Lit("DarkWood", new Color(0.30f, 0.20f, 0.13f), 0.2f);
            var leaf = Lit("Leaf", new Color(0.34f, 0.58f, 0.30f), 0.25f);
            var fruit = Lit("Fruit", new Color(0.86f, 0.32f, 0.30f), 0.4f);
            var fruitB = Lit("FruitB", new Color(0.92f, 0.55f, 0.22f), 0.4f);
            _roof = Lit("Roof", new Color(0.78f, 0.38f, 0.30f), 0.3f);
            var flame = Unlit("Flame", new Color(1f, 0.55f, 0.18f));
            var flame2 = Unlit("FlameCore", new Color(1f, 0.82f, 0.35f));
            var window = Unlit("WindowLit", new Color(1f, 0.86f, 0.45f));
            var flower = Lit("Flower", new Color(0.98f, 0.55f, 0.75f), 0.4f);
            var crop = Lit("Crop", new Color(0.80f, 0.72f, 0.28f), 0.2f);
            var soil = Lit("Soil", new Color(0.42f, 0.31f, 0.21f), 0.1f);
            var white = Lit("WhiteWall", new Color(0.95f, 0.95f, 0.93f), 0.25f);
            var red = Lit("Red", new Color(0.85f, 0.18f, 0.18f), 0.3f);
            var blue = Lit("Blue", new Color(0.25f, 0.42f, 0.78f), 0.3f);
            var trunk = Lit("Trunk", new Color(0.38f, 0.26f, 0.16f), 0.2f);
            var treeLeaf = Lit("TreeLeaf", new Color(0.26f, 0.48f, 0.26f), 0.2f);

            Color[] houseWalls =
            {
                new Color(0.93f, 0.88f, 0.78f), new Color(0.90f, 0.80f, 0.78f), new Color(0.82f, 0.88f, 0.80f),
                new Color(0.86f, 0.84f, 0.90f), new Color(0.93f, 0.86f, 0.72f), new Color(0.88f, 0.90f, 0.84f),
                new Color(0.90f, 0.82f, 0.72f), new Color(0.84f, 0.88f, 0.90f)
            };
            var wallMats = new Material[houseWalls.Length];
            for (int i = 0; i < houseWalls.Length; i++) wallMats[i] = Lit("HouseWall" + i, houseWalls[i], 0.22f);

            var walkable = new GameObject("Walkable");
            var ground = Prim(PrimitiveType.Plane, "Ground", walkable.transform, Vector3.zero, new Vector3(8.6f, 1f, 8.6f), grass);
            ground.isStatic = true;
            var surface = walkable.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.RenderMeshes;

            var props = new GameObject("VillageProps").transform;
            var fireLight = MakePlaza(props, flame, flame2);

            // Public buildings on an inner ring, doors facing the plaza.
            var pub = new (PlaceType t, string label, float ang, Vector3 size, Material wall)[]
            {
                (PlaceType.Mairie, "Mairie", 0f, new Vector3(4.2f, 2.6f, 3.2f), _stone),
                (PlaceType.Taverne, "Taverne", 45f, new Vector3(4.0f, 2.2f, 3.2f), wallMats[4]),
                (PlaceType.Marche, "Marché", 90f, new Vector3(3.6f, 1.6f, 2.4f), null),
                (PlaceType.Grenier, "Grenier", 135f, new Vector3(3.6f, 2.8f, 3.2f), Lit("Barn", new Color(0.62f, 0.25f, 0.20f), 0.2f)),
                (PlaceType.Ecole, "École", 180f, new Vector3(4.0f, 2.2f, 3.0f), Lit("School", new Color(0.95f, 0.88f, 0.55f), 0.25f)),
                (PlaceType.Infirmerie, "Infirmerie", 225f, new Vector3(3.4f, 2.0f, 2.8f), white),
                (PlaceType.Atelier, "Atelier", 270f, new Vector3(3.6f, 2.0f, 2.8f), _wood),
                (PlaceType.PosteDeGarde, "Poste de garde", 315f, new Vector3(2.4f, 3.6f, 2.4f), _stone),
            };
            foreach (var b in pub)
            {
                var dir = Dir(b.ang);
                MakeBuilding(props, b.t, b.label, dir * 12.5f, -dir, b.size, b.wall, red, blue, crop);
            }

            MakeWell(props, Dir(22.5f) * 7.2f, _stone, water, _wood);
            MakeWell(props, Dir(202.5f) * 7.2f, _stone, water, _wood);

            // Fields east, pond south, cemetery north-west, bushes in the west.
            for (int i = 0; i < 3; i++) MakeField(props, Dir(70f + i * 20f) * 36.5f, soil, crop, leaf, i);
            MakePond(props, Dir(180f) * 36f, water, _stone);
            MakeCemetery(props, Dir(330f) * 37f, _stone, out var tombTemplate);
            float[] bushAng = { 205f, 215f, 228f, 240f, 252f, 264f, 276f, 288f, 300f, 160f, 150f };
            for (int i = 0; i < bushAng.Length; i++)
                MakeBush(props, Dir(bushAng[i]) * (34.5f + (i % 3) * 1.6f), leaf, i % 2 == 0 ? fruit : fruitB);
            // Decorative trees outside the walkable village edge.
            var rnd = new System.Random(7);
            for (int i = 0; i < 46; i++)
            {
                float a = (float)rnd.NextDouble() * 360f, d = 40.5f + (float)rnd.NextDouble() * 2.5f;
                if (Mathf.Abs(Mathf.DeltaAngle(a, 330f)) < 14f || Mathf.Abs(Mathf.DeltaAngle(a, 180f)) < 10f || (a > 58f && a < 122f)) continue;
                MakeTree(props, Dir(a) * d, trunk, treeLeaf, 0.8f + (float)rnd.NextDouble() * 0.6f);
            }

            // House plots: 16 at r=20, 20 at r=27.5. The first 14 are built.
            var homesRoot = new GameObject("Homes").transform;
            homesRoot.SetParent(props, false);
            int idx = 0;
            for (int ring = 0; ring < 2; ring++)
            {
                int n = ring == 0 ? 16 : 20;
                float rad = ring == 0 ? 20f : 27.5f;
                for (int i = 0; i < n; i++)
                {
                    float ang = i * 360f / n + (ring == 0 ? 11.25f : 0f);
                    var dir = Dir(ang);
                    MakeHouse(homesRoot, dir * rad, -dir, wallMats[idx % wallMats.Length], window, idx, idx < 14);
                    idx++;
                }
            }

            // Paths from the plaza to each public building and to the outer areas.
            var paths = new GameObject("Paths").transform;
            paths.SetParent(props, false);
            for (int i = 0; i < 8; i++) MakePath(paths, Dir(i * 45f) * 4.6f, Dir(i * 45f) * 10.2f, 1.4f);
            foreach (var a in new[] { 90f, 180f, 330f, 250f })
                MakePath(paths, Dir(a) * 15f, Dir(a) * 32f, 1.1f);

            var controllerGo = new GameObject("VillageController");
            var controller = controllerGo.AddComponent<VillageController>();
            controller.Seed = 20261122;
            controller.GloubPrefab = prefab;
            controller.TombTemplate = tombTemplate;
            controller.UnlitTemplate = flame2;
            controller.FlowerMaterial = flower;
            controller.FireLight = fireLight;
            controller.Ground = ground.GetComponent<Renderer>();
            controller.Sun = MakeLights();
            new GameObject("Villagers").transform.SetParent(controllerGo.transform, false);

            MakeCamera();
            var hud = new GameObject("HUD");
            hud.AddComponent<VillageHUD>();
            hud.AddComponent<SimDriver>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("Saved village scene " + ScenePath);
        }

        [MenuItem("Gloub/Build Village and Play")]
        public static void BuildAndPlay()
        {
            Build();
            EditorSceneManager.OpenScene(ScenePath);
            EditorApplication.isPlaying = true;
        }

        static Vector3 Dir(float deg) => Quaternion.Euler(0f, deg, 0f) * Vector3.forward;

        static Light MakeLights()
        {
            var key = new GameObject("Sun");
            var k = key.AddComponent<Light>();
            k.type = LightType.Directional;
            k.color = new Color(1f, 0.96f, 0.88f);
            k.intensity = 1.12f;
            k.shadows = LightShadows.Soft;
            key.transform.rotation = Quaternion.LookRotation(new Vector3(0.38f, -0.86f, 0.30f));
            var fill = new GameObject("FillLight");
            var f = fill.AddComponent<Light>();
            f.type = LightType.Directional;
            f.color = new Color(0.72f, 0.82f, 0.95f);
            f.intensity = 0.25f;
            f.shadows = LightShadows.None;
            fill.transform.rotation = Quaternion.LookRotation(new Vector3(-0.55f, -0.30f, -0.55f));
            return k;
        }

        static void MakeCamera()
        {
            var go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            var cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.70f, 0.84f, 0.92f);
            cam.fieldOfView = 45f;
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 260f;
            cam.allowHDR = true;
            var data = cam.GetUniversalAdditionalCameraData();
            if (data != null) data.renderPostProcessing = false;
            go.AddComponent<AudioListener>();
            var rig = go.AddComponent<CameraRig>();
            rig.Distance = 52f; rig.Pitch = 50f; rig.Yaw = 30f;
            go.transform.position = new Vector3(20f, 40f, -30f);
            go.transform.LookAt(Vector3.zero);
        }

        static TextMesh Label(Transform parent, string name, string text, Vector3 localPos, float size, Color color, bool faceOut = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            // Text faces away from the parent's forward so it reads from the plaza side (parent forward points to the plaza).
            go.transform.localRotation = faceOut ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.font = _font;
            tm.fontSize = 64;
            tm.characterSize = size;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            go.GetComponent<MeshRenderer>().sharedMaterial = _textMat;
            return tm;
        }

        static Light MakePlaza(Transform parent, Material flame, Material flame2)
        {
            var root = new GameObject("Plaza");
            root.transform.SetParent(parent, false);
            Prim(PrimitiveType.Cylinder, "PlazaDisk", root.transform, new Vector3(0f, 0.012f, 0f), new Vector3(10f, 0.012f, 10f), _dirt);
            var fire = new GameObject("Campfire");
            fire.transform.SetParent(root.transform, false);
            for (int i = 0; i < 3; i++)
                Prim(PrimitiveType.Cylinder, "Log" + i, fire.transform, new Vector3(0f, 0.1f, 0f), new Vector3(0.22f, 0.55f, 0.22f), _wood)
                    .transform.localRotation = Quaternion.Euler(0f, i * 60f, 90f);
            for (int i = 0; i < 8; i++)
                Prim(PrimitiveType.Sphere, "Stone" + i, fire.transform, Dir(i * 45f) * 0.75f + Vector3.up * 0.06f, new Vector3(0.3f, 0.18f, 0.3f), _stone);
            Prim(PrimitiveType.Sphere, "Flame", fire.transform, new Vector3(0f, 0.42f, 0f), new Vector3(0.38f, 0.55f, 0.38f), flame);
            Prim(PrimitiveType.Sphere, "FlameCore", fire.transform, new Vector3(0f, 0.55f, 0f), new Vector3(0.2f, 0.28f, 0.2f), flame2);
            var lightGo = new GameObject("FireLight");
            lightGo.transform.SetParent(fire.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.8f, 0f);
            var pl = lightGo.AddComponent<Light>();
            pl.type = LightType.Point;
            pl.color = new Color(1f, 0.62f, 0.28f);
            pl.intensity = 1.4f;
            pl.range = 11f;
            pl.shadows = LightShadows.None;
            var obs = fire.AddComponent<NavMeshObstacle>();
            obs.carving = true; obs.shape = NavMeshObstacleShape.Capsule; obs.radius = 0.85f; obs.height = 0.8f;
            // Log benches.
            for (int i = 0; i < 4; i++)
            {
                var b = Prim(PrimitiveType.Cylinder, "Bench" + i, root.transform, Dir(i * 90f + 45f) * 3.6f + Vector3.up * 0.18f, new Vector3(0.36f, 0.75f, 0.36f), _wood);
                b.transform.localRotation = Quaternion.LookRotation(Dir(i * 90f + 135f)) * Quaternion.Euler(0f, 0f, 90f);
                Object.DestroyImmediate(b.GetComponent<Collider>());
            }
            var spot = root.AddComponent<SocialSpot>();
            var approach = new GameObject("Approach").transform;
            approach.SetParent(root.transform, false);
            approach.localPosition = new Vector3(2.2f, 0f, 0.4f);
            spot.Approach = approach;
            var wp = root.AddComponent<Workplace>();
            wp.Type = PlaceType.Place; wp.Label = "Place du village"; wp.Radius = 3.6f;
            var c = new GameObject("PlaceCenter").transform;
            c.SetParent(root.transform, false);
            c.localPosition = new Vector3(0f, 0f, 0f);
            wp.Approach = c;
            return pl;
        }

        static void MakeBuilding(Transform parent, PlaceType type, string label, Vector3 pos, Vector3 face, Vector3 size, Material wall, Material red, Material blue, Material crop)
        {
            var root = new GameObject("Bat_" + type);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.LookRotation(face);
            float w = size.x, h = size.y, d = size.z;
            float front = d * 0.5f;
            if (type == PlaceType.Marche)
            {
                // Open market: stalls with striped awnings, crates.
                for (int s = -1; s <= 1; s += 2)
                {
                    var stall = new GameObject("Stall" + s).transform;
                    stall.SetParent(root.transform, false);
                    stall.localPosition = new Vector3(s * 1.1f, 0f, 0f);
                    Prim(PrimitiveType.Cube, "Counter", stall, new Vector3(0f, 0.45f, 0.2f), new Vector3(1.6f, 0.9f, 0.8f), _wood);
                    for (int p = -1; p <= 1; p += 2)
                        Prim(PrimitiveType.Cube, "Pole", stall, new Vector3(p * 0.75f, 0.95f, -0.3f), new Vector3(0.08f, 1.9f, 0.08f), _darkWood);
                    Prim(PrimitiveType.Cube, "Awning", stall, new Vector3(0f, 1.85f, 0.1f), new Vector3(1.8f, 0.08f, 1.3f), s < 0 ? red : blue)
                        .transform.localRotation = Quaternion.Euler(-12f, 0f, 0f);
                    Prim(PrimitiveType.Sphere, "Goods", stall, new Vector3(-0.3f, 0.98f, 0.25f), new Vector3(0.35f, 0.2f, 0.35f), crop);
                }
            }
            else
            {
                Prim(PrimitiveType.Cube, "Walls", root.transform, new Vector3(0f, h * 0.5f, 0f), size, wall);
                if (type == PlaceType.PosteDeGarde)
                {
                    Prim(PrimitiveType.Cube, "Top", root.transform, new Vector3(0f, h + 0.15f, 0f), new Vector3(w + 0.4f, 0.3f, d + 0.4f), _stone);
                    for (int i = 0; i < 4; i++)
                        Prim(PrimitiveType.Cube, "Merlon" + i, root.transform, new Vector3((i % 2 == 0 ? -1 : 1) * (w * 0.5f), h + 0.5f, (i < 2 ? -1 : 1) * (d * 0.5f)), Vector3.one * 0.4f, _stone);
                }
                else
                {
                    float roofW = Mathf.Sqrt(d * d * 0.25f + 1f) + 0.15f;
                    Prim(PrimitiveType.Cube, "RoofA", root.transform, new Vector3(0f, h + 0.45f, -d * 0.24f), new Vector3(w + 0.3f, 0.14f, roofW), _roof)
                        .transform.localRotation = Quaternion.Euler(32f, 0f, 0f);
                    Prim(PrimitiveType.Cube, "RoofB", root.transform, new Vector3(0f, h + 0.45f, d * 0.24f), new Vector3(w + 0.3f, 0.14f, roofW), _roof)
                        .transform.localRotation = Quaternion.Euler(-32f, 0f, 0f);
                }
                Prim(PrimitiveType.Cube, "Door", root.transform, new Vector3(0f, 0.6f, front + 0.02f), new Vector3(0.7f, 1.2f, 0.08f), _darkWood);
                if (type == PlaceType.Infirmerie)
                {
                    Prim(PrimitiveType.Cube, "CrossV", root.transform, new Vector3(0f, h - 0.45f, front + 0.03f), new Vector3(0.18f, 0.6f, 0.04f), red);
                    Prim(PrimitiveType.Cube, "CrossH", root.transform, new Vector3(0f, h - 0.45f, front + 0.03f), new Vector3(0.6f, 0.18f, 0.04f), red);
                }
                if (type == PlaceType.Mairie)
                {
                    Prim(PrimitiveType.Cylinder, "FlagPole", root.transform, new Vector3(w * 0.5f + 0.4f, 2.2f, front), new Vector3(0.08f, 2.2f, 0.08f), _darkWood);
                    Prim(PrimitiveType.Cube, "Flag", root.transform, new Vector3(w * 0.5f + 0.85f, 3.9f, front), new Vector3(0.9f, 0.55f, 0.04f), blue);
                }
                if (type == PlaceType.Grenier)
                    for (int i = 0; i < 3; i++)
                        Prim(PrimitiveType.Cylinder, "Hay" + i, root.transform, new Vector3(w * 0.5f + 0.6f, 0.4f, -0.9f + i * 0.9f), new Vector3(0.8f, 0.4f, 0.8f), crop);
                if (type == PlaceType.Atelier)
                    for (int i = 0; i < 4; i++)
                        Prim(PrimitiveType.Cylinder, "Logpile" + i, root.transform, new Vector3(-w * 0.5f - 0.5f, 0.2f + (i / 2) * 0.35f, -0.4f + (i % 2) * 0.4f), new Vector3(0.35f, 0.7f, 0.35f), _wood)
                            .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                if (type == PlaceType.Taverne)
                    for (int i = -1; i <= 1; i += 2)
                    {
                        Prim(PrimitiveType.Cylinder, "Table" + i, root.transform, new Vector3(i * 1.4f, 0.4f, front + 1.6f), new Vector3(0.8f, 0.4f, 0.8f), _wood);
                    }
            }
            var signBoard = Prim(PrimitiveType.Cube, "SignBoard", root.transform, new Vector3(0f, (type == PlaceType.Marche ? 2.4f : h + 0.05f) - 0.2f, front + 0.12f), new Vector3(Mathf.Min(w, 2.6f), 0.5f, 0.06f), _darkWood);
            Object.DestroyImmediate(signBoard.GetComponent<Collider>());
            var sign = Label(root.transform, "Sign", label, new Vector3(0f, (type == PlaceType.Marche ? 2.4f : h + 0.05f) - 0.2f, front + 0.16f), 0.045f, new Color(1f, 0.95f, 0.8f), false);
            sign.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            var obs = root.AddComponent<NavMeshObstacle>();
            obs.carving = true;
            obs.shape = NavMeshObstacleShape.Box;
            obs.center = new Vector3(0f, 1f, type == PlaceType.Marche ? 0.15f : 0f);
            obs.size = type == PlaceType.Marche ? new Vector3(3.8f, 2f, 1.2f) : new Vector3(w + 0.3f, 2f, d + 0.3f);

            var wp = root.AddComponent<Workplace>();
            wp.Type = type;
            wp.Label = label;
            wp.Radius = type == PlaceType.Taverne ? 2.2f : 1.8f;
            var approach = new GameObject("Approach").transform;
            approach.SetParent(root.transform, false);
            approach.localPosition = new Vector3(0f, 0f, front + (type == PlaceType.Taverne ? 1.9f : 1.4f));
            wp.Approach = approach;
        }

        static void MakeField(Transform parent, Vector3 pos, Material soil, Material crop, Material leaf, int i)
        {
            var root = new GameObject("Champ" + i);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.LookRotation(-pos.normalized);
            var plot = Prim(PrimitiveType.Cube, "Soil", root.transform, new Vector3(0f, 0.02f, 0f), new Vector3(6.5f, 0.04f, 5f), soil);
            Object.DestroyImmediate(plot.GetComponent<Collider>());
            for (int r = 0; r < 4; r++)
                for (int c = 0; c < 6; c++)
                {
                    var p = Prim(PrimitiveType.Sphere, "Plant", root.transform, new Vector3(-2.6f + c * 1.05f, 0.25f, -1.7f + r * 1.15f), new Vector3(0.35f, 0.5f, 0.35f), (r + c + i) % 3 == 0 ? leaf : crop);
                    Object.DestroyImmediate(p.GetComponent<Collider>());
                }
            var wp = root.AddComponent<Workplace>();
            wp.Type = PlaceType.Champ; wp.Label = "Champs"; wp.Radius = 2.6f;
            var a = new GameObject("Approach").transform;
            a.SetParent(root.transform, false);
            a.localPosition = Vector3.zero;
            wp.Approach = a;
        }

        static void MakePond(Transform parent, Vector3 pos, Material water, Material stone)
        {
            var root = new GameObject("Etang");
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.LookRotation(-pos.normalized);
            var w = Prim(PrimitiveType.Cylinder, "Water", root.transform, new Vector3(0f, 0.03f, 0f), new Vector3(8f, 0.03f, 6f), water);
            Object.DestroyImmediate(w.GetComponent<Collider>());
            for (int i = 0; i < 12; i++)
            {
                var d = Dir(i * 30f);
                var s = Prim(PrimitiveType.Sphere, "Rock", root.transform, new Vector3(d.x * 4.1f, 0.08f, d.z * 3.1f), new Vector3(0.5f, 0.25f, 0.45f), stone);
                Object.DestroyImmediate(s.GetComponent<Collider>());
            }
            var pier = Prim(PrimitiveType.Cube, "Ponton", root.transform, new Vector3(0f, 0.1f, 2.6f), new Vector3(1f, 0.08f, 2.2f), _wood);
            Object.DestroyImmediate(pier.GetComponent<Collider>());
            var obs = root.AddComponent<NavMeshObstacle>();
            obs.carving = true; obs.shape = NavMeshObstacleShape.Box;
            obs.center = new Vector3(0f, 0.5f, -0.4f); obs.size = new Vector3(6.4f, 1f, 4.2f);
            var wp = root.AddComponent<Workplace>();
            wp.Type = PlaceType.Etang; wp.Label = "Étang"; wp.Radius = 2.5f;
            var a = new GameObject("Approach").transform;
            a.SetParent(root.transform, false);
            a.localPosition = new Vector3(0f, 0f, 3.2f);
            wp.Approach = a;
        }

        static void MakeCemetery(Transform parent, Vector3 pos, Material stone, out GameObject tombTemplate)
        {
            var root = new GameObject("Cimetiere");
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.LookRotation(-pos.normalized);
            var g = Prim(PrimitiveType.Cube, "Ground", root.transform, new Vector3(0f, 0.015f, 0f), new Vector3(10f, 0.03f, 10.5f), Lit("CemGrass", new Color(0.38f, 0.50f, 0.36f), 0.1f));
            Object.DestroyImmediate(g.GetComponent<Collider>());
            // Low fence (no collider: purely visual).
            for (int i = 0; i < 4; i++)
            {
                bool x = i % 2 == 0;
                float off = (i < 2 ? -1f : 1f) * (x ? 5.25f : 5f);
                var f = Prim(PrimitiveType.Cube, "Fence" + i, root.transform, x ? new Vector3(0f, 0.3f, off) : new Vector3(off, 0.3f, 0f),
                    x ? new Vector3(10f, 0.08f, 0.08f) : new Vector3(0.08f, 0.08f, 10.5f), _wood);
                Object.DestroyImmediate(f.GetComponent<Collider>());
            }
            var cross = Prim(PrimitiveType.Cube, "Cross", root.transform, new Vector3(0f, 1.2f, -4.6f), new Vector3(0.18f, 2.4f, 0.18f), stone);
            Object.DestroyImmediate(cross.GetComponent<Collider>());
            var cross2 = Prim(PrimitiveType.Cube, "CrossH", root.transform, new Vector3(0f, 1.8f, -4.6f), new Vector3(1f, 0.18f, 0.18f), stone);
            Object.DestroyImmediate(cross2.GetComponent<Collider>());
            Label(root.transform, "Sign", "Cimetière", new Vector3(0f, 0.9f, 5.4f), 0.05f, new Color(0.95f, 0.95f, 0.9f), false)
                .transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            tombTemplate = new GameObject("TombTemplate");
            tombTemplate.transform.SetParent(root.transform, false);
            var slab = Prim(PrimitiveType.Cube, "Stone", tombTemplate.transform, new Vector3(0f, 0.38f, 0f), new Vector3(0.6f, 0.76f, 0.14f), stone);
            Object.DestroyImmediate(slab.GetComponent<Collider>());
            var top = Prim(PrimitiveType.Cylinder, "Top", tombTemplate.transform, new Vector3(0f, 0.76f, 0f), new Vector3(0.6f, 0.07f, 0.6f), stone);
            top.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Object.DestroyImmediate(top.GetComponent<Collider>());
            var mound = Prim(PrimitiveType.Cube, "Mound", tombTemplate.transform, new Vector3(0f, 0.05f, -0.6f), new Vector3(0.6f, 0.1f, 1f), _dirt);
            Object.DestroyImmediate(mound.GetComponent<Collider>());
            Label(tombTemplate.transform, "Name", "", new Vector3(0f, 0.45f, 0.08f), 0.02f, new Color(0.15f, 0.15f, 0.15f), false)
                .transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            tombTemplate.SetActive(false);

            var wp = root.AddComponent<Workplace>();
            wp.Type = PlaceType.Cimetiere; wp.Label = "Cimetière"; wp.Radius = 3.5f;
            var a = new GameObject("Approach").transform;
            a.SetParent(root.transform, false);
            a.localPosition = new Vector3(0f, 0f, 0.5f);
            wp.Approach = a;
        }

        static void MakeTree(Transform parent, Vector3 pos, Material trunk, Material leaf, float s)
        {
            var root = new GameObject("Tree");
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.localScale = Vector3.one * s;
            var t = Prim(PrimitiveType.Cylinder, "Trunk", root.transform, new Vector3(0f, 1f, 0f), new Vector3(0.35f, 1f, 0.35f), trunk);
            Object.DestroyImmediate(t.GetComponent<Collider>());
            var l = Prim(PrimitiveType.Sphere, "Crown", root.transform, new Vector3(0f, 2.6f, 0f), new Vector3(2.2f, 2.4f, 2.2f), leaf);
            Object.DestroyImmediate(l.GetComponent<Collider>());
            var l2 = Prim(PrimitiveType.Sphere, "Crown2", root.transform, new Vector3(0.4f, 3.4f, 0.2f), new Vector3(1.4f, 1.5f, 1.4f), leaf);
            Object.DestroyImmediate(l2.GetComponent<Collider>());
        }

        static HomeBed MakeHouse(Transform parent, Vector3 pos, Vector3 faceDir, Material wall, Material windowMat, int index, bool built)
        {
            var root = new GameObject("Maison_" + index);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.LookRotation(faceDir.normalized);

            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            Prim(PrimitiveType.Cube, "Walls", visual, new Vector3(0f, 0.9f, 0f), new Vector3(2.6f, 1.8f, 2.4f), wall);
            Prim(PrimitiveType.Cube, "RoofL", visual, new Vector3(0f, 2.05f, -0.6f), new Vector3(2.95f, 0.14f, 1.62f), _roof).transform.localRotation = Quaternion.Euler(34f, 0f, 0f);
            Prim(PrimitiveType.Cube, "RoofR", visual, new Vector3(0f, 2.05f, 0.6f), new Vector3(2.95f, 0.14f, 1.62f), _roof).transform.localRotation = Quaternion.Euler(-34f, 0f, 0f);
            Prim(PrimitiveType.Cube, "Chimney", visual, new Vector3(0.8f, 2.5f, -0.4f), new Vector3(0.3f, 0.7f, 0.3f), _stone);
            Prim(PrimitiveType.Cube, "Door", visual, new Vector3(0f, 0.55f, 1.21f), new Vector3(0.5f, 1.1f, 0.06f), _darkWood);
            Prim(PrimitiveType.Cube, "WindowFrame", visual, new Vector3(0.82f, 1.1f, 1.215f), new Vector3(0.55f, 0.48f, 0.05f), _darkWood);
            foreach (var c in visual.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            var win = Prim(PrimitiveType.Quad, "WindowLit", root.transform, new Vector3(0.82f, 1.1f, 1.25f), new Vector3(0.42f, 0.36f, 1f), windowMat);
            win.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            Object.DestroyImmediate(win.GetComponent<Collider>());
            win.SetActive(false);

            var plot = new GameObject("Plot");
            plot.transform.SetParent(root.transform, false);
            for (int i = 0; i < 4; i++)
            {
                var stake = Prim(PrimitiveType.Cube, "Stake" + i, plot.transform, new Vector3((i % 2 == 0 ? -1.3f : 1.3f), 0.3f, (i < 2 ? -1.2f : 1.2f)), new Vector3(0.1f, 0.6f, 0.1f), _wood);
                Object.DestroyImmediate(stake.GetComponent<Collider>());
            }
            var patch = Prim(PrimitiveType.Cube, "Patch", plot.transform, new Vector3(0f, 0.01f, 0f), new Vector3(2.6f, 0.02f, 2.4f), _dirt);
            Object.DestroyImmediate(patch.GetComponent<Collider>());

            var sign = Label(root.transform, "Sign", "", new Vector3(0f, 2.9f, 1.0f), 0.04f, new Color(1f, 0.97f, 0.85f));
            var sleep = Label(root.transform, "Sleep", "", new Vector3(0f, 3.5f, 0f), 0.05f, new Color(0.85f, 0.9f, 1f));

            var obs = root.AddComponent<NavMeshObstacle>();
            obs.carving = true; obs.shape = NavMeshObstacleShape.Box;
            obs.center = new Vector3(0f, 0.9f, 0f); obs.size = new Vector3(2.8f, 1.8f, 2.6f);

            var home = root.AddComponent<HomeBed>();
            home.Index = index;
            home.Capacity = 5;
            home.Built = built;
            home.Progress = built ? 1f : 0f;
            home.Visual = visual;
            home.PlotMarker = plot;
            home.Sign = sign;
            home.SleepText = sleep;
            home.Window = win.GetComponent<Renderer>();
            var approach = new GameObject("Approach").transform;
            approach.SetParent(root.transform, false);
            approach.localPosition = new Vector3(0f, 0f, 1.95f);
            home.Approach = approach;
            return home;
        }

        static void MakePath(Transform parent, Vector3 a, Vector3 b, float width)
        {
            var mid = (a + b) * 0.5f;
            mid.y = 0.01f;
            var dir = b - a; dir.y = 0f;
            var go = Prim(PrimitiveType.Cube, "Path", parent, mid, new Vector3(width, 0.02f, dir.magnitude), _dirt);
            if (dir.sqrMagnitude > 0.001f) go.transform.rotation = Quaternion.LookRotation(dir.normalized);
            Object.DestroyImmediate(go.GetComponent<Collider>());
        }

        static void MakeWell(Transform parent, Vector3 pos, Material stone, Material water, Material wood)
        {
            var root = new GameObject("Well");
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            Prim(PrimitiveType.Cylinder, "Stone", root.transform, new Vector3(0f, 0.32f, 0f), new Vector3(1.7f, 0.32f, 1.7f), stone);
            Prim(PrimitiveType.Cylinder, "Water", root.transform, new Vector3(0f, 0.40f, 0f), new Vector3(1.15f, 0.05f, 1.15f), water);
            Prim(PrimitiveType.Cylinder, "Rim", root.transform, new Vector3(0f, 0.66f, 0f), new Vector3(1.78f, 0.05f, 1.78f), stone);
            var postL = Prim(PrimitiveType.Cylinder, "PostL", root.transform, new Vector3(-0.55f, 1.05f, 0f), new Vector3(0.12f, 0.42f, 0.12f), wood);
            var postR = Prim(PrimitiveType.Cylinder, "PostR", root.transform, new Vector3(0.55f, 1.05f, 0f), new Vector3(0.12f, 0.42f, 0.12f), wood);
            Prim(PrimitiveType.Cube, "Roof", root.transform, new Vector3(0f, 1.48f, 0f), new Vector3(1.5f, 0.08f, 0.7f), wood);

            var obs = root.AddComponent<NavMeshObstacle>();
            obs.carving = true;
            obs.shape = NavMeshObstacleShape.Capsule;
            obs.center = new Vector3(0f, 0.4f, 0f);
            obs.radius = 1.05f;
            obs.height = 1.1f;

            var src = root.AddComponent<WaterSource>();
            var approach = new GameObject("Approach").transform;
            approach.SetParent(root.transform, false);
            approach.localPosition = new Vector3(1.45f, 0f, 0.2f);
            src.Approach = approach;
        }

        static void MakeBush(Transform parent, Vector3 pos, Material leaf, Material fruitMat)
        {
            var root = new GameObject("FruitBush");
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            Prim(PrimitiveType.Sphere, "FoliageA", root.transform, new Vector3(0f, 0.45f, 0f), new Vector3(0.95f, 0.85f, 0.95f), leaf);
            Prim(PrimitiveType.Sphere, "FoliageB", root.transform, new Vector3(0.28f, 0.38f, 0.18f), new Vector3(0.62f, 0.55f, 0.60f), leaf);
            Prim(PrimitiveType.Sphere, "FoliageC", root.transform, new Vector3(-0.22f, 0.32f, -0.16f), new Vector3(0.50f, 0.48f, 0.52f), leaf);

            var f1 = Prim(PrimitiveType.Sphere, "Fruit0", root.transform, new Vector3(0.42f, 0.58f, 0.16f), Vector3.one * 0.28f, fruitMat);
            var f2 = Prim(PrimitiveType.Sphere, "Fruit1", root.transform, new Vector3(-0.30f, 0.62f, 0.28f), Vector3.one * 0.26f, fruitMat);

            var obs = root.AddComponent<NavMeshObstacle>();
            obs.carving = true;
            obs.shape = NavMeshObstacleShape.Capsule;
            obs.center = new Vector3(0f, 0.4f, 0f);
            obs.radius = 0.55f;
            obs.height = 0.9f;

            var bush = root.AddComponent<FruitBush>();
            var approach = new GameObject("Approach").transform;
            approach.SetParent(root.transform, false);
            approach.localPosition = new Vector3(0.95f, 0f, 0.15f);
            bush.Approach = approach;
            bush.Configure(3, 30f, new[] { f1.transform, f2.transform });
        }

        static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = mat;
            return go;
        }

        static Material Lit(string name, Color color, float smoothness)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var m = new Material(shader);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            return Save(m, name);
        }

        static Material Unlit(string name, Color color)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            var m = new Material(shader);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            return Save(m, name);
        }

        static Material Save(Material m, string name)
        {
            string p = MatDir + "/" + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (existing != null) { existing.shader = m.shader; existing.CopyPropertiesFromMaterial(m); EditorUtility.SetDirty(existing); return existing; }
            AssetDatabase.CreateAsset(m, p);
            return m;
        }
    }
}
