using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SolastaExpandedEquipmentMod
{
    /// <summary>
    /// Adds a live summary of the character's currently active attribute,
    /// saving throw, and other feature bonuses to the character portrait
    /// hover tooltip.
    ///
    /// Damage resistances, immunities, vulnerabilities, and damage reduction
    /// are displayed by CharacterResistanceTooltipPatch in ScottsSolastaMod.
    /// This patch deliberately skips damage-affinity features so the two
    /// tooltip patches do not display the same defenses twice.
    /// </summary>
    internal static class ActiveEquipmentBonusesTooltip
    {
        private const string LogPrefix = "[Solasta Expanded Equipment] ";
        private const string SectionHeader = "Active Bonuses & Defenses";
        private static bool initialized;
        private static int loggedErrors;

        internal static void Initialize()
        {
            if (initialized)
                return;

            try
            {
                MethodInfo target = AccessTools.Method(
                    typeof(TooltipFeatureCharacterDescription), "Bind");

                MethodInfo postfix = AccessTools.Method(
                    typeof(ActiveEquipmentBonusesTooltip), nameof(BindPostfix));

                if (target == null || postfix == null)
                {
                    Debug.LogError(LogPrefix +
                        "Active equipment tooltip could not initialize. " +
                        "TooltipFeatureCharacterDescription.Bind or postfix was not found.");
                    return;
                }

                Harmony harmony = new Harmony(
                    "SolastaExpandedEquipmentMod.ActiveEquipmentBonusesTooltip");

                harmony.Patch(target, postfix: new HarmonyMethod(postfix));
                initialized = true;

                Debug.Log(LogPrefix +
                    "Active equipment bonuses tooltip patch installed.");
            }
            catch (Exception ex)
            {
                Debug.LogError(LogPrefix +
                    "Active equipment bonuses tooltip initialization failed: " + ex);
            }
        }

        private static void BindPostfix(
            TooltipFeatureCharacterDescription __instance,
            ITooltip tooltip)
        {
            try
            {
                if (__instance == null || tooltip == null)
                    return;

                RulesetCharacter character = GetCharacter(ReadMember(tooltip, "Context"));
                if (character == null)
                    return;

                GuiLabel headerLabel = ReadMember(__instance, "headerLabel") as GuiLabel;
                if (headerLabel == null || string.IsNullOrEmpty(headerLabel.Text))
                    return;

                // Avoid appending the section more than once to a reused tooltip.
                if (headerLabel.Text.IndexOf(SectionHeader, StringComparison.Ordinal) >= 0)
                    return;

                string summary = BuildSummary(character);
                if (string.IsNullOrEmpty(summary))
                    return;

                headerLabel.Text += "\n\n" + SectionHeader + "\n" + summary;

                RectTransform rectTransform = __instance.GetComponent<RectTransform>();
                RebuildTooltipLayout(rectTransform);
            }
            catch (Exception ex)
            {
                if (loggedErrors < 5)
                {
                    loggedErrors++;
                    Debug.LogWarning(LogPrefix +
                        "Active equipment tooltip update failed: " + ex);
                }
            }
        }

        // Resolve Unity's UI layout helper at runtime so this mod does not
        // need a compile-time reference to UnityEngine.UI.dll.
        private static void RebuildTooltipLayout(RectTransform rectTransform)
        {
            if (rectTransform == null)
                return;

            try
            {
                Type layoutRebuilderType =
                    AccessTools.TypeByName("UnityEngine.UI.LayoutRebuilder");

                if (layoutRebuilderType == null)
                    return;

                MethodInfo rebuildMethod = AccessTools.Method(
                    layoutRebuilderType,
                    "ForceRebuildLayoutImmediate",
                    new[] { typeof(RectTransform) });

                if (rebuildMethod != null)
                    rebuildMethod.Invoke(null, new object[] { rectTransform });
            }
            catch (Exception ex)
            {
                if (loggedErrors < 5)
                {
                    loggedErrors++;
                    Debug.LogWarning(LogPrefix +
                        "Tooltip layout refresh was skipped: " + ex.Message);
                }
            }
        }

        private static RulesetCharacter GetCharacter(object context)
        {
            GameLocationCharacter locationCharacter = context as GameLocationCharacter;
            if (locationCharacter != null)
                return locationCharacter.RulesetActor as RulesetCharacter;

            GameCampaignCharacter campaignCharacter = context as GameCampaignCharacter;
            return campaignCharacter == null ? null : campaignCharacter.RulesetCharacter;
        }

        private static string BuildSummary(RulesetCharacter character)
        {
            List<FeatureDefinition> features = new List<FeatureDefinition>();
            character.EnumerateFeaturesToBrowse<FeatureDefinition>(features);

            if (features.Count == 0)
                return null;

            List<string> lines = new List<string>();

            Dictionary<string, int> attributeBonuses =
                new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, int> saveBonuses =
                new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            foreach (FeatureDefinition feature in features)
            {
                if (feature == null)
                    continue;

                FeatureDefinitionAttributeModifier attribute =
                    feature as FeatureDefinitionAttributeModifier;

                if (attribute != null)
                {
                    AddAttributeBonus(attribute, attributeBonuses);
                    continue;
                }

                FeatureDefinitionSavingThrowAffinity savingThrow =
                    feature as FeatureDefinitionSavingThrowAffinity;

                if (savingThrow != null)
                {
                    AddSavingThrowBonuses(savingThrow, saveBonuses);
                    continue;
                }

                // Damage-affinity features are intentionally handled only by
                // ScottsSolastaMod.CharacterResistanceTooltipPatch.
                if (feature is FeatureDefinitionDamageAffinity)
                    continue;

            }

            AddDictionaryLines(lines, attributeBonuses, "Attribute bonuses");
            AddSavingThrowLine(lines, saveBonuses);

            if (lines.Count == 0)
                return null;

            return string.Join("\n", lines.ToArray());
        }

        private static void AddAttributeBonus(
            FeatureDefinitionAttributeModifier feature,
            Dictionary<string, int> bonuses)
        {
            string attribute = Convert.ToString(ReadMember(feature, "modifiedAttribute"));
            object valueObject = ReadMember(feature, "modifierValue");
            object operationObject = ReadMember(feature, "modifierOperation");

            if (string.IsNullOrEmpty(attribute) || valueObject == null)
                return;

            int value;
            if (!int.TryParse(Convert.ToString(valueObject), out value) || value == 0)
                return;

            string operation = Convert.ToString(operationObject);
            if (!string.IsNullOrEmpty(operation) &&
                operation.IndexOf("Add", StringComparison.OrdinalIgnoreCase) < 0)
            {
                return;
            }

            int current;
            bonuses.TryGetValue(attribute, out current);
            bonuses[attribute] = current + value;
        }

        private static void AddSavingThrowBonuses(
            FeatureDefinitionSavingThrowAffinity feature,
            Dictionary<string, int> bonuses)
        {
            object groupsObject = ReadMember(feature, "affinityGroups");
            IEnumerable groups = groupsObject as IEnumerable;
            if (groups == null)
                return;

            foreach (object group in groups)
            {
                if (group == null)
                    continue;

                string ability = Convert.ToString(ReadMember(group, "abilityScoreName"));
                string modifierType = Convert.ToString(
                    ReadMember(group, "savingThrowModifierType"));
                object numberObject = ReadMember(group, "savingThrowModifierDiceNumber");
                object dieTypeObject = ReadMember(group, "savingThrowModifierDieType");

                if (string.IsNullOrEmpty(ability) || numberObject == null)
                    continue;

                // The mod's protection cloaks use AddDice with D1, which is a
                // fixed numeric saving-throw bonus. Do not misreport other dice.
                if (!string.Equals(modifierType, "AddDice", StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(Convert.ToString(dieTypeObject), "D1", StringComparison.OrdinalIgnoreCase))
                    continue;

                int amount;
                if (!int.TryParse(Convert.ToString(numberObject), out amount) || amount == 0)
                    continue;

                int current;
                bonuses.TryGetValue(ability, out current);
                bonuses[ability] = current + amount;
            }
        }

        private static void AddDictionaryLines(
            List<string> lines,
            Dictionary<string, int> values,
            string heading)
        {
            if (values.Count == 0)
                return;

            List<string> entries = new List<string>();
            foreach (KeyValuePair<string, int> pair in values)
                entries.Add(pair.Key + " " + FormatSigned(pair.Value));

            entries.Sort(StringComparer.OrdinalIgnoreCase);
            lines.Add(heading + ": " + string.Join(", ", entries.ToArray()));
        }

        private static void AddSavingThrowLine(
            List<string> lines,
            Dictionary<string, int> bonuses)
        {
            if (bonuses.Count == 0)
                return;

            string[] abilities =
            {
                "Strength", "Dexterity", "Constitution",
                "Intelligence", "Wisdom", "Charisma"
            };

            bool allSame = bonuses.Count == abilities.Length;
            int common = 0;

            if (allSame)
            {
                common = bonuses[abilities[0]];
                foreach (string ability in abilities)
                {
                    int value;
                    if (!bonuses.TryGetValue(ability, out value) || value != common)
                    {
                        allSame = false;
                        break;
                    }
                }
            }

            if (allSame)
            {
                lines.Add("Saving throws: " + FormatSigned(common) + " to all");
                return;
            }

            List<string> entries = new List<string>();
            foreach (KeyValuePair<string, int> pair in bonuses)
                entries.Add(pair.Key + " " + FormatSigned(pair.Value));

            entries.Sort(StringComparer.OrdinalIgnoreCase);
            lines.Add("Saving throws: " + string.Join(", ", entries.ToArray()));
        }

        private static string FormatSigned(int value)
        {
            return value > 0 ? "+" + value : value.ToString();
        }

        private static object ReadMember(object target, string name)
        {
            if (target == null)
                return null;

            const BindingFlags flags =
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

            for (Type type = target.GetType(); type != null; type = type.BaseType)
            {
                FieldInfo field = type.GetField(name, flags | BindingFlags.DeclaredOnly);
                if (field != null)
                    return field.GetValue(target);

                PropertyInfo property = type.GetProperty(name, flags | BindingFlags.DeclaredOnly);
                if (property != null &&
                    property.GetIndexParameters().Length == 0 &&
                    property.GetGetMethod(true) != null)
                    return property.GetValue(target, null);
            }

            return null;
        }
    }
}
