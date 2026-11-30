using System.Collections.Generic;
using UnityModManagerNet;

namespace SolastaExpandedEquipmentMod
{
    /// <summary>Magical and enhanced variants of the base-game Padded Leather armor.</summary>
    public static class PaddedArmor
    {
        public static bool Register(Database<ItemDefinition> itemDb, UnityModManager.ModEntry mod)
        {
            ItemDefinition armor = itemDb == null ? null : itemDb.GetElement("PaddedLeather", true);
            if (armor == null || armor.ArmorDescription == null ||
                armor.GuiPresentation == null || armor.ItemPresentation == null)
            {
                if (mod != null)
                    mod.Logger.Warning("[SolastaExpandedEquipmentMod] Could not find the base Padded Leather armor template.");
                return false;
            }

            string sourceId = armor.Name;
            int baseArmorClass = armor.ArmorDescription.ArmorClassValue;
            bool success = true;

            // Straight +1/+2/+3 magical padded armor.
            success &= RegisterArmorBonus(itemDb, sourceId, baseArmorClass, 1);
            success &= RegisterArmorBonus(itemDb, sourceId, baseArmorClass, 2);
            success &= RegisterArmorBonus(itemDb, sourceId, baseArmorClass, 3);

            // Light-armor Dexterity variants.
            success &= RegisterDexterity(itemDb, sourceId, baseArmorClass, 1);
            success &= RegisterDexterity(itemDb, sourceId, baseArmorClass, 2);
            success &= RegisterDexterity(itemDb, sourceId, baseArmorClass, 3);

            // Flat damage reduction variants, matching the other light armors.
            success &= RegisterDamageProtection(itemDb, sourceId, baseArmorClass, "Piercing", "DamagePiercing", 1);
            success &= RegisterDamageProtection(itemDb, sourceId, baseArmorClass, "Piercing", "DamagePiercing", 2);
            success &= RegisterDamageProtection(itemDb, sourceId, baseArmorClass, "Slashing", "DamageSlashing", 1);
            success &= RegisterDamageProtection(itemDb, sourceId, baseArmorClass, "Slashing", "DamageSlashing", 2);
            success &= RegisterDamageProtection(itemDb, sourceId, baseArmorClass, "Bludgeoning", "DamageBludgeoning", 1);
            success &= RegisterDamageProtection(itemDb, sourceId, baseArmorClass, "Bludgeoning", "DamageBludgeoning", 2);

            // Useful light-armor enchantments and spell-granting variants.
            success &= ArmorEnchantmentFactory.RegisterSharedSpellVariant(
                itemDb, "PaddedLeatherPlus1OfFreeMovement", "Padded Leather +1 of Free Movement",
                1, "Rare", "FreedomOfMovement", 3, sourceId, sourceId, baseArmorClass);
            success &= ArmorEnchantmentFactory.RegisterSharedSpellVariant(
                itemDb, "PaddedLeatherPlus1OfKnock", "Thief's Padded Leather +1 of Knock",
                1, "Rare", "Knock", 0, sourceId, sourceId, baseArmorClass);
            success &= ArmorEnchantmentFactory.RegisterSharedSpellVariant(
                itemDb, "PaddedLeatherPlus1OfFly", "Thief's Padded Leather +1 of Flight",
                1, "Rare", "Fly", 0, sourceId, sourceId, baseArmorClass);
            success &= ArmorEnchantmentFactory.RegisterSharedSpellVariant(
                itemDb, "PaddedLeatherPlus1OfTongues", "Spy's Padded Leather +1 of Tongues",
                1, "Rare", "Tongues", 0, sourceId, sourceId, baseArmorClass);
            success &= ArmorEnchantmentFactory.RegisterSharedSpellVariant(
                itemDb, "PaddedLeatherPlus1OfInvisibility", "Spy's Padded Leather +1 of Invisibility",
                1, "Rare", "Invisibility", 0, sourceId, sourceId, baseArmorClass);

            success &= RegisterArchery(itemDb, sourceId, baseArmorClass, 1);
            success &= RegisterArchery(itemDb, sourceId, baseArmorClass, 2);

            return success;
        }

        private static bool RegisterArmorBonus(
            Database<ItemDefinition> itemDb, string sourceId, int baseArmorClass, int tier)
        {
            string id = "PaddedLeatherPlus" + tier;
            string title = "Padded Leather +" + tier;
            return ArmorEnchantmentFactory.RegisterPassiveVariant(
                itemDb, id, title, tier,
                tier == 1 ? "Uncommon" : tier == 2 ? "Rare" : "VeryRare",
                new List<FeatureDefinition>(), sourceId, sourceId, baseArmorClass, false);
        }

        private static bool RegisterDexterity(
            Database<ItemDefinition> itemDb, string sourceId, int baseArmorClass, int tier)
        {
            string id = "PaddedLeatherPlus" + tier + "Dexterity";
            FeatureDefinitionAttributeModifier dexterity =
                ArmorEnchantmentFactory.CreateAttributeModifier(
                    id + "Bonus", "Dexterity", "Add", tier);

            return ArmorEnchantmentFactory.RegisterPassiveVariant(
                itemDb, id, "Padded Leather +" + tier + " Dexterity",
                tier, tier == 1 ? "Uncommon" : tier == 2 ? "Rare" : "VeryRare",
                new List<FeatureDefinition> { dexterity }, sourceId, sourceId, baseArmorClass);
        }

        private static bool RegisterDamageProtection(
            Database<ItemDefinition> itemDb, string sourceId, int baseArmorClass,
            string damageName, string damageType, int tier)
        {
            string id = "PaddedLeatherPlus" + tier + "Of" + damageName + "Protection";
            string title = "Padded Leather +" + tier + " vs. " + damageName + " Damage";
            FeatureDefinitionDamageAffinity reduction =
                ArmorEnchantmentFactory.CreateFlatDamageReduction(
                    id + "DamageReduction", damageType, tier);

            return ArmorEnchantmentFactory.RegisterPassiveVariant(
                itemDb, id, title, tier, tier == 1 ? "Uncommon" : "Rare",
                new List<FeatureDefinition> { reduction }, sourceId, sourceId, baseArmorClass);
        }

        private static bool RegisterArchery(
            Database<ItemDefinition> itemDb, string sourceId, int baseArmorClass, int tier)
        {
            string id = "PaddedLeatherPlus" + tier + "OfArchery";
            FeatureDefinitionAttributeModifier dexterity =
                ArmorEnchantmentFactory.CreateAttributeModifier(
                    id + "DexterityBonus", "Dexterity", "Additive", tier);
            List<FeatureDefinitionProficiency> bowProficiencies =
                StuddedLeatherArmor.CreateLongAndShortBowProficiencies(id + "BowProficiency", itemDb);

            if (dexterity == null || bowProficiencies == null || bowProficiencies.Count < 2)
                return false;

            List<FeatureDefinition> features = new List<FeatureDefinition> { dexterity };
            features.AddRange(bowProficiencies);
            return ArmorEnchantmentFactory.RegisterPassiveVariant(
                itemDb, id,
                "Thief's Padded Leather +" + tier + " of Archery",
                tier, tier == 1 ? "Rare" : "VeryRare", features,
                sourceId, sourceId, baseArmorClass);
        }
    }
}
