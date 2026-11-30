using System;
using System.Collections.Generic;
using System.Linq;
using UnityModManagerNet;

namespace SolastaExpandedEquipmentMod
{
    /// <summary>
    /// Captures item definitions created by this mod and adds them to existing
    /// campaign merchants that already sell the same equipment category.
    /// </summary>
    internal static class CampaignMerchantStock
    {
        private const string SharedCustomItemsKey =
            "Solasta.CampaignCustomItemIds.v1";

        private static readonly HashSet<string> distributedItemIds =
            new HashSet<string>(StringComparer.Ordinal);

        private sealed class MerchantProfile
        {
            internal MerchantDefinition Definition;
            internal bool Documents;
            internal bool Ammunition;
            internal bool Armor;
            internal bool MeleeWeapons;
            internal bool RangedWeapons;
            internal bool MagicalAmmunition;
            internal bool MagicalArmor;
            internal bool MagicalMeleeWeapons;
            internal bool MagicalRangedWeapons;
            internal bool MagicalEquipment;
            internal bool EquipmentSlots;
            internal bool UsableDevices;
            internal bool Food;
            internal bool Tools;
            internal readonly HashSet<string> MerchantCategories =
                new HashSet<string>(StringComparer.Ordinal);
        }

        private static readonly string[] RangedWeaponTypes =
        {
            "LightCrossbowType", "HeavyCrossbowType", "ShortbowType",
            "LongbowType", "DartType"
        };

        private static readonly string[] EquipmentSlotNames =
        {
            EquipmentDefinitions.SlotTypeBelt,
            EquipmentDefinitions.SlotTypeBack,
            EquipmentDefinitions.SlotTypeFeet,
            EquipmentDefinitions.SlotTypeFinger,
            EquipmentDefinitions.SlotTypeGloves,
            EquipmentDefinitions.SlotTypeHead,
            EquipmentDefinitions.SlotTypeNeck,
            EquipmentDefinitions.SlotTypeShoulders,
            EquipmentDefinitions.SlotTypeWrists
        };

        internal static HashSet<string> SnapshotItemNames()
        {
            Database<ItemDefinition> database =
                DatabaseRepository.GetDatabase<ItemDefinition>();
            if (database == null)
                return null;

            HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
            foreach (ItemDefinition item in database.GetAllElements())
            {
                if (item != null && !string.IsNullOrEmpty(item.Name))
                    names.Add(item.Name);
            }
            return names;
        }

        internal static string[] GetSharedCustomItemNames()
        {
            return GetSharedCustomItemIdSet().ToArray();
        }

        internal static void CaptureNewItems(
            HashSet<string> namesBefore,
            UnityModManager.ModEntry mod)
        {
            if (namesBefore == null)
                return;

            Database<ItemDefinition> itemDatabase =
                DatabaseRepository.GetDatabase<ItemDefinition>();
            if (itemDatabase == null)
                return;

            int captured = 0;
            foreach (ItemDefinition item in itemDatabase.GetAllElements())
            {
                if (item == null || string.IsNullOrEmpty(item.Name) ||
                    namesBefore.Contains(item.Name))
                    continue;

                item.IsUserContent = true;
                GetSharedCustomItemIdSet().Add(item.Name);
                if (distributedItemIds.Add(item.Name))
                    captured++;
            }

            if (captured > 0 && mod != null && mod.Logger != null)
                mod.Logger.Log("[CampaignStock] Captured " + captured +
                    " new custom item definition(s).");
        }

        private static HashSet<string> GetSharedCustomItemIdSet()
        {
            HashSet<string> ids = AppDomain.CurrentDomain.GetData(
                SharedCustomItemsKey) as HashSet<string>;
            if (ids == null)
            {
                ids = new HashSet<string>(StringComparer.Ordinal);
                AppDomain.CurrentDomain.SetData(SharedCustomItemsKey, ids);
            }
            return ids;
        }

