using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace SolastaExpandedEquipmentMod
{
    /// <summary>Applies race-changing accessories to heroes while they are equipped.</summary>
    internal static class RaceChangingEquipmentPatch
    {
        private sealed class OriginalRace { internal CharacterRaceDefinition Race; }
        private static readonly ConditionalWeakTable<RulesetCharacterHero, OriginalRace> OriginalRaces =
            new ConditionalWeakTable<RulesetCharacterHero, OriginalRace>();
        private static bool initialized;

        internal static void Initialize()
        {
            if (initialized) return;
            try
            {
                MethodInfo equipped = AccessTools.Method(typeof(RulesetCharacterHero), "ItemEquiped");
                MethodInfo unequipped = AccessTools.Method(typeof(RulesetCharacterHero), "ItemUnequiped");
                if (equipped == null || unequipped == null)
                {
                    Debug.LogError("[SEE Race Gear] Could not find hero equipment callbacks.");
                    return;
                }
                Harmony harmony = new Harmony("SolastaExpandedEquipmentMod.RaceChangingEquipment");
                harmony.Patch(equipped, postfix: new HarmonyMethod(typeof(RaceChangingEquipmentPatch), nameof(AfterEquip)));
                harmony.Patch(unequipped, postfix: new HarmonyMethod(typeof(RaceChangingEquipmentPatch), nameof(AfterUnequip)));
                initialized = true;
                Debug.Log("[SEE Race Gear] Race-changing equipment callbacks patched.");
            }
            catch (Exception ex)
            {
                Debug.LogError("[SEE Race Gear] Patch initialization failed: " + ex);
            }
        }

        private static void AfterEquip(RulesetCharacterHero __instance, RulesetInventory characterInventory,
            RulesetInventorySlot rulesetInventorySlot, RulesetItem rulesetItem)
        {
            string itemId = rulesetItem == null || rulesetItem.ItemDefinition == null
                ? string.Empty : rulesetItem.ItemDefinition.Name;
            if (string.Equals(itemId, "BeltOfMasculinityFemininity", StringComparison.OrdinalIgnoreCase) &&
                __instance != null && characterInventory != null)
            {
                if (__instance.Sex == RuleDefinitions.CreatureSex.Male)
                    __instance.Sex = RuleDefinitions.CreatureSex.Female;
                else if (__instance.Sex == RuleDefinitions.CreatureSex.Female)
                    __instance.Sex = RuleDefinitions.CreatureSex.Male;
                characterInventory.DestroyItem(rulesetItem);
                Debug.Log("[SEE Race Gear] Belt of Masculinity/Femininity changed the hero's sex and was consumed.");
                return;
            }
            string target = TargetRaceForItem(itemId);
            if (string.IsNullOrEmpty(target) || __instance == null) return;
            ApplyRace(__instance, target);
        }

        private static void AfterUnequip(RulesetCharacterHero __instance, RulesetInventory characterInventory,
            RulesetInventorySlot rulesetInventorySlot, RulesetItem rulesetItem)
        {
            if (__instance == null || characterInventory == null) return;
            string remainingTarget = null;
            if (characterInventory.InventorySlotsByName != null)
            {
                foreach (RulesetInventorySlot slot in characterInventory.InventorySlotsByName.Values)
                {
                    string itemId = slot == null || slot.EquipedItem == null || slot.EquipedItem.ItemDefinition == null
                        ? string.Empty : slot.EquipedItem.ItemDefinition.Name;
                    string candidate = TargetRaceForItem(itemId);
                    if (!string.IsNullOrEmpty(candidate)) { remainingTarget = candidate; break; }
                }
            }
            if (!string.IsNullOrEmpty(remainingTarget))
            {
                ApplyRace(__instance, remainingTarget);
                return;
            }
            OriginalRace original;
            if (!OriginalRaces.TryGetValue(__instance, out original)) return;
            if (original.Race != null)
            {
                __instance.RaceDefinition = original.Race;
                __instance.SubRaceDefinition = null;
                __instance.RefreshAll();
            }
            OriginalRaces.Remove(__instance);
        }

        private static void ApplyRace(RulesetCharacterHero hero, string raceQuery)
        {
            CharacterRaceDefinition target = FindRace(raceQuery);
            if (target == null)
            {
                Debug.LogWarning("[SEE Race Gear] No playable race definition matched '" + raceQuery + "'.");
                return;
            }
            OriginalRace original;
            if (!OriginalRaces.TryGetValue(hero, out original))
            {
                original = new OriginalRace { Race = hero.RaceDefinition };
                OriginalRaces.Add(hero, original);
            }
            if (hero.RaceDefinition == target) return;
            hero.RaceDefinition = target;
            hero.SubRaceDefinition = null;
            hero.RefreshAll();
            Debug.Log("[SEE Race Gear] Applied race " + target.Name + " to " + hero.Name + " while race gear is equipped.");
        }

        private static CharacterRaceDefinition FindRace(string query)
        {
            Database<CharacterRaceDefinition> db = DatabaseRepository.GetDatabase<CharacterRaceDefinition>();
            if (db == null) return null;
            foreach (CharacterRaceDefinition race in db.GetAllElements())
            {
                if (race == null) continue;
                string name = race.Name ?? string.Empty;
                string title = race.GuiPresentation == null ? string.Empty : race.GuiPresentation.Title ?? string.Empty;
                if (name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    title.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) return race;
            }
            return null;
        }

        private static string TargetRaceForItem(string itemId)
        {
            if (string.Equals(itemId, "HalflingBoots", StringComparison.OrdinalIgnoreCase)) return "Halfling";
            if (string.Equals(itemId, "KoboldBoots", StringComparison.OrdinalIgnoreCase)) return "Kobold";
            if (string.Equals(itemId, "FairyRing", StringComparison.OrdinalIgnoreCase)) return "Fairy";
            if (string.Equals(itemId, "BugbearsFriendHideArmorPlus2", StringComparison.OrdinalIgnoreCase)) return "Bugbear";
            return null;
        }
    }
}
