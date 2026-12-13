using System;
using System.Collections.Generic;
using TerraIncognita.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TerraIncognita.EditorTools
{
    public static class ForestVegetationSetup
    {
        public const string DefaultConfigAssetPath = "Assets/Settings/DefaultForestVegetationConfig.asset";

        public const string DefaultRainforestFolder = "Assets/Models/Tree/Prefabs/Rainforest";
        public const string DefaultDryFolder = "Assets/Models/Tree/Prefabs/Dry";
        public const string DefaultColdFolder = "Assets/Models/Tree/Prefabs/Cold";
        public const string DefaultTemperateFolder = "Assets/Models/Tree/Prefabs/Temperate";
        public const string DefaultSnowMaterialPath = "Assets/Models/Tree/Materials/Snow.mat";

        [MenuItem("Tools/Terra Incognita/Setup Default Forest Vegetation Config")]
        public static void SetupDefaultForestVegetationConfig()
        {
            ForestVegetationConfig config = LoadOrCreateDefaultConfig();
            PopulatePrefabsFromConfiguredFolders(config.settings);
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            ProceduralHexWorld[] worlds = UnityEngine.Object.FindObjectsByType<ProceduralHexWorld>(FindObjectsSortMode.None);
            int assignedCount = 0;
            for (int i = 0; i < worlds.Length; i++)
            {
                var serializedWorld = new SerializedObject(worlds[i]);
                SerializedProperty configProp = serializedWorld.FindProperty("forestConfig");
                if (configProp != null)
                {
                    configProp.objectReferenceValue = config;
                    serializedWorld.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(worlds[i]);
                    EditorSceneManager.MarkSceneDirty(worlds[i].gameObject.scene);
                    assignedCount++;
                }
            }

            Selection.activeObject = config;
            Debug.Log(
                $"[ForestVegetationSetup] Populated {DefaultConfigAssetPath} from biome subfolders " +
                $"(Rainforest: {config.settings.rainforestTreePrefabs.Length}, " +
                $"Dry: {config.settings.dryBiomeTreePrefabs.Length}, " +
                $"Cold: {config.settings.coldBiomeTreePrefabs.Length}, " +
                $"Temperate: {config.settings.temperateTreePrefabs.Length}) " +
                $"and assigned to {assignedCount} ProceduralHexWorld instance(s) in open scene(s).",
                config);
        }

        [MenuItem("CONTEXT/ForestVegetationConfig/Populate Tree Prefabs From Folders")]
        private static void PopulateSelectedConfigContextMenu(MenuCommand command)
        {
            if (command.context is ForestVegetationConfig config)
            {
                Undo.RecordObject(config, "Populate Tree Prefabs From Folders");
                if (config.settings == null)
                    config.settings = new ForestVegetationSettings();
                PopulatePrefabsFromConfiguredFolders(config.settings);
                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssets();
            }
        }

        public static ForestVegetationConfig LoadOrCreateDefaultConfig()
        {
            ForestVegetationConfig config = AssetDatabase.LoadAssetAtPath<ForestVegetationConfig>(DefaultConfigAssetPath);
            if (config != null)
            {
                if (config.settings == null)
                    config.settings = new ForestVegetationSettings();
                return config;
            }

            config = ScriptableObject.CreateInstance<ForestVegetationConfig>();
            config.settings = new ForestVegetationSettings();
            AssetDatabase.CreateAsset(config, DefaultConfigAssetPath);
            return config;
        }

        public static void PopulatePrefabsFromConfiguredFolders(ForestVegetationSettings settings)
        {
            if (settings == null)
                return;

            if (string.IsNullOrWhiteSpace(settings.rainforestPrefabFolder))
                settings.rainforestPrefabFolder = DefaultRainforestFolder;
            if (string.IsNullOrWhiteSpace(settings.dryBiomePrefabFolder))
                settings.dryBiomePrefabFolder = DefaultDryFolder;
            if (string.IsNullOrWhiteSpace(settings.coldBiomePrefabFolder))
                settings.coldBiomePrefabFolder = DefaultColdFolder;
            if (string.IsNullOrWhiteSpace(settings.temperatePrefabFolder))
                settings.temperatePrefabFolder = DefaultTemperateFolder;

            settings.rainforestTreePrefabs = LoadPrefabsInFolder(settings.rainforestPrefabFolder);
            settings.dryBiomeTreePrefabs = LoadPrefabsInFolder(settings.dryBiomePrefabFolder);
            settings.coldBiomeTreePrefabs = LoadPrefabsInFolder(settings.coldBiomePrefabFolder);
            settings.temperateTreePrefabs = LoadPrefabsInFolder(settings.temperatePrefabFolder);

            Material snowMat = AssetDatabase.LoadAssetAtPath<Material>(DefaultSnowMaterialPath);
            if (snowMat != null)
                settings.snowTreeMaterial = snowMat;
        }

        private static GameObject[] LoadPrefabsInFolder(string folderPath)
        {
            if (string.IsNullOrWhiteSpace(folderPath) || !AssetDatabase.IsValidFolder(folderPath))
            {
                Debug.LogWarning($"[ForestVegetationSetup] Folder not found: '{folderPath}'.");
                return Array.Empty<GameObject>();
            }

            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { folderPath });
            var paths = new List<string>(guids.Length);
            for (int i = 0; i < guids.Length; i++)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (!string.IsNullOrEmpty(assetPath))
                    paths.Add(assetPath);
            }

            paths.Sort(StringComparer.OrdinalIgnoreCase);

            var result = new List<GameObject>(paths.Count);
            for (int i = 0; i < paths.Count; i++)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]);
                if (prefab != null)
                    result.Add(prefab);
            }

            return result.ToArray();
        }
    }
}
