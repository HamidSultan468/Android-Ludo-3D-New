using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// Makes the SHAYAN URP materials and prefabs from the FBX files, then checks and photographs them.
/// Menu: Tools > SHAYAN > Build Prefabs
public static class ShayanBoardBuilder
{
    const string Root = "Assets/Models/SHAYAN";
    static readonly string[] Zones = { "Pink", "Yellow", "Blue", "Green" };
    static readonly string[] Anchors = { "Start_Pink", "Start_Yellow", "Start_Blue", "Start_Green", "Center_Home", "Dice_Spawn" };

    [MenuItem("Tools/SHAYAN/Build Prefabs")]
    public static void Build()
    {
        AssetDatabase.Refresh();
        foreach (var path in Directory.GetFiles(Root + "/Textures", "*.png"))
            ImportTexture(path.Replace('\\', '/'));
        foreach (var path in Directory.GetFiles(Root, "*.fbx"))
            ImportModel(path.Replace('\\', '/'));
        Directory.CreateDirectory(Root + "/Materials");
        Directory.CreateDirectory(Root + "/Prefabs");

        var atlas = Lit("SHAYAN_Atlas", "SHAYAN_Board", true);
        var glass = Glass();
        var board = Prefab("SHAYAN_Board", "SHAYAN_Board_Prefab", m => m.name.Contains("Glass") ? glass : atlas);
        var tokens = Zones.Select(z =>
        {
            var mat = Lit("SHAYAN_Token_" + z, "SHAYAN_Token_" + z, false);
            return Prefab("SHAYAN_Token_" + z, "SHAYAN_Token_" + z, _ => mat);
        }).ToArray();
        AssetDatabase.SaveAssets();
        Report(board, tokens);
    }

    static void ImportTexture(string path)
    {
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.maxTextureSize = path.Contains("Token") ? 512 : 2048;
        ti.sRGBTexture = !path.Contains("MetalSmooth");
        ti.alphaSource = path.Contains("MetalSmooth") ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
        ti.wrapMode = path.Contains("Token") ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        ti.anisoLevel = 4;
        var android = ti.GetPlatformTextureSettings("Android");
        android.overridden = true;
        android.maxTextureSize = ti.maxTextureSize;
        android.format = TextureImporterFormat.ASTC_6x6;
        ti.SetPlatformTextureSettings(android);
        ti.SaveAndReimport();
    }

    static void ImportModel(string path)
    {
        var mi = (ModelImporter)AssetImporter.GetAtPath(path);
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        mi.importAnimation = false;
        mi.importCameras = false;
        mi.importLights = false;
        mi.animationType = ModelImporterAnimationType.None;
        mi.isReadable = false;
        mi.meshCompression = ModelImporterMeshCompression.Low;
        mi.SaveAndReimport();
    }

