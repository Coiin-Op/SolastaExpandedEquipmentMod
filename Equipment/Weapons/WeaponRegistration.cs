using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEngine;

namespace SolastaExpandedEquipmentMod
{
    public static class WeaponRegistration
    {
        public static bool Register()
        {
            bool defenderSwordsRegistered = DefenderSwords.Register();

            // DAGGER ISOLATION: only Fey Slayer Dagger has a confirmed clean startup.
            // Keep creature-family, magical, and Quickness dagger groups disabled for now.
            const bool ENABLE_CREATURE_FAMILY_DAGGERS = true;
            const bool ENABLE_FEY_SLAYER_DAGGER = true;
            const bool ENABLE_MAGICAL_DAGGERS = true;
            const bool ENABLE_QUICKNESS_DAGGER = true;

            const bool ENABLE_SCIMITAR_FAMILY_SLAYER = true;
            const bool ENABLE_MAGICAL_SCIMITARS = true;
            const bool ENABLE_ADVANCED_SCIMITARS = true;

            bool dartsRegistered = WeaponFactory.RegisterDarts();
            bool aspNestRegistered = WeaponFactory.RegisterAspNestDart();
            bool longswordRegistered =
                WeaponFactory.RegisterBeastSlayerLongsword();
            bool creatureFamilyLongswordsRegistered =
                WeaponFactory.RegisterCreatureFamilySlayerLongswords();
            bool creatureFamilyShortswordsRegistered =
                WeaponFactory.RegisterCreatureFamilySlayerShortswords();
            bool creatureFamilyDaggersRegistered =
                !ENABLE_CREATURE_FAMILY_DAGGERS ||
                WeaponFactory.RegisterCreatureFamilySlayerDaggers();
            bool magicalLongswordsRegistered =
                WeaponFactory.RegisterMagicalLongswords();
            bool magicalShortswordsRegistered =
                WeaponFactory.RegisterMagicalShortswords();
            bool advancedLongswordsRegistered =
                WeaponFactory.RegisterAdvancedLongswords();
            bool advancedShortswordsRegistered =
                WeaponFactory.RegisterAdvancedShortswords();
            bool scimitarFamilyRegistered =
                !ENABLE_SCIMITAR_FAMILY_SLAYER ||
                WeaponFactory.RegisterCreatureFamilySlayerScimitars();
            bool magicalScimitarsRegistered =
                !ENABLE_MAGICAL_SCIMITARS ||
                WeaponFactory.RegisterMagicalScimitars();
            bool advancedScimitarsRegistered =
                !ENABLE_ADVANCED_SCIMITARS ||
                WeaponFactory.RegisterAdvancedScimitars();
            bool creatureFamilyRapiersRegistered =
                WeaponFactory.RegisterCreatureFamilySlayerRapiers();
            bool magicalRapiersRegistered =
                WeaponFactory.RegisterMagicalRapiers();
            bool advancedRapiersRegistered =
                WeaponFactory.RegisterAdvancedRapiers();
            bool creatureFamilyGreatswordsRegistered =
                WeaponFactory.RegisterCreatureFamilySlayerGreatswords();
            bool magicalGreatswordsRegistered =
                WeaponFactory.RegisterMagicalGreatswords();
            bool advancedGreatswordsRegistered =
                WeaponFactory.RegisterAdvancedGreatswords();
            bool creatureFamilyKatanasRegistered =
                WeaponFactory.RegisterCreatureFamilySlayerKatanas();
            bool magicalKatanasRegistered =
                WeaponFactory.RegisterMagicalKatanas();
            bool advancedKatanasRegistered =
                WeaponFactory.RegisterAdvancedKatanas();
            bool creatureFamilyLongbowsRegistered =
                WeaponFactory.RegisterCreatureFamilySlayerLongbows();
            bool magicalLongbowsRegistered =
                WeaponFactory.RegisterMagicalLongbows();
            bool advancedLongbowsRegistered =
                WeaponFactory.RegisterAdvancedLongbows();
            bool creatureFamilyShortbowsRegistered =
                WeaponFactory.RegisterCreatureFamilySlayerShortbows();
            bool creatureFamilyMacesRegistered = WeaponFactory.RegisterCreatureFamilySlayerMaces();
            bool magicalMacesRegistered = WeaponFactory.RegisterMagicalMaces();
            bool advancedMacesRegistered = WeaponFactory.RegisterAdvancedMaces();
            bool magicalShortbowsRegistered =
                WeaponFactory.RegisterMagicalShortbows();
            bool advancedShortbowsRegistered =
                WeaponFactory.RegisterAdvancedShortbows();
            bool creatureFamilyWarhammersRegistered = WeaponFactory.RegisterCreatureFamilySlayerWarhammers();
            bool magicalWarhammersRegistered = WeaponFactory.RegisterMagicalWarhammers();
            bool advancedWarhammersRegistered = WeaponFactory.RegisterAdvancedWarhammers();
            bool additionalWeaponBatchesRegistered = WeaponFactory.RegisterAdditionalWeaponBatches();
            bool shortswordRegistered =
                WeaponFactory.RegisterBeastSlayerShortsword();
            bool greatswordRegistered =
                WeaponFactory.RegisterBeastSlayerGreatsword();
            bool feyShortswordRegistered =
                WeaponFactory.RegisterFeySlayerShortsword();
            bool feyDaggerRegistered =
                !ENABLE_FEY_SLAYER_DAGGER ||
                WeaponFactory.RegisterFeySlayerDagger();
            bool magicalBowRegistered =
                WeaponFactory.RegisterMagicalSlayerBow();
            bool magicalDaggersRegistered =
                !ENABLE_MAGICAL_DAGGERS ||
                WeaponFactory.RegisterMagicalDaggers();
            bool quicknessDaggerRegistered =
                !ENABLE_QUICKNESS_DAGGER ||
                WeaponFactory.RegisterQuicknessDagger();

            // Begin the Holy Avenger set with a clone of the native +3 longsword.
            bool holyAvengerLongswordRegistered =
                WeaponFactory.RegisterHolyAvengerLongsword();
            bool holyAvengerGreatswordRegistered =
                WeaponFactory.RegisterHolyAvengerGreatsword();
            bool holyAvengerScimitarRegistered =
                WeaponFactory.RegisterHolyAvengerScimitar();
            bool holyAvengerBattleaxeRegistered =
                WeaponFactory.RegisterHolyAvengerBattleaxe();
            bool holyAvengerWarhammerRegistered =
                WeaponFactory.RegisterHolyAvengerWarhammer();
            bool carlRegistered = WeaponFactory.RegisterCarl();

            // Copy every registered custom weapon with a numeric enchantment tier and
            // create its next-rung version. This runs only after all weapon families
            // and special-effect batches have registered, so the copies inherit their
            // existing effects instead of rebuilding them.
            bool tierUpgradesRegistered = RegisterNextTierWeaponCopies();

            ApplyGeneratedWeaponPrices();

            return defenderSwordsRegistered &&
                holyAvengerLongswordRegistered &&
                holyAvengerGreatswordRegistered &&
                holyAvengerScimitarRegistered &&
                holyAvengerBattleaxeRegistered &&
                holyAvengerWarhammerRegistered &&
                carlRegistered &&
                tierUpgradesRegistered &&
                dartsRegistered &&
                aspNestRegistered &&
                longswordRegistered &&
                creatureFamilyLongswordsRegistered &&
                creatureFamilyShortswordsRegistered &&
                creatureFamilyDaggersRegistered &&
                magicalLongswordsRegistered &&
                magicalShortswordsRegistered &&
                advancedLongswordsRegistered &&
                advancedShortswordsRegistered &&
                scimitarFamilyRegistered &&
                magicalScimitarsRegistered &&
                advancedScimitarsRegistered &&
                creatureFamilyRapiersRegistered &&
                magicalRapiersRegistered &&
                advancedRapiersRegistered &&
                creatureFamilyGreatswordsRegistered &&
                magicalGreatswordsRegistered &&
                advancedGreatswordsRegistered &&
                creatureFamilyKatanasRegistered &&
                magicalKatanasRegistered &&
                advancedKatanasRegistered &&
                creatureFamilyLongbowsRegistered &&
                magicalLongbowsRegistered &&
                advancedLongbowsRegistered &&
                creatureFamilyShortbowsRegistered &&
                magicalShortbowsRegistered &&
                advancedShortbowsRegistered &&
                creatureFamilyMacesRegistered &&
                magicalMacesRegistered &&
                advancedMacesRegistered &&
                creatureFamilyWarhammersRegistered &&
                magicalWarhammersRegistered &&
                advancedWarhammersRegistered &&
                additionalWeaponBatchesRegistered &&
                shortswordRegistered &&
                greatswordRegistered &&
                feyShortswordRegistered &&
                feyDaggerRegistered &&
                magicalBowRegistered &&
                magicalDaggersRegistered &&
                quicknessDaggerRegistered;
        }

