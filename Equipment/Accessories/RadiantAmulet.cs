using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace SolastaExpandedEquipmentMod
{
    public static class RadiantAmulet
    {
        private const string ItemId = "AmuletOfRadiance";
        private const string DisplayName = "Amulet of Radiance";

        private const string CustomSpellId = "SEERadiantAmuletLight";
        private const string CustomLightFeatureId = "FeatureAmuletOfRadianceLight";

        // Solasta uses 5-foot cells.
        private const int BrightLightCells = 18; // 90 feet
        private const int DimLightCells = 12;    // Additional 60 feet

        public static bool Register(Database<ItemDefinition> itemDb)
        {
            if (itemDb == null)
                return false;

            if (itemDb.GetElement(ItemId, true) != null)
                return true;

            Database<SpellDefinition> spellDb =
                DatabaseRepository.GetDatabase<SpellDefinition>();

            if (spellDb == null)
                return false;

            ItemDefinition amuletTemplate =
                itemDb.GetElement("AmuletOfHealth", true);

            if (amuletTemplate == null ||
                amuletTemplate.GuiPresentation == null)
            {
                Debug.LogError(
                    "[RadiantAmulet] Amulet template missing.");
                return false;
            }

            SpellDefinition lightSpell =
                CreateAtWillLightSpell(spellDb);

            if (lightSpell == null)
                return false;

            Database<FeatureDefinitionLightSource> lightSourceDb =
                DatabaseRepository.GetDatabase<FeatureDefinitionLightSource>();

            FeatureDefinitionLightSource passiveLightFeature =
                CreatePassiveLightFeature(lightSourceDb, lightSpell);

            if (passiveLightFeature == null)
                return false;

            ItemPropertyDescription lightProperty =
                CreateLightSourceProperty(amuletTemplate, passiveLightFeature);

            if (lightProperty == null)
                return false;

            UsableDeviceDescription device =
                CreateAtWillLightDevice(itemDb, lightSpell);

            if (device == null)
                return false;

            ItemDefinition item =
                UnityEngine.Object.Instantiate(amuletTemplate);

            if (item == null)
                return false;

            item.ForceName(ItemId);
            item.SetUserContentGUID(Guid.NewGuid().ToString());
            item.IsUserContent = true;

            GuiPresentation gui =
                new GuiPresentation(amuletTemplate.GuiPresentation);

            gui.Title = DisplayName;
            gui.Description =
                "Continuously radiates 90 feet of bright light and " +
                "an additional 60 feet of dim light while equipped. " +
                "The wearer can also cast its special Light spell at will.";

            bool configured =
                SetMember(item, "guiPresentation", gui) &&
                SetMember(item, "magical", true) &&
                SetMember(item, "requiresAttunement", false) &&
                SetMember(item, "requiresIdentification", false) &&
                SetEnumMember(item, "itemRarity", "VeryRare") &&

                // Replace the Amulet of Health bonus with passive illumination.
                SetMember(item, "staticProperties",
                    new List<ItemPropertyDescription> { lightProperty }) &&

                // Give the amulet its native at-will spell action.
                SetMember(item, "isUsableDevice", true) &&
                SetMember(item, "usableDeviceDescription", device) &&

                // Keep it a necklace, never a torch.
                SetMember(item, "isLightSourceItem", false) &&
                SetMember(item, "lightSourceItemDefinition", null);

            if (!configured)
            {
                Debug.LogError(
                    "[RadiantAmulet] Could not configure the amulet.");
                UnityEngine.Object.Destroy(item);
                return false;
            }

            itemDb.Add(item);

            bool registered =
                itemDb.GetElement(ItemId, true) != null;

            if (registered)
            {
                Debug.Log(
                    "[RadiantAmulet] Amulet of Radiance registered " +
                    "with passive light and at-will fallback: " +
                    "90 ft bright / 60 ft additional dim.");
            }

            return registered;
        }

        private static FeatureDefinitionLightSource CreatePassiveLightFeature(
            Database<FeatureDefinitionLightSource> lightSourceDb,
            SpellDefinition lightSpell)
        {
            if (lightSourceDb == null || lightSpell == null)
            {
                Debug.LogError(
                    "[RadiantAmulet] Light-source feature database or spell missing.");
                return null;
            }

            FeatureDefinitionLightSource template =
                lightSourceDb.GetElement("LightSourceFireElemental", true);

            if (template == null || template.GuiPresentation == null)
            {
                Debug.LogError(
                    "[RadiantAmulet] Native light-source feature template missing.");
                return null;
            }

            FeatureDefinitionLightSource feature =
                lightSourceDb.GetElement(CustomLightFeatureId, true);

            bool isNew = feature == null;

            if (isNew)
            {
                feature = UnityEngine.Object.Instantiate(template);

                if (feature == null)
                    return null;

                feature.ForceName(CustomLightFeatureId);
                feature.SetUserContentGUID(Guid.NewGuid().ToString());
                feature.IsUserContent = true;
            }

            object configuredLightForm =
                CreateConfiguredLightSourceForm(lightSpell);

            if (configuredLightForm == null ||
                !SetMember(feature, "lightSourceForm", configuredLightForm))
            {
                Debug.LogError(
                    "[RadiantAmulet] Could not configure passive light-source form.");
                return null;
            }

            GuiPresentation presentation =
                new GuiPresentation(template.GuiPresentation);

            presentation.Title = DisplayName;
            presentation.Description =
                "Continuously emits 90 feet of bright light and an " +
                "additional 60 feet of dim light while equipped.";

            if (!SetMember(feature, "guiPresentation", presentation))
            {
                Debug.LogError(
                    "[RadiantAmulet] Could not configure passive light presentation.");
                return null;
            }

            if (isNew)
                lightSourceDb.Add(feature);

            FeatureDefinitionLightSource registered =
                lightSourceDb.GetElement(CustomLightFeatureId, true);

            if (registered == null)
            {
                Debug.LogError(
                    "[RadiantAmulet] Passive light feature registration failed.");
                return null;
            }

            Debug.Log(
                "[RadiantAmulet] Passive light feature registered: " +
                "90 ft bright / 60 ft additional dim.");

            return registered;
        }

        private static object CreateConfiguredLightSourceForm(
            SpellDefinition lightSpell)
        {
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
                    formType,
                    "LightSource",
                    StringComparison.OrdinalIgnoreCase))
                    continue;

                object originalLightForm =
                    ReadMember(effectForm, "lightSourceForm");

                object lightForm =
                    ShallowClone(originalLightForm);

                if (lightForm == null)
                    return null;

                bool rangesConfigured =
                    SetMember(lightForm, "brightRange", BrightLightCells) &&
                    SetMember(lightForm, "dimAdditionalRange", DimLightCells);

                return rangesConfigured ? lightForm : null;
            }

            Debug.LogError(
                "[RadiantAmulet] Custom Light spell has no LightSource effect form.");
            return null;
        }

        private static ItemPropertyDescription CreateLightSourceProperty(
            ItemDefinition amuletTemplate,
            FeatureDefinitionLightSource lightFeature)
        {
            if (amuletTemplate == null || lightFeature == null)
                return null;

            IList templateProperties =
                ReadMember(amuletTemplate, "staticProperties") as IList;

            if (templateProperties == null || templateProperties.Count == 0 ||
                !(templateProperties[0] is ItemPropertyDescription templateProperty))
            {
                Debug.LogError(
                    "[RadiantAmulet] Amulet template has no property to clone.");
                return null;
            }

            ItemPropertyDescription property =
                new ItemPropertyDescription(templateProperty);

            bool configured =
                SetEnumMember(property, "type", "Feature") &&
                SetMember(property, "featureDefinition", lightFeature) &&
                SetMember(property, "conditionDefinition", null) &&
                SetMember(property, "appliesOnItemOnly", false);

            if (!configured)
            {
                Debug.LogError(
                    "[RadiantAmulet] Could not configure passive light item property.");
                return null;
            }

            return property;
        }

        private static SpellDefinition CreateAtWillLightSpell(
            Database<SpellDefinition> spellDb)
        {
            if (spellDb == null)
                return null;

            SpellDefinition baseSpell =
                spellDb.GetElement("Light", true);

            if (baseSpell == null ||
                baseSpell.EffectDescription == null ||
                baseSpell.GuiPresentation == null)
            {
                Debug.LogError(
                    "[RadiantAmulet] Native Light spell missing.");
                return null;
            }

            SpellDefinition spell =
                spellDb.GetElement(CustomSpellId, true);

            bool isNew = spell == null;

            if (isNew)
            {
                spell =
                    UnityEngine.Object.Instantiate(baseSpell);

                if (spell == null)
                    return null;

                spell.ForceName(CustomSpellId);
                spell.SetUserContentGUID(Guid.NewGuid().ToString());
                spell.IsUserContent = true;
            }

            // Copy the native Light spell effect.
            EffectDescription effect =
                new EffectDescription();

            effect.Copy(baseSpell.EffectDescription);

            IList forms =
                ReadMember(effect, "effectForms") as IList;

            if (forms == null || forms.Count == 0)
                return null;

            bool foundLightForm = false;

            for (int i = 0; i < forms.Count; i++)
            {
                object originalForm = forms[i];

                string formType = Convert.ToString(
                    ReadMember(originalForm, "formType"));

                if (!string.Equals(
                    formType,
                    "LightSource",
                    StringComparison.OrdinalIgnoreCase))
                    continue;

                // Clone both objects so the normal Light spell
                // remains completely unchanged.
                object effectForm =
                    ShallowClone(originalForm);

                object originalLight =
                    ReadMember(effectForm, "lightSourceForm");

                object lightForm =
                    ShallowClone(originalLight);

                if (effectForm == null || lightForm == null)
                    return null;

                bool rangesConfigured =
                    SetMember(lightForm,
                        "brightRange", BrightLightCells) &&
                    SetMember(lightForm,
                        "dimAdditionalRange", DimLightCells);

                if (!rangesConfigured)
                {
                    Debug.LogError(
                        "[RadiantAmulet] Could not set light radius.");
                    return null;
                }

                if (!SetMember(
                    effectForm, "lightSourceForm", lightForm))
                    return null;

                forms[i] = effectForm;
                foundLightForm = true;
                break;
            }

            if (!foundLightForm)
            {
                Debug.LogError(
                    "[RadiantAmulet] Light spell has no LightSource form.");
                return null;
            }

            if (!SetMember(spell, "effectDescription", effect))
                return null;

            GuiPresentation presentation =
                new GuiPresentation(baseSpell.GuiPresentation);

            presentation.Title = "Amulet Light";
            presentation.Description =
                "Creates 90 feet of bright light and an additional " +
                "60 feet of dim light for one hour.";

            if (!SetMember(spell, "guiPresentation", presentation))
                return null;

            if (isNew)
                spellDb.Add(spell);

            SpellDefinition registered =
                spellDb.GetElement(CustomSpellId, true);

            if (registered == null)
            {
                Debug.LogError(
                    "[RadiantAmulet] Custom Light spell registration failed.");
                return null;
            }

            Debug.Log(
                "[RadiantAmulet] Custom Light spell configured: " +
                "90 ft bright / 60 ft additional dim.");

            return registered;
        }

        private static UsableDeviceDescription CreateAtWillLightDevice(
            Database<ItemDefinition> itemDb,
            SpellDefinition spell)
        {
            if (itemDb == null || spell == null)
                return null;

            // Use a base-game scroll as the device-function template.
            ItemDefinition template =
                itemDb.GetElement("ScrollMagicMissile", true);

            if (template == null ||
                template.UsableDeviceDescription == null ||
                template.UsableDeviceDescription.DeviceFunctions == null ||
                template.UsableDeviceDescription.DeviceFunctions.Count == 0)
            {
                Debug.LogError(
                    "[RadiantAmulet] Native spell-device template missing.");
                return null;
            }

            UsableDeviceDescription baseDevice =
                template.UsableDeviceDescription;

            UsableDeviceDescription device =
                new UsableDeviceDescription(baseDevice);

            device.DeviceFunctions.Clear();

            DeviceFunctionDescription function =
                new DeviceFunctionDescription(
                    baseDevice.DeviceFunctions[0]);

            // ByFunction + AtWill means no charge pool and no daily limit.
            bool configured =
                SetEnumMember(device, "usage", "ByFunction") &&
                // The template is a scroll. Remove its Scroll tag so UB
                // does not classify this amulet as a merchant scroll.
                SetMember(device, "usableDeviceTags", new List<string>()) &&

                SetEnumMember(function, "type", "Spell") &&
                SetMember(function, "spellDefinition", spell) &&
                SetMember(function, "featureDefinitionPower", null) &&
                SetEnumMember(function, "parentUsage", "ByFunction") &&
                SetEnumMember(function, "useAffinity", "AtWill") &&
                SetMember(function, "useAmount", 1) &&
                SetEnumMember(function, "rechargeRate", "Dawn") &&
                SetMember(
                    function,
                    "durationType",
                    spell.EffectDescription.DurationType) &&
                SetMember(function, "canOverchargeSpell", false);

            if (!configured)
            {
                Debug.LogError(
                    "[RadiantAmulet] Could not configure at-will casting.");
                return null;
            }

            device.DeviceFunctions.Add(function);

            return device;
        }

        private static object ShallowClone(object source)
        {
            if (source == null)
                return null;

            for (Type type = source.GetType();
                 type != null;
                 type = type.BaseType)
            {
                MethodInfo method = type.GetMethod(
                    "MemberwiseClone",
                    BindingFlags.Instance |
                    BindingFlags.NonPublic |
                    BindingFlags.DeclaredOnly);

                if (method != null)
                    return method.Invoke(source, null);
            }

            return null;
        }

        private static object ReadMember(
            object target, string name)
        {
            if (target == null)
                return null;

            const BindingFlags flags =
                BindingFlags.Instance |
                BindingFlags.Public |
                BindingFlags.NonPublic;

            string propertyName =
                char.ToUpperInvariant(name[0]) + name.Substring(1);

            for (Type type = target.GetType();
                 type != null;
                 type = type.BaseType)
            {
                FieldInfo field = type.GetField(
                    name, flags | BindingFlags.DeclaredOnly);

                if (field != null)
                    return field.GetValue(target);

                PropertyInfo property = type.GetProperty(
                    propertyName, flags | BindingFlags.DeclaredOnly);

                if (property != null &&
                    property.GetIndexParameters().Length == 0)
                    return property.GetValue(target, null);
            }

            return null;
        }

        private static bool SetMember(
            object target, string name, object value)
        {
            if (target == null)
                return false;

            const BindingFlags flags =
                BindingFlags.Instance |
                BindingFlags.Public |
                BindingFlags.NonPublic;

            string propertyName =
                char.ToUpperInvariant(name[0]) + name.Substring(1);

            for (Type type = target.GetType();
                 type != null;
                 type = type.BaseType)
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

        private static bool SetEnumMember(
            object target, string name, string value)
        {
            object current = ReadMember(target, name);
            Type enumType =
                current == null ? null : current.GetType();

            if (enumType == null || !enumType.IsEnum)
                return false;

            try
            {
                return SetMember(
                    target,
                    name,
                    Enum.Parse(enumType, value, true));
            }
            catch
            {
                return false;
            }
        }
    }
}