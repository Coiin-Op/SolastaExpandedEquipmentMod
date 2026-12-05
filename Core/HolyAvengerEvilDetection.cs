using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TA;
using UnityEngine;

namespace SolastaExpandedEquipmentMod
{
    /// <summary>
    /// Detects Evil creatures near the wielder of Holy Avenger (internal item ID HolyAvengerLongsword).
    /// When an Evil creature is within 90 feet, Holy Avenger receives a temporary native
    /// light source on the equipped RulesetItem, so Solasta attaches the visual
    /// effect to the weapon's EffectDummy transform. Also applies temporary SEE
    /// alignment tags to aligned creatures within 90 feet of any active wielder.
    /// </summary>
    public static class HolyAvengerEvilDetection
    {
        private const string LogPrefix = "[SEE Holy Avenger Evil Detection] ";
        private const string HolyAvengerLongswordName = "HolyAvengerLongsword";
        private const string HolyAvengerGreatswordName = "HolyAvengerGreatsword";
        private const string HolyAvengerScimitarName = "HolyAvengerScimitar";
        private const string HolyAvengerBattleaxeName = "HolyAvengerBattleaxe";
        private const string HolyAvengerWarhammerName = "HolyAvengerWarhammer";
        private const string MainHandSlotName = "MainHandSlot";
        private const string OffHandSlotName = "OffHandSlot";

        // Solasta uses 5-foot cells: 18 cells = 90 feet.
        private const int DetectionRangeCells = 18;
        private const int BrightLightCells = 18;
        private const int DimLightAdditionalCells = 12;
        private const float UpdateIntervalSeconds = 0.5f;

        // The Paladin's Holy Avenger aura extends 2 five-foot cells (10 feet).
        private const int PaladinSpellResistanceAuraRangeCells = 2;
        private const string HolyAvengerSpellResistanceAuraFeatureTag =
            "SEEHolyAvengerSpellResistanceAura";
        private static FeatureDefinitionSavingThrowAffinity holyAvengerSpellResistanceFeature;
        private static readonly Dictionary<ulong, RulesetCharacterHero> HeroesWithSpellResistanceAura =
            new Dictionary<ulong, RulesetCharacterHero>();

        // Greater Dispel Magic is a Paladin-only action power. Its native TurnStart
        // recharge grants one use at the beginning of the wielder's next turn, so
        // Action Surge cannot refresh it early. The dispel check receives actual
        // Paladin level through the narrowly-scoped Harmony patch.
        private const string HolyAvengerGreaterDispelPowerName =
            "PowerHolyAvengerGreaterDispelMagic";
        private const string HolyAvengerGreaterDispelFeatureTag =
            "SEEHolyAvengerGreaterDispelMagic";
        private static FeatureDefinitionPower holyAvengerGreaterDispelPower;
        private static readonly Dictionary<ulong, RulesetCharacterHero>
            HeroesWithGreaterDispelMagic =
                new Dictionary<ulong, RulesetCharacterHero>();
        private static bool greaterDispelHarmonyInitialized;
        private static bool greaterDispelHarmonyInitializationAttempted;
        private static Harmony greaterDispelHarmony;
        private static bool greaterDispelGuiWarningLogged;

        // The vanilla item tooltip reads the attack and damage totals from
        // GuiEquipmentItem, but its damage label accidentally prints the attack
        // total. These patches also switch the Holy Avenger description while its
        // Paladin-only dynamic +2/+2 property is active.
        private static bool holyAvengerTooltipPatchesInitialized;
        private static Harmony holyAvengerTooltipHarmony;
        private static bool tooltipDamageLabelWarningLogged;
        private static bool tooltipPatchLookupWarningLogged;

        [ThreadStatic]
        private static int currentGreaterDispelPaladinLevel;

        [ThreadStatic]
        private static ulong currentGreaterDispelCasterGuid;

        private struct GreaterDispelPatchState
        {
            public int PreviousPaladinLevel;
            public ulong PreviousCasterGuid;
        }

        // Bright white emission used when Evil is detected.
        private static readonly Color HolyAvengerBladeEmissionColor =
            new Color(2.0f, 2.0f, 2.0f, 1.0f);

        private static float nextUpdateTime;
        private sealed class ActiveHolyAvengerLight
        {
            public RulesetCharacterHero Hero;
            public GameLocationCharacter Character;
            public RulesetItem Item;
            public RulesetLightSource LightSource;
            public bool GraphicsRefreshPending;
            public bool AttachmentDiagnosticLogged;
            public int AttachmentDiagnosticAttempts;
            public bool WeaponEmissionApplied;
        }

        // Save each material's original emission color and shader-keyword state so
        // removing the temporary glow does not damage the weapon's normal appearance.
        private sealed class HolyAvengerMaterialState
        {
            public Color EmissionColor;
            public readonly Dictionary<string, bool> Keywords =
                new Dictionary<string, bool>();
        }

        private static readonly string[] HolyAvengerEmissionKeywords =
        {
            "_EMISSION_ON",
            "_EMISSION",
            "_EMISSION__",
            "_HASEMISSIONMAP__",
            "_COLORREPLACE_OFF",
            "_METALLICGLOSSMAP",
            "_NORMALMAP"
        };

        private static readonly Dictionary<Material, HolyAvengerMaterialState>
            HolyAvengerOriginalMaterialStates =
                new Dictionary<Material, HolyAvengerMaterialState>();

        private sealed class AppliedAlignmentTag
        {
            public RulesetCharacter Character;
            public string Tag;
        }

        private sealed class DesiredAlignmentTag
        {
            public RulesetCharacter Character;
            public string Tag;
        }

        private static LightSourceForm holyAvengerLightForm;
        private static bool holyAvengerLightPrefabLogged;
        private static bool evilCreatureRosterLogged;
        private static readonly Dictionary<ulong, ActiveHolyAvengerLight> LitHolyAvengerWeapons =
            new Dictionary<ulong, ActiveHolyAvengerLight>();

        // Only tags actually added by this class are tracked and later removed.
        // Existing tags with the same name are left untouched.
        private static readonly Dictionary<ulong, AppliedAlignmentTag> AppliedAlignmentTags =
            new Dictionary<ulong, AppliedAlignmentTag>();

        // The Paladin rider is granted dynamically while this exact weapon is held.
        // It is deliberately kept separate from the weapon's universal +3 property.
        private const string HolyAvengerPaladinRadiantDamageFeatureTag =
            "SEEHolyAvengerPaladinRadiantDamage";
        private static readonly Dictionary<ulong, RulesetCharacterHero> HeroesWithPaladinRadiantDamage =
            new Dictionary<ulong, RulesetCharacterHero>();

        // The Paladin's +2/+2 enhancement is attached to the individual RulesetItem,
        // not the shared ItemDefinition. This allows the weapon to revert to +3/+3
        // as soon as a non-Paladin takes it or a Paladin stops wielding it.
        private sealed class ActiveHolyAvengerPaladinBonus
        {
            public RulesetCharacterHero Hero;
            public RulesetItem Item;
        }

        private static readonly Dictionary<ulong, ActiveHolyAvengerPaladinBonus>
            HeroesWithPaladinAttackBonus =
                new Dictionary<ulong, ActiveHolyAvengerPaladinBonus>();
        private static FeatureDefinitionAttackModifier holyAvengerPaladinAttackModifier;

        private static CharacterClassDefinition paladinClassDefinition;
        private static bool paladinClassLookupAttempted;
        private static FeatureDefinitionAdditionalDamage holyAvengerRadiantDamageFeature;

