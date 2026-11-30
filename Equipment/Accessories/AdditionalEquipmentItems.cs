using System;
using System.Collections.Generic;
using UnityEngine;

namespace SolastaExpandedEquipmentMod
{
    /// <summary>Additional belts, brooches and circlets.</summary>
    internal static class AdditionalEquipmentItems
    {
        private const string Prefix = "[Solasta Expanded Equipment] ";
        private sealed class DailySpell
        {
            internal readonly string Id, Title;
            internal readonly int Uses;
            internal DailySpell(string id, string title, int uses) { Id = id; Title = title; Uses = uses; }
        }

        internal static bool Register()
        {
            Database<ItemDefinition> db = DatabaseRepository.GetDatabase<ItemDefinition>();
            if (db == null) return false;
            bool ok = true;
            ok &= Add(db, "AthleticBelt", "Athletic Belt", "Uncommon", "BeltSlot", "Grants +5 to Athletics checks.", new[] { Skill("AthleticBeltAthletics", "Athletics", "Strength", 5) }, null, "BeltOfGiantStrength", "BeltOfDwarvenkind");
            ok &= Add(db, "GreaterAthleticBelt", "Greater Athletic Belt", "Rare", "BeltSlot", "Grants +7 to Athletics checks and +1 Strength.", new FeatureDefinition[] { Skill("GreaterAthleticBeltAthletics", "Athletics", "Strength", 7), Attribute("GreaterAthleticBeltStrength", "Strength", 1) }, null, "BeltOfGiantStrength", "BeltOfDwarvenkind");
            ok &= Add(db, "BeltOfSpiderClimbing", "Belt of Spider Climbing", "Rare", "BeltSlot", "Allows the wearer to move on walls while worn.", new[] { WallClimb("BeltSpiderClimb") }, null, "BeltOfGiantStrength", "BeltOfDwarvenkind");
            ok &= Add(db, "GreaterBeltOfDefense", "Greater Belt of Defense", "Rare", "BeltSlot", "Grants +1 AC and reduces bludgeoning, piercing, and slashing damage by 1.", new FeatureDefinition[] { Attribute("GreaterBeltAC", AttributeDefinitions.ArmorClass, 1), Reduction("GreaterBeltBludgeoning", "DamageBludgeoning", 1), Reduction("GreaterBeltPiercing", "DamagePiercing", 1), Reduction("GreaterBeltSlashing", "DamageSlashing", 1) }, null, "BeltOfGiantStrength", "BeltOfDwarvenkind");
            ok &= Add(db, "MasterBeltOfDefense", "Master Belt of Defense", "VeryRare", "BeltSlot", "Grants +2 AC and reduces bludgeoning, piercing, and slashing damage by 2.", new FeatureDefinition[] { Attribute("MasterBeltAC", AttributeDefinitions.ArmorClass, 2), Reduction("MasterBeltBludgeoning", "DamageBludgeoning", 2), Reduction("MasterBeltPiercing", "DamagePiercing", 2), Reduction("MasterBeltSlashing", "DamageSlashing", 2) }, null, "BeltOfGiantStrength", "BeltOfDwarvenkind");
            ok &= Add(db, "BeltOfFlying", "Belt of Flying", "VeryRare", "BeltSlot", "Allows the wearer to cast Fly three times per day. Recharges at dawn.", null, new[] { Spell("Fly", "Fly", 3) }, "BeltOfGiantStrength", "BeltOfDwarvenkind");
            ok &= Add(db, "AcrobaticBelt", "Acrobatic Belt", "Uncommon", "BeltSlot", "Grants +3 to Athletics checks for climbing, +3 to Acrobatics checks, and increases jump distance.", new FeatureDefinition[] { Skill("AcrobaticBeltClimb", "Athletics", "Strength", 3), Skill("AcrobaticBeltAcrobatics", "Acrobatics", "Dexterity", 3), Jump("AcrobaticBeltJump", 3) }, null, "BeltOfGiantStrength", "BeltOfDwarvenkind");
            ok &= Add(db, "GreaterAcrobaticBelt", "Greater Acrobatic Belt", "Rare", "BeltSlot", "Grants +7 to Athletics checks for climbing, +7 to Acrobatics checks, and greatly increases jump distance.", new FeatureDefinition[] { Skill("GreaterAcrobaticBeltClimb", "Athletics", "Strength", 7), Skill("GreaterAcrobaticBeltAcrobatics", "Acrobatics", "Dexterity", 7), Jump("GreaterAcrobaticBeltJump", 7) }, null, "BeltOfGiantStrength", "BeltOfDwarvenkind");
            ok &= Add(db, "BeltOfAnimalHandling", "Belt of Animal Handling", "Uncommon", "BeltSlot", "Grants +5 to Animal Handling checks and allows Calm Emotions to be cast three times per day. Recharges at dawn.", new[] { Skill("BeltAnimalHandling", "AnimalHandling", "Wisdom", 5) }, new[] { Spell("CalmEmotions", "Calm Emotions", 3) }, "BeltOfGiantStrength", "BeltOfDwarvenkind");
            ok &= Add(db, "MirrorBelt", "Mirror Belt", "Rare", "BeltSlot", "Allows the wearer to cast Mirror Image three times per day. Recharges at dawn.", null, new[] { Spell("MirrorImage", "Mirror Image", 3) }, "BeltOfGiantStrength", "BeltOfDwarvenkind");
            ok &= Add(db, "NerklesBelt", "Nerkle's Belt", "Legendary", "BeltSlot", "Allows Jump, Blur, and Wall of Thorns to be cast three times each per day. Recharges at dawn.", null, new[] { Spell("Jump", "Jump", 3), Spell("Blur", "Blur", 3), Spell("WallOfThorns", "Wall of Thorns", 3) }, "BeltOfGiantStrength", "BeltOfDwarvenkind");
            ok &= Add(db, "BlueBelt", "Blue Belt", "Uncommon", "BeltSlot", "Allows the wearer to cast Hold Person three times per day. Recharges at dawn.", null, new[] { Spell("HoldPerson", "Hold Person", 3) }, "BeltOfGiantStrength", "BeltOfDwarvenkind");
            ok &= Add(db, "ManyColoredBelt", "Many-Colored Belt", "Rare", "BeltSlot", "Allows the wearer to cast Hypnotic Pattern three times per day. Recharges at dawn.", null, new[] { Spell("HypnoticPattern", "Hypnotic Pattern", 3) }, "BeltOfGiantStrength", "BeltOfDwarvenkind");
            ok &= Add(db, "BeltOfDeathWard", "Belt of Death Ward", "VeryRare", "BeltSlot", "Allows the wearer to cast Death Ward once per day. Recharges at dawn.", null, new[] { Spell("DeathWard", "Death Ward", 1) }, "BeltOfGiantStrength", "BeltOfDwarvenkind");
            ok &= Add(db, "BeltOfMasculinityFemininity", "Belt of Masculinity/Femininity", "Rare", "BeltSlot", "Changes the wearer's sex once when equipped. The change is permanent.", null, null, "BeltOfGiantStrength", "BeltOfDwarvenkind");

            ok &= Add(db, "BroochOfFireShield", "Brooch of Fire Shield", "Rare", "NeckSlot", "Allows the wearer to cast Fire Shield once per day. Recharges at dawn.", null, new[] { Spell("FireShield", "Fire Shield", 1) }, "BroochOfShielding", "AmuletOfHealth");
            ok &= Add(db, "BroochOfStoneskin", "Brooch of Stoneskin", "Rare", "NeckSlot", "Allows the wearer to cast Stoneskin once per day. Recharges at dawn.", null, new[] { Spell("Stoneskin", "Stoneskin", 1) }, "BroochOfShielding", "AmuletOfHealth");
            ok &= Add(db, "BroochOfTongues", "Brooch of Tongues", "Uncommon", "NeckSlot", "Allows the wearer to cast Tongues twice per day. Recharges at dawn.", null, new[] { Spell("Tongues", "Tongues", 2) }, "BroochOfShielding", "AmuletOfHealth");
            ok &= Add(db, "BroochOfDefense", "Brooch of Defense", "VeryRare", "NeckSlot", "Grants +1 AC and allows the wearer to cast Shield three times per day. Recharges at dawn.", new[] { Attribute("BroochDefenseAC", AttributeDefinitions.ArmorClass, 1) }, new[] { Spell("Shield", "Shield", 3) }, "BroochOfShielding", "AmuletOfHealth");


            ok &= RadiantAmulet.Register(db);
            ok &= GreaterRadiantAmulet.Register(db);

            ok &= Add(db, "CircletOfMigraines", "Circlet of Migraines", "Uncommon", "HeadSlot", "Allows the wearer to cast Phantasmal Force three times per day. Each casting gives the wearer a migraine, reducing Intelligence by 1 for one hour. Recharges at dawn.", null, new[] { Spell("PhantasmalForce", "Phantasmal Force", 3) }, "HeadbandOfIntellect", "CircletOfBlasting");
            ok &= RegisterMigrainesCondition();
            foreach (string ability in new[] { "Strength", "Dexterity", "Constitution", "Intelligence", "Wisdom", "Charisma" })
                ok &= AddCirclet(db, ability, 1, null);
            ok &= AddCirclet(db, "Intelligence", 2, "Wisdom");
            ok &= AddCirclet(db, "Wisdom", 2, "Intelligence");
            ok &= AddCirclet(db, "Charisma", 2, "Constitution");
            ok &= AddCirclet(db, "Constitution", 2, "Charisma");
            ok &= AddCirclet(db, "Strength", 2, "Dexterity");
            ok &= AddCirclet(db, "Dexterity", 2, "Strength");

            ok &= Add(db, "HalflingBoots", "Halfling Boots", "Rare", "FeetSlot", "Changes the wearer's race to Halfling while worn.", null, null, "BootsOfStridingAndSpringing");
            ok &= Add(db, "KoboldBoots", "Kobold Boots", "Rare", "FeetSlot", "Changes the wearer's race to Kobold while worn.", null, null, "BootsOfStridingAndSpringing");
            ok &= Add(db, "FairyRing", "Fairy Ring", "VeryRare", "FingerSlot", "Changes the wearer's race to Fairy while worn.", null, null, "RingDarkvision", "RingOfTheLightbringers");
            ok &= RegisterBugbearFriendHideArmor(db);

            Debug.Log(Prefix + "Additional accessory registration result: " + ok + ".");
            return ok;
        }

