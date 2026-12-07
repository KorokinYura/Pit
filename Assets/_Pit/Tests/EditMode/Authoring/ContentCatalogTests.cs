using System.Collections.Generic;
using NUnit.Framework;
using Pit.Authoring;
using Pit.ContentAssets;
using Pit.Sim.Content;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Pit.Tests.Authoring
{
    public sealed class ContentCatalogTests
    {
        private const string SimulationScenePath = "Assets/_Pit/Scenes/SubScenes/Simulation.unity";

        /// <summary>
        /// The list ContentCatalogAuthoring.Assets held in Simulation.unity before the catalog asset (Plan 04 Task 5):
        /// asset GUID and key, in list order (locations register in this order).
        /// </summary>
        private static readonly (string Guid, string Key)[] OldList =
        {
            ("1f3ea201c18a24344aa2ee47c2ce9184", "slash"),
            ("2ea3b097437491c4aa01dcc59953b951", "battle_cry"),
            ("e351aaad3490de84bb11d499a55214a2", "bite"),
            ("a68d6e10fcb63b742a4e6f4c4cd1544d", "poison_bite"),
            ("53ded8b537edd324c8529bcb8f47c709", "battle_cry_fx"),
            ("02409e034a4fedc4f84e6bb67108819c", "poison"),
            ("fbac4a7924dc21f4bb0a3b05ea3ff36f", "warrior"),
            ("b94747e29d11e3342a5fb691aa86442c", "rat_tail"),
            ("00d9a59a18c07154cb1862837c94ca49", "rusty_sword"),
            ("a8cbe8f94ccdfbe46a48e5ada37b0504", "rat_loot"),
            ("0ce3901246a74ce468c101f2b6848d9a", "rat"),
            ("0d1672623cd773b4ab6c062b2f41eeca", "rat_king"),
            ("748a0f023d52aaa4fae474890d26243c", "field"),
            ("7537ed7df613e0149b082ec011dd54da", "cellar"),
            ("f501c13edb8bd7a45ac9f19691aea425", "hub"),
            ("5d25eccc764ebd045890cfc6358b1b6d", "rage_fx"),
            ("3177186923049cf4cbb149614b294e9a", "armor_scroll"),
            ("78a253cb5ef1eeb4987a2ce10240661d", "bandage"),
            ("9621d75f26e380f4c9686497363861f7", "coal"),
            ("1116f7842d3b367488b8fa928bce828b", "copper_ring"),
            ("7e89a7bb9a5c47e4f94d77b73d2d0337", "crystal"),
            ("daf6c0c1264355540af168a7d508e1bb", "great_axe"),
            ("cdaf9611520d1f14292ac78599211318", "heal_potion"),
            ("eb082612e13311e4680e7c6737a1037a", "iron_helmet"),
            ("713d9f135ab74544bab17932e9dcaea1", "iron_ore"),
            ("4d5b5cedde29cf442a491e23fea140c0", "iron_sword"),
            ("42c4788ff2da5654f8d2235f77bcabe3", "leather"),
            ("8ccdee1b6a8c0814188793e25ffd7dbb", "leather_cap"),
            ("db6f33ae100dc7249836ad14ec2d9774", "long_sword"),
            ("5bd007f53ef2d6743a871e6f965dbca5", "long_sword_blade"),
            ("4402f68082ab5464a98d9a717b40a2d1", "rage_potion"),
            ("8f49a41e9d59895449f8fb259e3da040", "rare_spellbook"),
            ("5593c60e178e072468895043026df967", "stable_weapon_scroll"),
            ("44daf7ad41572604388b8c32535750b2", "treated_leather"),
            ("12c9da2728ce1c145819bf8cd29d7163", "weapon_scroll"),
            ("3156c090163e050419a241c39430d92d", "wooden_shield"),
            ("758b1b9deca7c5e4f80b24aeb38bb012", "rat_king_loot"),
            ("599b3c3705d1df0429bb8047a2a82e46", "king_slayer"),
            ("c660ba4fe05a7fe4babedbaf04938282", "rat_hunt"),
            ("926239f7af07779438edaff466d5c8b6", "tail_collector"),
            ("afb58fafeabdd5949b64ec9de48d8a8d", "veteran"),
            ("63cac298c969ffa4682c2932c7b708cc", "long_sword"),
            ("6bbcf01449c21da4fa68a79d71eebc47", "treated_leather"),
            ("3a0b385c1aade5d45a2ccbb7b25ad77d", "general_store"),
            ("213f0889b9040534ca9331ef3a972586", "drink_bandage"),
            ("ed34d047d652f984a85e3b3a55ece343", "drink_heal"),
            ("d1e552d6057df8d47a76163be285f496", "drink_rage"),
            ("520b5f57173edf24caf8e92a4ae46a79", "pack_mule"),
            ("db9d98f71f66ee44286592387a02c21e", "second_wind"),
            ("a63b97c694b9ba34eac22f05c06d266c", "toughness"),
            ("3ce1d7fd050e2e5449eed1b7f5c6c051", "whirlwind"),
        };

        [Test]
        public void Catalog_SameAssetsAsBefore()
        {
            var assets = ShippedCatalog().Assets;

            var keys = new List<string>();
            var guids = new List<string>();
            foreach (var asset in assets)
            {
                keys.Add(asset.name);
                guids.Add(AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(asset)));
            }

            var oldKeys = new List<string>();
            var oldGuids = new List<string>();
            foreach (var (guid, key) in OldList)
            {
                oldKeys.Add(key);
                oldGuids.Add(guid);
            }

            Assert.That(keys, Is.EqualTo(oldKeys));
            Assert.That(guids, Is.EqualTo(oldGuids));
        }

        [Test]
        public void Bake_FromCatalog_SameBlobAsBefore()
        {
            var oldAssets = new List<ScriptableObject>();
            foreach (var (guid, _) in OldList)
            {
                oldAssets.Add(AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(guid)));
            }

            var converter = new ContentAssetConverter(new MapReader());
            var fromCatalog = converter.Convert(ShippedCatalog().Assets);
            var fromOldList = converter.Convert(oldAssets);

            Assert.That(KeysOf(fromCatalog), Is.EqualTo(KeysOf(fromOldList)));
            using var blob = new ContentBlobBuilder().Build(fromCatalog);
            Assert.That(blob.Value.Locations.Length, Is.EqualTo(fromOldList.Locations.Count));
            Assert.That(blob.Value.Items.Length, Is.EqualTo(fromOldList.Items.Count));
        }

        /// <summary>Every definition's kind and key, kind by kind, in converted order.</summary>
        private List<string> KeysOf(ContentDefinitions content)
        {
            var keys = new List<string>();
            content.Classes.ForEach(definition => keys.Add("class " + definition.Key));
            content.Skills.ForEach(definition => keys.Add("skill " + definition.Key));
            content.Effects.ForEach(definition => keys.Add("effect " + definition.Key));
            content.Enemies.ForEach(definition => keys.Add("enemy " + definition.Key));
            content.Items.ForEach(definition => keys.Add("item " + definition.Key));
            content.LootTables.ForEach(definition => keys.Add("loot " + definition.Key));
            content.Locations.ForEach(definition => keys.Add("location " + definition.Key));
            content.Shops.ForEach(definition => keys.Add("shop " + definition.Key));
            content.Recipes.ForEach(definition => keys.Add("recipe " + definition.Key));
            content.Quests.ForEach(definition => keys.Add("quest " + definition.Key));
            return keys;
        }

        /// <summary>The catalog the Simulation subscene's ContentCatalogAuthoring bakes.</summary>
        private ContentCatalog ShippedCatalog()
        {
            bool wasLoaded = SceneManager.GetSceneByPath(SimulationScenePath).isLoaded;
            var scene = wasLoaded ? SceneManager.GetSceneByPath(SimulationScenePath) : EditorSceneManager.OpenScene(SimulationScenePath, OpenSceneMode.Additive);
            try
            {
                foreach (var root in scene.GetRootGameObjects())
                {
                    var authoring = root.GetComponentInChildren<ContentCatalogAuthoring>(true);
                    if (authoring != null)
                    {
                        Assert.That(authoring.Catalog, Is.Not.Null, "the subscene's catalog is set");
                        return authoring.Catalog!;
                    }
                }

                Assert.Fail("ContentCatalogAuthoring is missing from " + SimulationScenePath);
                return null!;
            }
            finally
            {
                // A scene someone already had open stays open; the catalog is an asset and outlives it.
                if (!wasLoaded)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }
    }
}
