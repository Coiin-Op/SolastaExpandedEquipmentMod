using System;
using System.Collections.Generic;
using System.Reflection;
using UnityModManagerNet;
using UnityEngine;

namespace SolastaExpandedEquipmentMod
{
    /// <summary>
    /// Registers Wizard, Sorcerer, and Warlock armor in the seven Noble clothing
    /// colorways. Every new item is cloned from an already-registered class item,
    /// preserving its armor rules, properties, charges, spells, and special features.
    /// Only the visual and display presentation is changed.
    /// </summary>
    public static class WizardAdventuringGarb
    {
        private const string LogPrefix = "[SolastaExpandedEquipmentMod][Noble Garb] ";
        private static bool appearanceDiagnosticLogged;

        private sealed class ArmorFamily
        {
            public string ItemPrefix;
            public string DisplayName;
        }

        private static readonly ArmorFamily[] ArmorFamilies =
        {
            new ArmorFamily
            {
                ItemPrefix = "WizardsAdventuringGarb",
                DisplayName = "Wizard's Adventuring Garb"
            },
            new ArmorFamily
            {
                ItemPrefix = "SorcerersArmor",
                DisplayName = "Sorcerer's Armor"
            },
            new ArmorFamily
            {
                ItemPrefix = "WarlocksArmor",
                DisplayName = "Warlock's Armor"
            }
        };

        private static readonly string[] NobleColors =
        {
            "Cherry",
            "Green",
            "Orange",
            "Pink",
            "Purple",
            "Red",
            "Silver"
        };

        public static bool Register(
            Database<ItemDefinition> itemDb,
            UnityModManager.ModEntry mod)
        {
            if (itemDb == null || mod == null)
                return false;

            LogAppearanceDiagnostics(itemDb, mod);

            bool success = true;
            int baseVariantCount = 0;
            int enchantedVariantCount = 0;

            foreach (ArmorFamily family in ArmorFamilies)
            {
                // Gather the original special variants once per class. The newly
                // created color copies do not match the uncolored source prefix.
                List<ItemDefinition> specialSources = FindSpecialArmorVariants(
                    itemDb, family.ItemPrefix);

                foreach (string color in NobleColors)
                {
                    string appearanceId = "ClothesNoble_Valley_" + color;
                    ItemDefinition appearanceSource = itemDb.GetElement(appearanceId, true);

                    if (appearanceSource == null ||
                        appearanceSource.GuiPresentation == null ||
                        appearanceSource.ItemPresentation == null)
                    {
                        mod.Logger.Warning(
                            LogPrefix + "Missing Noble appearance source: " + appearanceId);
                        success = false;
                        continue;
                    }

                    // The ordinary +1, +2, and +3 versions are the foundation
                    // for each class/color combination.
                    for (int tier = 1; tier <= 3; tier++)
                    {
                        string sourceId = family.ItemPrefix + "Plus" + tier;
                        ItemDefinition tierSource = itemDb.GetElement(sourceId, true);
                        string itemId = family.ItemPrefix + color + "Plus" + tier;

                        if (tierSource == null)
                        {
                            mod.Logger.Warning(
                                LogPrefix + "Missing tier source " + sourceId +
                                "; could not create " + itemId + ".");
                            success = false;
                            continue;
                        }

                        string itemTitle = family.DisplayName + " (" + color + ") +" + tier;
                        if (RegisterColoredCopy(itemDb, mod, color,
                                appearanceSource, tierSource, itemId, itemTitle))
                        {
                            baseVariantCount++;
                        }
                        else
                        {
                            success = false;
                        }
                    }

                    // Copy every already-registered special enchantment for this
                    // class as well (Brilliance, Deep Pockets, Wizardry/Sorcery,
                    // resistances, spell powers, and any future "Of..." variants).
                    foreach (ItemDefinition specialSource in specialSources)
                    {
                        string sourceId = GetItemId(specialSource);
                        if (string.IsNullOrEmpty(sourceId))
                            continue;

                        string suffix = sourceId.Substring(family.ItemPrefix.Length);
                        string itemId = family.ItemPrefix + color + suffix;

                        string sourceTitle = specialSource.GuiPresentation == null
                            ? null
                            : specialSource.GuiPresentation.Title;
                        string itemTitle = BuildColoredTitle(
                            family.DisplayName, color, sourceTitle, sourceId);

                        if (RegisterColoredCopy(itemDb, mod, color,
                                appearanceSource, specialSource, itemId, itemTitle))
                        {
                            enchantedVariantCount++;
                        }
                        else
                        {
                            success = false;
                        }
                    }
                }
            }

            mod.Logger.Log(
                LogPrefix + "Registration pass complete. Base tier color variants=" +
                baseVariantCount + "; special enchantment color variants=" +
                enchantedVariantCount + "; Success=" + success + ".");
            return success;
        }