        private static DailySpell Spell(string id, string title, int uses) { return new DailySpell(id, title, uses); }

        private static bool AddCirclet(Database<ItemDefinition> db, string ability, int bonus, string penalty)
        {
            bool cursed = penalty != null;
            string id = cursed ? "CursedCircletPlus2" + ability + "Minus2" + penalty : "CircletPlus1" + ability;
            string title = cursed ? "Cursed Circlet +2 " + ability + ", -2 " + penalty : "Circlet +1 " + ability;
            List<FeatureDefinition> features = new List<FeatureDefinition> { Attribute(id + "Bonus", ability, bonus) };
            if (cursed) features.Add(Attribute(id + "Penalty", penalty, -2));
            string description = "Grants +" + bonus + " " + ability + (cursed ? " and -2 " + penalty + "." : ".");
            return Add(db, id, title, cursed ? "Uncommon" : "Rare", "HeadSlot", description,
                features.ToArray(), null, "HeadbandOfIntellect", "CircletOfBlasting");
        }

        private static FeatureDefinitionAttributeModifier Attribute(string id, string name, int value)
        { return ArmorEnchantmentFactory.CreateAttributeModifier(id, name, "Additive", value); }

        private static bool RegisterMigrainesCondition()
        {
            const string conditionId = "ConditionCircletOfMigraines";
            Database<ConditionDefinition> db = DatabaseRepository.GetDatabase<ConditionDefinition>();
            if (db == null) return false;
            ConditionDefinition existing = db.GetElement(conditionId, true);
            if (existing != null) return true;
            ConditionDefinition template = db.GetElement("ConditionBlinded", true);
            if (template == null || template.GuiPresentation == null) return false;
            FeatureDefinitionAttributeModifier penalty = Attribute("CircletOfMigrainesIntPenalty", "Intelligence", -1);
            if (penalty == null) return false;
            RingItems.SetMember(penalty, "minimum1", true);
            ConditionDefinition condition = UnityEngine.Object.Instantiate(template);
            if (condition == null) return false;
            condition.ForceName(conditionId);
            condition.SetUserContentGUID(Guid.NewGuid().ToString());
            condition.IsUserContent = true;
            GuiPresentation gui = new GuiPresentation(template.GuiPresentation);
            gui.Title = "Circlet of Migraines";
            gui.Description = "A migraine temporarily reduces Intelligence by 1.";
            RingItems.SetMember(condition, "guiPresentation", gui);
            RingItems.SetEnumMember(condition, "conditionType", "Detrimental");
            RingItems.SetEnumMember(condition, "durationType", "Hour");
            RingItems.SetMember(condition, "durationParameter", 1);
            RingItems.SetMember(condition, "specialDuration", false);
            RingItems.SetMember(condition, "features", new List<FeatureDefinition> { penalty });
            db.Add(condition);
            return db.GetElement(conditionId, true) != null;
        }