        private static bool tierUpgradePassCompleted;

        private static bool RegisterNextTierWeaponCopies()
        {
            if (tierUpgradePassCompleted)
                return true;

            Database<ItemDefinition> itemDb = DatabaseRepository.GetDatabase<ItemDefinition>();
            Database<FeatureDefinitionAttackModifier> featureDb =
                DatabaseRepository.GetDatabase<FeatureDefinitionAttackModifier>();

            if (itemDb == null || featureDb == null)
            {
                Debug.LogError("[Solasta Expanded Equipment] Cannot create next-tier weapon copies: item or attack-modifier database is unavailable.");
                return false;
            }

            string[] weaponPrefixes =
            {
                "Longsword", "Shortsword", "Scimitar", "Rapier", "Greatsword", "Katana",
                "Longbow", "Shortbow", "Dagger", "Mace", "Warhammer", "Greataxe", "Maul",
                "Battleaxe", "Handaxe", "Halberd", "Pike", "LongMace", "Morningstar",
                "Quarterstaff", "Javelin", "Spear", "Arrow", "Bolt", "Dart"
            };

            // Take a snapshot before adding anything. That prevents a newly-created
            // +2 copy from being picked up again and immediately turned into +3.
            List<ItemDefinition> sourceItems = new List<ItemDefinition>();
            foreach (ItemDefinition item in itemDb.GetAllElements())
            {
                if (item == null || !item.IsUserContent || !item.IsWeapon ||
                    string.IsNullOrEmpty(item.Name) || item.GuiPresentation == null)
                    continue;

                if (!IsGeneratedWeaponId(item.Name, weaponPrefixes))
                    continue;

                if (!Regex.IsMatch(item.Name, "Plus[1-3]", RegexOptions.IgnoreCase))
                    continue;

                sourceItems.Add(item);
            }

            int registered = 0;
            int alreadyPresent = 0;
            int skippedWithoutModifier = 0;
            int failed = 0;

            foreach (ItemDefinition source in sourceItems)
            {
                string upgradedId = UpgradeTierText(source.Name, "Plus");
                if (string.IsNullOrEmpty(upgradedId) || upgradedId == source.Name)
                {
                    skippedWithoutModifier++;
                    continue;
                }

                if (itemDb.GetElement(upgradedId, true) != null)
                {
                    alreadyPresent++;
                    continue;
                }

                bool created;
                bool result = TryRegisterNextTierCopy(itemDb, featureDb, source, upgradedId, out created);
                if (!result)
                    failed++;
                else if (created)
                    registered++;
                else
                    skippedWithoutModifier++;
            }

            // Never rerun in the same session, even after a failed item. This avoids
            // accidentally treating a partially generated copy as a fresh source tier.
            tierUpgradePassCompleted = true;

            Debug.Log("[Solasta Expanded Equipment] Next-tier weapon copy pass: " +
                registered + " created, " + alreadyPresent + " already present, " +
                skippedWithoutModifier + " skipped, " + failed + " failed.");

            return failed == 0;
        }