        /// <summary>
        /// Returns true when Holy Avenger is equipped in the active main or off hand.
        /// Inventory and backup weapon configurations do not count.
        /// </summary>
        public static bool IsHolyAvengerWeaponName(string itemName)
        {
            return string.Equals(itemName, HolyAvengerLongswordName, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(itemName, HolyAvengerGreatswordName, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(itemName, HolyAvengerScimitarName, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(itemName, HolyAvengerBattleaxeName, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(itemName, HolyAvengerWarhammerName, StringComparison.OrdinalIgnoreCase);
        }

        private static string GetHolyAvengerWeaponType(string itemName)
        {
            if (string.Equals(itemName, HolyAvengerGreatswordName, StringComparison.OrdinalIgnoreCase))
                return "greatsword";
            if (string.Equals(itemName, HolyAvengerScimitarName, StringComparison.OrdinalIgnoreCase))
                return "scimitar";
            if (string.Equals(itemName, HolyAvengerBattleaxeName, StringComparison.OrdinalIgnoreCase))
                return "battleaxe";
            if (string.Equals(itemName, HolyAvengerWarhammerName, StringComparison.OrdinalIgnoreCase))
                return "warhammer";
            return "longsword";
        }

        public static bool IsHolyAvengerHeld(object character)
        {
            return FindHolyAvengerItem(character) != null;
        }

        private static RulesetItem FindHolyAvengerItem(object character)
        {
            if (character == null)
                return null;

            object inventory =
                ReadMember(character, "CharacterInventory") ??
                ReadMember(character, "characterInventory");

            if (inventory == null)
                return null;

            object slotsObject =
                ReadMember(inventory, "InventorySlotsByName") ??
                ReadMember(inventory, "inventorySlotsByName");

            System.Collections.IDictionary slots =
                slotsObject as System.Collections.IDictionary;

            if (slots == null)
                return null;

            RulesetItem mainHand = GetHolyAvengerFromSlot(slots[MainHandSlotName]);
            if (mainHand != null)
                return mainHand;

            return GetHolyAvengerFromSlot(slots[OffHandSlotName]);
        }

        private static RulesetItem GetHolyAvengerFromSlot(object slot)
        {
            if (slot == null)
                return null;

            object equippedItem =
                ReadMember(slot, "EquipedItem") ??
                ReadMember(slot, "equipedItem");

            RulesetItem item = equippedItem as RulesetItem;
            if (item == null || item.ItemDefinition == null)
                return null;

            return IsHolyAvengerWeaponName(item.ItemDefinition.Name) ? item : null;
        }

        /// <summary>
        /// Writes a one-time diagnostic roster of creatures whose alignment is Evil.
        /// Main may call this every frame; the actual database scan runs only once
        /// after the monster database is available.
        /// </summary>
        public static void LogEvilCreatureRoster()
        {
            if (evilCreatureRosterLogged)
                return;

            Database<MonsterDefinition> monsterDb =
                DatabaseRepository.GetDatabase<MonsterDefinition>();

            if (monsterDb == null)
                return;

            List<string> evilNames = new List<string>();

            foreach (MonsterDefinition monster in monsterDb.GetAllElements())
            {
                if (monster == null)
                    continue;

                string alignment =
                    ReadMemberString(monster, "Alignment") ??
                    ReadMemberString(monster, "alignment");

                if (string.IsNullOrEmpty(alignment) ||
                    alignment.IndexOf("Evil", StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                string monsterName =
                    ReadMemberString(monster, "Name") ??
                    ReadMemberString(monster, "name") ??
                    "<unnamed Evil creature>";

                evilNames.Add(monsterName);
            }

            evilNames.Sort(StringComparer.OrdinalIgnoreCase);

            Debug.Log(LogPrefix + "Evil-alignment monster roster (" + evilNames.Count + "): " +
                string.Join(", ", evilNames.ToArray()));

            evilCreatureRosterLogged = true;
        }

        /// <summary>
        /// Called by Main.OnUpdate. Applies or removes a light source on Holy Avenger's
        /// equipped RulesetItem when the wielder is near an Evil creature.
        /// </summary>
        public static void UpdateDetection()
        {
            InitializeHolyAvengerTooltipPatches();

            if (Time.realtimeSinceStartup < nextUpdateTime)
                return;

            nextUpdateTime = Time.realtimeSinceStartup + UpdateIntervalSeconds;

            try
            {
                IGameLocationCharacterService characterService =
                    ServiceRepository.GetService<IGameLocationCharacterService>();

                if (characterService == null ||
                    characterService.PartyCharacters == null ||
                    characterService.ValidCharacters == null)
                    return;

                HashSet<ulong> partyHeroGuids = new HashSet<ulong>();
                List<GameLocationCharacter> holyAvengerWielders =
                    new List<GameLocationCharacter>();
                List<GameLocationCharacter> holyAvengerAuraWielders =
                    new List<GameLocationCharacter>();

                foreach (GameLocationCharacter partyCharacter in characterService.PartyCharacters)
                {
                    if (partyCharacter == null)
                        continue;

                    RulesetCharacterHero hero =
                        partyCharacter.RulesetCharacter as RulesetCharacterHero;

                    if (hero == null)
                        continue;

                    partyHeroGuids.Add(hero.Guid);

                    RulesetItem heldHolyAvenger = FindHolyAvengerItem(hero);
                    if (heldHolyAvenger != null)
                        holyAvengerWielders.Add(partyCharacter);

                    // Only a Paladin wielding Holy Avenger projects the Mantle aura.
                    // The wielder is included as a recipient as well as nearby allies.
                    if (heldHolyAvenger != null && HasAtLeastOnePaladinLevel(hero))
                        holyAvengerAuraWielders.Add(partyCharacter);

                    // Paladins gain the native 2d6 Radiant rider only while the
                    // Holy Avenger is actively equipped in a hand. This does not
                    // depend on whether an Evil creature is currently nearby.
                    if (heldHolyAvenger != null && HasAtLeastOnePaladinLevel(hero))
                    {
                        ApplyPaladinWeaponAttackModifier(hero, heldHolyAvenger);
                        ApplyPaladinRadiantDamageFeature(hero);
                        ApplyGreaterDispelMagicPower(hero);
                    }
                    else
                    {
                        // Pass the currently held Holy Avenger as well as the tracked
                        // previous one. This also removes a stale save-loaded property
                        // if a non-Paladin is the first wielder seen after loading.
                        RemovePaladinWeaponAttackModifier(hero, heldHolyAvenger);
                        RemovePaladinRadiantDamageFeature(hero);
                        RemoveGreaterDispelMagicPower(hero);
                    }

                    GameLocationCharacter nearbyEvilCreature = heldHolyAvenger == null
                        ? null
                        : FindEvilCreatureWithinRange(
                            partyCharacter,
                            characterService.ValidCharacters);

                    ActiveHolyAvengerLight activeLight;
                    bool isAlreadyLit = LitHolyAvengerWeapons.TryGetValue(hero.Guid, out activeLight);

                    // Remove the previous light if the Evil creature left, Holy Avenger was
                    // put away, or a different item is now in the hand.
                    if (isAlreadyLit &&
                        (nearbyEvilCreature == null ||
                         activeLight.Item != heldHolyAvenger ||
                         activeLight.Item.RulesetLightSource != activeLight.LightSource))
                    {
                        RemoveHolyAvengerLight(hero.Guid);
                        isAlreadyLit = false;
                    }

                    if (nearbyEvilCreature != null && heldHolyAvenger != null)
                    {
                        if (!isAlreadyLit)
                        {
                            ApplyHolyAvengerLight(partyCharacter, hero, heldHolyAvenger);
                        }
                        else
                        {
                            if (activeLight.GraphicsRefreshPending)
                            {
                                // Retry only if the 3D character model was not
                                // available during the initial state change.
                                activeLight.GraphicsRefreshPending =
                                    !RefreshWeaponGraphics(activeLight.Character);
                            }
                            else
                            {
                                // Apply emission only after the equipped weapon model
                                // and its material instances are available. This is
                                // retried at the normal 0.5-second detection interval
                                // until Holy Avenger's weapon material is found.
                                if (!activeLight.WeaponEmissionApplied)
                                {
                                    activeLight.WeaponEmissionApplied =
                                        SetHolyAvengerWeaponEmission(activeLight, true);
                                }

                                if (!activeLight.AttachmentDiagnosticLogged)
                                {
                                    activeLight.AttachmentDiagnosticAttempts++;
                                    if (activeLight.AttachmentDiagnosticAttempts >= 5)
                                    {
                                        activeLight.AttachmentDiagnosticLogged =
                                            LogWeaponAttachment(activeLight);
                                    }
                                }
                            }
                        }
                    }
                }

                // Grant the native Mantle saving-throw advantage to each party ally
                // within 10 feet of at least one eligible Paladin wielder. The desired
                // set is recalculated each update so entering/leaving range is handled.
                UpdatePaladinSpellResistanceAura(
                    characterService.PartyCharacters, holyAvengerAuraWielders);

                // Alignment tags are shared across all active Holy Avenger wielders.
                // A creature keeps its tag while at least one wielder remains within 90 feet.
                UpdateAlignmentTags(characterService.ValidCharacters, holyAvengerWielders);

                // Remove lights from heroes who left the active party/location.
                List<ulong> trackedHeroGuids = new List<ulong>(LitHolyAvengerWeapons.Keys);
                foreach (ulong heroGuid in trackedHeroGuids)
                {
                    if (!partyHeroGuids.Contains(heroGuid))
                        RemoveHolyAvengerLight(heroGuid);
                }

                // Remove the item-level +2/+2 property from Paladins who left the
                // active party/location while it was applied.
                List<ActiveHolyAvengerPaladinBonus> heroesWithPaladinAttackBonus =
                    new List<ActiveHolyAvengerPaladinBonus>(HeroesWithPaladinAttackBonus.Values);
                foreach (ActiveHolyAvengerPaladinBonus activeBonus in heroesWithPaladinAttackBonus)
                {
                    if (activeBonus != null && activeBonus.Hero != null &&
                        !partyHeroGuids.Contains(activeBonus.Hero.Guid))
                    {
                        RemovePaladinWeaponAttackModifier(activeBonus.Hero, null);
                    }
                }

                // Also clean up the Paladin rider for heroes who left the active
                // party/location while it was granted.
                List<RulesetCharacterHero> heroesWithRadiantDamage =
                    new List<RulesetCharacterHero>(HeroesWithPaladinRadiantDamage.Values);
                foreach (RulesetCharacterHero hero in heroesWithRadiantDamage)
                {
                    if (hero == null || !partyHeroGuids.Contains(hero.Guid))
                        RemovePaladinRadiantDamageFeature(hero);
                }

                // Remove the Greater Dispel power from heroes who left the active
                // party/location while it was granted.
                List<RulesetCharacterHero> heroesWithGreaterDispel =
                    new List<RulesetCharacterHero>(HeroesWithGreaterDispelMagic.Values);
                foreach (RulesetCharacterHero hero in heroesWithGreaterDispel)
                {
                    if (hero == null || !partyHeroGuids.Contains(hero.Guid))
                        RemoveGreaterDispelMagicPower(hero);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError(LogPrefix + "Update failed: " + ex);
            }
        }

        /// <summary>
        /// Installs the two tooltip fixes once the game's UI types are available.
        /// Called from UpdateDetection, which Main already invokes during gameplay.
        /// </summary>
        private static void InitializeHolyAvengerTooltipPatches()
        {
            if (holyAvengerTooltipPatchesInitialized)
                return;

            Type equipmentItemType = AccessTools.TypeByName("GuiEquipmentItem");
            Type weaponParametersType = AccessTools.TypeByName("TooltipFeatureWeaponParameters");
            if (equipmentItemType == null || weaponParametersType == null)
                return; // UI assemblies may not be ready yet; retry on the next update.

            MethodInfo descriptionGetter =
                AccessTools.PropertyGetter(equipmentItemType, "Description");
            MethodInfo weaponParametersBind =
                AccessTools.Method(weaponParametersType, "Bind", new Type[] { typeof(ITooltip) });

            if (descriptionGetter == null || weaponParametersBind == null)
            {
                if (!tooltipPatchLookupWarningLogged)
                {
                    Debug.LogWarning(LogPrefix +
                        "Could not find the item-description getter or weapon-parameters tooltip Bind method; tooltip enhancements will retry.");
                    tooltipPatchLookupWarningLogged = true;
                }
                return;
            }

            try
            {
                holyAvengerTooltipHarmony = new Harmony(
                    "SolastaExpandedEquipmentMod.HolyAvenger.Tooltips");

                holyAvengerTooltipHarmony.Patch(
                    descriptionGetter,
                    postfix: new HarmonyMethod(
                        typeof(HolyAvengerEvilDetection),
                        nameof(HolyAvengerDescriptionPostfix)));

                holyAvengerTooltipHarmony.Patch(
                    weaponParametersBind,
                    postfix: new HarmonyMethod(
                        typeof(HolyAvengerEvilDetection),
                        nameof(WeaponParametersTooltipPostfix)));

                holyAvengerTooltipPatchesInitialized = true;
                Debug.Log(LogPrefix +
                    "Holy Avenger conditional description and weapon damage-tooltip correction are active.");
            }
            catch (Exception ex)
            {
                Debug.LogError(LogPrefix +
                    "Holy Avenger tooltip patch initialization failed: " + ex);
            }
        }

        /// <summary>
        /// The item receives the Paladin description only while its individual
        /// RulesetItem carries the Paladin +2/+2 dynamic property. A non-Paladin
        /// wielder therefore continues to see the ordinary +3 description.
        /// </summary>
        private static void HolyAvengerDescriptionPostfix(object __instance, ref string __result)
        {
            try
            {
                if (__instance == null)
                    return;

                object itemDefinitionObject = ReadMember(__instance, "ItemDefinition");
                string itemName = ReadMemberString(itemDefinitionObject, "Name");
                if (!IsHolyAvengerWeaponName(itemName))
                    return;

                RulesetItem item = ReadMember(__instance, "EquipementItem") as RulesetItem;
                if (item == null)
                    return;

                FeatureDefinitionAttackModifier paladinFeature =
                    GetHolyAvengerPaladinAttackModifier();
                if (FindHolyAvengerPaladinAttackProperty(item, paladinFeature) == null)
                    return;

                string weaponType = GetHolyAvengerWeaponType(itemName);
                __result =
                    "A +3 magical " + weaponType + " whose enhancement bonus rises to +5 attack and +5 damage " +
                    "when wielded by a Paladin. " +
                    "The blade detects Evil creatures within 90 feet and glows white when Evil is near. " +
                    "It is treated as Good-aligned for bypassing physical damage reduction. " +
                    "Against Evil creatures, it deals an additional 2d6 radiant damage. " +
                    "While wielded by a Paladin, the wielder and allies within 10 feet gain advantage " +
                    "on saving throws against spells and magical effects. The Paladin can unleash " +
                    "Greater Dispel Magic as an action in a 20-foot-radius burst, once per turn. " +
                    "When wielded by anyone other than a Paladin, the " + weaponType + " retains its +3 enhancement.";
            }
            catch (Exception ex)
            {
                Debug.LogWarning(LogPrefix +
                    "Could not update the Holy Avenger's conditional tooltip description: " + ex.Message);
            }
        }

        /// <summary>
        /// Corrects a vanilla tooltip copy/paste error: the original Bind method
        /// fills the damage label using AttackRollModifier instead of DamageRollModifier.
        /// </summary>
        private static void WeaponParametersTooltipPostfix(object __instance, ITooltip tooltip)
        {
            try
            {
                if (__instance == null || tooltip == null)
                    return;

                IWeaponParametersProvider weaponProvider =
                    tooltip.DataProvider as IWeaponParametersProvider;
                if (weaponProvider == null || !weaponProvider.IsWeapon)
                    return;

                FieldInfo damageLabelField =
                    AccessTools.Field(__instance.GetType(), "damageModifierValue");
                object damageLabel = damageLabelField == null
                    ? null
                    : damageLabelField.GetValue(__instance);

                if (damageLabel == null ||
                    !SetMember(damageLabel, "text",
                        weaponProvider.DamageRollModifier.ToString("+0;-#")))
                {
                    if (!tooltipDamageLabelWarningLogged)
                    {
                        Debug.LogWarning(LogPrefix +
                            "Could not correct the weapon tooltip damage modifier label.");
                        tooltipDamageLabelWarningLogged = true;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning(LogPrefix +
                    "Could not correct the weapon tooltip damage modifier: " + ex.Message);
            }
        }

        private static bool HasAtLeastOnePaladinLevel(RulesetCharacterHero hero)
        {
            return GetPaladinLevel(hero) >= 1;
        }

        private static int GetPaladinLevel(RulesetCharacterHero hero)
        {
            if (hero == null || hero.ClassesAndLevels == null)
                return 0;

            if (!paladinClassLookupAttempted)
            {
                Database<CharacterClassDefinition> classDb =
                    DatabaseRepository.GetDatabase<CharacterClassDefinition>();

                // The database may not be ready on an early update. Retry until it is.
                if (classDb == null)
                    return 0;

                paladinClassDefinition = classDb.GetElement("Paladin", true);
                paladinClassLookupAttempted = true;

                if (paladinClassDefinition == null)
                {
                    Debug.LogError(LogPrefix +
                        "Could not find the vanilla Paladin class definition; Holy Avenger Paladin powers will remain inactive.");
                    return 0;
                }
            }

            if (paladinClassDefinition == null)
                return 0;

            int paladinLevel;
            return hero.ClassesAndLevels.TryGetValue(paladinClassDefinition, out paladinLevel)
                ? paladinLevel
                : 0;
        }

        private static FeatureDefinitionAttackModifier GetHolyAvengerPaladinAttackModifier()
        {
            if (holyAvengerPaladinAttackModifier == null)
            {
                holyAvengerPaladinAttackModifier =
                    WeaponFactory.GetOrCreateHolyAvengerPaladinAttackModifierFeature();
            }

            return holyAvengerPaladinAttackModifier;
        }

        private static RulesetItemProperty FindHolyAvengerPaladinAttackProperty(
            RulesetItem item,
            FeatureDefinitionAttackModifier feature)
        {
            if (item == null || feature == null || item.DynamicItemProperties == null)
                return null;

            foreach (RulesetItemProperty property in item.DynamicItemProperties)
            {
                if (property != null && property.FeatureDefinition == feature)
                    return property;
            }

            return null;
        }

        private static void ApplyPaladinWeaponAttackModifier(
            RulesetCharacterHero hero,
            RulesetItem item)
        {
            if (hero == null || item == null)
                return;

            FeatureDefinitionAttackModifier feature =
                GetHolyAvengerPaladinAttackModifier();
            if (feature == null)
                return;

            ActiveHolyAvengerPaladinBonus previousBonus;
            if (HeroesWithPaladinAttackBonus.TryGetValue(hero.Guid, out previousBonus) &&
                previousBonus != null && previousBonus.Item != null &&
                previousBonus.Item != item)
            {
                RemoveHolyAvengerPaladinAttackProperty(previousBonus.Item, feature);
            }

            RulesetItemProperty property =
                FindHolyAvengerPaladinAttackProperty(item, feature);
            bool propertyAdded = false;

            if (property == null)
            {
                property = item.AddDynamicProperty(
                    feature,
                    RuleDefinitions.ItemPropertyUsage.Unlimited,
                    0,
                    0UL);
                propertyAdded = property != null;
            }

            if (property == null)
            {
                Debug.LogError(LogPrefix + hero.Name +
                    " | Could not attach the Paladin +2/+2 property to Holy Avenger.");
                return;
            }

            HeroesWithPaladinAttackBonus[hero.Guid] =
                new ActiveHolyAvengerPaladinBonus { Hero = hero, Item = item };

            if (propertyAdded)
            {
                RefreshHero(hero);
                Debug.Log(LogPrefix + hero.Name +
                    " | Holy Avenger Paladin enhancement activated: +2 attack/+2 damage (total +5/+5).");
            }
        }

        private static bool RemoveHolyAvengerPaladinAttackProperty(
            RulesetItem item,
            FeatureDefinitionAttackModifier feature)
        {
            RulesetItemProperty property =
                FindHolyAvengerPaladinAttackProperty(item, feature);
            if (property == null)
                return false;

            item.RemoveDynamicProperty(property);
            return true;
        }

        private static void RemovePaladinWeaponAttackModifier(
            RulesetCharacterHero hero,
            RulesetItem currentlyHeldItem)
        {
            ActiveHolyAvengerPaladinBonus trackedBonus = null;
            if (hero != null)
            {
                HeroesWithPaladinAttackBonus.TryGetValue(hero.Guid, out trackedBonus);
                HeroesWithPaladinAttackBonus.Remove(hero.Guid);
            }

            FeatureDefinitionAttackModifier feature =
                GetHolyAvengerPaladinAttackModifier();
            if (feature == null)
                return;

            bool propertyRemoved = false;

            if (trackedBonus != null && trackedBonus.Item != null)
            {
                propertyRemoved |=
                    RemoveHolyAvengerPaladinAttackProperty(trackedBonus.Item, feature);
            }

            if (currentlyHeldItem != null &&
                (trackedBonus == null || trackedBonus.Item != currentlyHeldItem))
            {
                propertyRemoved |=
                    RemoveHolyAvengerPaladinAttackProperty(currentlyHeldItem, feature);
            }

            if (propertyRemoved && hero != null)
            {
                RefreshHero(hero);
                Debug.Log(LogPrefix + hero.Name +
                    " | Holy Avenger Paladin +2/+2 enhancement removed; weapon returns to +3/+3.");
            }
        }

        private static FeatureDefinitionAdditionalDamage GetHolyAvengerRadiantDamageFeature()
        {
            if (holyAvengerRadiantDamageFeature == null)
            {
                holyAvengerRadiantDamageFeature =
                    WeaponFactory.GetOrCreateHolyAvengerRadiantDamageFeature();
            }

            return holyAvengerRadiantDamageFeature;
        }

        private static void ApplyPaladinRadiantDamageFeature(RulesetCharacterHero hero)
        {
            if (hero == null || hero.ActiveFeatures == null)
                return;

            FeatureDefinitionAdditionalDamage feature =
                GetHolyAvengerRadiantDamageFeature();
            if (feature == null)
                return;

            List<FeatureDefinition> featuresForTag;
            if (!hero.ActiveFeatures.TryGetValue(
                    HolyAvengerPaladinRadiantDamageFeatureTag, out featuresForTag) ||
                featuresForTag == null)
            {
                featuresForTag = new List<FeatureDefinition>();
                hero.ActiveFeatures[HolyAvengerPaladinRadiantDamageFeatureTag] = featuresForTag;
            }

            if (featuresForTag.Contains(feature))
            {
                HeroesWithPaladinRadiantDamage[hero.Guid] = hero;
                return;
            }

            featuresForTag.Add(feature);
            hero.ClearFeatureModifiers(HolyAvengerPaladinRadiantDamageFeatureTag);
            hero.UpdateFeatureModifiers(HolyAvengerPaladinRadiantDamageFeatureTag, false);
            RefreshHero(hero);

            HeroesWithPaladinRadiantDamage[hero.Guid] = hero;

            Debug.Log(LogPrefix + hero.Name +
                " | Paladin Holy Avenger power activated: +2d6 Radiant damage against Evil creatures.");
        }

        private static void RemovePaladinRadiantDamageFeature(RulesetCharacterHero hero)
        {
            if (hero == null)
                return;

            HeroesWithPaladinRadiantDamage.Remove(hero.Guid);

            if (hero.ActiveFeatures == null)
                return;

            FeatureDefinitionAdditionalDamage feature =
                GetHolyAvengerRadiantDamageFeature();
            if (feature == null)
                return;

            List<FeatureDefinition> featuresForTag;
            if (!hero.ActiveFeatures.TryGetValue(
                    HolyAvengerPaladinRadiantDamageFeatureTag, out featuresForTag) ||
                featuresForTag == null || !featuresForTag.Contains(feature))
                return;

            hero.ClearFeatureModifiers(HolyAvengerPaladinRadiantDamageFeatureTag);
            featuresForTag.Remove(feature);

            if (featuresForTag.Count == 0)
            {
                hero.ActiveFeatures.Remove(HolyAvengerPaladinRadiantDamageFeatureTag);
            }
            else
            {
                hero.UpdateFeatureModifiers(HolyAvengerPaladinRadiantDamageFeatureTag, false);
            }

            RefreshHero(hero);

            Debug.Log(LogPrefix + hero.Name +
                " | Paladin Holy Avenger Radiant-damage power removed.");
        }

        private static void RefreshHero(RulesetCharacterHero hero)
        {
            if (hero == null)
                return;

            IHeroBuildingCommandService heroCommandService =
                ServiceRepository.GetService<IHeroBuildingCommandService>();

            if (heroCommandService != null)
                heroCommandService.RefreshHero(hero);
            else
                hero.RefreshAll();
        }

        /// <summary>
        /// Creates the once-per-turn Greater Dispel Magic power using the vanilla Dispel
        /// Magic spell's range, but targets a 20-foot-radius position area and keeps
        /// only the native DissipateSpells counter form. There is no single-target
        /// alteration form and no Counterspell behavior.
        /// </summary>
        private static FeatureDefinitionPower GetOrCreateHolyAvengerGreaterDispelPower()
        {
            if (holyAvengerGreaterDispelPower != null)
                return holyAvengerGreaterDispelPower;

            Database<FeatureDefinitionPower> powerDb =
                DatabaseRepository.GetDatabase<FeatureDefinitionPower>();
            Database<SpellDefinition> spellDb =
                DatabaseRepository.GetDatabase<SpellDefinition>();

            if (powerDb == null || spellDb == null)
                return null;

            FeatureDefinitionPower existing =
                powerDb.GetElement(HolyAvengerGreaterDispelPowerName, true);
            if (existing != null)
            {
                // FeatureDefinitionPower has no UsesPerTurn field. TurnStart is the
                // native recharge mode: one use is restored at the start of the
                // wielder's next turn. This also prevents Action Surge from refreshing it.
                bool existingRechargeSet = SetEnumMember(existing, "rechargeRate", "TurnStart");
                bool useCountSet = SetMember(existing, "fixedUsesPerRecharge", 1);
                bool determinationSet = SetEnumMember(existing, "usesDetermination", "Fixed");
                if (!existingRechargeSet || !useCountSet || !determinationSet)
                {
                    Debug.LogError(LogPrefix +
                        "Could not repair existing Greater Dispel Magic turn-start recharge. " +
                        "Set flags: recharge=" + existingRechargeSet + ", uses=" + useCountSet +
                        ", determination=" + determinationSet + ".");
                    return null;
                }

                holyAvengerGreaterDispelPower = existing;
                InitializeGreaterDispelHarmony();
                return holyAvengerGreaterDispelPower;
            }

            SpellDefinition dispelMagic = spellDb.GetElement("DispelMagic", true);
            if (dispelMagic == null || dispelMagic.EffectDescription == null)
            {
                Debug.LogWarning(LogPrefix +
                    "Waiting for the vanilla DispelMagic spell definition before creating Greater Dispel Magic.");
                return null;
            }

            EffectDescription effect = ShallowClone(dispelMagic.EffectDescription) as EffectDescription;
            if (effect == null)
            {
                Debug.LogError(LogPrefix +
                    "Could not clone the vanilla DispelMagic effect description.");
                return null;
            }

            EffectForm counterEffectForm = CreateGreaterDispelCounterEffectForm();
            if (counterEffectForm == null)
                return null;

            List<EffectForm> effectForms = new List<EffectForm> { counterEffectForm };
            bool formsSet = SetMember(effect, "effectForms", effectForms);
            bool targetTypeSet = SetEnumMember(effect, "targetType", "Position");
            bool targetParameterSet = SetMember(effect, "targetParameter", 4);
            bool rangeTypeSet = SetEnumMember(effect, "rangeType", "Distance");
            bool durationSet = SetEnumMember(effect, "durationType", "Instantaneous");
            bool durationParameterSet = SetMember(effect, "durationParameter", 0);
            bool targetSideSet = SetAnyEnumMember(effect, "targetSide",
                "Both", "All", "Any", "AllyAndEnemy", "AllyAndEnemies");

            if (!formsSet || !targetTypeSet || !targetParameterSet || !rangeTypeSet ||
                !durationSet || !durationParameterSet || !targetSideSet)
            {
                Debug.LogError(LogPrefix +
                    "Could not configure the Greater Dispel Magic area effect. " +
                    "Set flags: forms=" + formsSet + ", targetType=" + targetTypeSet +
                    ", radius=" + targetParameterSet + ", rangeType=" + rangeTypeSet +
                    ", duration=" + durationSet + ", targetSide=" + targetSideSet + ".");
                return null;
            }

            // RuleDefinitions.Side.Both allows the burst to dispel ongoing spells
            // affecting allies and enemies alike.

            FeatureDefinitionPower power =
                ScriptableObject.CreateInstance<FeatureDefinitionPower>();
            if (power == null)
                return null;

            power.ForceName(HolyAvengerGreaterDispelPowerName);
            power.SetUserContentGUID(Guid.NewGuid().ToString());
            power.IsUserContent = true;

            GuiPresentation presentation = dispelMagic.GuiPresentation == null
                ? new GuiPresentation()
                : new GuiPresentation(dispelMagic.GuiPresentation);
            presentation.Title = "Greater Dispel Magic";
            presentation.Description =
                "Once on each of your turns, use your action to unleash a 20-foot-radius burst that attempts to dispel ongoing magical effects. " +
                "For each spell, roll a d20 and add your Paladin level against DC 10 + the spell's level. " +
                "A natural 20 succeeds automatically; a natural 1 fails automatically. " +
                "Available only while wielding the Holy Avenger.";

            bool guiSet = SetMember(power, "guiPresentation", presentation);
            bool effectSet = SetMember(power, "effectDescription", effect);
            bool activationSet = SetEnumMember(power, "activationTime", "Action");
            bool rechargeSet = SetEnumMember(power, "rechargeRate", "TurnStart");
            bool usesSet = SetEnumMember(power, "usesDetermination", "Fixed");
            bool fixedUsesSet = SetMember(power, "fixedUsesPerRecharge", 1);
            bool uniqueSet = SetMember(power, "uniqueInstance", true);
            bool castingSet = SetMember(power, "showCasting", true);

            if (!guiSet || !effectSet || !activationSet || !rechargeSet ||
                !usesSet || !fixedUsesSet || !uniqueSet || !castingSet)
            {
                Debug.LogError(LogPrefix +
                    "Could not fully configure Greater Dispel Magic power. " +
                    "Set flags: gui=" + guiSet + ", effect=" + effectSet +
                    ", action=" + activationSet + ", turnStartRecharge=" + rechargeSet +
                    ", uses=" + usesSet + ", fixedUses=" + fixedUsesSet +
                    ", unique=" + uniqueSet + ", casting=" + castingSet + ".");
                UnityEngine.Object.Destroy(power);
                return null;
            }

            powerDb.Add(power);
            holyAvengerGreaterDispelPower =
                powerDb.GetElement(HolyAvengerGreaterDispelPowerName, true);

            if (holyAvengerGreaterDispelPower == null)
            {
                Debug.LogError(LogPrefix +
                    "Greater Dispel Magic power registration verification failed.");
                return null;
            }

            Debug.Log(LogPrefix +
                "Registered Greater Dispel Magic: 20-foot-radius area, action activation, one use recharged at the wielder's turn start, Paladin-level dispel checks.");

            InitializeGreaterDispelHarmony();
            return holyAvengerGreaterDispelPower;
        }

        private static EffectForm CreateGreaterDispelCounterEffectForm()
        {
            try
            {
                CounterForm counter =
                    Activator.CreateInstance(typeof(CounterForm), true) as CounterForm;
                EffectForm form =
                    Activator.CreateInstance(typeof(EffectForm), true) as EffectForm;

                if (counter == null || form == null)
                {
                    Debug.LogError(LogPrefix +
                        "Could not create the native CounterForm/EffectForm objects for Greater Dispel Magic.");
                    return null;
                }

                bool typeSet = SetEnumMember(counter, "type", "DissipateSpells");
                // -1 prevents the native helper from automatically dispelling
                // cantrips/level-zero effects before the Paladin-level roll check.
                bool autoLevelSet = SetMember(counter, "automaticSpellLevel", -1);
                bool baseDcSet = SetMember(counter, "checkBaseDC", 10);
                bool castingAbilitySet = SetMember(counter, "addSpellCastingAbility", false);
                bool proficiencySet = SetMember(counter, "addProficiencyBonus", false);
                bool abilityBonusSet = SetMember(counter, "addAbilityBonus", false);
                bool abilitySet = SetMember(counter, "abilityToAdd", string.Empty);

                bool formTypeSet = SetEnumMember(form, "formType", "Counter");
                bool counterFormSet = SetMember(form, "counterForm", counter);

                if (!typeSet || !autoLevelSet || !baseDcSet || !castingAbilitySet ||
                    !proficiencySet || !abilityBonusSet || !abilitySet ||
                    !formTypeSet || !counterFormSet)
                {
                    Debug.LogError(LogPrefix +
                        "Could not configure native DissipateSpells counter form. " +
                        "Set flags: type=" + typeSet + ", autoLevel=" + autoLevelSet +
                        ", baseDC=" + baseDcSet + ", casting=" + castingAbilitySet +
                        ", proficiency=" + proficiencySet + ", abilityBonus=" + abilityBonusSet +
                        ", ability=" + abilitySet + ", formType=" + formTypeSet +
                        ", counterForm=" + counterFormSet + ".");
                    return null;
                }

                return form;
            }
            catch (Exception ex)
            {
                Debug.LogError(LogPrefix +
                    "Creating Greater Dispel Magic counter form failed: " + ex);
                return null;
            }
        }

        private static bool SetAnyEnumMember(object target, string memberName,
            params string[] candidates)
        {
            if (target == null || candidates == null)
                return false;

            foreach (string candidate in candidates)
            {
                if (SetEnumMember(target, memberName, candidate))
                {
                    Debug.Log(LogPrefix + "Greater Dispel Magic target-side setting: " +
                        memberName + "=" + candidate + ".");
                    return true;
                }
            }

            return false;
        }

        private static void ApplyGreaterDispelMagicPower(RulesetCharacterHero hero)
        {
            if (hero == null || hero.ActiveFeatures == null)
                return;

            FeatureDefinitionPower power = GetOrCreateHolyAvengerGreaterDispelPower();
            if (power == null)
                return;

            // FeatureDefinitionPower registration alone is not enough for Solasta's
            // power-selection UI. GuiWrapperManager keeps a separate lookup map, and
            // UsablePowerBox.Bind dereferences the matching GuiPowerDefinition.
            // Register it here and retry on subsequent update ticks if the GUI manager
            // has not completed its initialization yet.
            if (!EnsureHolyAvengerGreaterDispelGuiDefinition(power))
                return;

            List<FeatureDefinition> featuresForTag;
            if (!hero.ActiveFeatures.TryGetValue(
                    HolyAvengerGreaterDispelFeatureTag, out featuresForTag) ||
                featuresForTag == null)
            {
                featuresForTag = new List<FeatureDefinition>();
                hero.ActiveFeatures[HolyAvengerGreaterDispelFeatureTag] = featuresForTag;
            }

            if (featuresForTag.Contains(power))
            {
                HeroesWithGreaterDispelMagic[hero.Guid] = hero;
                return;
            }

            featuresForTag.Add(power);
            hero.ClearFeatureModifiers(HolyAvengerGreaterDispelFeatureTag);
            hero.UpdateFeatureModifiers(HolyAvengerGreaterDispelFeatureTag, false);
            RefreshHero(hero);
            HeroesWithGreaterDispelMagic[hero.Guid] = hero;

            Debug.Log(LogPrefix + hero.Name +
                " | Greater Dispel Magic activated: action power, limited to one use per turn while Holy Avenger is held.");
        }

        private static void RemoveGreaterDispelMagicPower(RulesetCharacterHero hero)
        {
            if (hero == null)
                return;

            HeroesWithGreaterDispelMagic.Remove(hero.Guid);
            if (hero.ActiveFeatures == null)
                return;

            FeatureDefinitionPower power = GetOrCreateHolyAvengerGreaterDispelPower();
            if (power == null)
                return;

            List<FeatureDefinition> featuresForTag;
            if (!hero.ActiveFeatures.TryGetValue(
                    HolyAvengerGreaterDispelFeatureTag, out featuresForTag) ||
                featuresForTag == null || !featuresForTag.Contains(power))
                return;

            hero.ClearFeatureModifiers(HolyAvengerGreaterDispelFeatureTag);
            featuresForTag.Remove(power);

            if (featuresForTag.Count == 0)
                hero.ActiveFeatures.Remove(HolyAvengerGreaterDispelFeatureTag);
            else
                hero.UpdateFeatureModifiers(HolyAvengerGreaterDispelFeatureTag, false);

            RefreshHero(hero);
            Debug.Log(LogPrefix + hero.Name +
                " | Greater Dispel Magic removed: Holy Avenger no longer qualifies.");
        }

        private static bool EnsureHolyAvengerGreaterDispelGuiDefinition(
            FeatureDefinitionPower power)
        {
            if (power == null || string.IsNullOrEmpty(power.Name))
                return false;

            try
            {
                IGuiWrapperService guiService =
                    ServiceRepository.GetService<IGuiWrapperService>();
                if (guiService == null)
                    return false;

                // This is the same native wrapper map used by GuiWrapperManager's
                // GetGuiPowerDefinition method. The game stores entries by feature name.
                FieldInfo mapField = AccessTools.Field(
                    guiService.GetType(), "powerDefinitionsMap");
                if (mapField == null)
                {
                    if (!greaterDispelGuiWarningLogged)
                    {
                        greaterDispelGuiWarningLogged = true;
                        Debug.LogWarning(LogPrefix +
                            "GuiWrapperManager.powerDefinitionsMap was not found; Greater Dispel Magic GUI registration will retry.");
                    }
                    return false;
                }

                IDictionary guiMap = mapField.GetValue(guiService) as IDictionary;
                if (guiMap == null)
                    return false;

                object existingWrapper = guiMap[power.Name];
                if (existingWrapper == null)
                {
                    if (power.GuiPresentation == null)
                    {
                        if (!greaterDispelGuiWarningLogged)
                        {
                            greaterDispelGuiWarningLogged = true;
                            Debug.LogWarning(LogPrefix +
                                "Greater Dispel Magic has no GuiPresentation; GUI wrapper registration will retry.");
                        }
                        return false;
                    }

                    GuiPowerDefinition wrapper = new GuiPowerDefinition(power);
                    if (wrapper == null)
                        return false;

                    guiMap[power.Name] = wrapper;
                    existingWrapper = guiMap[power.Name];

                    if (existingWrapper != null)
                    {
                        Debug.Log(LogPrefix +
                            "Registered GuiPowerDefinition for " + power.Name + ".");
                        greaterDispelGuiWarningLogged = false;
                    }
                }

                return existingWrapper != null;
            }
            catch (Exception ex)
            {
                if (!greaterDispelGuiWarningLogged)
                {
                    greaterDispelGuiWarningLogged = true;
                    Debug.LogWarning(LogPrefix +
                        "Greater Dispel Magic GUI wrapper registration failed; it will retry: " + ex);
                }
                return false;
            }
        }

        private static void InitializeGreaterDispelHarmony()
        {
            if (greaterDispelHarmonyInitialized || greaterDispelHarmonyInitializationAttempted)
                return;

            greaterDispelHarmonyInitializationAttempted = true;

            MethodInfo applyCounterForm = AccessTools.Method(
                typeof(RulesetImplementationManagerLocation), "ApplyCounterForm");
            MethodInfo dissipateSpells = AccessTools.Method(
                typeof(RulesetCharacter), "DissipateSpells",
                new Type[] { typeof(RulesetActor), typeof(int), typeof(int), typeof(int), typeof(int) });
            MethodInfo dissipateProxySpell = AccessTools.Method(
                typeof(RulesetCharacterEffectProxy), "DissipateSpell");

            if (applyCounterForm == null || dissipateSpells == null || dissipateProxySpell == null)
            {
                Debug.LogError(LogPrefix +
                    "Could not find the native ApplyCounterForm, DissipateSpells, or proxy DissipateSpell method; " +
                    "Greater Dispel Magic will remain unavailable.");
                return;
            }

            try
            {
                greaterDispelHarmony = new Harmony(
                    "SolastaExpandedEquipmentMod.HolyAvenger.GreaterDispelMagic");

                greaterDispelHarmony.Patch(
                    applyCounterForm,
                    prefix: new HarmonyMethod(typeof(HolyAvengerEvilDetection),
                        nameof(GreaterDispelApplyCounterFormPrefix)),
                    finalizer: new HarmonyMethod(typeof(HolyAvengerEvilDetection),
                        nameof(GreaterDispelApplyCounterFormFinalizer)));

                greaterDispelHarmony.Patch(
                    dissipateSpells,
                    prefix: new HarmonyMethod(typeof(HolyAvengerEvilDetection),
                        nameof(GreaterDispelDissipateSpellsPrefix)));

                greaterDispelHarmony.Patch(
                    dissipateProxySpell,
                    prefix: new HarmonyMethod(typeof(HolyAvengerEvilDetection),
                        nameof(GreaterDispelDissipateSpellsPrefix)));

                greaterDispelHarmonyInitialized = true;
                Debug.Log(LogPrefix +
                    "Greater Dispel Magic Paladin-level scaling patch active. Dispel check: d20 + Paladin level vs. DC 10 + spell level.");
            }
            catch (Exception ex)
            {
                Debug.LogError(LogPrefix +
                    "Greater Dispel Magic Harmony initialization failed: " + ex);
            }
        }

        private static void GreaterDispelApplyCounterFormPrefix(
            EffectForm effectForm,
            RulesetImplementationDefinitions.ApplyFormsParams formsParams,
            out GreaterDispelPatchState __state)
        {
            __state = new GreaterDispelPatchState
            {
                PreviousPaladinLevel = currentGreaterDispelPaladinLevel,
                PreviousCasterGuid = currentGreaterDispelCasterGuid
            };

            if (effectForm == null ||
                effectForm.FormType != EffectForm.EffectFormType.Counter ||
                effectForm.CounterForm == null ||
                effectForm.CounterForm.Type != CounterForm.CounterType.DissipateSpells ||
                formsParams.activeEffect == null)
                return;

            object sourceDefinition = ReadMember(
                formsParams.activeEffect, "SourceDefinition");
            string sourceDefinitionName = ReadMemberString(sourceDefinition, "Name");

            if (!string.Equals(sourceDefinitionName,
                    HolyAvengerGreaterDispelPowerName, StringComparison.Ordinal))
                return;

            RulesetCharacterHero caster =
                formsParams.sourceCharacter as RulesetCharacterHero;
            int paladinLevel = GetPaladinLevel(caster);
            if (paladinLevel < 1)
                return;

            currentGreaterDispelPaladinLevel = paladinLevel;
            currentGreaterDispelCasterGuid = caster.Guid;
        }

        private static Exception GreaterDispelApplyCounterFormFinalizer(
            Exception __exception, GreaterDispelPatchState __state)
        {
            currentGreaterDispelPaladinLevel = __state.PreviousPaladinLevel;
            currentGreaterDispelCasterGuid = __state.PreviousCasterGuid;
            return __exception;
        }

        private static void GreaterDispelDissipateSpellsPrefix(object[] __args)
        {
            // Both native character and effect-proxy dispel methods receive the
            // caster first and the roll bonus fifth. object[] keeps this patch
            // compatible with their slightly different final parameter lists.
            if (currentGreaterDispelPaladinLevel < 1 ||
                __args == null || __args.Length < 5)
                return;

            RulesetActor sourceEntity = __args[0] as RulesetActor;
            if (sourceEntity == null)
                return;

            object sourceGuidValue = ReadMember(sourceEntity, "Guid");
            ulong sourceGuid;
            try
            {
                sourceGuid = Convert.ToUInt64(sourceGuidValue);
            }
            catch
            {
                return;
            }

            if (sourceGuid != currentGreaterDispelCasterGuid)
                return;

            try
            {
                int rollBonus = Convert.ToInt32(__args[4]);
                __args[4] = rollBonus + currentGreaterDispelPaladinLevel;
            }
            catch
            {
                // Leave the vanilla bonus unchanged if the runtime signature differs.
            }
        }

        /// <summary>
        /// Retrieves the exact native saving-throw affinity feature used by the
        /// vanilla Mantle of Spell Resistance. This preserves Solasta's six native
        /// advantage groups rather than recreating them.
        /// </summary>
        private static FeatureDefinitionSavingThrowAffinity GetHolyAvengerSpellResistanceFeature()
        {
            if (holyAvengerSpellResistanceFeature != null)
                return holyAvengerSpellResistanceFeature;

            Database<ItemDefinition> itemDb =
                DatabaseRepository.GetDatabase<ItemDefinition>();

            if (itemDb == null)
                return null;

            ItemDefinition mantle = itemDb.GetElement("MantleOfSpellResistance", true);
            if (mantle == null || mantle.StaticProperties == null)
                return null;

            foreach (ItemPropertyDescription property in mantle.StaticProperties)
            {
                if (property == null ||
                    property.Type != ItemPropertyDescription.PropertyType.Feature)
                    continue;

                FeatureDefinitionSavingThrowAffinity affinity =
                    property.FeatureDefinition as FeatureDefinitionSavingThrowAffinity;

                if (affinity == null)
                    continue;

                holyAvengerSpellResistanceFeature = affinity;
                Debug.Log(LogPrefix +
                    "Native Mantle saving-throw feature found: " + affinity.Name + ".");
                return holyAvengerSpellResistanceFeature;
            }

            Debug.LogError(LogPrefix +
                "MantleOfSpellResistance did not contain a FeatureDefinitionSavingThrowAffinity.");
            return null;
        }

        /// <summary>
        /// Reconciles the Paladin aura against the current party. An ally receives
        /// the Mantle feature while within 10 feet of any eligible Holy Avenger
        /// wielder, and loses only the feature granted under this system's tag
        /// after leaving every active aura.
        /// </summary>
        private static void UpdatePaladinSpellResistanceAura(
            IList<GameLocationCharacter> partyCharacters,
            IList<GameLocationCharacter> auraWielders)
        {
            FeatureDefinitionSavingThrowAffinity feature =
                GetHolyAvengerSpellResistanceFeature();

            // The item database can be unavailable during early startup. Do not
            // disturb any already-applied feature while waiting for it.
            if (feature == null)
                return;

            Dictionary<ulong, RulesetCharacterHero> desiredRecipients =
                new Dictionary<ulong, RulesetCharacterHero>();

            if (partyCharacters != null && auraWielders != null &&
                auraWielders.Count > 0)
            {
                foreach (GameLocationCharacter candidate in partyCharacters)
                {
                    if (candidate == null)
                        continue;

                    RulesetCharacterHero ally =
                        candidate.RulesetCharacter as RulesetCharacterHero;

                    if (ally == null)
                        continue;

                    bool withinAnyAura = false;

                    foreach (GameLocationCharacter wielder in auraWielders)
                    {
                        if (IsWithinPaladinSpellResistanceAura(wielder, candidate))
                        {
                            withinAnyAura = true;
                            break;
                        }
                    }

                    if (withinAnyAura)
                        desiredRecipients[ally.Guid] = ally;
                }
            }

            // Remove only recipients no longer covered by any active Paladin wielder.
            List<ulong> previouslyAffectedGuids =
                new List<ulong>(HeroesWithSpellResistanceAura.Keys);

            foreach (ulong guid in previouslyAffectedGuids)
            {
                RulesetCharacterHero previouslyAffected;
                if (!HeroesWithSpellResistanceAura.TryGetValue(guid, out previouslyAffected))
                    continue;

                RulesetCharacterHero stillCovered;
                bool remainsCovered =
                    desiredRecipients.TryGetValue(guid, out stillCovered) &&
                    ReferenceEquals(previouslyAffected, stillCovered);

                if (!remainsCovered)
                    RemovePaladinSpellResistanceAuraFeature(previouslyAffected);
            }

            // Apply the native feature to every currently covered ally.
            foreach (KeyValuePair<ulong, RulesetCharacterHero> entry in desiredRecipients)
                ApplyPaladinSpellResistanceAuraFeature(entry.Value);
        }

        private static bool IsWithinPaladinSpellResistanceAura(
            GameLocationCharacter wielder,
            GameLocationCharacter candidate)
        {
            if (wielder == null || candidate == null ||
                wielder.RulesetCharacter == null || candidate.RulesetCharacter == null)
                return false;

            // Include the wielder itself in the aura.
            if (ReferenceEquals(wielder, candidate) ||
                wielder.RulesetCharacter.Guid == candidate.RulesetCharacter.Guid)
                return true;

            object wielderPosition = ReadMember(wielder, "LocationPosition");
            object candidatePosition = ReadMember(candidate, "LocationPosition");

            int wielderX;
            int wielderY;
            int wielderZ;
            int candidateX;
            int candidateY;
            int candidateZ;

            if (wielderPosition == null || candidatePosition == null ||
                !TryReadCoordinate(wielderPosition, "x", out wielderX) ||
                !TryReadCoordinate(wielderPosition, "y", out wielderY) ||
                !TryReadCoordinate(wielderPosition, "z", out wielderZ) ||
                !TryReadCoordinate(candidatePosition, "x", out candidateX) ||
                !TryReadCoordinate(candidatePosition, "y", out candidateY) ||
                !TryReadCoordinate(candidatePosition, "z", out candidateZ))
                return false;

            int dx = wielderX - candidateX;
            int dy = wielderY - candidateY;
            int dz = wielderZ - candidateZ;
            int distanceSquared = dx * dx + dy * dy + dz * dz;
            int maxDistanceSquared =
                PaladinSpellResistanceAuraRangeCells * PaladinSpellResistanceAuraRangeCells;

            return distanceSquared <= maxDistanceSquared;
        }

        private static void ApplyPaladinSpellResistanceAuraFeature(RulesetCharacterHero hero)
        {
            if (hero == null || hero.ActiveFeatures == null)
                return;

            FeatureDefinitionSavingThrowAffinity feature =
                GetHolyAvengerSpellResistanceFeature();

            if (feature == null)
                return;

            List<FeatureDefinition> featuresForTag;
            if (!hero.ActiveFeatures.TryGetValue(
                    HolyAvengerSpellResistanceAuraFeatureTag, out featuresForTag) ||
                featuresForTag == null)
            {
                featuresForTag = new List<FeatureDefinition>();
                hero.ActiveFeatures[HolyAvengerSpellResistanceAuraFeatureTag] = featuresForTag;
            }

            if (featuresForTag.Contains(feature))
            {
                HeroesWithSpellResistanceAura[hero.Guid] = hero;
                return;
            }

            featuresForTag.Add(feature);
            hero.ClearFeatureModifiers(HolyAvengerSpellResistanceAuraFeatureTag);
            hero.UpdateFeatureModifiers(HolyAvengerSpellResistanceAuraFeatureTag, false);
            RefreshHero(hero);

            HeroesWithSpellResistanceAura[hero.Guid] = hero;

            Debug.Log(LogPrefix + hero.Name +
                " | Holy Avenger Mantle aura applied: advantage on all six saving throws.");
        }

        private static void RemovePaladinSpellResistanceAuraFeature(RulesetCharacterHero hero)
        {
            if (hero == null)
                return;

            FeatureDefinitionSavingThrowAffinity feature =
                GetHolyAvengerSpellResistanceFeature();

            if (feature == null)
                return;

            List<FeatureDefinition> featuresForTag;
            if (hero.ActiveFeatures == null ||
                !hero.ActiveFeatures.TryGetValue(
                    HolyAvengerSpellResistanceAuraFeatureTag, out featuresForTag) ||
                featuresForTag == null || !featuresForTag.Contains(feature))
            {
                HeroesWithSpellResistanceAura.Remove(hero.Guid);
                return;
            }

            hero.ClearFeatureModifiers(HolyAvengerSpellResistanceAuraFeatureTag);
            featuresForTag.Remove(feature);

            if (featuresForTag.Count == 0)
            {
                hero.ActiveFeatures.Remove(HolyAvengerSpellResistanceAuraFeatureTag);
            }
            else
            {
                hero.UpdateFeatureModifiers(HolyAvengerSpellResistanceAuraFeatureTag, false);
            }

            HeroesWithSpellResistanceAura.Remove(hero.Guid);
            RefreshHero(hero);

            Debug.Log(LogPrefix + hero.Name +
                " | Holy Avenger Mantle aura removed: no eligible Paladin wielder within 10 feet.");
        }

        private static GameLocationCharacter FindEvilCreatureWithinRange(
            GameLocationCharacter source,
            IList<GameLocationCharacter> candidates)
        {
            if (source == null || candidates == null)
                return null;

            object sourcePosition = ReadMember(source, "LocationPosition");
            if (sourcePosition == null)
                return null;

            int sourceX;
            int sourceY;
            int sourceZ;

            if (!TryReadCoordinate(sourcePosition, "x", out sourceX) ||
                !TryReadCoordinate(sourcePosition, "y", out sourceY) ||
                !TryReadCoordinate(sourcePosition, "z", out sourceZ))
                return null;

            int maxDistanceSquared = DetectionRangeCells * DetectionRangeCells;

            foreach (GameLocationCharacter candidate in candidates)
            {
                if (candidate == null || ReferenceEquals(candidate, source))
                    continue;

                RulesetCharacterMonster monster =
                    candidate.RulesetCharacter as RulesetCharacterMonster;

                if (monster == null || !IsEvilCreature(monster))
                    continue;

                object evilPosition = ReadMember(candidate, "LocationPosition");
                if (evilPosition == null)
                    continue;

                int evilX;
                int evilY;
                int evilZ;

                if (!TryReadCoordinate(evilPosition, "x", out evilX) ||
                    !TryReadCoordinate(evilPosition, "y", out evilY) ||
                    !TryReadCoordinate(evilPosition, "z", out evilZ))
                    continue;

                int dx = sourceX - evilX;
                int dy = sourceY - evilY;
                int dz = sourceZ - evilZ;
                int distanceSquared = dx * dx + dy * dy + dz * dz;

                if (distanceSquared <= maxDistanceSquared)
                    return candidate;
            }

            return null;
        }

        private static bool IsEvilCreature(RulesetCharacterMonster monster)
        {
            if (monster == null || monster.MonsterDefinition == null)
                return false;

            string alignment =
                ReadMemberString(monster.MonsterDefinition, "Alignment") ??
                ReadMemberString(monster.MonsterDefinition, "alignment");

            return !string.IsNullOrEmpty(alignment) &&
                alignment.IndexOf("Evil", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// Adds temporary SEE alignment tags to aligned creatures within 90 feet of
        /// any active Holy Avenger wielder. Tags are shared between wielders and are
        /// removed only when this class is certain it added them.
        /// </summary>
        private static void UpdateAlignmentTags(
            IList<GameLocationCharacter> candidates,
            IList<GameLocationCharacter> holyAvengerWielders)
        {
            Dictionary<ulong, DesiredAlignmentTag> desiredTags =
                new Dictionary<ulong, DesiredAlignmentTag>();

            if (candidates != null && holyAvengerWielders != null &&
                holyAvengerWielders.Count > 0)
            {
                foreach (GameLocationCharacter candidate in candidates)
                {
                    if (candidate == null || candidate.RulesetCharacter == null)
                        continue;

                    string tag = GetAlignmentTag(candidate.RulesetCharacter);
                    if (string.IsNullOrEmpty(tag))
                        continue;

                    bool withinRange = false;
                    foreach (GameLocationCharacter wielder in holyAvengerWielders)
                    {
                        if (IsWithinDetectionRange(wielder, candidate))
                        {
                            withinRange = true;
                            break;
                        }
                    }

                    if (!withinRange)
                        continue;

                    RulesetCharacter rulesetCharacter = candidate.RulesetCharacter;
                    desiredTags[rulesetCharacter.Guid] = new DesiredAlignmentTag
                    {
                        Character = rulesetCharacter,
                        Tag = tag
                    };
                }
            }

            // Remove only tags that this class previously inserted and that are
            // no longer required by any active Holy Avenger wielder.
            List<ulong> previouslyTaggedGuids =
                new List<ulong>(AppliedAlignmentTags.Keys);

            foreach (ulong guid in previouslyTaggedGuids)
            {
                AppliedAlignmentTag appliedTag;
                if (!AppliedAlignmentTags.TryGetValue(guid, out appliedTag))
                    continue;

                DesiredAlignmentTag desiredTag;
                bool stillNeeded = desiredTags.TryGetValue(guid, out desiredTag) &&
                    ReferenceEquals(appliedTag.Character, desiredTag.Character) &&
                    string.Equals(appliedTag.Tag, desiredTag.Tag, StringComparison.Ordinal);

                bool tagStillPresent = appliedTag.Character != null &&
                    appliedTag.Character.Tags != null &&
                    appliedTag.Character.Tags.Contains(appliedTag.Tag);

                if (!stillNeeded || !tagStillPresent)
                {
                    if (tagStillPresent)
                        RemoveOwnedAlignmentTag(appliedTag);

                    AppliedAlignmentTags.Remove(guid);
                }
            }

            // Add any missing tags. If the tag was already present before this
            // class encountered the creature, leave it alone and do not claim it.
            foreach (KeyValuePair<ulong, DesiredAlignmentTag> entry in desiredTags)
            {
                if (AppliedAlignmentTags.ContainsKey(entry.Key))
                    continue;

                RulesetCharacter character = entry.Value.Character;
                if (character == null || character.Tags == null ||
                    character.Tags.Contains(entry.Value.Tag))
                    continue;

                character.Tags.Add(entry.Value.Tag);
                AppliedAlignmentTags[entry.Key] = new AppliedAlignmentTag
                {
                    Character = character,
                    Tag = entry.Value.Tag
                };

                Debug.Log(LogPrefix + "Applied temporary alignment tag " +
                    entry.Value.Tag + " to " + character.Name +
                    " (within 90 feet of Holy Avenger).");
            }
        }

        private static void RemoveOwnedAlignmentTag(AppliedAlignmentTag appliedTag)
        {
            if (appliedTag == null || appliedTag.Character == null ||
                appliedTag.Character.Tags == null)
                return;

            // The tag is uniquely namespaced for this mod. Remove only the tag
            // recorded as having been added by this class.
            appliedTag.Character.Tags.Remove(appliedTag.Tag);

            Debug.Log(LogPrefix + "Removed temporary alignment tag " +
                appliedTag.Tag + " from " + appliedTag.Character.Name + ".");
        }

        private static string GetAlignmentTag(RulesetCharacter character)
        {
            if (character == null)
                return null;

            string alignment = null;
            RulesetCharacterMonster monster = character as RulesetCharacterMonster;
            if (monster != null && monster.MonsterDefinition != null)
            {
                alignment =
                    ReadMemberString(monster.MonsterDefinition, "Alignment") ??
                    ReadMemberString(monster.MonsterDefinition, "alignment");
            }

            // Some non-monster character types expose alignment directly or
            // through their character definition. Reflection keeps this optional
            // and avoids depending on a particular hero implementation.
            if (string.IsNullOrEmpty(alignment))
            {
                alignment =
                    ReadMemberString(character, "Alignment") ??
                    ReadMemberString(character, "alignment");
            }

            if (string.IsNullOrEmpty(alignment))
            {
                object definition =
                    ReadMember(character, "CharacterDefinition") ??
                    ReadMember(character, "characterDefinition");

                alignment =
                    ReadMemberString(definition, "Alignment") ??
                    ReadMemberString(definition, "alignment");
            }

            if (string.IsNullOrEmpty(alignment))
                return null;

            if (alignment.IndexOf("Evil", StringComparison.OrdinalIgnoreCase) >= 0)
                return "SEEEvil";

            if (alignment.IndexOf("Good", StringComparison.OrdinalIgnoreCase) >= 0)
                return "SEEGood";

            if (alignment.IndexOf("Neutral", StringComparison.OrdinalIgnoreCase) >= 0)
                return "SEENeutral";

            return null;
        }

        private static bool IsWithinDetectionRange(
            GameLocationCharacter source,
            GameLocationCharacter candidate)
        {
            if (source == null || candidate == null || ReferenceEquals(source, candidate))
                return false;

            object sourcePosition = ReadMember(source, "LocationPosition");
            object candidatePosition = ReadMember(candidate, "LocationPosition");
            if (sourcePosition == null || candidatePosition == null)
                return false;

            int sourceX;
            int sourceY;
            int sourceZ;
            int candidateX;
            int candidateY;
            int candidateZ;

            if (!TryReadCoordinate(sourcePosition, "x", out sourceX) ||
                !TryReadCoordinate(sourcePosition, "y", out sourceY) ||
                !TryReadCoordinate(sourcePosition, "z", out sourceZ) ||
                !TryReadCoordinate(candidatePosition, "x", out candidateX) ||
                !TryReadCoordinate(candidatePosition, "y", out candidateY) ||
                !TryReadCoordinate(candidatePosition, "z", out candidateZ))
                return false;

            int dx = sourceX - candidateX;
            int dy = sourceY - candidateY;
            int dz = sourceZ - candidateZ;
            int distanceSquared = dx * dx + dy * dy + dz * dz;
            int maxDistanceSquared = DetectionRangeCells * DetectionRangeCells;

            return distanceSquared <= maxDistanceSquared;
        }

        private static bool ApplyHolyAvengerLight(
            GameLocationCharacter character,
            RulesetCharacterHero hero,
            RulesetItem item)
        {
            if (character == null || hero == null || item == null)
                return false;

            if (item.RulesetLightSource != null)
            {
                Debug.LogWarning(LogPrefix +
                    "Holy Avenger already has a RulesetLightSource; leaving the existing light untouched.");
                return false;
            }

            LightSourceForm lightForm = GetOrCreateHolyAvengerLightForm();
            if (lightForm == null)
                return false;

            IGameLocationVisibilityService visibilityService =
                ServiceRepository.GetService<IGameLocationVisibilityService>();

            if (visibilityService == null)
                return false;

            RulesetLightSource lightSource = new RulesetLightSource(
                lightForm.Color,
                BrightLightCells,
                BrightLightCells + DimLightAdditionalCells,
                lightForm.GraphicsPrefabAssetGUID,
                lightForm.LightSourceType,
                "HolyAvengerEvilGlow",
                hero.Guid,
                item.Guid,
                false,
                default(int3),
                0uL);

            try
            {
                lightSource.Register(generateGuid: true);
                item.RulesetLightSource = lightSource;
                visibilityService.AddCharacterLightSource(character, lightSource);

                bool refreshed = RefreshWeaponGraphics(character);

                LitHolyAvengerWeapons[hero.Guid] = new ActiveHolyAvengerLight
                {
                    Hero = hero,
                    Character = character,
                    Item = item,
                    LightSource = lightSource,
                    GraphicsRefreshPending = !refreshed
                };

                Debug.Log(LogPrefix + hero.Name +
                    " | Holy Avenger detected an Evil creature within 90 feet; blade light activated " +
                    "(90 ft bright / 60 ft additional dim)." +
                    (refreshed ? string.Empty : " Graphics refresh will retry when the model is available."));

                return true;
            }
            catch
            {
                if (ReferenceEquals(item.RulesetLightSource, lightSource))
                    item.RulesetLightSource = null;

                try
                {
                    visibilityService.RemoveCharacterLightSource(character, lightSource);
                }
                catch
                {
                    // Continue cleanup if the source was never added.
                }

                if (lightSource.Guid != 0UL)
                    lightSource.Unregister();

                throw;
            }
        }

        private static void RemoveHolyAvengerLight(ulong heroGuid)
        {
            ActiveHolyAvengerLight activeLight;
            if (!LitHolyAvengerWeapons.TryGetValue(heroGuid, out activeLight))
                return;

            // Turn off the weapon's own emissive material before removing its
            // temporary Evil-detection light source.
            if (activeLight.WeaponEmissionApplied)
            {
                SetHolyAvengerWeaponEmission(activeLight, false);
                activeLight.WeaponEmissionApplied = false;
            }

            LitHolyAvengerWeapons.Remove(heroGuid);

            if (activeLight.Item != null &&
                ReferenceEquals(activeLight.Item.RulesetLightSource, activeLight.LightSource))
            {
                activeLight.Item.RulesetLightSource = null;
            }

            IGameLocationVisibilityService visibilityService =
                ServiceRepository.GetService<IGameLocationVisibilityService>();

            if (visibilityService != null && activeLight.Character != null)
            {
                visibilityService.RemoveCharacterLightSource(
                    activeLight.Character, activeLight.LightSource);
            }

            if (activeLight.LightSource != null && activeLight.LightSource.Guid != 0UL)
                activeLight.LightSource.Unregister();

            // The normal (non-forced) graphics refresh re-checks wielded items.
            // Since the item's RulesetLightSource is now null, Solasta destroys
            // the old weapon-attached light object instead of recreating it.
            RefreshWeaponGraphics(activeLight.Character);

            string heroName = activeLight.Hero == null ? heroGuid.ToString() : activeLight.Hero.Name;
            Debug.Log(LogPrefix + heroName +
                " | no Evil creature within 90 feet or Holy Avenger is no longer held; blade light removed.");
        }

        private static LightSourceForm GetOrCreateHolyAvengerLightForm()
        {
            if (holyAvengerLightForm != null)
                return holyAvengerLightForm;

            Database<FeatureDefinitionLightSource> featureDb =
                DatabaseRepository.GetDatabase<FeatureDefinitionLightSource>();

            if (featureDb == null)
                return null;

            FeatureDefinitionLightSource template =
                featureDb.GetElement("LightSourceFireElemental", true);

            if (template == null || template.LightSourceForm == null)
            {
                Debug.LogError(LogPrefix +
                    "Native LightSourceFireElemental light template is missing.");
                return null;
            }

            object clonedForm = ShallowClone(template.LightSourceForm);
            if (clonedForm == null)
                return null;

            bool configured =
                SetMember(clonedForm, "brightRange", BrightLightCells) &&
                SetMember(clonedForm, "dimAdditionalRange", DimLightAdditionalCells) &&
                SetMember(clonedForm, "color", new Color(1.0f, 1.0f, 1.0f, 1.0f));

            if (!configured)
            {
                Debug.LogError(LogPrefix +
                    "Could not configure Holy Avenger's native light-source form.");
                return null;
            }

            holyAvengerLightForm = clonedForm as LightSourceForm;
            if (holyAvengerLightForm == null)
                return null;

            if (!holyAvengerLightPrefabLogged)
            {
                Debug.Log(LogPrefix +
                    "Holy Avenger light template graphics prefab GUID: " +
                    holyAvengerLightForm.GraphicsPrefabAssetGUID);
                holyAvengerLightPrefabLogged = true;
            }

            return holyAvengerLightForm;
        }

        /// <summary>
        /// Toggles emission on Holy Avenger's actual equipped weapon material instances.
        /// Solasta keeps these separately from the character's armor materials.
        /// </summary>
        private static bool SetHolyAvengerWeaponEmission(ActiveHolyAvengerLight activeLight, bool enabled)
        {
            if (activeLight == null || activeLight.Character == null || activeLight.Item == null)
                return false;

            IWorldLocationEntityFactoryService worldFactory =
                ServiceRepository.GetService<IWorldLocationEntityFactoryService>();

            if (worldFactory == null)
                return false;

            WorldLocationCharacter worldCharacter;
            if (!worldFactory.TryFindWorldCharacter(activeLight.Character, out worldCharacter) ||
                worldCharacter == null || worldCharacter.GraphicsCharacter == null)
                return false;

            GraphicsCharacter graphicsCharacter = worldCharacter.GraphicsCharacter;
            string weaponSlot = null;

            foreach (KeyValuePair<string, RulesetItem> entry in graphicsCharacter.WieldedRulesetItems)
            {
                if (ReferenceEquals(entry.Value, activeLight.Item))
                {
                    weaponSlot = entry.Key;
                    break;
                }
            }

            if (string.IsNullOrEmpty(weaponSlot))
                return false;

            int changedTrackedMaterials = 0;
            List<string> materialNames = new List<string>();
            string weaponName = activeLight.Item.ItemDefinition == null
                ? string.Empty
                : activeLight.Item.ItemDefinition.Name;
            bool repairMissingModelKeywords =
                string.Equals(weaponName, HolyAvengerGreatswordName,
                    StringComparison.OrdinalIgnoreCase) ||
                string.Equals(weaponName, HolyAvengerScimitarName,
                    StringComparison.OrdinalIgnoreCase);

            // First update Solasta's tracked weapon-material instances.
            Material[] trackedMaterials;
            if (graphicsCharacter.WieldedItemMaterials.TryGetValue(weaponSlot, out trackedMaterials) &&
                trackedMaterials != null)
            {
                foreach (Material material in trackedMaterials)
                {
                    if (ApplyHolyAvengerEmissionToMaterial(material, enabled, repairMissingModelKeywords))
                    {
                        changedTrackedMaterials++;
                        materialNames.Add(material.name + " [tracked]");
                    }
                }
            }

            // Then update the materials actually used by the rendered weapon mesh.
            // Some weapon models keep renderer-owned material instances separate
            // from GraphicsCharacter.WieldedItemMaterials. Greatsword+3 appears to
            // use this path, so changing only the tracked array is not sufficient.
            GameObject weaponObject = null;
            if (graphicsCharacter.WieldedInstantiatedItems != null)
                graphicsCharacter.WieldedInstantiatedItems.TryGetValue(weaponSlot, out weaponObject);

            int changedRendererMaterials = 0;
            if (weaponObject != null)
            {
                Renderer[] renderers = weaponObject.GetComponentsInChildren<Renderer>(true);
                if (renderers != null)
                {
                    foreach (Renderer renderer in renderers)
                    {
                        if (renderer == null)
                            continue;

                        // renderer.materials returns the renderer's instantiated
                        // material copies, not merely the shared project materials.
                        Material[] rendererMaterials = renderer.materials;
                        if (rendererMaterials == null || rendererMaterials.Length == 0)
                            continue;

                        bool rendererChanged = false;
                        foreach (Material material in rendererMaterials)
                        {
                            if (ApplyHolyAvengerEmissionToMaterial(material, enabled, repairMissingModelKeywords))
                            {
                                changedRendererMaterials++;
                                rendererChanged = true;
                                materialNames.Add(material.name + " [renderer]");
                            }
                        }

                        if (rendererChanged)
                            renderer.materials = rendererMaterials;
                    }
                }
            }

            int totalChangedMaterials = changedTrackedMaterials + changedRendererMaterials;
            if (totalChangedMaterials == 0)
                return false;

            Debug.Log(LogPrefix + activeLight.Hero.Name +
                " | Holy Avenger weapon emission " + (enabled ? "ENABLED" : "DISABLED") +
                " | slot=" + weaponSlot +
                " | trackedMaterials=" + changedTrackedMaterials +
                " | rendererMaterials=" + changedRendererMaterials +
                " | materials=" + string.Join(", ", materialNames.ToArray()) +
                (enabled ? " | color=" + HolyAvengerBladeEmissionColor : string.Empty));

            return true;
        }

        private static bool ApplyHolyAvengerEmissionToMaterial(
            Material material, bool enabled, bool repairMissingModelKeywords)
        {
            // Holy Avenger's ghost overlay has no emission property, so it is skipped.
            if (material == null || !material.HasProperty("_EmissionColor"))
                return false;

            if (enabled)
            {
                // Capture the material's original state exactly once. This is
                // especially important for the Scimitar and Greatsword, whose
                // normal shader setup differs from the Longsword and Warhammer.
                if (!HolyAvengerOriginalMaterialStates.ContainsKey(material))
                {
                    HolyAvengerMaterialState originalState =
                        new HolyAvengerMaterialState();
                    originalState.EmissionColor = material.GetColor("_EmissionColor");

                    foreach (string keyword in HolyAvengerEmissionKeywords)
                        originalState.Keywords[keyword] = material.IsKeywordEnabled(keyword);

                    HolyAvengerOriginalMaterialStates.Add(material, originalState);
                }

                material.EnableKeyword("_EMISSION_ON");
                material.EnableKeyword("_EMISSION");
                material.EnableKeyword("_EMISSION__");
                material.EnableKeyword("_HASEMISSIONMAP__");

                // The latest renderer diagnostics showed these three keywords
                // on the working Longsword/Warhammer but absent from the
                // Scimitar/Greatsword. Repair only those two model variants.
                if (repairMissingModelKeywords)
                {
                    material.EnableKeyword("_COLORREPLACE_OFF");
                    material.EnableKeyword("_METALLICGLOSSMAP");
                    material.EnableKeyword("_NORMALMAP");
                }

                material.SetColor("_EmissionColor", HolyAvengerBladeEmissionColor);
            }
            else
            {
                HolyAvengerMaterialState originalState;
                if (HolyAvengerOriginalMaterialStates.TryGetValue(material, out originalState))
                {
                    material.SetColor("_EmissionColor", originalState.EmissionColor);
                    foreach (KeyValuePair<string, bool> keywordState in originalState.Keywords)
                    {
                        if (keywordState.Value)
                            material.EnableKeyword(keywordState.Key);
                        else
                            material.DisableKeyword(keywordState.Key);
                    }

                    HolyAvengerOriginalMaterialStates.Remove(material);
                }
                // If this material has no snapshot, it was either never changed
                // by this pass or was already restored through another renderer
                // reference. Leave it untouched rather than applying a second,
                // destructive cleanup.
            }

            return true;
        }

        private static bool RefreshWeaponGraphics(GameLocationCharacter character)
        {
            if (character == null)
                return false;

            IWorldLocationEntityFactoryService worldFactory =
                ServiceRepository.GetService<IWorldLocationEntityFactoryService>();

            if (worldFactory == null)
                return false;

            WorldLocationCharacter worldCharacter;
            if (!worldFactory.TryFindWorldCharacter(character, out worldCharacter) ||
                worldCharacter == null)
                return false;

            GraphicsCharacterHero graphicsHero =
                worldCharacter.GraphicsCharacter as GraphicsCharacterHero;

            if (graphicsHero == null)
                return false;

            IGraphicsCharacterFactoryService graphicsFactory =
                ServiceRepository.GetService<IGraphicsCharacterFactoryService>();

            if (graphicsFactory == null)
                return false;

            // Do not force a full rebuild. Solasta's normal refresh still runs
            // CheckLightSource for equipped weapons, but avoids needless reloads.
            graphicsFactory.RefreshGraphicsCharacter(graphicsHero);
            return true;
        }

        /// <summary>
        /// Logs where Solasta actually instantiated Holy Avenger's light relative to
        /// the equipped weapon and its EffectDummy attachment point.
        /// This runs once after the graphics refresh has had time to complete.
        /// </summary>
        private static bool LogWeaponAttachment(ActiveHolyAvengerLight activeLight)
        {
            if (activeLight == null || activeLight.Character == null ||
                activeLight.Item == null)
                return false;

            IWorldLocationEntityFactoryService worldFactory =
                ServiceRepository.GetService<IWorldLocationEntityFactoryService>();

            if (worldFactory == null)
                return false;

            WorldLocationCharacter worldCharacter;
            if (!worldFactory.TryFindWorldCharacter(activeLight.Character, out worldCharacter) ||
                worldCharacter == null || worldCharacter.GraphicsCharacter == null)
                return false;

            GraphicsCharacter graphicsCharacter = worldCharacter.GraphicsCharacter;

            string weaponSlot = "<not found in WieldedRulesetItems>";
            GameObject weaponObject = null;

            foreach (KeyValuePair<string, RulesetItem> entry in graphicsCharacter.WieldedRulesetItems)
            {
                if (ReferenceEquals(entry.Value, activeLight.Item))
                {
                    weaponSlot = entry.Key;
                    graphicsCharacter.WieldedInstantiatedItems.TryGetValue(
                        weaponSlot, out weaponObject);
                    break;
                }
            }

            GameObject lightObject = null;
            bool lightVisualFound =
                graphicsCharacter.RulesetItemLightSources.TryGetValue(
                    activeLight.Item, out lightObject) && lightObject != null;

            if (weaponObject == null && !lightVisualFound)
            {
                Debug.LogWarning(LogPrefix +
                    "Attachment diagnostic: Holy Avenger is not currently present in the rendered " +
                    "wielded-item list, and no weapon light visual is registered. " +
                    "Slot=" + weaponSlot +
                    ", item RulesetLightSource assigned=" +
                    (activeLight.Item.RulesetLightSource != null) + ".");
                return true;
            }

            Transform effectDummy = weaponObject == null
                ? null
                : FindChildRecursive(weaponObject.transform, "EffectDummy");

            string weaponPosition = weaponObject == null
                ? "<weapon model unavailable>"
                : weaponObject.transform.position.ToString();

            string dummyDetails = effectDummy == null
                ? "<EffectDummy not found>"
                : "name=" + effectDummy.name +
                  ", localPosition=" + effectDummy.localPosition +
                  ", worldPosition=" + effectDummy.position;

            string lightDetails = !lightVisualFound
                ? "<no entry in RulesetItemLightSources>"
                : "object=" + lightObject.name +
                  ", parent=" + (lightObject.transform.parent == null
                      ? "<none>"
                      : lightObject.transform.parent.name) +
                  ", localPosition=" + lightObject.transform.localPosition +
                  ", worldPosition=" + lightObject.transform.position +
                  ", offsetFromWeaponOrigin=" +
                  Vector3.Distance(weaponObject == null
                      ? lightObject.transform.position
                      : weaponObject.transform.position,
                      lightObject.transform.position) +
                  ", GraphicsLightSource=" +
                  (lightObject.GetComponentInChildren<GraphicsLightSource>() != null) +
                  ", UnityLight=" +
                  (lightObject.GetComponentInChildren<Light>() != null);

            string trackedMaterialDetails = DescribeTrackedWeaponMaterials(
                graphicsCharacter, weaponSlot);
            string rendererMaterialDetails = DescribeWeaponRendererMaterials(weaponObject);

            Debug.Log(LogPrefix +
                "Attachment diagnostic | item=" + activeLight.Item.SystemName +
                ", slot=" + weaponSlot +
                ", weaponObject=" + (weaponObject == null ? "<null>" : weaponObject.name) +
                ", weaponWorldPosition=" + weaponPosition +
                ", EffectDummy=" + dummyDetails +
                ", lightVisual=" + lightDetails +
                ", WieldedItemMaterials=" + trackedMaterialDetails +
                ", MeshRendererMaterials=" + rendererMaterialDetails);

            return true;
        }

        private static string DescribeTrackedWeaponMaterials(
            GraphicsCharacter graphicsCharacter, string weaponSlot)
        {
            if (graphicsCharacter == null || string.IsNullOrEmpty(weaponSlot))
                return "<unavailable>";

            Material[] materials;
            if (!graphicsCharacter.WieldedItemMaterials.TryGetValue(weaponSlot, out materials) ||
                materials == null)
                return "<no tracked material array>";

            List<string> details = new List<string>();
            for (int i = 0; i < materials.Length; i++)
            {
                Material material = materials[i];
                if (material == null)
                {
                    details.Add("[" + i + "]=<null>");
                    continue;
                }

                details.Add("[" + i + "]=" + material.name +
                    " | shader=" + (material.shader == null ? "<null>" : material.shader.name) +
                    " | " + DescribeMaterialVisualProperties(material));
            }

            return details.Count == 0 ? "<empty>" : string.Join(" || ", details.ToArray());
        }

        private static string DescribeWeaponRendererMaterials(GameObject weaponObject)
        {
            if (weaponObject == null)
                return "<weapon model unavailable>";

            Renderer[] renderers = weaponObject.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0)
                return "<no Renderer components>";

            List<string> details = new List<string>();
            foreach (Renderer renderer in renderers)
            {
                if (renderer == null)
                    continue;

                Material[] materials = renderer.sharedMaterials;
                if (materials == null || materials.Length == 0)
                {
                    details.Add(renderer.name + "=<no materials>");
                    continue;
                }

                for (int i = 0; i < materials.Length; i++)
                {
                    Material material = materials[i];
                    if (material == null)
                    {
                        details.Add(renderer.name + "[" + i + "]=<null>");
                        continue;
                    }

                    details.Add(renderer.name + "[" + i + "]=" + material.name +
                        " | shader=" + (material.shader == null ? "<null>" : material.shader.name) +
                        " | " + DescribeMaterialVisualProperties(material));
                }
            }

            return details.Count == 0 ? "<no non-null renderer materials>" :
                string.Join(" || ", details.ToArray());
        }

        private static string DescribeMaterialVisualProperties(Material material)
        {
            if (material == null)
                return "<null material>";

            return
                "_Color=" + DescribeMaterialColor(material, "_Color") +
                " | _BaseColor=" + DescribeMaterialColor(material, "_BaseColor") +
                " | _MainTex=" + DescribeMaterialTexture(material, "_MainTex") +
                " | _BaseMap=" + DescribeMaterialTexture(material, "_BaseMap") +
                " | _Metallic=" + DescribeMaterialFloat(material, "_Metallic") +
                " | _Glossiness=" + DescribeMaterialFloat(material, "_Glossiness") +
                " | _Smoothness=" + DescribeMaterialFloat(material, "_Smoothness") +
                " | _EmissionColor=" + DescribeMaterialColor(material, "_EmissionColor") +
                " | _EmissionMap=" + DescribeMaterialTexture(material, "_EmissionMap") +
                " | _EMISSION_ON=" + material.IsKeywordEnabled("_EMISSION_ON") +
                " | _EMISSION=" + material.IsKeywordEnabled("_EMISSION") +
                " | renderQueue=" + material.renderQueue +
                " | keywords=" + string.Join(",", material.shaderKeywords);
        }

        private static string DescribeMaterialColor(Material material, string propertyName)
        {
            return material != null && material.HasProperty(propertyName)
                ? material.GetColor(propertyName).ToString()
                : "<missing>";
        }

        private static string DescribeMaterialFloat(Material material, string propertyName)
        {
            return material != null && material.HasProperty(propertyName)
                ? material.GetFloat(propertyName).ToString("0.###")
                : "<missing>";
        }

        private static string DescribeMaterialTexture(Material material, string propertyName)
        {
            if (material == null || !material.HasProperty(propertyName))
                return "<missing>";

            Texture texture = material.GetTexture(propertyName);
            return texture == null
                ? "<none>"
                : texture.name + " (" + texture.width + "x" + texture.height + ")";
        }

        private static Transform FindChildRecursive(Transform parent, string childName)
        {
            if (parent == null)
                return null;

            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);

                if (string.Equals(child.name, childName, StringComparison.Ordinal))
                    return child;

                Transform nested = FindChildRecursive(child, childName);
                if (nested != null)
                    return nested;
            }

            return null;
        }

        private static object ShallowClone(object source)
        {
            if (source == null)
                return null;

            for (Type type = source.GetType(); type != null; type = type.BaseType)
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

        private static object ReadMember(object instance, string memberName)
        {
            if (instance == null || string.IsNullOrEmpty(memberName))
                return null;

            const BindingFlags flags =
                BindingFlags.Instance |
                BindingFlags.Public |
                BindingFlags.NonPublic;

            for (Type type = instance.GetType(); type != null; type = type.BaseType)
            {
                FieldInfo field = type.GetField(
                    memberName, flags | BindingFlags.DeclaredOnly);

                if (field != null)
                    return field.GetValue(instance);

                PropertyInfo property = type.GetProperty(
                    memberName, flags | BindingFlags.DeclaredOnly);

                if (property != null && property.GetIndexParameters().Length == 0)
                    return property.GetValue(instance, null);

                string alternateName =
                    char.ToUpperInvariant(memberName[0]) + memberName.Substring(1);

                if (!string.Equals(alternateName, memberName, StringComparison.Ordinal))
                {
                    property = type.GetProperty(
                        alternateName, flags | BindingFlags.DeclaredOnly);

                    if (property != null && property.GetIndexParameters().Length == 0)
                        return property.GetValue(instance, null);
                }
            }

            return null;
        }

        private static string ReadMemberString(object instance, string memberName)
        {
            object value = ReadMember(instance, memberName);
            return value == null ? null : Convert.ToString(value);
        }

        private static bool SetMember(object target, string memberName, object value)
        {
            if (target == null || string.IsNullOrEmpty(memberName))
                return false;

            const BindingFlags flags =
                BindingFlags.Instance |
                BindingFlags.Public |
                BindingFlags.NonPublic;

            for (Type type = target.GetType(); type != null; type = type.BaseType)
            {
                FieldInfo field = type.GetField(
                    memberName, flags | BindingFlags.DeclaredOnly);

                if (field != null)
                {
                    if (field.IsInitOnly)
                        return false;

                    field.SetValue(target, value);
                    return true;
                }

                string propertyName =
                    char.ToUpperInvariant(memberName[0]) + memberName.Substring(1);

                PropertyInfo property = type.GetProperty(
                    propertyName, flags | BindingFlags.DeclaredOnly);

                if (property != null && property.GetIndexParameters().Length == 0 &&
                    property.GetSetMethod(true) != null)
                {
                    property.SetValue(target, value, null);
                    return true;
                }
            }

            return false;
        }

        private static bool SetEnumMember(object target, string memberName, string enumValue)
        {
            if (target == null || string.IsNullOrEmpty(memberName))
                return false;

            Type memberType = GetMemberType(target.GetType(), memberName);
            if (memberType == null || !memberType.IsEnum)
                return false;

            try
            {
                object parsed = Enum.Parse(memberType, enumValue, true);
                return SetMember(target, memberName, parsed);
            }
            catch
            {
                return false;
            }
        }

        private static Type GetMemberType(Type type, string memberName)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            for (Type current = type; current != null; current = current.BaseType)
            {
                FieldInfo field = current.GetField(memberName, flags | BindingFlags.DeclaredOnly);
                if (field != null)
                    return field.FieldType;

                string propertyName = char.ToUpperInvariant(memberName[0]) + memberName.Substring(1);
                PropertyInfo property = current.GetProperty(propertyName, flags | BindingFlags.DeclaredOnly);
                if (property != null && property.GetIndexParameters().Length == 0)
                    return property.PropertyType;
            }

            return null;
        }

        private static bool TryReadCoordinate(
            object position, string coordinateName, out int coordinate)
        {
            coordinate = 0;
            object value = ReadMember(position, coordinateName);

            if (value == null)
                return false;

            try
            {
                coordinate = Convert.ToInt32(value);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
