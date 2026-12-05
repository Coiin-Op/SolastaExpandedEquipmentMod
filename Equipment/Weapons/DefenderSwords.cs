using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace SolastaExpandedEquipmentMod
{
    /// <summary>
    /// Adds the +3 and +4 Defender longswords. Each sword offers a once-per-battle
    /// set of free powers; choose how much of its enchantment to move to AC.
    /// </summary>
    internal static class DefenderSwords
    {
        private const string MarkerId = "ConditionDefenderAllocationChosen";
        private const string ConditionPrefix = "ConditionDefenderPlus";
        private const string PowerFeatureTag = "SEEDefenderAllocationPowers";
        private static float nextPowerUpdateTime;
        internal static string MarkerConditionName { get { return MarkerId; } }

        internal static bool Register()
        {
            Database<ItemDefinition> itemDb = DatabaseRepository.GetDatabase<ItemDefinition>();
            if (itemDb == null)
                return false;

            ItemDefinition template = itemDb.GetElement("Longsword", true);
            if (template == null || template.GuiPresentation == null || template.ItemPresentation == null)
            {
                Debug.LogError("[Solasta Expanded Equipment] Defender longsword template unavailable.");
                return false;
            }

            ConditionDefinition marker = GetOrCreateCondition(MarkerId, "Defender Choice Used",
                "The wielder has chosen how to allocate a Defender's bonus for this battle.", null);
            if (marker == null)
                return false;

            bool success = RegisterVariant(itemDb, template, marker, 3) &
                           RegisterVariant(itemDb, template, marker, 4);
            Debug.Log("[Solasta Expanded Equipment] Defender longswords registered: " + success + ".");
            return success;
        }

        private static bool RegisterVariant(Database<ItemDefinition> itemDb, ItemDefinition template,
            ConditionDefinition marker, int tier)
        {
            string id = "DefenderLongswordPlus" + tier;
            if (itemDb.GetElement(id, true) != null)
                return true;

            string title = "Defender Longsword +" + tier;
            ItemDefinition item = UnityEngine.Object.Instantiate(template);
            if (item == null)
                return false;

            item.ForceName(id);
            item.SetUserContentGUID(Guid.NewGuid().ToString());
            item.IsUserContent = true;

            GuiPresentation presentation = new GuiPresentation(template.GuiPresentation);
            presentation.Title = title;
            presentation.Description = title + ". Grants +" + tier +
                " to attack and damage. Once per battle, choose one of the free Defender powers " +
                "to move 0 through " + tier + " points of that bonus to AC for the rest of the battle.";

            if (!WeaponFactory.SetField(item, "guiPresentation", presentation) ||
                !WeaponFactory.SetField(item, "magical", true) ||
                !WeaponFactory.SetField(item, "requiresAttunement", true) ||
                !WeaponFactory.SetField(item, "inDungeonEditor", true))
                return false;

            List<ItemPropertyDescription> properties = new List<ItemPropertyDescription>();
            FeatureDefinitionAttackModifier attackBonus = WeaponFactory.CreateAttackModifier(
                id, title, tier, template.GuiPresentation);
            if (!AddFeatureProperty(itemDb, template, properties, attackBonus))
                return false;

            for (int ac = 0; ac <= tier; ac++)
            {
                FeatureDefinitionAttributeModifier acModifier = ac == 0 ? null :
                    ArmorEnchantmentFactory.CreateAttributeModifier(
                        "DefenderPlus" + tier + "ACModifier" + ac,
                        AttributeDefinitions.ArmorClass, "Additive", ac);
                if (ac > 0 && acModifier == null)
                    return false;

                ConditionDefinition allocation = GetOrCreateCondition(
                    ConditionPrefix + tier + "Allocation" + ac,
                    "Defender: +" + ac + " AC",
                    "Moves " + ac + " point" + (ac == 1 ? "" : "s") +
                    " of the Defender's +" + tier + " bonus to AC for this battle.",
                    ac == 0 ? null : new List<FeatureDefinition> { acModifier });
                if (allocation == null)
                    return false;

                FeatureDefinitionPower choice = CreateChoicePower(tier, ac, allocation, marker);
                if (choice == null)
                    return false;
            }

            if (!WeaponFactory.SetField(item, "staticProperties", properties))
                return false;

            itemDb.Add(item);
            return itemDb.GetElement(id, true) != null;
        }

        /// <summary>
        /// Adds the matching no-cost allocation choices to the wielder's Power list
        /// only during combat. Solasta does not expose a modal item-choice prompt for
        /// custom equipment, so these are presented as power-bar buttons instead.
        /// </summary>
        internal static void UpdatePowerButtons()
        {
            if (Time.realtimeSinceStartup < nextPowerUpdateTime)
                return;
            nextPowerUpdateTime = Time.realtimeSinceStartup + 0.25f;

            try
            {
                IGameLocationCharacterService characterService =
                    ServiceRepository.GetService<IGameLocationCharacterService>();
                IGameLocationBattleService battleService =
                    ServiceRepository.GetService<IGameLocationBattleService>();
                Database<ItemDefinition> itemDb = DatabaseRepository.GetDatabase<ItemDefinition>();
                Database<FeatureDefinitionPower> powerDb =
                    DatabaseRepository.GetDatabase<FeatureDefinitionPower>();

                if (characterService == null || characterService.PartyCharacters == null ||
                    battleService == null || itemDb == null || powerDb == null)
                    return;

                bool inBattle = battleService.IsBattleInProgress;
                foreach (GameLocationCharacter locationCharacter in characterService.PartyCharacters)
                {
                    RulesetCharacterHero hero = locationCharacter == null
                        ? null
                        : locationCharacter.RulesetCharacter as RulesetCharacterHero;
                    if (hero == null || hero.ActiveFeatures == null)
                        continue;

                    int tier = GetWieldedDefenderTier(hero, itemDb);
                    bool shouldShow = inBattle && tier > 0 && !hero.HasConditionOfType(MarkerId);
                    List<FeatureDefinition> desired = new List<FeatureDefinition>();

                    if (shouldShow)
                    {
                        for (int ac = 0; ac <= tier; ac++)
                        {
                            FeatureDefinitionPower power = powerDb.GetElement(
                                "PowerDefenderPlus" + tier + "Move" + ac + "ToAC", true);
                            if (power == null || !EnsurePowerGuiDefinition(power))
                                continue;
                            desired.Add(power);
                        }
                    }

                    UpdateHeroPowerFeatures(hero, desired);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Solasta Expanded Equipment] Could not update Defender power buttons: " + ex);
            }
        }

        private static int GetWieldedDefenderTier(
            RulesetCharacterHero hero, Database<ItemDefinition> itemDb)
        {
            foreach (int tier in new[] { 3, 4 })
            {
                ItemDefinition definition = itemDb.GetElement(
                    "DefenderLongswordPlus" + tier, true);
                if (definition != null && hero.WieldsItemOfDefinition(definition))
                    return tier;
            }
            return 0;
        }

        private static void UpdateHeroPowerFeatures(
            RulesetCharacterHero hero, List<FeatureDefinition> desired)
        {
            List<FeatureDefinition> current;
            if (!hero.ActiveFeatures.TryGetValue(PowerFeatureTag, out current) || current == null)
            {
                current = new List<FeatureDefinition>();
                hero.ActiveFeatures[PowerFeatureTag] = current;
            }

            bool changed = false;
            for (int i = current.Count - 1; i >= 0; i--)
            {
                FeatureDefinition feature = current[i];
                if (feature == null ||
                    !feature.Name.StartsWith("PowerDefenderPlus", StringComparison.Ordinal))
                    continue;
                if (!desired.Contains(feature))
                {
                    current.RemoveAt(i);
                    changed = true;
                }
            }

            foreach (FeatureDefinition feature in desired)
            {
                if (current.Contains(feature))
                    continue;
                current.Add(feature);
                changed = true;
            }

            if (!changed)
                return;

            hero.ClearFeatureModifiers(PowerFeatureTag);
            if (current.Count == 0)
                hero.ActiveFeatures.Remove(PowerFeatureTag);
            else
                hero.UpdateFeatureModifiers(PowerFeatureTag, false);

            IHeroBuildingCommandService heroCommandService =
                ServiceRepository.GetService<IHeroBuildingCommandService>();
            if (heroCommandService != null)
                heroCommandService.RefreshHero(hero);
            else
                hero.RefreshAll();
        }

        private static bool AddFeatureProperty(Database<ItemDefinition> itemDb, ItemDefinition template,
            List<ItemPropertyDescription> properties, FeatureDefinition feature)
        {
            if (feature == null)
                return false;
            ItemPropertyDescription property = WeaponFactory.CreateFeatureProperty(itemDb, template, feature);
            if (property == null)
                return false;
            properties.Add(property);
            return true;
        }

        private static ConditionDefinition GetOrCreateCondition(string id, string title,
            string description, List<FeatureDefinition> features)
        {
            Database<ConditionDefinition> db = DatabaseRepository.GetDatabase<ConditionDefinition>();
            if (db == null)
                return null;
            ConditionDefinition existing = db.GetElement(id, true);
            if (existing != null)
                return existing;

            ConditionDefinition condition = ScriptableObject.CreateInstance<ConditionDefinition>();
            if (condition == null)
                return null;
            condition.ForceName(id);
            condition.SetUserContentGUID(Guid.NewGuid().ToString());
            condition.IsUserContent = true;

            // Start from a real condition presentation. A bare GuiPresentation leaves
            // internal sprite references unset, which makes Solasta's effect tooltip
            // formatter throw when it inspects this condition.
            Database<ConditionDefinition> conditionDb = db;
            ConditionDefinition conditionTemplate = conditionDb.GetElement("ConditionBless", true);
            GuiPresentation gui = conditionTemplate != null && conditionTemplate.GuiPresentation != null
                ? new GuiPresentation(conditionTemplate.GuiPresentation)
                : new GuiPresentation();
            gui.Title = title;
            gui.Description = description;
            if (!ArmorFactory.SetField(condition, "guiPresentation", gui) ||
                !ArmorFactory.SetField(condition, "conditionType", RuleDefinitions.ConditionType.Beneficial) ||
                !ArmorFactory.SetField(condition, "durationType", RuleDefinitions.DurationType.Permanent) ||
                !ArmorFactory.SetField(condition, "specialDuration", true) ||
                !ArmorFactory.SetField(condition, "features", features ?? new List<FeatureDefinition>()) ||
                !ArmorFactory.SetField(condition, "conditionStartParticleReference", new AssetReference()) ||
                !ArmorFactory.SetField(condition, "conditionParticleReference", new AssetReference()) ||
                !ArmorFactory.SetField(condition, "conditionEndParticleReference", new AssetReference()) ||
                !ArmorFactory.SetField(condition, "recurrentEffectParticleReference", new AssetReference()) ||
                !ArmorFactory.SetField(condition, "characterShaderReference", new AssetReference()))
                return null;

            db.Add(condition);
            return db.GetElement(id, true);
        }

        private static FeatureDefinitionPower CreateChoicePower(int tier, int ac,
            ConditionDefinition allocation, ConditionDefinition marker)
        {
            string id = "PowerDefenderPlus" + tier + "Move" + ac + "ToAC";
            Database<FeatureDefinitionPower> db = DatabaseRepository.GetDatabase<FeatureDefinitionPower>();
            if (db == null)
                return null;
            FeatureDefinitionPower existing = db.GetElement(id, true);
            if (existing != null)
                return EnsurePowerGuiDefinition(existing) ? existing : null;

            FeatureDefinitionPower power = ScriptableObject.CreateInstance<FeatureDefinitionPower>();
            if (power == null)
                return null;
            power.ForceName(id);
            power.SetUserContentGUID(Guid.NewGuid().ToString());
            power.IsUserContent = true;

            EffectDescription effect = new EffectDescription();
            effect.RangeType = RuleDefinitions.RangeType.Self;
            effect.TargetType = RuleDefinitions.TargetType.Self;
            effect.TargetSide = RuleDefinitions.Side.Ally;
            effect.DurationType = RuleDefinitions.DurationType.Permanent;
            effect.EffectForms.Add(CreateConditionEffect(allocation));
            effect.EffectForms.Add(CreateConditionEffect(marker));

            FeatureDefinitionPower powerTemplate = db.GetElement("PowerHelp", true);
            GuiPresentation gui = powerTemplate != null && powerTemplate.GuiPresentation != null
                ? new GuiPresentation(powerTemplate.GuiPresentation)
                : new GuiPresentation();
            gui.Title = "Defender: Move " + ac + " to AC";
            gui.Description = "Once per battle, move " + ac + " point" + (ac == 1 ? "" : "s") +
                " from this sword's attack and damage bonus to AC. The choice lasts for the battle.";

            if (!WeaponFactory.SetField(power, "effectDescription", effect) ||
                !WeaponFactory.SetField(power, "activationTime", RuleDefinitions.ActivationTime.NoCost) ||
                !WeaponFactory.SetField(power, "rechargeRate", RuleDefinitions.RechargeRate.AtWill) ||
                !WeaponFactory.SetField(power, "usesDetermination", RuleDefinitions.UsesDetermination.Fixed) ||
                !WeaponFactory.SetField(power, "fixedUsesPerRecharge", 1) ||
                !WeaponFactory.SetField(power, "disableIfConditionIsOwned", marker) ||
                !WeaponFactory.SetField(power, "uniqueInstance", true) ||
                !WeaponFactory.SetField(power, "guiPresentation", gui))
                return null;

            db.Add(power);
            FeatureDefinitionPower registered = db.GetElement(id, true);
            return registered != null && EnsurePowerGuiDefinition(registered) ? registered : null;
        }

        private static EffectForm CreateConditionEffect(ConditionDefinition condition)
        {
            ConditionForm conditionForm = ConditionForm.Get();
            conditionForm.ConditionDefinition = condition;
            conditionForm.Operation = ConditionForm.ConditionOperation.Add;
            ArmorFactory.SetField(conditionForm, "forceOnSelf", true);

            EffectForm form = EffectForm.Get();
            form.FormType = EffectForm.EffectFormType.Condition;
            form.ConditionForm = conditionForm;
            return form;
        }

        private static bool EnsurePowerGuiDefinition(FeatureDefinitionPower power)
        {
            try
            {
                IGuiWrapperService guiService = ServiceRepository.GetService<IGuiWrapperService>();
                if (guiService == null || power == null || power.GuiPresentation == null)
                    return false;

                FieldInfo mapField = null;
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                for (Type type = guiService.GetType(); type != null && mapField == null; type = type.BaseType)
                    mapField = type.GetField("powerDefinitionsMap", flags | BindingFlags.DeclaredOnly);
                IDictionary map = mapField == null ? null : mapField.GetValue(guiService) as IDictionary;
                if (map == null)
                    return false;
                if (map[power.Name] == null)
                    map[power.Name] = new GuiPowerDefinition(power);
                return map[power.Name] != null;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Solasta Expanded Equipment] Could not register Defender power UI: " + ex.Message);
                return false;
            }
        }
    }

    /// <summary>Applies the AC allocation to Defender weapon attacks and clears it at battle end.</summary>
    internal static class DefenderCombatPatch
    {
        private const string LogPrefix = "[Solasta Expanded Equipment] Defender: ";
        private static bool initialized;
        private static readonly List<object> battleCharacters = new List<object>();

        private sealed class AppliedStamp
        {
            internal int AttackAfter;
            internal int DamageAfter;
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<object, AppliedStamp> Applied =
            new System.Runtime.CompilerServices.ConditionalWeakTable<object, AppliedStamp>();

        internal static void Initialize()
        {
            if (initialized)
                return;
            try
            {
                Type characterType = AccessTools.TypeByName("RulesetCharacter");
                MethodInfo attackMethod = characterType == null ? null :
                    AccessTools.Method(characterType, "ComputeAttackModifier");
                Type managerType = AccessTools.TypeByName("GameLocationBattleManager");
                MethodInfo battleEndMethod = managerType == null ? null :
                    AccessTools.Method(managerType, "TriggerBattleEnd");
                if (attackMethod == null || battleEndMethod == null)
                {
                    Debug.LogError(LogPrefix + "could not find required combat methods.");
                    return;
                }

                Harmony harmony = new Harmony("SolastaExpandedEquipmentMod.Defender");
                harmony.Patch(attackMethod, postfix: new HarmonyMethod(typeof(DefenderCombatPatch),
                    nameof(AfterComputeAttackModifier)));
                harmony.Patch(battleEndMethod,
                    prefix: new HarmonyMethod(typeof(DefenderCombatPatch), nameof(BeforeBattleEnd)),
                    postfix: new HarmonyMethod(typeof(DefenderCombatPatch), nameof(AfterBattleEnd)));
                initialized = true;
                Debug.Log(LogPrefix + "combat patch active.");
            }
            catch (Exception ex)
            {
                Debug.LogError(LogPrefix + "combat patch initialization failed: " + ex);
            }
        }

        private static void AfterComputeAttackModifier(object __instance, object[] __args)
        {
            try
            {
                if (__instance == null || __args == null || __args.Length < 3 ||
                    __args[1] == null || __args[2] == null)
                    return;

                object weapon = ReadMember(__args[1], "SourceObject");
                object definition = ReadMember(weapon, "ItemDefinition");
                string itemName = ReadString(definition, "Name");
                int tier = itemName == "DefenderLongswordPlus3" ? 3 :
                           itemName == "DefenderLongswordPlus4" ? 4 : 0;
                if (tier == 0)
                    return;

                int allocation = ReadAllocation(__instance, tier);
                if (allocation <= 0)
                    return;

                object modifier = __args[2];
                int attack = ReadInt(modifier, "AttackRollModifier");
                int damage = ReadInt(modifier, "DamageRollModifier");
                AppliedStamp stamp;
                if (Applied.TryGetValue(modifier, out stamp) &&
                    stamp.AttackAfter == attack && stamp.DamageAfter == damage)
                    return;

                WriteInt(modifier, "AttackRollModifier", attack - allocation);
                WriteInt(modifier, "DamageRollModifier", damage - allocation);
                Applied.Remove(modifier);
                Applied.Add(modifier, new AppliedStamp
                {
                    AttackAfter = attack - allocation,
                    DamageAfter = damage - allocation
                });
            }
            catch (Exception ex)
            {
                Debug.LogWarning(LogPrefix + "could not apply the allocation: " + ex.Message);
            }
        }

        private static int ReadAllocation(object character, int tier)
        {
            object conditions = ReadMember(character, "AllConditions");
            IEnumerable enumerable = conditions as IEnumerable;
            if (enumerable == null)
                return 0;
            string prefix = "ConditionDefenderPlus" + tier + "Allocation";
            foreach (object condition in enumerable)
            {
                object conditionDefinition = ReadMember(condition, "ConditionDefinition");
                string name = ReadString(conditionDefinition, "Name");
                if (name == null || !name.StartsWith(prefix, StringComparison.Ordinal))
                    continue;
                int amount;
                return int.TryParse(name.Substring(prefix.Length), out amount) ? amount : 0;
            }
            return 0;
        }

        private static void BeforeBattleEnd(object __instance)
        {
            battleCharacters.Clear();
            object battle = ReadMember(__instance, "Battle");
            IEnumerable contenders = ReadMember(battle, "AllContenders") as IEnumerable;
            if (contenders == null)
                return;
            foreach (object contender in contenders)
            {
                object character = ReadMember(contender, "RulesetCharacter");
                if (character != null && !battleCharacters.Contains(character))
                    battleCharacters.Add(character);
            }
        }

        private static void AfterBattleEnd()
        {
            try
            {
                foreach (object character in battleCharacters)
                {
                    object conditionsObject = ReadMember(character, "AllConditions");
                    List<object> toRemove = new List<object>();
                    IEnumerable conditions = conditionsObject as IEnumerable;
                    if (conditions != null)
                    {
                        foreach (object condition in conditions)
                        {
                            object definition = ReadMember(condition, "ConditionDefinition");
                            string name = ReadString(definition, "Name");
                            if (name == DefenderSwords.MarkerConditionName ||
                                (name != null && name.StartsWith("ConditionDefenderPlus", StringComparison.Ordinal)))
                                toRemove.Add(condition);
                        }
                    }

                    foreach (object condition in toRemove)
                    {
                        MethodInfo remove = FindMethod(character.GetType(), "RemoveCondition", 3);
                        if (remove != null)
                            remove.Invoke(character, new object[] { condition, false, false });
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning(LogPrefix + "could not clear battle choices: " + ex.Message);
            }
            finally
            {
                battleCharacters.Clear();
            }
        }

        private static MethodInfo FindMethod(Type type, string name, int parameterCount)
        {
            for (Type current = type; current != null; current = current.BaseType)
                foreach (MethodInfo method in current.GetMethods(BindingFlags.Instance | BindingFlags.Public |
                    BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    if (method.Name == name && method.GetParameters().Length == parameterCount)
                        return method;
            return null;
        }

        private static object ReadMember(object target, string name)
        {
            if (target == null) return null;
            for (Type type = target.GetType(); type != null; type = type.BaseType)
            {
                PropertyInfo property = type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public |
                    BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (property != null) return property.GetValue(target, null);
                FieldInfo field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public |
                    BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (field != null) return field.GetValue(target);
            }
            return null;
        }

        private static string ReadString(object target, string name)
        {
            object value = ReadMember(target, name);
            return value == null ? null : value.ToString();
        }

        private static int ReadInt(object target, string name)
        {
            object value = ReadMember(target, name);
            return value == null ? 0 : Convert.ToInt32(value);
        }

        private static void WriteInt(object target, string name, int value)
        {
            for (Type type = target.GetType(); type != null; type = type.BaseType)
            {
                FieldInfo field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public |
                    BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (field != null) { field.SetValue(target, value); return; }
                PropertyInfo property = type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public |
                    BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (property != null && property.CanWrite) { property.SetValue(target, value, null); return; }
            }
        }
    }
}