        private static bool TryRegisterNextTierCopy(
            Database<ItemDefinition> itemDb,
            Database<FeatureDefinitionAttackModifier> featureDb,
            ItemDefinition source,
            string upgradedId,
            out bool created)
        {
            created = false;
            ItemDefinition upgraded = null;
            try
            {
                upgraded = UnityEngine.Object.Instantiate(source);
                if (upgraded == null)
                    return false;

                upgraded.ForceName(upgradedId);
                upgraded.SetUserContentGUID(Guid.NewGuid().ToString());
                upgraded.IsUserContent = true;

                GuiPresentation presentation = new GuiPresentation(source.GuiPresentation);
                presentation.Title = UpgradeTierText(presentation.Title, "+");
                presentation.Description = UpgradeTierText(presentation.Description, "+");

                if (!SetRegistrationMember(upgraded, "guiPresentation", presentation))
                {
                    Debug.LogError("[Solasta Expanded Equipment] Could not update the presentation for next-tier copy " + upgradedId + ".");
                    UnityEngine.Object.Destroy(upgraded);
                    return false;
                }

                List<ItemPropertyDescription> properties = upgraded.StaticProperties;
                if (properties == null || properties.Count == 0)
                {
                    Debug.LogWarning("[Solasta Expanded Equipment] Skipping " + source.Name + ": no static properties were available to copy.");
                    UnityEngine.Object.Destroy(upgraded);
                    return true;
                }

                Dictionary<FeatureDefinitionAttackModifier, FeatureDefinitionAttackModifier> copiedModifiers =
                    new Dictionary<FeatureDefinitionAttackModifier, FeatureDefinitionAttackModifier>();
                int modifiersUpgraded = 0;

                foreach (ItemPropertyDescription property in properties)
                {
                    if (property == null)
                        continue;

                    FeatureDefinitionAttackModifier sourceModifier =
                        ReadRegistrationMember(property, "FeatureDefinition") as FeatureDefinitionAttackModifier;
                    if (sourceModifier == null)
                        continue;

                    FeatureDefinitionAttackModifier upgradedModifier;
                    if (!copiedModifiers.TryGetValue(sourceModifier, out upgradedModifier))
                    {
                        upgradedModifier = UnityEngine.Object.Instantiate(sourceModifier);
                        if (upgradedModifier == null)
                        {
                            Debug.LogError("[Solasta Expanded Equipment] Could not clone attack modifier for " + upgradedId + ".");
                            UnityEngine.Object.Destroy(upgraded);
                            return false;
                        }

                        upgradedModifier.ForceName(upgradedId + "AttackModifier" + modifiersUpgraded);
                        upgradedModifier.SetUserContentGUID(Guid.NewGuid().ToString());
                        upgradedModifier.IsUserContent = true;

                        object attackMethod = ReadRegistrationMember(sourceModifier, "attackRollModifierMethod");
                        object damageMethod = ReadRegistrationMember(sourceModifier, "damageRollModifierMethod");
                        object attackValue = ReadRegistrationMember(sourceModifier, "attackRollModifier");
                        object damageValue = ReadRegistrationMember(sourceModifier, "damageRollModifier");

                        if (attackMethod == null || damageMethod == null ||
                            !string.Equals(attackMethod.ToString(), "FlatValue", StringComparison.Ordinal) ||
                            !string.Equals(damageMethod.ToString(), "FlatValue", StringComparison.Ordinal) ||
                            !(attackValue is int) || !(damageValue is int))
                        {
                            Debug.LogWarning("[Solasta Expanded Equipment] Could not safely raise non-flat attack modifier on " + source.Name + ".");
                            UnityEngine.Object.Destroy(upgradedModifier);
                            continue;
                        }

                        if (!SetRegistrationMember(upgradedModifier, "attackRollModifier", (int)attackValue + 1) ||
                            !SetRegistrationMember(upgradedModifier, "damageRollModifier", (int)damageValue + 1))
                        {
                            Debug.LogError("[Solasta Expanded Equipment] Could not raise both attack and damage values for " + upgradedId + ".");
                            UnityEngine.Object.Destroy(upgradedModifier);
                            UnityEngine.Object.Destroy(upgraded);
                            return false;
                        }

                        if (sourceModifier.GuiPresentation != null)
                        {
                            GuiPresentation modifierPresentation =
                                new GuiPresentation(sourceModifier.GuiPresentation);
                            modifierPresentation.Title = UpgradeTierText(modifierPresentation.Title, "+");
                            modifierPresentation.Description = UpgradeTierText(modifierPresentation.Description, "+");
                            if (!SetRegistrationMember(upgradedModifier, "guiPresentation", modifierPresentation))
                            {
                                Debug.LogError("[Solasta Expanded Equipment] Could not update attack modifier presentation for " + upgradedId + ".");
                                UnityEngine.Object.Destroy(upgradedModifier);
                                UnityEngine.Object.Destroy(upgraded);
                                return false;
                            }
                        }

                        FeatureDefinitionAttackModifier existingModifier =
                            featureDb.GetElement(upgradedModifier.Name, true);
                        if (existingModifier == null)
                            featureDb.Add(upgradedModifier);

                        copiedModifiers[sourceModifier] = upgradedModifier;
                        modifiersUpgraded++;
                    }

                    if (upgradedModifier != null &&
                        !SetRegistrationMember(property, "featureDefinition", upgradedModifier))
                    {
                        Debug.LogError("[Solasta Expanded Equipment] Could not attach upgraded attack modifier to " + upgradedId + ".");
                        UnityEngine.Object.Destroy(upgraded);
                        return false;
                    }
                }

                if (modifiersUpgraded == 0)
                {
                    Debug.LogWarning("[Solasta Expanded Equipment] Skipping " + source.Name + ": no flat attack/damage modifier could be safely copied.");
                    UnityEngine.Object.Destroy(upgraded);
                    return true;
                }

                itemDb.Add(upgraded);
                if (itemDb.GetElement(upgradedId, true) == null)
                {
                    Debug.LogError("[Solasta Expanded Equipment] Next-tier weapon registration verification failed for " + upgradedId + ".");
                    return false;
                }

                created = true;
                Debug.Log("[Solasta Expanded Equipment] Created next-tier copy " + upgradedId +
                    " from " + source.Name + " with " + modifiersUpgraded +
                    " attack modifier(s) increased by +1. Existing on-hit weapon effects were preserved.");
                return true;
            }
            catch (Exception ex)
            {
                if (upgraded != null)
                    UnityEngine.Object.Destroy(upgraded);
                Debug.LogError("[Solasta Expanded Equipment] Next-tier copy failed for " + source.Name + ": " + ex);
                return false;
            }
        }

