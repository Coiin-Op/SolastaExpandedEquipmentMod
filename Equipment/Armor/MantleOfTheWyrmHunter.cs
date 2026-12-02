using System.Collections.Generic;
using System.Reflection;
using UnityModManagerNet;

namespace SolastaExpandedEquipmentMod
{
    public static class MantleOfTheWyrmHunter
    {
        public static bool Register(
            Database<ItemDefinition> itemDb,
            UnityModManager.ModEntry mod)
        {
            const string itemId = "MantleOfTheWyrmHunter";
            const string title = "The Mantle of the Wyrm Hunter";
            const string sourceId = "DragonPlateArmor";

            ItemDefinition sourceArmor = itemDb.GetElement(sourceId, true);

            if (sourceArmor == null || sourceArmor.StaticProperties == null)
            {
                if (mod != null)
                    mod.Logger.Error(
                        "[SolastaExpandedEquipmentMod] Could not find Dragon Plate Armor properties for the Mantle.");

                return false;
            }

            // The game's StaticProperties are ItemPropertyDescription objects.
            // Extract their FeatureDefinition objects for the armor factory.
            List<FeatureDefinition> features = new List<FeatureDefinition>();

            foreach (ItemPropertyDescription property in sourceArmor.StaticProperties)
            {
                FeatureDefinition feature =
                    GetMemberValue(property, "featureDefinition") as FeatureDefinition;

                if (feature == null)
                {
                    if (mod != null)
                        mod.Logger.Error(
                            "[SolastaExpandedEquipmentMod] Could not read an original Dragon Plate Armor feature.");

                    return false;
                }

                features.Add(feature);
            }

            FeatureDefinitionDamageAffinity cold =
                ArmorEnchantmentFactory.CreateDamageResistance(
                    itemId + "ColdResistance", "DamageCold");

            FeatureDefinitionDamageAffinity lightning =
                ArmorEnchantmentFactory.CreateDamageResistance(
                    itemId + "LightningResistance", "DamageLightning");

            if (cold == null || lightning == null)
            {
                if (mod != null)
                    mod.Logger.Error(
                        "[SolastaExpandedEquipmentMod] Could not create Mantle cold and lightning resistance features.");

                return false;
            }

            // Give the custom resistance features player-facing names and descriptions.
            // This changes only their tooltip presentation, not their resistance mechanics.
            GuiPresentation coldPresentation = new GuiPresentation(cold.GuiPresentation);
            coldPresentation.Title = "Cold Resistance";
            coldPresentation.Description = "You have resistance to cold damage.";
            cold.GuiPresentation = coldPresentation;

            GuiPresentation lightningPresentation = new GuiPresentation(lightning.GuiPresentation);
            lightningPresentation.Title = "Lightning Resistance";
            lightningPresentation.Description = "You have resistance to lightning damage.";
            lightning.GuiPresentation = lightningPresentation;

            // Preserve all original Dragon Plate features, then add two more.
            features.Add(cold);
            features.Add(lightning);

            bool registered = ArmorEnchantmentFactory.RegisterVariant(
                itemDb,
                itemId,
                title,
                6,
                "Legendary",
                "Legendary dragon-scale plate armor. " +
                "Armor Class 24. Requires Strength 15.",
                features,
                null,
                null,
                0,
                sourceId,
                sourceId,
                18,
                null,
                false,
                true);

            if (mod != null)
            {
                if (registered)
                    mod.Logger.Log(
                        "[SolastaExpandedEquipmentMod] Mantle of the Wyrm Hunter registered successfully.");
                else
                    mod.Logger.Error(
                        "[SolastaExpandedEquipmentMod] Mantle of the Wyrm Hunter registration failed.");
            }

            return registered;
        }

        private static object GetMemberValue(object target, string name)
        {
            if (target == null)
                return null;

            const BindingFlags flags =
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

            for (System.Type type = target.GetType(); type != null; type = type.BaseType)
            {
                FieldInfo field = type.GetField(name, flags | BindingFlags.DeclaredOnly);
                if (field != null)
                    return field.GetValue(target);

                PropertyInfo property = type.GetProperty(name, flags | BindingFlags.DeclaredOnly);
                if (property != null && property.GetIndexParameters().Length == 0)
                    return property.GetValue(target, null);
            }

            return null;
        }
    }
}
