using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SolastaExpandedEquipmentMod
{
    internal static class DragonBaneLocalization
    {
        private const string FormatKey = "Feedback/&AdditionalDamageCarlDragonBaneDamageFormat";
        private const string LineKey = "Feedback/&AdditionalDamageCarlDragonBaneDamageLine";

        internal static void Register()
        {
            try
            {
                Type manager = Type.GetType("I2.Loc.LocalizationManager, I2", false);
                if (manager == null)
                {
                    Debug.LogWarning("[Solasta Expanded Equipment] I2 localization manager is unavailable; Carl's combat feedback text was not registered.");
                    return;
                }

                MethodInfo updateSources = manager.GetMethod("UpdateSources", BindingFlags.Public | BindingFlags.Static);
                if (updateSources != null)
                    updateSources.Invoke(null, null);

                FieldInfo sourcesField = manager.GetField("Sources", BindingFlags.Public | BindingFlags.Static);
                IEnumerable sources = sourcesField == null ? null : sourcesField.GetValue(null) as IEnumerable;
                if (sources == null)
                    return;

                int added = 0;
                foreach (object source in sources)
                {
                    if (source == null)
                        continue;
                    added += RegisterTerm(source, FormatKey, "Carl's Dragon Bane!");
                    added += RegisterTerm(source, LineKey,
                        "{0}: I keeeEEEELLL you, {1}! (+{2})");
                }

                if (added > 0)
                    Debug.Log("[Solasta Expanded Equipment] Registered Carl's Dragon Bane combat log text.");
            }
            catch (Exception ex)
            {
                Debug.LogError("[Solasta Expanded Equipment] Could not register Carl's Dragon Bane combat log text: " + ex);
            }
        }

        private static int RegisterTerm(object source, string key, string value)
        {
            Type sourceType = source.GetType();
            MethodInfo getTerm = sourceType.GetMethod("GetTermData", new[] { typeof(string), typeof(bool) });
            object term = getTerm == null ? null : getTerm.Invoke(source, new object[] { key, false });
            if (term == null)
            {
                MethodInfo addTerm = sourceType.GetMethod("AddTerm", new[] { typeof(string) });
                term = addTerm == null ? null : addTerm.Invoke(source, new object[] { key });
            }
            if (term == null)
                return 0;

            Type termType = term.GetType();
            FieldInfo languagesField = termType.GetField("Languages", BindingFlags.Public | BindingFlags.Instance);
            string[] languages = languagesField == null ? null : languagesField.GetValue(term) as string[];
            if (languages == null || languages.Length == 0)
                return 0;

            MethodInfo setTranslation = termType.GetMethod("SetTranslation", new[] { typeof(int), typeof(string), typeof(string) });
            if (setTranslation == null)
                return 0;

            // Fill the language slots with the English fallback so these custom feedback keys
            // never leak as raw localization tokens in a non-English game language.
            for (int index = 0; index < languages.Length; index++)
                setTranslation.Invoke(term, new object[] { index, value, null });
            return 1;
        }
    }

    [HarmonyPatch(typeof(Gui), "LocalizeImpl")]
    internal static class CarlDragonBaneFeedbackPatch
    {
        [HarmonyPostfix]
        private static void Postfix(string key, ref string translation)
        {
            if (string.Equals(key, "Feedback/&AdditionalDamageCarlDragonBaneDamageFormat", StringComparison.Ordinal))
                translation = "Carl's Dragon Bane!";
            else if (string.Equals(key, "Feedback/&AdditionalDamageCarlDragonBaneDamageLine", StringComparison.Ordinal))
                translation = "{0}: I keeeEEEELLL you, {1}! (+{2})";
        }
    }
}
