using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace SolastaExpandedEquipmentMod
{
    /// <summary>Recovers one spent Warlock pact slot when the Pact Keeper staff power is used.</summary>
    internal static class PactKeeperSlotRecoveryPatch
    {
        private const string RecoveryPowerId = "PactKeeperRecoverWarlockSlot";
        private static bool initialized;

        internal static void Initialize()
        {
            if (initialized) return;
            try
            {
                var target = AccessTools.Method(typeof(RulesetCharacter), "UsePower");
                if (target == null)
                {
                    Debug.LogError("[SEE Pact Keeper] Could not find RulesetCharacter.UsePower.");
                    return;
                }
                Harmony harmony = new Harmony("SolastaExpandedEquipmentMod.PactKeeperSlotRecovery");
                harmony.Patch(target, postfix: new HarmonyMethod(typeof(PactKeeperSlotRecoveryPatch), nameof(AfterUsePower)));
                initialized = true;
                Debug.Log("[SEE Pact Keeper] One-slot Warlock recovery patch active.");
            }
            catch (Exception ex)
            {
                Debug.LogError("[SEE Pact Keeper] Patch initialization failed: " + ex);
            }
        }

        private static void AfterUsePower(RulesetCharacter __instance, RulesetUsablePower usablePower)
        {
            if (__instance == null || usablePower == null || usablePower.PowerDefinition == null ||
                !string.Equals(usablePower.PowerDefinition.Name, RecoveryPowerId, StringComparison.Ordinal))
                return;

            foreach (RulesetSpellRepertoire repertoire in __instance.SpellRepertoires)
            {
                if (!IsWarlockRepertoire(repertoire)) continue;
                int maxLevel = repertoire.MaxSpellLevelOfSpellCastingLevel;
                for (int level = maxLevel; level >= 1; level--)
                {
                    int remaining, maximum;
                    repertoire.GetSlotsNumber(level, out remaining, out maximum);
                    if (maximum <= 0 || remaining >= maximum) continue;

                    repertoire.RecoverMissingSlots(new Dictionary<int, int> { { level, 1 } });
                    Debug.Log("[SEE Pact Keeper] Restored one level " + level + " Warlock spell slot for " + __instance.Name + ".");
                    return;
                }
            }

            // If all Pact slots are already available, refund the daily power use.
            __instance.RepayPowerUse(usablePower);
            Debug.Log("[SEE Pact Keeper] No expended Warlock slot to restore; refunded the staff power use.");
        }

        private static bool IsWarlockRepertoire(RulesetSpellRepertoire repertoire)
        {
            if (repertoire == null || repertoire.SpellCastingClass == null) return false;
            string name = repertoire.SpellCastingClass.Name ?? string.Empty;
            string title = repertoire.SpellCastingClass.GuiPresentation == null
                ? string.Empty : repertoire.SpellCastingClass.GuiPresentation.Title ?? string.Empty;
            return name.IndexOf("Warlock", StringComparison.OrdinalIgnoreCase) >= 0 ||
                title.IndexOf("Warlock", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
