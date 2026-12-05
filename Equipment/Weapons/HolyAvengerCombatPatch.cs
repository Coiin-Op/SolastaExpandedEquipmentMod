using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SolastaExpandedEquipmentMod
{
    /// <summary>
    /// Implements the Holy Avenger's Paladin-only Good-aligned weapon damage.
    /// A custom attack tag is added only to attacks made with the Holy Avenger
    /// by a hero who has at least one Paladin level. The damage-processing
    /// patch then ignores matching physical Damage Reduction providers for
    /// those attacks. Resistance and immunity are not bypassed.
    /// </summary>
    public static class HolyAvengerCombatPatch
    {
        private const string LogPrefix = "[SEE Holy Avenger Combat] ";
        private const string PaladinAlignedAttackTag = "SEEGodAligned";

        private static bool attackModePatchInitialized;
        private static bool damageReductionPatchInitialized;
        private static CharacterClassDefinition paladinClassDefinition;

        private static int alignedAttackTagsApplied;
        private static int reductionsBypassed;
        private const int MaxDiagnosticLogs = 20;

        public static void Initialize()
        {
            try
            {
                Type characterType = AccessTools.TypeByName("RulesetCharacter");
                MethodInfo computeAttackModifier = characterType == null
                    ? null
                    : AccessTools.Method(characterType, "ComputeAttackModifier");

                Type implementationManagerType =
                    AccessTools.TypeByName("RulesetImplementationManager");
                MethodInfo modulateSustainedDamage = implementationManagerType == null
                    ? null
                    : AccessTools.Method(
                        implementationManagerType,
                        "ModulateSustainedDamage");

                if (computeAttackModifier == null)
                {
                    Debug.LogError(LogPrefix +
                        "Could not find RulesetCharacter.ComputeAttackModifier.");
                }
                else if (!attackModePatchInitialized)
                {
                    Harmony harmony = new Harmony(
                        "SolastaExpandedEquipmentMod.HolyAvengerCombatPatch");
                    HarmonyMethod prefix = new HarmonyMethod(
                        typeof(HolyAvengerCombatPatch).GetMethod(
                            nameof(BeforeComputeAttackModifier),
                            BindingFlags.Static | BindingFlags.NonPublic));

                    harmony.Patch(computeAttackModifier, prefix: prefix);
                    attackModePatchInitialized = true;
                    Debug.Log(LogPrefix +
                        "Attack-mode tag patch active: Paladin Holy Avenger attacks receive " +
                        PaladinAlignedAttackTag + ".");
                }

                if (modulateSustainedDamage == null)
                {
                    Debug.LogError(LogPrefix +
                        "Could not find RulesetImplementationManager.ModulateSustainedDamage.");
                }
                else if (!damageReductionPatchInitialized)
                {
                    Harmony harmony = new Harmony(
                        "SolastaExpandedEquipmentMod.HolyAvengerCombatPatch");
                    HarmonyMethod prefix = new HarmonyMethod(
                        typeof(HolyAvengerCombatPatch).GetMethod(
                            nameof(BeforeModulateSustainedDamage),
                            BindingFlags.Static | BindingFlags.NonPublic));

                    harmony.Patch(modulateSustainedDamage, prefix: prefix);
                    damageReductionPatchInitialized = true;
                    Debug.Log(LogPrefix +
                        "Damage-reduction patch active: Good-aligned Holy Avenger attacks " +
                        "bypass matching physical Damage Reduction only.");
                }
            }
            catch (Exception ex)
            {
                Debug.LogError(LogPrefix + "Patch initialization failed: " + ex);
            }
        }

        /// <summary>
        /// ComputeAttackModifier arguments in this game are: defender,
        /// attack mode, and action modifier. Mark only the exact Holy Avenger
        /// attack mode, and remove our tag from all other modes.
        /// </summary>
        private static void BeforeComputeAttackModifier(
            object __instance,
            object[] __args)
        {
            try
            {
                if (__args == null || __args.Length < 2)
                    return;

                object attackMode = __args[1];
                if (attackMode == null)
                    return;

                RulesetCharacterHero hero = __instance as RulesetCharacterHero;
                bool shouldBeGoodAligned =
                    hero != null &&
                    HasAtLeastOnePaladinLevel(hero) &&
                    HolyAvengerEvilDetection.IsHolyAvengerHeld(hero) &&
                    IsHolyAvengerAttackMode(attackMode);

                UpdateAttackTag(attackMode, shouldBeGoodAligned);
            }
            catch (Exception ex)
            {
                Debug.LogWarning(LogPrefix +
                    "Could not update Holy Avenger attack tag: " + ex.Message);
            }
        }

        /// <summary>
        /// RulesetImplementationManager.ModulateSustainedDamage signature:
        /// provider, provider damage type, damaged actor, incoming damage type,
        /// multiplier, source tags, first-damage flag, and damage-reduction out value.
        /// Skip only the matching Reduction provider for physical weapon damage
        /// when the attack carries our Good-aligned tag.
        /// </summary>
        private static bool BeforeModulateSustainedDamage(
            object[] __args,
            ref float __result)
        {
            try
            {
                if (__args == null || __args.Length < 8)
                    return true;

                object provider = __args[0];
                string providerDamageType = SafeToString(__args[1]);
                string incomingDamageType = SafeToString(__args[3]);
                float multiplier = Convert.ToSingle(__args[4]);
                List<string> sourceTags = __args[5] as List<string>;

                if (provider == null || sourceTags == null ||
                    !sourceTags.Contains(PaladinAlignedAttackTag))
                    return true;

                // A Good-aligned weapon bypasses weapon Damage Reduction, not
                // elemental/radiant resistance or immunity. Keep this limited
                // to the three physical weapon damage types.
                if (!IsPhysicalWeaponDamage(incomingDamageType) ||
                    !string.Equals(providerDamageType, incomingDamageType,
                        StringComparison.OrdinalIgnoreCase))
                    return true;

                string affinityType = ReadMember(provider, "DamageAffinityType");
                if (!string.Equals(affinityType, "Reduction",
                    StringComparison.OrdinalIgnoreCase))
                    return true;

                // This provider would subtract flat physical damage. Returning
                // the incoming multiplier unchanged and skipping only this
                // provider leaves resistance, immunity, and other providers alone.
                __result = multiplier;

                if (reductionsBypassed < MaxDiagnosticLogs)
                {
                    reductionsBypassed++;
                    Debug.Log(LogPrefix + "GOOD-ALIGNED HIT #" + reductionsBypassed +
                        " | bypassed " + providerDamageType + " Damage Reduction provider " +
                        ReadMember(provider, "Name") + ".");
                    if (reductionsBypassed == MaxDiagnosticLogs)
                        Debug.Log(LogPrefix + "Further bypass logs suppressed.");
                }

                return false;
            }
            catch (Exception ex)
            {
                Debug.LogWarning(LogPrefix +
                    "Damage-reduction check failed; vanilla damage handling will continue: " +
                    ex.Message);
                return true;
            }
        }

        private static bool IsPhysicalWeaponDamage(string damageType)
        {
            return string.Equals(damageType, "DamageSlashing",
                       StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(damageType, "DamageBludgeoning",
                       StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(damageType, "DamagePiercing",
                       StringComparison.OrdinalIgnoreCase);
        }

        private static void UpdateAttackTag(object attackMode, bool shouldHaveTag)
        {
            object tagObject = ReadMemberObject(attackMode, "AttackTags") ??
                               ReadMemberObject(attackMode, "attackTags");
            List<string> attackTags = tagObject as List<string>;
            if (attackTags == null)
                return;

            bool alreadyPresent = attackTags.Contains(PaladinAlignedAttackTag);

            if (shouldHaveTag && !alreadyPresent)
            {
                attackTags.Add(PaladinAlignedAttackTag);

                if (alignedAttackTagsApplied < MaxDiagnosticLogs)
                {
                    alignedAttackTagsApplied++;
                    Debug.Log(LogPrefix + "GOOD-ALIGNED ATTACK TAG #" +
                        alignedAttackTagsApplied + " added to Holy Avenger attack mode.");
                    if (alignedAttackTagsApplied == MaxDiagnosticLogs)
                        Debug.Log(LogPrefix + "Further attack-tag logs suppressed.");
                }
            }
            else if (!shouldHaveTag && alreadyPresent)
            {
                attackTags.Remove(PaladinAlignedAttackTag);
            }
        }

        private static bool HasAtLeastOnePaladinLevel(RulesetCharacterHero hero)
        {
            if (hero == null || hero.ClassesAndLevels == null)
                return false;

            if (paladinClassDefinition == null)
            {
                Database<CharacterClassDefinition> classDb =
                    DatabaseRepository.GetDatabase<CharacterClassDefinition>();
                if (classDb == null)
                    return false;

                paladinClassDefinition = classDb.GetElement("Paladin", true);
                if (paladinClassDefinition == null)
                {
                    Debug.LogError(LogPrefix +
                        "Vanilla Paladin class definition was not found.");
                    return false;
                }
            }

            int paladinLevel;
            return hero.ClassesAndLevels.TryGetValue(
                       paladinClassDefinition, out paladinLevel) &&
                   paladinLevel >= 1;
        }

        private static bool IsHolyAvengerAttackMode(object attackMode)
        {
            string[] memberNames =
            {
                "weaponDefinition", "WeaponDefinition",
                "sourceDefinition", "SourceDefinition",
                "itemDefinition", "ItemDefinition",
                "weapon", "Weapon",
                "sourceObject", "SourceObject"
            };

            foreach (string memberName in memberNames)
            {
                object value = ReadMemberObject(attackMode, memberName);
                if (IsHolyAvengerItemOrDefinition(value))
                    return true;
            }

            // Some builds nest the item/source object under a differently named
            // weapon or item member. Inspect only those members, not the whole mode.
            foreach (MemberInfo member in GetMembers(attackMode.GetType()))
            {
                if (member.Name.IndexOf("weapon", StringComparison.OrdinalIgnoreCase) < 0 &&
                    member.Name.IndexOf("item", StringComparison.OrdinalIgnoreCase) < 0 &&
                    member.Name.IndexOf("source", StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                if (IsHolyAvengerItemOrDefinition(GetMemberValue(attackMode, member)))
                    return true;
            }

            return false;
        }

        private static bool IsHolyAvengerItemOrDefinition(object value)
        {
            if (value == null)
                return false;

            if (IsHolyAvengerName(ReadMember(value, "Name")))
                return true;

            object itemDefinition = ReadMemberObject(value, "ItemDefinition") ??
                                   ReadMemberObject(value, "itemDefinition");
            return itemDefinition != null &&
                   IsHolyAvengerName(ReadMember(itemDefinition, "Name"));
        }

        private static bool IsHolyAvengerName(string name)
        {
            return HolyAvengerEvilDetection.IsHolyAvengerWeaponName(name);
        }

        private static string ReadMember(object target, string name)
        {
            object value = ReadMemberObject(target, name);
            return value == null ? null : SafeToString(value);
        }

        private static object ReadMemberObject(object target, string name)
        {
            if (target == null || string.IsNullOrEmpty(name))
                return null;

            const BindingFlags flags =
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

            for (Type current = target.GetType(); current != null; current = current.BaseType)
            {
                FieldInfo field = current.GetField(
                    name, flags | BindingFlags.DeclaredOnly);
                if (field != null)
                    return field.GetValue(target);

                PropertyInfo property = current.GetProperty(
                    name, flags | BindingFlags.DeclaredOnly);
                if (property != null && property.GetIndexParameters().Length == 0 &&
                    property.GetGetMethod(true) != null)
                    return property.GetValue(target, null);

                string alternateName =
                    char.ToUpperInvariant(name[0]) + name.Substring(1);
                if (!string.Equals(alternateName, name, StringComparison.Ordinal))
                {
                    property = current.GetProperty(
                        alternateName, flags | BindingFlags.DeclaredOnly);
                    if (property != null && property.GetIndexParameters().Length == 0 &&
                        property.GetGetMethod(true) != null)
                        return property.GetValue(target, null);
                }
            }

            return null;
        }

        private static MemberInfo[] GetMembers(Type type)
        {
            const BindingFlags flags =
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic |
                BindingFlags.DeclaredOnly;
            List<MemberInfo> members = new List<MemberInfo>();

            for (Type current = type; current != null; current = current.BaseType)
            {
                members.AddRange(current.GetFields(flags));
                members.AddRange(current.GetProperties(flags));
            }

            return members.ToArray();
        }

        private static object GetMemberValue(object target, MemberInfo member)
        {
            try
            {
                FieldInfo field = member as FieldInfo;
                if (field != null)
                    return field.GetValue(target);

                PropertyInfo property = member as PropertyInfo;
                if (property != null && property.GetIndexParameters().Length == 0 &&
                    property.GetGetMethod(true) != null)
                    return property.GetValue(target, null);
            }
            catch (Exception ex)
            {
                Debug.LogWarning(LogPrefix +
                    "Could not inspect attack-mode member " + member.Name +
                    ": " + ex.Message);
            }

            return null;
        }

        private static string SafeToString(object value)
        {
            try
            {
                return value == null ? null : value.ToString();
            }
            catch
            {
                return null;
            }
        }
    }
}