        internal static FeatureDefinitionMagicAffinity PactKeeperBonus()
        {
            FeatureDefinitionMagicAffinity feature = CreateFeature<FeatureDefinitionMagicAffinity>("StaffOfThePactKeeperBonus");
            if (feature == null) return null;
            RingItems.SetEnumMember(feature, "spellAttackModifierType", "FlatValue");
            RingItems.SetMember(feature, "spellAttackModifier", 1);
            RingItems.SetEnumMember(feature, "saveDCModifierType", "FlatValue");
            RingItems.SetMember(feature, "saveDCModifier", 1);
            return feature;
        }

        internal static FeatureDefinitionPower PactKeeperRecoveryPower()
        {
            FeatureDefinitionPower power = CreateFeature<FeatureDefinitionPower>("PactKeeperRecoverWarlockSlot");
            if (power == null) return null;
            EffectDescription effect = new EffectDescription();
            RingItems.SetEnumMember(effect, "rangeType", "Self");
            RingItems.SetEnumMember(effect, "targetType", "Self");
            RingItems.SetEnumMember(effect, "durationType", "Instantaneous");
            RingItems.SetMember(effect, "rangeParameter", 0);
            RingItems.SetMember(effect, "effectForms", new List<EffectForm>());
            RingItems.SetMember(power, "effectDescription", effect);
            RingItems.SetEnumMember(power, "activationTime", "Action");
            RingItems.SetEnumMember(power, "rechargeRate", "Dawn");
            RingItems.SetMember(power, "fixedUsesPerRecharge", 1);
            RingItems.SetEnumMember(power, "usesDetermination", "Fixed");
            RingItems.SetMember(power, "uniqueInstance", true);
            RingItems.SetMember(power, "showCasting", true);
            return power;
        }

