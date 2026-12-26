using System.Linq;
using LudoEmpire.Ludo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.UI;
using UnityEngine;

/// Puts the SHAYAN board into SampleScene without changing the game's rules: the old board's waypoints,
/// dice and token anchors stay, they are moved onto the new board and only the old meshes are switched off.
/// SHAYAN uses the same 15 x 15 grid, so scaling the prefab to the game's cell size lines every cell up.
/// Safe to run again. Menu: Ludo Tools > Apply SHAYAN Board
public static class ShayanGameSetup
{
    const string ScenePath = "Assets/Scenes/SampleScene.unity";
    const string Prefabs = "Assets/Models/SHAYAN/Prefabs/";
    const float Cell = 1.6f;                              // LudoBoardSceneBuilder's cell size
    const float Scale = Cell / (10f / 18.6f);             // prefab units per cell -> game units per cell
    static readonly string[] Zone = { "Pink", "Green", "Yellow", "Blue" };          // by PlayerColor
    static readonly Vector2[] Outward = { new Vector2(-1, 0), new Vector2(0, -1), new Vector2(0, 1), new Vector2(1, 0) };
    static readonly Vector2Int[] StartCells = { new Vector2Int(1, 6), new Vector2Int(8, 1), new Vector2Int(13, 8), new Vector2Int(6, 13) };

    [MenuItem("Ludo Tools/Apply SHAYAN Board")]
    public static void Apply()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var board = Object.FindAnyObjectByType<LudoBoardLogic>();
        var root = board.transform.parent;