        private static string UpgradeTierText(string value, string marker)
        {
            if (string.IsNullOrEmpty(value))
                return value;

            if (marker == "Plus")
            {
                return Regex.Replace(value, @"Plus([1-3])", match =>
                {
                    int tier = int.Parse(match.Groups[1].Value);
                    return "Plus" + (tier + 1);
                }, RegexOptions.IgnoreCase);
            }

            return Regex.Replace(value, @"\+([1-3])", match =>
            {
                int tier = int.Parse(match.Groups[1].Value);
                return "+" + (tier + 1);
            });
        }

        private static object ReadRegistrationMember(object target, string memberName)
        {
            if (target == null)
                return null;

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            for (Type current = target.GetType(); current != null; current = current.BaseType)
            {
                FieldInfo field = current.GetField(memberName, flags | BindingFlags.DeclaredOnly);
                if (field != null)
                    return field.GetValue(target);

                PropertyInfo property = current.GetProperty(memberName, flags | BindingFlags.DeclaredOnly);
                if (property != null && property.GetIndexParameters().Length == 0 &&
                    property.GetGetMethod(true) != null)
                    return property.GetValue(target, null);
            }

            return null;
        }

        private static bool SetRegistrationMember(object target, string memberName, object value)
        {
            if (target == null)
                return false;

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            for (Type current = target.GetType(); current != null; current = current.BaseType)
            {
                FieldInfo field = current.GetField(memberName, flags | BindingFlags.DeclaredOnly);
                if (field != null)
                {
                    if (field.IsInitOnly)
                        return false;
                    field.SetValue(target, value);
                    return true;
                }

                PropertyInfo property = current.GetProperty(memberName, flags | BindingFlags.DeclaredOnly);
                if (property != null && property.GetIndexParameters().Length == 0 &&
                    property.GetSetMethod(true) != null)
                {
                    property.SetValue(target, value, null);
                    return true;
                }
            }

            return false;
        }