    static Texture2D Tex(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/Textures/{name}.png");

    static Material Asset(string name)
    {
        var path = $"{Root}/Materials/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        return mat;
    }

    static Material Lit(string name, string textures, bool metalMap)
    {
        var mat = Asset(name);
        mat.SetTexture("_BaseMap", Tex(textures + "_Base"));
        mat.SetColor("_BaseColor", Color.white);
        mat.SetTexture("_EmissionMap", Tex(textures + "_Emission"));
        mat.SetColor("_EmissionColor", Color.white * 1.35f);
        mat.EnableKeyword("_EMISSION");
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        if (metalMap)
        {
            mat.SetTexture("_MetallicGlossMap", Tex(textures + "_MetalSmooth"));
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetFloat("_Smoothness", 1f);
        }
        else
        {
            mat.SetFloat("_Metallic", 0.1f);
            mat.SetFloat("_Smoothness", 0.85f);
        }
        mat.enableInstancing = true;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    /// Plain alpha blending: a tinted pane with highlights, no refraction and no mirror reflection.
    static Material Glass()
    {
        var mat = Asset("SHAYAN_DisplayGlass");
        mat.SetColor("_BaseColor", new Color(1f, 0.78f, 0.25f, 0.14f));
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Smoothness", 0.95f);
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static GameObject Prefab(string model, string prefab, System.Func<Material, Material> swap)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/{model}.fbx");
        var root = new GameObject(prefab);
        var child = Object.Instantiate(source);
        child.name = "Model";
        child.transform.SetParent(root.transform, false);
        foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
        {
            r.sharedMaterials = r.sharedMaterials.Select(swap).ToArray();
            r.shadowCastingMode = ShadowCastingMode.Off;
        }
        // anchors sit directly under the prefab root so game code can find them by name
        foreach (var name in Anchors)
        {
            var found = root.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == name);
            if (found != null) found.SetParent(root.transform, true);
        }
        var saved = PrefabUtility.SaveAsPrefabAsset(root, $"{Root}/Prefabs/{prefab}.prefab");
        Object.DestroyImmediate(root);
        return saved;
    }

    static int Tris(GameObject go) =>
        go.GetComponentsInChildren<MeshFilter>().Sum(f => Enumerable.Range(0, f.sharedMesh.subMeshCount)
            .Sum(i => (int)f.sharedMesh.GetIndexCount(i)) / 3);

    static void Report(GameObject board, GameObject[] tokens)
    {
        var review = Path.GetFullPath(Path.Combine(Application.dataPath, "../../SHAYAN_Unity/review"));
        Directory.CreateDirectory(review);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(board);
        var bounds = inst.GetComponentsInChildren<Renderer>().Select(r => r.bounds)
            .Aggregate((a, b) => { a.Encapsulate(b); return a; });

        var log = new StringBuilder();
        log.AppendLine($"Unity {Application.unityVersion}; pipeline {GraphicsSettings.currentRenderPipeline?.name}");
        log.AppendLine($"board tris {Tris(board)}; token tris {string.Join(",", tokens.Select(Tris))}");
        log.AppendLine($"size {bounds.size.x:F3} x {bounds.size.z:F3} x {bounds.size.y:F3}; centre {bounds.center.ToString("F3")}");
        log.AppendLine($"renderers {inst.GetComponentsInChildren<Renderer>().Length}");
        foreach (var name in Anchors)
        {
            var t = inst.transform.Find(name);
            log.AppendLine(t == null ? $"MISSING {name}" : $"{name} {t.position.ToString("F3")}");
        }

        // tokens placed at the start anchors, only for the pictures
        for (int i = 0; i < Zones.Length; i++)
        {
            var token = (GameObject)PrefabUtility.InstantiatePrefab(tokens[i]);
            token.transform.position = inst.transform.Find("Start_" + Zones[i]).position;
        }
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.1f;
        sun.transform.rotation = Quaternion.Euler(52f, -30f, 0f);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.32f, 0.36f, 0.48f);

        var cam = new GameObject("Cam").AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.02f, 0.03f, 0.07f);
        cam.fieldOfView = 32f;
        // photograph with the Android (mobile) pipeline asset; compile shaders up front, discard one warm-up frame
        var previous = QualitySettings.renderPipeline;
        var mobile = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
        if (mobile != null) QualitySettings.renderPipeline = mobile;
        ShaderUtil.allowAsyncCompilation = false;
        log.AppendLine($"screenshots rendered with {GraphicsSettings.currentRenderPipeline?.name}");
        Shoot(cam, new Vector3(0f, 13.5f, -12.2f), Vector3.zero, review + "/unity_game_view.png", 1200, 1200);
        Shoot(cam, new Vector3(0f, 13.5f, -12.2f), new Vector3(0f, 0f, -0.3f), review + "/unity_game_view.png", 1200, 1200);
        Shoot(cam, new Vector3(0f, 18.5f, -0.01f), Vector3.zero, review + "/unity_top_view.png", 1200, 1200);
        Shoot(cam, new Vector3(0f, 26f, -23.5f), new Vector3(0f, 0f, -0.3f), review + "/unity_phone_portrait.png", 1080, 2160);
        QualitySettings.renderPipeline = previous;
        File.WriteAllText(review + "/unity_report.txt", log.ToString());
        Debug.Log("[SHAYAN]\n" + log);
    }

    static void Shoot(Camera cam, Vector3 from, Vector3 at, string file, int w, int h)
    {
        cam.transform.position = from;
        cam.transform.LookAt(at);
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        var request = new RenderPipeline.StandardRequest { destination = rt };
        RenderPipeline.SubmitRenderRequest(cam, request);
        RenderTexture.active = rt;
        var img = new Texture2D(w, h, TextureFormat.RGB24, false);
        img.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        img.Apply();
        File.WriteAllBytes(file, img.EncodeToPNG());
        RenderTexture.active = null;
        rt.Release();
    }
}