        private static bool RegisterBugbearFriendHideArmor(Database<ItemDefinition> db)
        {
            ItemDefinition hide = db.GetElement("HideArmor", true);
            if (hide == null || hide.ArmorDescription == null) return false;
            return ArmorEnchantmentFactory.RegisterPassiveVariant(db,
                "BugbearsFriendHideArmorPlus2", "Hide Armor +2 (Bugbear's Friend)", 2, "Rare",
                new List<FeatureDefinition>(), hide.Name, hide.Name, hide.ArmorDescription.ArmorClassValue);
        }

        private static FeatureDefinitionAbilityCheckAffinity Skill(string id, string skill, string ability, int bonus)
        {
            FeatureDefinitionAbilityCheckAffinity feature = CreateFeature<FeatureDefinitionAbilityCheckAffinity>(id);
            if (feature == null) return null;
            var group = new FeatureDefinitionAbilityCheckAffinity.AbilityCheckAffinityGroup();
            RingItems.SetMember(group, "abilityScoreName", ability);
            RingItems.SetMember(group, "proficiencyName", skill);
            RingItems.SetEnumMember(group, "abilityCheckGroupOperation", "AddDie");
            RingItems.SetMember(group, "abilityCheckModifierDiceNumber", bonus);
            RingItems.SetEnumMember(group, "abilityCheckModifierDieType", "D1");
            RingItems.SetEnumMember(group, "abilityCheckContext", "None");
            RingItems.SetMember(feature, "affinityGroups", new List<FeatureDefinitionAbilityCheckAffinity.AbilityCheckAffinityGroup> { group });
            return feature;
        }