        private static void ApplyGeneratedWeaponPrices()
        {
            Database<ItemDefinition> itemDb = DatabaseRepository.GetDatabase<ItemDefinition>();
            if (itemDb == null)
                return;

            string[] weaponPrefixes =
            {
                "Longsword", "Shortsword", "Scimitar", "Rapier", "Greatsword", "Katana",
                "Longbow", "Shortbow", "Dagger", "Mace", "Warhammer", "Greataxe", "Maul", "Battleaxe",
                "Handaxe", "Halberd", "Pike", "LongMace", "Morningstar", "Quarterstaff",
                "Javelin", "Spear", "Arrow", "Bolt", "Dart", "BeastSlayer", "FeySlayer",
                "MagicalSlayer", "Quickness"
            };

            foreach (ItemDefinition item in itemDb.GetAllElements())
            {
                if (item == null || !item.IsUserContent || !item.IsWeapon ||
                    string.IsNullOrEmpty(item.Name) || !IsGeneratedWeaponId(item.Name, weaponPrefixes))
                    continue;

                int priceGp = GetGeneratedWeaponPriceGp(item.Name);
                int[] costs = item.Costs;
                if (costs == null || costs.Length < 5)
                    continue;

                // Costs are ordered Platinum, Gold, Electrum, Silver, Copper.
                // Keep the full value in gold so merchant display rounds predictably.
                for (int i = 0; i < costs.Length; i++)
                    costs[i] = 0;
                costs[1] = priceGp;
            }
        }