        // One-time, read-only comparison of the vanilla clothing definitions.
        // This deliberately logs presentation metadata only; it does not modify
        // any item or influence the registration result.
        private static void LogAppearanceDiagnostics(
            Database<ItemDefinition> itemDb,
            UnityModManager.ModEntry mod)
        {
            if (appearanceDiagnosticLogged || itemDb == null || mod == null)
                return;

            appearanceDiagnosticLogged = true;
            mod.Logger.Log(LogPrefix + "===== APPEARANCE DIAGNOSTIC BEGIN =====");

            string[] inspectIds =
            {
                "ClothesNoble",
                "ClothesNoble_Valley",
                "ClothesNoble_Valley_Cherry",
                "ClothesCommon",
                "ClothesCommon_Valley",
                "ClothesWizard",
                "SorcererArmor",
                "Warlock_Armor"
            };

            foreach (string id in inspectIds)
            {
                ItemDefinition item = itemDb.GetElement(id, true);
                if (item == null)
                {
                    mod.Logger.Warning(LogPrefix + "DIAG missing definition: " + id);
                    continue;
                }

                mod.Logger.Log(LogPrefix + "DIAG ITEM " + id +
                    " | Name=" + GetItemId(item) +
                    " | ArmorType=" + (item.ArmorDescription == null
                        ? "<none>" : item.ArmorDescription.ArmorType));

                DumpDiagnosticMembers(mod, id + ".ItemPresentation",
                    item.ItemPresentation, false);
                DumpDiagnosticMembers(mod, id + ".ItemDefinition",
                    item, true);
            }

            int underclothingNameMatches = 0;
            foreach (ItemDefinition candidate in itemDb.GetAllElements())
            {
                if (candidate == null)
                    continue;

                string id = GetItemId(candidate);
                if (string.IsNullOrEmpty(id))
                    continue;

                if (id.IndexOf("under", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    underclothingNameMatches++;
                    mod.Logger.Log(LogPrefix + "DIAG UNDER-NAMED DEFINITION " + id);
                }
            }

            mod.Logger.Log(LogPrefix + "DIAG under-name matches=" +
                underclothingNameMatches);
            mod.Logger.Log(LogPrefix + "===== APPEARANCE DIAGNOSTIC END =====");
        }

        private static void DumpDiagnosticMembers(
            UnityModManager.ModEntry mod,
            string label,
            object instance,
            bool filterMembers)
        {
            if (instance == null)
            {
                mod.Logger.Log(LogPrefix + "DIAG " + label + "=<null>");
                return;
            }

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public |
                                       BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);

            for (Type type = instance.GetType(); type != null; type = type.BaseType)
            {
                FieldInfo[] fields;
                try { fields = type.GetFields(flags); }
                catch { continue; }

                foreach (FieldInfo field in fields)
                {
                    if (filterMembers && !IsAppearanceMember(field.Name))
                        continue;
                    if (!seen.Add("F:" + field.Name))
                        continue;

                    try
                    {
                        mod.Logger.Log(LogPrefix + "DIAG " + label + "." +
                            field.Name + "=" + FormatDiagnosticValue(field.GetValue(instance)));
                    }
                    catch (Exception ex)
                    {
                        mod.Logger.Log(LogPrefix + "DIAG " + label + "." +
                            field.Name + "=<read failed: " + ex.GetType().Name + ">");
                    }
                }

                PropertyInfo[] properties;
                try { properties = type.GetProperties(flags); }
                catch { continue; }

                foreach (PropertyInfo property in properties)
                {
                    if (property.GetIndexParameters().Length != 0 ||
                        property.GetGetMethod(true) == null)
                        continue;
                    if (filterMembers && !IsAppearanceMember(property.Name))
                        continue;
                    if (!seen.Add("P:" + property.Name))
                        continue;

                    try
                    {
                        mod.Logger.Log(LogPrefix + "DIAG " + label + "." +
                            property.Name + "=" +
                            FormatDiagnosticValue(property.GetValue(instance, null)));
                    }
                    catch (Exception ex)
                    {
                        mod.Logger.Log(LogPrefix + "DIAG " + label + "." +
                            property.Name + "=<read failed: " + ex.GetType().Name + ">");
                    }
                }
            }
        }