        private static FeatureDefinitionMovementAffinity WallClimb(string id)
        {
            FeatureDefinitionMovementAffinity feature = CreateFeature<FeatureDefinitionMovementAffinity>(id);
            if (feature != null) RingItems.SetMember(feature, "canMoveOnWalls", true);
            return feature;
        }

        private static FeatureDefinitionMovementAffinity Jump(string id, int cells)
        {
            FeatureDefinitionMovementAffinity feature = CreateFeature<FeatureDefinitionMovementAffinity>(id);
            if (feature != null) { RingItems.SetMember(feature, "enhancedJump", true); RingItems.SetMember(feature, "additionalJumpCells", cells); }
            return feature;
        }

        private static FeatureDefinitionDamageAffinity Reduction(string id, string damageType, int amount)
        { return ArmorEnchantmentFactory.CreateFlatDamageReduction(id, damageType, amount); }

        private static T CreateFeature<T>(string id) where T : FeatureDefinition
        {
            Database<T> db = DatabaseRepository.GetDatabase<T>();
            if (db == null) return null;
            T feature = db.GetElement(id, true);
            if (feature != null) return feature;
            feature = ScriptableObject.CreateInstance<T>();
            if (feature == null) return null;
            feature.ForceName(id);
            feature.SetUserContentGUID(Guid.NewGuid().ToString());
            feature.IsUserContent = true;
            foreach (T source in db.GetAllElements())
            {
                if (source == null || source.GuiPresentation == null || string.IsNullOrWhiteSpace(source.GuiPresentation.Description)) continue;
                GuiPresentation gui = new GuiPresentation(source.GuiPresentation);
                gui.Title = id;
                gui.Description = "Custom equipment feature used by Solasta Expanded Equipment: " + id + ".";
                feature.GuiPresentation = gui;
                break;
            }
            if (feature.GuiPresentation == null || string.IsNullOrWhiteSpace(feature.GuiPresentation.Description)) return null;
            db.Add(feature);
            return db.GetElement(id, true) ?? feature;
        }

