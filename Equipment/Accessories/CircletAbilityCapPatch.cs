using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace SolastaExpandedEquipmentMod
{
    /// <summary>Raises a circlet user's editable ability score ceiling to 25 while the circlet is equipped.</summary>
    internal static class CircletAbilityCapPatch
    {
        private sealed class OriginalCaps
        {
            internal readonly Dictionary<string, int> Values = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        }

        private static readonly ConditionalWeakTable<RulesetCharacterHero, OriginalCaps> SavedCaps =
            new ConditionalWeakTable<RulesetCharacterHero, OriginalCaps>();
        private static bool initialized;

        internal static void Initialize()
        {
            if (initialized) return;
            try
            {
                var target = AccessTools.Method(typeof(RulesetCharacterHero), "RefreshAll");
                if (target == null) { Debug.LogError("[SEE Circlet] Could not find hero RefreshAll."); return; }
                Harmony harmony = new Harmony("SolastaExpandedEquipmentMod.CircletAbilityCap");
                harmony.Patch(target, postfix: new HarmonyMethod(typeof(CircletAbilityCapPatch), nameof(AfterRefreshAll)));
                initialized = true;
                Debug.Log("[SEE Circlet] Ability score cap patch active.");
            }
            catch (Exception ex) { Debug.LogError("[SEE Circlet] Cap patch initialization failed: " + ex); }
        }

        private static void AfterRefreshAll(RulesetCharacterHero __instance)
        {
            try
            {
                if (__instance == null || __instance.CharacterInventory == null ||
                    __instance.CharacterInventory.InventorySlotsByName == null) return;
                string ability = null;
                foreach (RulesetInventorySlot slot in __instance.CharacterInventory.InventorySlotsByName.Values)
                {
                    ItemDefinition item = slot == null || slot.EquipedItem == null ? null : slot.EquipedItem.ItemDefinition;
                    string candidate = AbilityForCirclet(item == null ? null : item.Name);
                    if (!string.IsNullOrEmpty(candidate)) { ability = candidate; break; }
                }

                OriginalCaps caps;
                if (ability != null)
                {
                    if (!SavedCaps.TryGetValue(__instance, out caps))
                    {
                        caps = new OriginalCaps();
                        foreach (string score in AttributeDefinitions.AbilityScoreNames)
                        {
                            RulesetAttribute attr;
                            if (__instance.TryGetAttribute(score, out attr)) caps.Values[score] = attr.MaxEditableValue;
                        }
                        SavedCaps.Add(__instance, caps);
                    }
                    foreach (KeyValuePair<string, int> entry in caps.Values)
                    {
                        RulesetAttribute attr;
                        if (!__instance.TryGetAttribute(entry.Key, out attr)) continue;
                        int desiredCap = string.Equals(entry.Key, ability, StringComparison.OrdinalIgnoreCase)
                            ? Math.Max(entry.Value, 25) : entry.Value;
                        if (attr.MaxEditableValue != desiredCap)
                        {
                            attr.MaxEditableValue = desiredCap;
                            attr.Refresh();
                        }
                    }
                    return;
                }

                if (!SavedCaps.TryGetValue(__instance, out caps)) return;
                foreach (KeyValuePair<string, int> entry in caps.Values)
                {
                    RulesetAttribute attr;
                    if (__instance.TryGetAttribute(entry.Key, out attr) && attr.MaxEditableValue != entry.Value)
                    {
                        attr.MaxEditableValue = entry.Value;
                        attr.Refresh();
                    }
                }
                SavedCaps.Remove(__instance);
            }
            catch (Exception ex) { Debug.LogWarning("[SEE Circlet] Could not update an ability score cap: " + ex.Message); }
        }

        private static string AbilityForCirclet(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (id.StartsWith("CircletPlus1", StringComparison.Ordinal))
                return id.Substring("CircletPlus1".Length);
            if (!id.StartsWith("CursedCircletPlus2", StringComparison.Ordinal)) return null;
            int end = id.IndexOf("Minus2", StringComparison.Ordinal);
            return end < 0 ? null : id.Substring("CursedCircletPlus2".Length, end - "CursedCircletPlus2".Length);
        }
    }
}