        private static bool IsGeneratedWeaponId(string itemId, string[] weaponPrefixes)
        {
            bool knownFamily = false;
            foreach (string prefix in weaponPrefixes)
            {
                if (itemId.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase))
                {
                    knownFamily = true;
                    break;
                }
            }

            if (!knownFamily)
                return false;

            return itemId.IndexOf("Plus", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                   itemId.IndexOf("Vs", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                   itemId.IndexOf("Slayer", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                   itemId.IndexOf("Quickness", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static int GetGeneratedWeaponPriceGp(string itemId)
        {
            string id = itemId.ToLowerInvariant();

            // These are the strongest on-hit effects and should be the rarest,
            // most expensive items in the current weapon batches.
            if (id.Contains("curse")) return 2000;
            if (id.Contains("petrification")) return 1800;
            if (id.Contains("mindnumbing") || id.Contains("feeblemind")) return 1700;
            if (id.Contains("blindness")) return 1600;

            if (id.Contains("quickness")) return 1200;
            if (id.Contains("demonicinfluence")) return 1100;
            if (id.Contains("slow")) return 800;

            if (id.Contains("ofacid") || id.Contains("offire") || id.Contains("oflightning") ||
                id.Contains("ofcold") || id.Contains("ofpoison") || id.Contains("ofwilting") ||
                id.Contains("oflight") || id.Contains("ofboomin"))
                return 300;

            if (id.Contains("ofbane")) return 450;
            if (id.Contains("ofweakening") || id.Contains("ofpower")) return 500;

            if (id.Contains("vs") && id.Contains("plus4")) return 1200;
            if (id.Contains("vs") && id.Contains("plus3")) return 800;
            if (id.Contains("vs") && id.Contains("plus2")) return 500;
            if (id.Contains("vs") && id.Contains("plus1")) return 200;

            if (id.Contains("plus4")) return 1500;
            if (id.Contains("plus3")) return 1000;
            if (id.Contains("plus2")) return 600;
            if (id.Contains("plus1")) return 200;

            return 200;
        }
    }
}
