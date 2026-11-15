using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Scotoma.EditorScripts
{
    /// <summary>One-time, deterministic stock dressing with empty, packed and disturbed shelf bays.</summary>
    public static class ShopStockDressingTools
    {
        private static readonly int[,] Counts = { { 0, 1, 0, 2, 0 }, { 12, 10, 12, 10, 5 }, { 3, 0, 5, 1, 0 }, { 4, 2, 0, 3, 0 }, { 7, 8, 0, 9, 3 }, { 2, 4, 6, 0, 2 } };
        private static readonly string[] Styles = { "Picked_Clean", "Well_Stocked", "Patchy_Clusters", "Disturbed", "Bulk_Stack", "Mixed" };
        private static readonly string[] Types = { "SodaCan", "FoodCan", "WaterBottle" };
        private static System.Random random;
        private static int serial;
        private static Dictionary<string, Queue<GameObject>> pools;
        private static Dictionary<string, GameObject> prototypes;

        [MenuItem("Scotoma/Map/Dress Natural Convenience Stock")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty)
                throw new InvalidOperationException("Open the saved lobby in Edit mode.");
            if (GameObject.Find("Shop_Stock_Dressing") != null) throw new InvalidOperationException("Stock dressing already exists; preserve manual edits.");
            var shop = GameObject.Find("Lobby_Convenience_Store").transform;
            var shelves = shop.Cast<Transform>().Where(t => t.name.StartsWith("Shop_Double_Sided_Shelf_", StringComparison.Ordinal)).OrderBy(t => t.name).ToArray();
            var original = shop.Cast<Transform>().Where(t => t.name.StartsWith("Shop_Product_", StringComparison.Ordinal)).Select(t => t.gameObject).ToArray();
            if (shelves.Length != 6 || original.Length != 144) throw new InvalidOperationException("Expected the original six shelves and stock.");
            pools = Types.ToDictionary(t => t, t => new Queue<GameObject>(original.Where(o => o.GetComponent<MeshFilter>().sharedMesh.name.EndsWith(t, StringComparison.Ordinal))));
            prototypes = pools.ToDictionary(k => k.Key, k => k.Value.Peek());
            ExpansionGeometry.Backup(scene, "NaturalShopStock");
            var root = new GameObject("Shop_Stock_Dressing").transform; root.SetParent(shop, false);
            Undo.RegisterCreatedObjectUndo(root.gameObject, "Dress natural store stock"); random = new System.Random(351160); serial = 0;

            for (int shelfIndex = 0; shelfIndex < shelves.Length; shelfIndex++) for (int sideIndex = 0; sideIndex < 2; sideIndex++)
            {
                var shelf = shelves[shelfIndex]; int style = (shelfIndex * 2 + sideIndex) % 6;
                float sign = sideIndex == 0 ? -1 : 1;
                for (int tier = 0; tier < 5; tier++)
                {
                    int count = Counts[style, tier];
                    var group = new GameObject("Stock_Shelf_" + shelfIndex + "_Side_" + sideIndex + "_Tier_" + tier + "_" + (count == 0 ? "Empty" : Styles[style])).transform;
                    group.SetParent(root, false); Undo.RegisterCreatedObjectUndo(group.gameObject, "Dress shelf bay");
                    var occupied = new List<Bounds>();
                    for (int i = 0; i < count; i++)
                    {
                        string type = style == 4 ? (tier % 2 == 0 ? "FoodCan" : "SodaCan") : Types[(shelfIndex + tier + i / 3 + sideIndex) % 3];
                        bool fallen = (style == 3 && i % 3 == 0) || (style == 5 && i == count - 1 && tier < 3);
                        var obj = Stock(type, group, fallen);
                        bool placed = false;
                        for (int attempt = 0; attempt < 150; attempt++)
                        {
                            float x, z;
                            if (attempt == 0 && style == 1) { x = -.42f + (i % 6) * .16f + Range(-.01f, .01f); z = sign * (i < 6 ? .25f : .12f); }
                            else if (attempt == 0 && style == 4) { x = .17f + (i % 3 - 1) * .112f; z = sign * (.24f - (i / 3) * .0875f); }
                            else { float cluster = (tier + shelfIndex) % 2 == 0 ? -.2f : .2f; x = Range(Mathf.Max(-.44f, cluster - .23f), Mathf.Min(.44f, cluster + .23f)); z = sign * Range(.09f, .255f); }
                            if (attempt > 50) { x = Range(-.43f, .43f); z = sign * Range(.07f, .26f); }
                            float heading = (sideIndex == 0 ? 180 : 0) + Range(style == 4 ? -3 : -12, style == 4 ? 3 : 12);
                            if (fallen) heading = Range(0, 360);
                            obj.transform.rotation = shelf.rotation * Quaternion.Euler(0, heading, fallen ? 90 : Range(-1.5f, 1.5f));
                            obj.transform.position = shelf.TransformPoint(new Vector3(x, .224f + tier * .4f, z));
                            var bounds = obj.GetComponent<Renderer>().bounds;
                            obj.transform.position += Vector3.up * (shelf.position.y + .224f + tier * .4f + .0015f - bounds.min.y);
                            var footprint = LocalBounds(shelf, obj.GetComponent<Renderer>().bounds);
                            if (footprint.min.x < -.54f || footprint.max.x > .54f || (sign > 0 ? footprint.min.z < .012f || footprint.max.z > .306f : footprint.max.z > -.012f || footprint.min.z < -.306f)) continue;
                            bool overlap = occupied.Any(b => footprint.min.x < b.max.x + .003f && footprint.max.x > b.min.x - .003f && footprint.min.z < b.max.z + .003f && footprint.max.z > b.min.z - .003f);
                            if (overlap) continue;
                            occupied.Add(footprint); placed = true; break;
                        }
                        if (!placed) throw new InvalidOperationException("No supported stock placement: " + group.name);
                    }
                }
            }
            var floorStock = new GameObject("Shop_Fallen_Floor_Stock").transform; floorStock.SetParent(root, false); Undo.RegisterCreatedObjectUndo(floorStock.gameObject, "Place disturbed floor stock");
            var positions = new[] { new Vector3(12.95f, .005f, 6.24f), new Vector3(13.13f, .005f, 6.35f), new Vector3(16.54f, .005f, 2.15f), new Vector3(16.68f, .005f, 2.28f), new Vector3(12.98f, .005f, 2.1f), new Vector3(16.1f, .005f, 6.3f) };
            for (int i = 0; i < positions.Length; i++)
            {
                var obj = Stock(Types[i % 3], floorStock, true); obj.transform.rotation = Quaternion.Euler(0, Range(0, 360), 90);
                ExpansionGeometry.Place(obj, positions[i]);
            }
            var preserved = new GameObject("Preserved_Unused_Original_Stock").transform; preserved.SetParent(root, false);
            Undo.RegisterCreatedObjectUndo(preserved.gameObject, "Preserve unused original stock");
            foreach (var pool in pools.Values) while (pool.Count > 0) { var obj = pool.Dequeue(); obj.transform.SetParent(preserved, true); obj.name = "Original_" + obj.name; }
            preserved.gameObject.SetActive(false);
            AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Selection.activeGameObject = root.gameObject;
        }
        private static GameObject Stock(string type, Transform parent, bool fallen)
        {
            GameObject obj;
            if (pools[type].Count > 0) obj = pools[type].Dequeue();
            else { obj = UnityEngine.Object.Instantiate(prototypes[type]); Undo.RegisterCreatedObjectUndo(obj, "Add clustered shop product"); }
            obj.transform.SetParent(parent, true); obj.transform.localScale = Vector3.one;
            obj.name = "Shop_Product_" + serial++ + "_" + type + (fallen ? "_Fallen" : "_Standing"); obj.SetActive(true); obj.isStatic = true; return obj;
        }
        internal static Bounds LocalBounds(Transform frame, Bounds world)
        {
            var b = new Bounds(frame.InverseTransformPoint(world.min), Vector3.zero);
            for (int i = 0; i < 8; i++) b.Encapsulate(frame.InverseTransformPoint(new Vector3((i & 1) == 0 ? world.min.x : world.max.x, (i & 2) == 0 ? world.min.y : world.max.y, (i & 4) == 0 ? world.min.z : world.max.z)));
            return b;
        }
        private static float Range(float min, float max) => min + (float)random.NextDouble() * (max - min);
    }
}