        private static bool IsAppearanceMember(string name)
        {
            if (string.IsNullOrEmpty(name))
                return false;

            string[] keywords =
            {
                "armor", "under", "cloth", "model", "visual", "address",
                "asset", "body", "torso", "slot", "prefab", "appearance"
            };

            foreach (string keyword in keywords)
            {
                if (name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }

            return false;
        }

        private static string FormatDiagnosticValue(object value)
        {
            if (value == null)
                return "<null>";

            if (value is string || value.GetType().IsPrimitive || value.GetType().IsEnum)
                return value.ToString();

            return "<" + value.GetType().FullName + ">";
        }

        private static List<ItemDefinition> FindSpecialArmorVariants(
            Database<ItemDefinition> itemDb,
            string itemPrefix)
        {
            List<ItemDefinition> matches = new List<ItemDefinition>();
            string specialPrefix = itemPrefix + "Plus";

            foreach (ItemDefinition candidate in itemDb.GetAllElements())
            {
                if (candidate == null || candidate.ArmorDescription == null ||
                    candidate.GuiPresentation == null || candidate.ItemPresentation == null)
                    continue;

                string candidateId = GetItemId(candidate);
                if (string.IsNullOrEmpty(candidateId) ||
                    !candidateId.StartsWith(specialPrefix, StringComparison.Ordinal))
                    continue;

                // Base tier definitions have no "Of" suffix. Only copy the
                // named enchanted variants here; the base tiers were handled above.
                int suffixStart = specialPrefix.Length;
                if (candidateId.IndexOf("Of", suffixStart, StringComparison.Ordinal) < 0)
                    continue;

                matches.Add(candidate);
            }

            return matches;
        }

        private static string GetItemId(ItemDefinition item)
        {
            if (item == null)
                return null;

            return !string.IsNullOrWhiteSpace(item.Name) ? item.Name : item.name;
        }

        private static string BuildColoredTitle(
            string familyName,
            string color,
            string sourceTitle,
            string sourceId)
        {
            if (!string.IsNullOrWhiteSpace(sourceTitle) &&
                sourceTitle.StartsWith(familyName, StringComparison.Ordinal))
            {
                return familyName + " (" + color + ")" +
                    sourceTitle.Substring(familyName.Length);
            }

            // The fallback retains the source identifier's distinguishing suffix
            // rather than flattening all enchanted items to the same display name.
            string marker = "Plus";
            int plusIndex = sourceId.IndexOf(marker, StringComparison.Ordinal);
            string suffix = plusIndex >= 0
                ? sourceId.Substring(plusIndex + marker.Length)
                : sourceId;

            return familyName + " (" + color + ") +" + suffix;
        }

        private static bool RegisterColoredCopy(
            Database<ItemDefinition> itemDb,
            UnityModManager.ModEntry mod,
            string color,
            ItemDefinition appearanceSource,
            ItemDefinition sourceItem,
            string itemId,
            string itemTitle)
        {
            try
            {
                if (itemDb.GetElement(itemId, true) != null)
                {
                    mod.Logger.Log(LogPrefix + "Already registered: " + itemTitle);
                    return true;
                }

                if (sourceItem == null || sourceItem.ArmorDescription == null ||
                    sourceItem.GuiPresentation == null || sourceItem.ItemPresentation == null)
                {
                    mod.Logger.Warning(
                        LogPrefix + "Source item is incomplete; could not create " + itemTitle + ".");
                    return false;
                }

                ItemDefinition item = UnityEngine.Object.Instantiate(sourceItem);
                if (item == null)
                {
                    mod.Logger.Error(LogPrefix + "Could not clone source item for " + itemTitle + ".");
                    return false;
                }

                item.ForceName(itemId);
                item.SetUserContentGUID(Guid.NewGuid().ToString());
                item.IsUserContent = true;

                // Noble color clothing uses one shared model addressable and a
                // separate color-specific material. For example:
                //   ArmorAddressableName = ClothesNoble_Valley
                //   CustomArmorMaterial  = ClothesNoble_Valley_Cherry
                // Keep those two values separate. Replacing the model addressable
                // with the color definition ID makes the renderer choose the wrong
                // asset and loses the complete Noble outfit appearance.
                ItemPresentation itemPresentation =
                    new ItemPresentation(appearanceSource.ItemPresentation);

                string armorAddressableName =
                    appearanceSource.ItemPresentation.ArmorAddressableName;
                string customArmorMaterial =
                    appearanceSource.ItemPresentation.CustomArmorMaterial;
                bool useArmorAddressableName =
                    appearanceSource.ItemPresentation.UseArmorAddressableName;
                bool useCustomArmorMaterial =
                    appearanceSource.ItemPresentation.UseCustomArmorMaterial;
                bool genderSpecific =
                    appearanceSource.ItemPresentation.IsArmorAddressableNameGenderSpecific;

                string expectedMaterial = GetItemId(appearanceSource);
                if (!useArmorAddressableName ||
                    string.IsNullOrWhiteSpace(armorAddressableName) ||
                    !useCustomArmorMaterial ||
                    !string.Equals(customArmorMaterial, expectedMaterial,
                        StringComparison.Ordinal))
                {
                    mod.Logger.Error(
                        LogPrefix + "Noble appearance definition has an unexpected model/material setup: " +
                        expectedMaterial + " | UseArmorAddressable=" + useArmorAddressableName +
                        " | Addressable=" + armorAddressableName +
                        " | UseCustomArmorMaterial=" + useCustomArmorMaterial +
                        " | CustomArmorMaterial=" + customArmorMaterial);
                    UnityEngine.Object.Destroy(item);
                    return false;
                }

                bool visualConfigured =
                    ArmorFactory.SetField(itemPresentation,
                        "useArmorAddressableName", useArmorAddressableName) &&
                    ArmorFactory.SetField(itemPresentation,
                        "armorAddressableName", armorAddressableName) &&
                    ArmorFactory.SetField(itemPresentation,
                        "isArmorAddressableNameGenderSpecific", genderSpecific) &&
                    ArmorFactory.SetField(itemPresentation,
                        "useCustomArmorMaterial", useCustomArmorMaterial) &&
                    ArmorFactory.SetField(itemPresentation,
                        "customArmorMaterial", customArmorMaterial) &&
                    ArmorFactory.SetField(itemPresentation,
                        "ignoreCustomArmorMaterialOnCommonClothes",
                        appearanceSource.ItemPresentation.IgnoreCustomArmorMaterialOnCommonClothes) &&
                    ArmorFactory.SetField(item, "itemPresentation", itemPresentation);

                // Use the Noble color definition for the inventory icon, while
                // retaining the enchanted source item's custom title and description.
                // The item itself was cloned from sourceItem, so its armor rules,
                // features, powers, charges, and other mechanics remain unchanged.
                bool hasNobleIcon =
                    appearanceSource.GuiPresentation != null &&
                    appearanceSource.GuiPresentation.SpriteReference != null;

                GuiPresentation guiPresentation = new GuiPresentation(
                    hasNobleIcon
                        ? appearanceSource.GuiPresentation
                        : sourceItem.GuiPresentation);
                guiPresentation.Title = itemTitle;
                guiPresentation.Description =
                    (string.IsNullOrWhiteSpace(sourceItem.GuiPresentation.Description)
                        ? itemTitle + "."
                        : sourceItem.GuiPresentation.Description) +
                    " Noble " + color + " colorway.";

                if (!hasNobleIcon)
                {
                    mod.Logger.Warning(
                        LogPrefix + "Noble icon unavailable for " +
                        GetItemId(appearanceSource) +
                        "; source armor icon retained for " + itemTitle + ".");
                }

                bool guiConfigured = ArmorFactory.SetField(
                    item, "guiPresentation", guiPresentation);

                if (!visualConfigured || !guiConfigured)
                {
                    mod.Logger.Error(
                        LogPrefix + "Could not configure visual or GUI presentation for " +
                        itemTitle + ".");
                    UnityEngine.Object.Destroy(item);
                    return false;
                }

                itemDb.Add(item);

                if (itemDb.GetElement(itemId, true) == null)
                {
                    mod.Logger.Error(
                        LogPrefix + "Registration verification failed: " + itemTitle);
                    return false;
                }

                mod.Logger.Log(
                    LogPrefix + "Registered " + itemTitle +
                    " | Source=" + GetItemId(sourceItem) +
                    " | Appearance=" + GetItemId(appearanceSource) +
                    " | UseArmorAddressable=" + item.ItemPresentation.UseArmorAddressableName +
                    " | Addressable=" + item.ItemPresentation.ArmorAddressableName +
                    " | UseCustomArmorMaterial=" + item.ItemPresentation.UseCustomArmorMaterial +
                    " | CustomArmorMaterial=" + item.ItemPresentation.CustomArmorMaterial);
                return true;
            }
            catch (Exception ex)
            {
                mod.Logger.Error(
                    LogPrefix + "Failed to register " + itemTitle + ": " + ex);
                return false;
            }
        }
    }
}