        var old = root.Find("SHAYAN_Board");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var skin = (GameObject)PrefabUtility.InstantiatePrefab(
            AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "SHAYAN_Board_Prefab.prefab"), scene);
        skin.name = "SHAYAN_Board";
        skin.transform.SetParent(root, false);
        skin.transform.localScale = Vector3.one * Scale;

        // old meshes off; their parents (waypoints, the board collider) stay
        foreach (var group in new[] { "BoardBase", "BoardBorder", "TrackTiles", "HomeStretches", "HomeBases", "CenterHome" })
        {
            var t = root.Find(group);
            if (t == null) continue;
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true)) r.gameObject.SetActive(false);
        }

        var so = new SerializedObject(board);
        var order = so.FindProperty("turnOrder");
        var colours = new[] { PlayerColor.Red, PlayerColor.Yellow, PlayerColor.Blue, PlayerColor.Green };
        order.arraySize = 4;
        for (int i = 0; i < 4; i++) order.GetArrayElementAtIndex(i).intValue = (int)colours[i];

        // shared path: keep the transforms, set the height of the tile under each
        var common = so.FindProperty("commonPathWaypoints");
        for (int i = 0; i < common.arraySize; i++) Settle((Transform)common.GetArrayElementAtIndex(i).objectReferenceValue);

        // home columns: hand each colour the column that leads from its own side
        var homeRoot = root.Find("HomeStretches");
        var columns = homeRoot.GetComponentsInChildren<Transform>(true).Where(t => t.parent != null && t.parent.parent == homeRoot).ToArray();
        var homes = so.FindProperty("homeStretches");
        for (int c = 0; c < 4; c++)
        {
            var list = homes.GetArrayElementAtIndex(c).FindPropertyRelative("waypoints");
            for (int i = 0; i < 6; i++)
            {
                Vector3 want = new Vector3(Outward[c].x * (6 - i) * Cell, 0f, Outward[c].y * (6 - i) * Cell);
                var tile = columns.First(t => Mathf.Abs(t.position.x - want.x) < 0.1f && Mathf.Abs(t.position.z - want.z) < 0.1f);
                Settle(tile);
                list.GetArrayElementAtIndex(i).objectReferenceValue = tile;
            }
        }

        // yards: four spots around the Start_ anchor, inside the compartment
        var yards = so.FindProperty("yardSlots");
        var slots = new Transform[4][];
        for (int c = 0; c < 4; c++)
        {
            Vector3 home = skin.transform.Find("Start_" + Zone[c]).position;
            var list = yards.GetArrayElementAtIndex(c).FindPropertyRelative("waypoints");
            slots[c] = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                var slot = (Transform)list.GetArrayElementAtIndex(i).objectReferenceValue;
                slot.position = new Vector3(home.x + (i % 2 == 0 ? -1 : 1) * 0.72f * Cell, 0.42f * Cell,
                                            home.z + (i < 2 ? 1 : -1) * 0.72f * Cell);
                slots[c][i] = slot;
            }
        }

        // finished tokens rest in their own centre triangle
        var oldFinish = root.Find("FinishPoints");
        if (oldFinish != null) Object.DestroyImmediate(oldFinish.gameObject);
        var finishRoot = new GameObject("FinishPoints").transform;
        finishRoot.SetParent(root, false);
        Vector3 centre = skin.transform.Find("Center_Home").position;
        var finish = so.FindProperty("finishWaypoints");
        finish.arraySize = 4;
        for (int c = 0; c < 4; c++)
        {
            var p = new GameObject("Finish_" + Zone[c]).transform;
            p.SetParent(finishRoot, false);
            p.position = new Vector3(centre.x + Outward[c].x * 1.0f * Cell, 0.22f * Cell, centre.z + Outward[c].y * 1.0f * Cell);
            finish.GetArrayElementAtIndex(c).objectReferenceValue = p;
        }
        so.ApplyModifiedPropertiesWithoutUndo();

        // 16 tokens: same anchors and tap colliders, new visuals
        var tokens = root.Find("Tokens");
        for (int c = 0; c < 4; c++)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "SHAYAN_Token_" + Zone[c] + ".prefab");
            for (int i = 0; i < 4; i++)
            {
                var token = tokens.Find($"Token_{(PlayerColor)c}_{i}");
                var themed = token.GetComponent<LudoThemedElement>();
                if (themed != null) Object.DestroyImmediate(themed);
                var visual = token.Find("Visual");
                if (visual != null) Object.DestroyImmediate(visual.gameObject);
                var piece = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                piece.name = "Visual";
                piece.transform.SetParent(token, false);
                piece.transform.localScale = Vector3.one * Scale;
                token.position = slots[c][i].position;
                var bounds = piece.GetComponentInChildren<Renderer>().bounds;
                var box = token.GetComponent<BoxCollider>();
                if (box == null) box = token.gameObject.AddComponent<BoxCollider>();   // older scenes have none, so taps missed
                box.center = token.InverseTransformPoint(bounds.center);
                box.size = bounds.size * 1.25f;
            }
        }

        // the win banner was saved switched off, which also switched off the script listening for the win
        foreach (var victory in root.GetComponentsInChildren<LudoVictoryScreenController>(true))
            victory.gameObject.SetActive(true);

        // dice: the saved throw was so hard that the die flew off or through the board; keep it a short toss
        foreach (var roller in root.GetComponentsInChildren<LudoDiceRoller>(true))
        {
            var settings = new SerializedObject(roller);
            settings.FindProperty("minForce").floatValue = 1f;
            settings.FindProperty("maxForce").floatValue = 1.6f;
            settings.FindProperty("minTorque").floatValue = 0.6f;
            settings.FindProperty("maxTorque").floatValue = 1.4f;
            settings.ApplyModifiedPropertiesWithoutUndo();
            roller.GetComponent<Rigidbody>().collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }

        // Hidden for SHAYAN board, can be re-enabled later: the demo character stood on Center_Home.
        foreach (var child in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)))
            if (child.name == "character (3)") child.gameObject.SetActive(false);
        const string note = "NOTE: 'character (3)' hidden for SHAYAN board, can be re-enabled later";
        if (scene.GetRootGameObjects().All(g => g.name != note)) new GameObject(note).tag = "EditorOnly";

        // landscape: keep the Roll Dice button beside the board instead of on top of it
        var rollButton = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Button>(true))
            .First(b => b.name == "RollDiceButton");
        if (!rollButton.TryGetComponent(out LudoRollButtonLayout layout))
            layout = rollButton.gameObject.AddComponent<LudoRollButtonLayout>();
        var layoutSettings = new SerializedObject(layout);
        layoutSettings.FindProperty("boardRoot").objectReferenceValue = root.GetComponentsInChildren<Transform>(true)
            .First(x => x.name == "SHAYAN_Board");
        layoutSettings.ApplyModifiedPropertiesWithoutUndo();

        // dice: spawn above the centre, land on the height of the glass tiles
        Vector3 spawn = skin.transform.Find("Dice_Spawn").position;
        root.Find("DiceSpawnPoint").position = spawn;
        root.Find("Dice").position = spawn;
        var floor = root.Find("BoardBase").GetComponent<BoxCollider>();
        floor.center = new Vector3(0f, 0.17f * Cell, 0f);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[SHAYAN] SampleScene now uses the SHAYAN board.");
    }

    /// Puts a path waypoint on the surface of the SHAYAN tile at its cell.
    static void Settle(Transform t)
    {
        var cell = new Vector2Int(Mathf.RoundToInt(t.position.x / Cell) + 7, 7 - Mathf.RoundToInt(t.position.z / Cell));
        float height = cell.x == 7 || cell.y == 7 ? 0.14f : StartCells.Contains(cell) ? 0.01f : 0.175f;
        t.position = new Vector3(t.position.x, height * Cell, t.position.z);
    }
}