        private static bool Add(Database<ItemDefinition> db, string id, string title, string rarity, string slot,
            string description, FeatureDefinition[] features, DailySpell[] spells, params string[] preferredIds)
        {
            if (db.GetElement(id, true) != null) return true;
            ItemDefinition template = FindTemplate(db, slot, preferredIds);
            if (template == null) { Debug.LogError(Prefix + "No " + slot + " template found for " + title + "."); return false; }
            ItemDefinition item = UnityEngine.Object.Instantiate(template);
            if (item == null) return false;
            item.ForceName(id);
            item.SetUserContentGUID(Guid.NewGuid().ToString());
            item.IsUserContent = true;
            RingItems.SetMember(item, "inDungeonEditor", true);
            GuiPresentation guiPresentation = new GuiPresentation(template.GuiPresentation);
            guiPresentation.Title = title;
            guiPresentation.Description = description;
            RingItems.SetMember(item, "guiPresentation", guiPresentation);
            RingItems.SetMember(item, "magical", true);
            RingItems.SetMember(item, "requiresAttunement", true);
            RingItems.SetMember(item, "requiresIdentification", false);
            RingItems.SetEnumMember(item, "itemRarity", rarity);

            List<ItemPropertyDescription> properties = new List<ItemPropertyDescription>();
            if (features != null && features.Length > 0)
            {
                ItemPropertyDescription sourceProperty = FindPropertyTemplate(db);
                if (sourceProperty == null) return false;
                foreach (FeatureDefinition feature in features)
                {
                    if (feature == null) return false;
                    ItemPropertyDescription property = new ItemPropertyDescription(sourceProperty);
                    RingItems.SetMember(property, "appliesOnItemOnly", false);
                    RingItems.SetEnumMember(property, "type", "Feature");
                    RingItems.SetMember(property, "featureDefinition", feature);
                    RingItems.SetMember(property, "conditionDefinition", null);
                    RingItems.SetEnumMember(property, "knowledgeAffinity", "ActiveAndVisible");
                    properties.Add(property);
                }
            }
            RingItems.SetMember(item, "staticProperties", properties);

            if (spells != null && spells.Length > 0)
            {
                Database<SpellDefinition> spellDb = DatabaseRepository.GetDatabase<SpellDefinition>();
                List<KeyValuePair<SpellDefinition, int>> uses = new List<KeyValuePair<SpellDefinition, int>>();
                foreach (DailySpell entry in spells)
                {
                    SpellDefinition spell = FindSpell(spellDb, entry.Id, entry.Title);
                    if (spell == null) { Debug.LogError(Prefix + "Spell not found: " + entry.Title + " for " + title + "."); return false; }
                    uses.Add(new KeyValuePair<SpellDefinition, int>(spell, entry.Uses));
                }
                UsableDeviceDescription device = RingItems.CreateSpellFunctionsByRecharge(db, uses);
                if (device == null) return false;
                RingItems.SetMember(item, "isUsableDevice", true);
                RingItems.SetMember(item, "usableDeviceDescription", device);
            }
            else
            {
                RingItems.SetMember(item, "isUsableDevice", false);
                RingItems.SetMember(item, "usableDeviceDescription", null);
            }
            db.Add(item);
            bool registered = db.GetElement(id, true) != null;
            if (registered) Debug.Log(Prefix + "Registered " + title + " in " + slot + ".");
            return registered;
        }

        private static SpellDefinition FindSpell(Database<SpellDefinition> db, string id, string title)
        {
            if (db == null) return null;
            SpellDefinition spell = db.GetElement(id, true);
            if (spell != null) return spell;
            foreach (SpellDefinition item in db.GetAllElements())
                if (item != null && item.GuiPresentation != null && string.Equals(item.GuiPresentation.Title, title, StringComparison.OrdinalIgnoreCase)) return item;
            return null;
        }

        private static ItemDefinition FindTemplate(Database<ItemDefinition> db, string slot, string[] preferred)
        {
            foreach (string id in preferred)
            {
                ItemDefinition candidate = db.GetElement(id, true);
                if (HasSlot(candidate, slot) && candidate.GuiPresentation != null && candidate.ItemPresentation != null) return candidate;
            }
            foreach (ItemDefinition candidate in db.GetAllElements())
                if (HasSlot(candidate, slot) && candidate.GuiPresentation != null && candidate.ItemPresentation != null) return candidate;
            return null;
        }

        private static bool HasSlot(ItemDefinition item, string slot)
        {
            if (item == null || item.SlotTypes == null) return false;
            foreach (string candidate in item.SlotTypes)
                if (string.Equals(candidate, slot, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static ItemPropertyDescription FindPropertyTemplate(Database<ItemDefinition> db)
        {
            foreach (ItemDefinition item in db.GetAllElements())
                if (item != null && item.StaticProperties != null)
                    foreach (ItemPropertyDescription property in item.StaticProperties)
                        if (property != null) return property;
            return null;
        }
    }
}