        /// <summary>Retries until the merchant database exists, then runs once.</summary>
        internal static bool AddToCampaignMerchants(
            UnityModManager.ModEntry mod)
        {
            if (distributedItemIds.Count == 0)
                return false;

            Database<ItemDefinition> itemDatabase =
                DatabaseRepository.GetDatabase<ItemDefinition>();
            Database<MerchantDefinition> merchantDatabase =
                DatabaseRepository.GetDatabase<MerchantDefinition>();
            if (itemDatabase == null || merchantDatabase == null)
                return false;

            List<MerchantDefinition> merchants = merchantDatabase.GetAllElements()
                .Where(merchant => merchant != null &&
                    merchant.StockUnitDescriptions != null &&
                    merchant.StockUnitDescriptions.Count > 0)
                .ToList();
            if (merchants.Count == 0)
                return false;

            List<MerchantProfile> profiles = merchants
                .Select(BuildProfile)
                .ToList();

            int added = 0;
            int unmatched = 0;
            foreach (string itemId in distributedItemIds)
            {
                ItemDefinition item = itemDatabase.GetElement(itemId, true);
                if (item == null)
                    continue;

                bool matched = false;
                foreach (MerchantProfile profile in profiles)
                {
                    if (!Matches(item, profile) || HasItem(profile.Definition, itemId))
                        continue;

                    StockUnitDescription stock = new StockUnitDescription();
                    stock.Initialize();
                    stock.ItemDefinition = item;
                    stock.StackCount = 1;
                    stock.InitialAmount = 1;
                    stock.MinAmount = 0;
                    stock.MaxAmount = 1;
                    stock.ReassortAmount = 1;
                    stock.ReassortRateType = RuleDefinitions.DurationType.Day;
                    stock.ReassortRateValue = 1;
                    profile.Definition.StockUnitDescriptions.Add(stock);
                    added++;
                    matched = true;
                }

                if (!matched)
                    unmatched++;
            }

            if (mod != null && mod.Logger != null)
                mod.Logger.Log("[CampaignStock] Added " + added +
                    " custom stock entries across " + merchants.Count +
                    " campaign merchants; " + unmatched +
                    " item(s) had no matching merchant category.");

            distributedItemIds.Clear();
            return true;
        }

        private static MerchantProfile BuildProfile(MerchantDefinition merchant)
        {
            MerchantProfile profile = new MerchantProfile();
            profile.Definition = merchant;
            foreach (StockUnitDescription stock in merchant.StockUnitDescriptions)
            {
                ItemDefinition item = stock == null ? null : stock.ItemDefinition;
                if (item == null)
                    continue;

                if (!string.IsNullOrEmpty(item.MerchantCategory))
                    profile.MerchantCategories.Add(item.MerchantCategory);

                profile.Documents |= item.IsDocument;
                profile.Ammunition |= item.IsAmmunition && !item.Magical;
                profile.MagicalAmmunition |= item.IsAmmunition && item.Magical;
                profile.Armor |= item.IsArmor && !item.Magical;
                profile.MagicalArmor |= item.IsArmor && item.Magical;
                profile.MeleeWeapons |= IsMeleeWeapon(item) && !item.Magical;
                profile.RangedWeapons |= IsRangedWeapon(item) && !item.Magical;
                profile.MagicalMeleeWeapons |= IsMeleeWeapon(item) && item.Magical;
                profile.MagicalRangedWeapons |= IsRangedWeapon(item) && item.Magical;
                profile.EquipmentSlots |= HasEquipmentSlot(item);
                profile.UsableDevices |= item.IsUsableDevice;
                profile.Food |= item.IsFood;
                profile.Tools |= item.IsTool;
            }

            int magicalEquipmentCount = merchant.StockUnitDescriptions.Count(stock =>
                stock != null && stock.ItemDefinition != null &&
                stock.ItemDefinition.Magical && HasEquipmentSlot(stock.ItemDefinition));
            profile.MagicalEquipment = magicalEquipmentCount >= 5;
            return profile;
        }

        private static bool Matches(ItemDefinition item, MerchantProfile profile)
        {
            if (item.IsDocument)
                return profile.Documents;

            if (item.IsAmmunition)
                return item.Magical ? profile.MagicalAmmunition : profile.Ammunition;

            if (item.IsArmor)
                return item.Magical ? profile.MagicalArmor : profile.Armor;

            if (item.IsWeapon)
            {
                bool ranged = IsRangedWeapon(item);
                if (item.Magical)
                    return ranged ? profile.MagicalRangedWeapons : profile.MagicalMeleeWeapons;
                return ranged ? profile.RangedWeapons : profile.MeleeWeapons;
            }

            if (HasEquipmentSlot(item))
                return item.Magical ? profile.MagicalEquipment : profile.EquipmentSlots;

            if (!string.IsNullOrEmpty(item.MerchantCategory) &&
                profile.MerchantCategories.Contains(item.MerchantCategory))
                return true;

            return (item.IsUsableDevice && profile.UsableDevices) ||
                   (item.IsFood && profile.Food) ||
                   (item.IsTool && profile.Tools);
        }

        private static bool HasItem(MerchantDefinition merchant, string itemId)
        {
            return merchant.StockUnitDescriptions.Any(stock =>
                stock != null && stock.ItemDefinition != null &&
                string.Equals(stock.ItemDefinition.Name, itemId, StringComparison.Ordinal));
        }

        private static bool IsRangedWeapon(ItemDefinition item)
        {
            return item != null && item.IsWeapon && item.WeaponDescription != null &&
                   RangedWeaponTypes.Contains(item.WeaponDescription.WeaponType);
        }

        private static bool IsMeleeWeapon(ItemDefinition item)
        {
            return item != null && item.IsWeapon && item.WeaponDescription != null &&
                   !RangedWeaponTypes.Contains(item.WeaponDescription.WeaponType);
        }

        private static bool HasEquipmentSlot(ItemDefinition item)
        {
            return item != null && item.SlotTypes != null &&
                   item.SlotTypes.Any(slot => EquipmentSlotNames.Contains(slot));
        }
    }
}

