using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace SolastaExpandedEquipmentMod
{
    /// <summary>Applies the circlet's one-hour Intelligence penalty after casting Phantasmal Force from it.</summary>
    internal static class MigrainesCircletPenaltyPatch
    {
        private const string ItemId = "CircletOfMigraines";
        private const string SpellId = "PhantasmalForce";
        private const string ConditionId = "ConditionCircletOfMigraines";
        private static bool initialized;

        internal static void Initialize()
        {
            if (initialized) return;
            try
            {
                var target = AccessTools.Method(typeof(RulesetCharacter), "UseDeviceSpell");
                if (target == null) { Debug.LogError("[SEE Circlet] Could not find RulesetCharacter.UseDeviceSpell."); return; }
                Harmony harmony = new Harmony("SolastaExpandedEquipmentMod.MigrainesCircletPenalty");
                harmony.Patch(target, postfix: new HarmonyMethod(typeof(MigrainesCircletPenaltyPatch), nameof(AfterUseDeviceSpell)));
                initialized = true;
                Debug.Log("[SEE Circlet] Migraine penalty patch active.");
            }
            catch (Exception ex) { Debug.LogError("[SEE Circlet] Migraine patch initialization failed: " + ex); }
        }

        private static void AfterUseDeviceSpell(RulesetCharacter __instance, RulesetItemDevice usableDevice,
            SpellDefinition spellDefinition, int additionalCharges)
        {
            if (__instance == null || usableDevice == null || usableDevice.ItemDefinition == null || spellDefinition == null ||
                !string.Equals(usableDevice.ItemDefinition.Name, ItemId, StringComparison.Ordinal) ||
                !string.Equals(spellDefinition.Name, SpellId, StringComparison.Ordinal)) return;
            if (__instance.AllConditions != null)
            {
                foreach (RulesetCondition condition in new List<RulesetCondition>(__instance.AllConditions))
                {
                    if (condition != null && condition.ConditionDefinition != null &&
                        string.Equals(condition.ConditionDefinition.Name, ConditionId, StringComparison.Ordinal))
                        __instance.RemoveCondition(condition);
                }
            }
            string faction = __instance.CurrentFaction == null ? string.Empty : __instance.CurrentFaction.Name;
            __instance.InflictCondition(ConditionId, RuleDefinitions.DurationType.Hour, 1,
                RuleDefinitions.TurnOccurenceType.StartOfTurn, "11Effect", __instance.Guid,
                faction, 0, string.Empty, 0, 0, 0);
            Debug.Log("[SEE Circlet] Applied -1 Intelligence for one hour to " + __instance.Name + ".");
        }
    }
}
