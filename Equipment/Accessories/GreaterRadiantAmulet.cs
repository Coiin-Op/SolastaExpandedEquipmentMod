using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SolastaExpandedEquipmentMod
{
    /// <summary>
    /// Native passive-light version of the Amulet of Radiance.
    /// This item uses Solasta's built-in item light-source system and has
    /// no dependency on Unfinished Business.
    /// </summary>
    internal static class GreaterRadiantAmulet
    {
        private const string ItemId = "GreaterAmuletOfRadiance";
        private const string DisplayName = "Greater Amulet of Radiance";

        // Solasta uses 5-foot cells: 18 bright = 90 feet;
        // 12 additional dim = another 60 feet.
        private const int BrightLightCells = 18;
        private const int DimLightCells = 12;
        private const string ActiveSlotName = "NeckSlot";
        private static bool lightSourcePatchInitialized;
        private static bool lightVisualCleanupPatchInitialized;
        private static string lightPrefabAssetGuid;

        internal static bool Register(Database<ItemDefinition> itemDb)
        {
            if (itemDb == null)
                return false;

            // Install this patch before the existing-item fast path. Registration
            // can be requested more than once, and an already-created item must
            // never cause the constructor patch to be skipped.
            if (!InitializeLightSourcePatch())
            {
                Debug.LogError(
                    "[GreaterRadiantAmulet] Could not initialize the native light-source patch.");
                return false;
            }

            if (itemDb.GetElement(ItemId, true) != null)
                return true;

            ItemDefinition amuletTemplate =
                itemDb.GetElement("AmuletOfHealth", true);

            if (amuletTemplate == null || amuletTemplate.GuiPresentation == null)
            {
                Debug.LogError(
                    "[GreaterRadiantAmulet] Amulet of Health template missing.");
                return false;
            }

            ItemDefinition item = UnityEngine.Object.Instantiate(amuletTemplate);
            if (item == null)
                return false;

            item.ForceName(ItemId);
            item.SetUserContentGUID(Guid.NewGuid().ToString());
            item.IsUserContent = true;

            GuiPresentation gui = new GuiPresentation(amuletTemplate.GuiPresentation);
            gui.Title = DisplayName;
            gui.Description =
                "Continuously radiates 90 feet of bright light and an additional " +
                "60 feet of dim light while equipped. The light turns off when " +
                "the amulet is removed.";

            bool configured =
                SetMember(item, "guiPresentation", gui) &&
                SetMember(item, "magical", true) &&
                SetMember(item, "requiresAttunement", false) &&
                SetMember(item, "requiresIdentification", false) &&
                SetEnumMember(item, "itemRarity", "VeryRare") &&
                SetMember(item, "staticProperties", new List<ItemPropertyDescription>()) &&
                SetMember(item, "isUsableDevice", false) &&
                SetMember(item, "usableDeviceDescription", null);

            // The game checks this list before creating RulesetLightSource.
            // Modify the native list directly, matching the game's own builder
            // behavior without referencing or calling Unfinished Business.
            List<string> activeSlots =
                ReadMember(item, "slotsWhereActive") as List<string>;

            if (activeSlots == null)
            {
                configured = configured &&
                    SetMember(item, "slotsWhereActive", new List<string> { ActiveSlotName });
            }
            else
            {
                activeSlots.Clear();
                activeSlots.Add(ActiveSlotName);
            }

            if (!configured)
            {
                Debug.LogError(
                    "[GreaterRadiantAmulet] Could not configure item definition.");
                UnityEngine.Object.Destroy(item);
                return false;
            }

            // The inventory UI unconditionally loads ActiveSpriteReference
            // for an equipped light-source item. Use the amulet's own item icon
            // instead of the Torch icon, so the necklace remains recognizable.
            object amuletSpriteReference =
                ReadMember(amuletTemplate.GuiPresentation, "spriteReference");

            // The property setter creates the native description object.
            item.IsLightSourceItem = true;

            LightSourceItemDescription lightDescription =
                item.LightSourceItemDescription;

            bool lightConfigured =
                lightDescription != null &&
                amuletSpriteReference != null &&
                SetMember(lightDescription, "activeSpriteReference", amuletSpriteReference) &&
                SetEnumMember(lightDescription, "lightSourceType", "Basic") &&
                // Unlike a torch, this item's light is permanent while its native
                // equipped-item light source exists. Equipment lifecycle handles removal.
                SetEnumMember(lightDescription, "durationType", "Permanent") &&
                SetMember(lightDescription, "brightRange", BrightLightCells) &&
                SetMember(lightDescription, "dimAdditionalRange", DimLightCells) &&
                SetMember(lightDescription, "color", Color.white);

            if (!lightConfigured)
            {
                Debug.LogError(
                    "[GreaterRadiantAmulet] Could not configure native light description.");
                UnityEngine.Object.Destroy(item);
                return false;
            }

            itemDb.Add(item);

            bool registered = itemDb.GetElement(ItemId, true) != null;
            if (registered)
            {
                Debug.Log(
                    "[GreaterRadiantAmulet] Registered native passive light: " +
                    "90 ft bright / 60 ft additional dim, permanent duration, active in NeckSlot.");
            }

            return registered;
        }

        private static bool InitializeLightSourcePatch()
        {
            if (lightSourcePatchInitialized && lightVisualCleanupPatchInitialized)
                return true;

            try
            {
                var harmony = new Harmony(
                    "SolastaExpandedEquipmentMod.GreaterRadiantAmuletLightPatch");

                // Give the native light source the same graphics prefab used by
                // Solasta's Light spell. This patch is installed only once.
                if (!lightSourcePatchInitialized)
                {
                    Type lightSourceType = AccessTools.TypeByName("RulesetLightSource");
                    Type itemDefinitionType = AccessTools.TypeByName("ItemDefinition");

                    if (lightSourceType == null || itemDefinitionType == null)
                    {
                        Debug.LogError(
                            "[GreaterRadiantAmulet] Could not find RulesetLightSource or ItemDefinition.");
                        return false;
                    }

                    ConstructorInfo constructor = AccessTools.Constructor(
                        lightSourceType,
                        new[] { itemDefinitionType, typeof(ulong), typeof(ulong) });

                    if (constructor == null)
                    {
                        Debug.LogError(
                            "[GreaterRadiantAmulet] Could not find RulesetLightSource(ItemDefinition, ulong, ulong).");
                        return false;
                    }

                    MethodInfo constructorPostfix = typeof(GreaterRadiantAmulet).GetMethod(
                        nameof(AfterRulesetLightSourceConstructor),
                        BindingFlags.Static | BindingFlags.NonPublic);

                    if (constructorPostfix == null)
                    {
                        Debug.LogError(
                            "[GreaterRadiantAmulet] Could not find light-source constructor postfix.");
                        return false;
                    }

                    harmony.Patch(
                        constructor,
                        postfix: new HarmonyMethod(constructorPostfix));
                    lightSourcePatchInitialized = true;

                    Debug.Log(
                        "[GreaterRadiantAmulet] Native light-source constructor patch active.");
                }

                // The vanilla graphics cleanup deliberately skips every item
                // whose IsLightSourceItem flag is true. That leaves this amulet's
                // character-attached visual in RulesetItemLightSources after the
                // necklace is removed. Clean up only our own item's stale visual
                // after the game's normal inventory-light refresh has completed.
                if (!lightVisualCleanupPatchInitialized)
                {
                    Type graphicsManagerType =
                        AccessTools.TypeByName("GraphicsCharacterFactoryManager");

                    MethodInfo cleanupTarget = graphicsManagerType == null
                        ? null
                        : AccessTools.Method(
                            graphicsManagerType,
                            "CheckLightSource_Inventory",
                            new[] { typeof(GraphicsCharacterHero), typeof(RulesetInventory) });

                    MethodInfo cleanupPostfix = typeof(GreaterRadiantAmulet).GetMethod(
                        nameof(AfterCheckLightSourceInventory),
                        BindingFlags.Static | BindingFlags.NonPublic);

                    if (cleanupTarget == null || cleanupPostfix == null)
                    {
                        Debug.LogError(
                            "[GreaterRadiantAmulet] Could not find the native inventory light-source refresh method or its cleanup postfix.");
                        return false;
                    }

                    harmony.Patch(
                        cleanupTarget,
                        postfix: new HarmonyMethod(cleanupPostfix));
                    lightVisualCleanupPatchInitialized = true;

                    Debug.Log(
                        "[GreaterRadiantAmulet] Targeted character-light visual cleanup patch active.");
                }

                return lightSourcePatchInitialized && lightVisualCleanupPatchInitialized;
            }
            catch (Exception ex)
            {
                Debug.LogError(
                    "[GreaterRadiantAmulet] Light-source patch initialization failed: " + ex);
                return false;
            }
        }

        private static void AfterCheckLightSourceInventory(
            object __instance, object[] __args)
        {
            try
            {
                if (__args == null || __args.Length < 2)
                    return;

                GraphicsCharacterHero graphicsCharacterHero =
                    __args[0] as GraphicsCharacterHero;
                RulesetInventory rulesetInventory = __args[1] as RulesetInventory;

                if (graphicsCharacterHero == null || rulesetInventory == null)
                    return;

                Dictionary<RulesetItem, GameObject> trackedLights =
                    graphicsCharacterHero.RulesetItemLightSources;

                if (trackedLights == null || trackedLights.Count == 0)
                    return;

                List<RulesetItem> staleAmuletVisuals = new List<RulesetItem>();

                foreach (KeyValuePair<RulesetItem, GameObject> entry in trackedLights)
                {
                    RulesetItem item = entry.Key;
                    if (item == null || item.ItemDefinition == null ||
                        !string.Equals(
                            item.ItemDefinition.Name,
                            ItemId,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    bool stillInActiveLightSlot = false;

                    foreach (RulesetInventorySlot slot in rulesetInventory.EnumerateAllSlots(
                        considerContainers: false,
                        sortByDisplayArmorSortingIndex: false,
                        considerProxy: true))
                    {
                        if (slot == null || slot.EquipedItem != item ||
                            slot.ConfigSlot || slot.SlotTypeDefinition == null ||
                            !slot.SlotTypeDefinition.CanDisplayLight)
                        {
                            continue;
                        }

                        List<string> activeSlots = item.ItemDefinition.SlotsWhereActive;
                        string slotName = slot.Name;

                        if (activeSlots != null && activeSlots.Contains(slotName))
                        {
                            stillInActiveLightSlot = true;
                            break;
                        }
                    }

                    if (!stillInActiveLightSlot)
                    {
                        if (entry.Value != null)
                            UnityEngine.Object.Destroy(entry.Value);

                        staleAmuletVisuals.Add(item);
                    }
                }

                for (int i = 0; i < staleAmuletVisuals.Count; i++)
                    trackedLights.Remove(staleAmuletVisuals[i]);

                if (staleAmuletVisuals.Count > 0)
                {
                    Debug.Log(
                        "[GreaterRadiantAmulet] Removed " + staleAmuletVisuals.Count +
                        " stale character light visual(s) after the amulet was unequipped.");
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning(
                    "[GreaterRadiantAmulet] Targeted character-light visual cleanup failed: " + ex);
            }
        }

        private static void AfterRulesetLightSourceConstructor(
            object __instance, object[] __args)
        {
            try
            {
                if (__instance == null || __args == null || __args.Length == 0)
                    return;

                object itemDefinition = __args[0];
                string itemName = ReadMember(itemDefinition, "name") as string;

                if (!string.Equals(itemName, ItemId, StringComparison.OrdinalIgnoreCase))
                    return;

                string assetGuid = GetNativeLightPrefabAssetGuid();
                if (string.IsNullOrEmpty(assetGuid))
                {
                    Debug.LogError(
                        "[GreaterRadiantAmulet] Could not read GraphicsPrefabAssetGUID from the native Light spell.");
                    return;
                }

                if (!SetMember(__instance, "assetGUID", assetGuid))
                {
                    Debug.LogError(
                        "[GreaterRadiantAmulet] Could not set RulesetLightSource.assetGUID.");
                    return;
                }

                Debug.Log(
                    "[GreaterRadiantAmulet] Assigned native Light graphics prefab to Greater Amulet light source.");
            }
            catch (Exception ex)
            {
                Debug.LogWarning(
                    "[GreaterRadiantAmulet] Could not configure constructed light source: " + ex);
            }
        }

        private static string GetNativeLightPrefabAssetGuid()
        {
            if (!string.IsNullOrEmpty(lightPrefabAssetGuid))
                return lightPrefabAssetGuid;

            Database<SpellDefinition> spellDb =
                DatabaseRepository.GetDatabase<SpellDefinition>();

            SpellDefinition lightSpell =
                spellDb != null ? spellDb.GetElement("Light", true) : null;

            if (lightSpell == null || lightSpell.EffectDescription == null)
                return null;

            IList forms =
                ReadMember(lightSpell.EffectDescription, "effectForms") as IList;

            if (forms == null || forms.Count == 0)
                return null;

            for (int i = 0; i < forms.Count; i++)
            {
                object effectForm = forms[i];
                string formType = Convert.ToString(
                    ReadMember(effectForm, "formType"));

                if (!string.Equals(
                    formType, "LightSource", StringComparison.OrdinalIgnoreCase))
                    continue;

                object lightForm =
                    ReadMember(effectForm, "lightSourceForm");

                string guid =
                    ReadMember(lightForm, "graphicsPrefabAssetGUID") as string;

                if (!string.IsNullOrEmpty(guid))
                {
                    lightPrefabAssetGuid = guid;
                    Debug.Log(
                        "[GreaterRadiantAmulet] Retrieved native Light graphics prefab GUID.");
                    return lightPrefabAssetGuid;
                }
            }

            return null;
        }

        private static object ReadMember(object target, string name)
        {
            if (target == null || string.IsNullOrEmpty(name))
                return null;

            const BindingFlags flags =
                BindingFlags.Instance |
                BindingFlags.Public |
                BindingFlags.NonPublic;

            string propertyName =
                char.ToUpperInvariant(name[0]) + name.Substring(1);

            for (Type type = target.GetType(); type != null; type = type.BaseType)
            {
                FieldInfo field = type.GetField(
                    name, flags | BindingFlags.DeclaredOnly);

                if (field != null)
                    return field.GetValue(target);

                PropertyInfo property = type.GetProperty(
                    propertyName, flags | BindingFlags.DeclaredOnly);

                if (property != null && property.GetIndexParameters().Length == 0)
                    return property.GetValue(target, null);
            }

            return null;
        }

        private static bool SetMember(object target, string name, object value)
        {
            if (target == null || string.IsNullOrEmpty(name))
                return false;

            const BindingFlags flags =
                BindingFlags.Instance |
                BindingFlags.Public |
                BindingFlags.NonPublic;

            string propertyName =
                char.ToUpperInvariant(name[0]) + name.Substring(1);

            for (Type type = target.GetType(); type != null; type = type.BaseType)
            {
                FieldInfo field = type.GetField(
                    name, flags | BindingFlags.DeclaredOnly);

                if (field != null)
                {
                    if (field.IsInitOnly)
                        return false;

                    field.SetValue(target, value);
                    return true;
                }

                PropertyInfo property = type.GetProperty(
                    propertyName, flags | BindingFlags.DeclaredOnly);

                if (property != null &&
                    property.GetIndexParameters().Length == 0 &&
                    property.GetSetMethod(true) != null)
                {
                    property.SetValue(target, value, null);
                    return true;
                }
            }

            return false;
        }

        private static bool SetEnumMember(object target, string name, string value)
        {
            object current = ReadMember(target, name);
            Type enumType = current == null ? null : current.GetType();

            if (enumType == null || !enumType.IsEnum)
                return false;

            try
            {
                return SetMember(target, name, Enum.Parse(enumType, value, true));
            }
            catch
            {
                return false;
            }
        }
    }
}
