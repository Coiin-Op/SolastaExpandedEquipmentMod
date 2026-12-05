using System;
using System.Collections.Generic;
using System.Reflection;
using TA;
using UnityEngine;

namespace SolastaExpandedEquipmentMod
{
    /// <summary>
    /// Detects True Dragons near the wielder of Carl (internal item ID WyrmsBane).
    /// When a True Dragon is within 90 feet, Carl receives a temporary native
    /// light source on the equipped RulesetItem, so Solasta attaches the visual
    /// effect to the weapon's EffectDummy transform.
    /// </summary>
    public static class TrueDragonDetection
    {
        private const string LogPrefix = "[SEE True Dragon Detection] ";
        private const string WyrmsBaneItemName = "WyrmsBane";
        private const string MainHandSlotName = "MainHandSlot";
        private const string OffHandSlotName = "OffHandSlot";

        // Solasta uses 5-foot cells: 18 cells = 90 feet.
        private const int DetectionRangeCells = 18;
        private const int BrightLightCells = 18;
        private const int DimLightAdditionalCells = 12;
        private const float UpdateIntervalSeconds = 0.5f;

        // Warm auburn-red emission requested for Carl's blade.
        // The elevated red channel keeps the glow vivid while the lower green
        // and blue channels give it a rich copper/auburn tone.
        private static readonly Color CarlBladeEmissionColor =
            new Color(2.0f, 0.55f, 0.30f, 1.0f);

        private static float nextUpdateTime;
        private sealed class ActiveBladeLight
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

        private static LightSourceForm dragonLightForm;
        private static bool dragonLightPrefabLogged;
        private static bool dragonFamilyRosterLogged;
        private static readonly Dictionary<ulong, ActiveBladeLight> LitWeapons =
            new Dictionary<ulong, ActiveBladeLight>();

        /// <summary>
        /// Returns true when Carl is equipped in the active main or off hand.
        /// Inventory and backup weapon configurations do not count.
        /// </summary>
        public static bool IsWyrmsBaneHeld(object character)
        {
            return FindWyrmsBaneItem(character) != null;
        }

        private static RulesetItem FindWyrmsBaneItem(object character)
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

            RulesetItem mainHand = GetWyrmsBaneFromSlot(slots[MainHandSlotName]);
            if (mainHand != null)
                return mainHand;

            return GetWyrmsBaneFromSlot(slots[OffHandSlotName]);
        }

        private static RulesetItem GetWyrmsBaneFromSlot(object slot)
        {
            if (slot == null)
                return null;

            object equippedItem =
                ReadMember(slot, "EquipedItem") ??
                ReadMember(slot, "equipedItem");

            RulesetItem item = equippedItem as RulesetItem;
            if (item == null || item.ItemDefinition == null)
                return null;

            return string.Equals(item.ItemDefinition.Name, WyrmsBaneItemName,
                StringComparison.OrdinalIgnoreCase) ? item : null;
        }

        /// <summary>
        /// Writes a one-time diagnostic roster of creatures whose family is Dragon.
        /// Main may call this every frame; the actual database scan runs only once
        /// after the monster database is available.
        /// </summary>
        public static void LogDragonFamilyRoster()
        {
            if (dragonFamilyRosterLogged)
                return;

            Database<MonsterDefinition> monsterDb =
                DatabaseRepository.GetDatabase<MonsterDefinition>();

            if (monsterDb == null)
                return;

            List<string> dragonNames = new List<string>();

            foreach (MonsterDefinition monster in monsterDb.GetAllElements())
            {
                if (monster == null)
                    continue;

                string family =
                    ReadMemberString(monster, "CharacterFamily") ??
                    ReadMemberString(monster, "characterFamily");

                if (!string.Equals(family, "Dragon", StringComparison.OrdinalIgnoreCase))
                    continue;

                string monsterName =
                    ReadMemberString(monster, "Name") ??
                    ReadMemberString(monster, "name") ??
                    "<unnamed dragon-family creature>";

                dragonNames.Add(monsterName);
            }

            dragonNames.Sort(StringComparer.OrdinalIgnoreCase);

            Debug.Log(LogPrefix + "Dragon-family roster (" + dragonNames.Count + "): " +
                string.Join(", ", dragonNames.ToArray()));

            dragonFamilyRosterLogged = true;
        }

        /// <summary>
        /// Called by Main.OnUpdate. Applies or removes a light source on Carl's
        /// equipped RulesetItem when the wielder is near a True Dragon.
        /// </summary>
        public static void UpdateDetection()
        {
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

                foreach (GameLocationCharacter partyCharacter in characterService.PartyCharacters)
                {
                    if (partyCharacter == null)
                        continue;

                    RulesetCharacterHero hero =
                        partyCharacter.RulesetCharacter as RulesetCharacterHero;

                    if (hero == null)
                        continue;

                    partyHeroGuids.Add(hero.Guid);

                    RulesetItem heldCarl = FindWyrmsBaneItem(hero);
                    GameLocationCharacter nearbyDragon = heldCarl == null
                        ? null
                        : FindTrueDragonWithinRange(
                            partyCharacter,
                            characterService.ValidCharacters);

                    ActiveBladeLight activeLight;
                    bool isAlreadyLit = LitWeapons.TryGetValue(hero.Guid, out activeLight);

                    // Remove the previous light if the dragon left, Carl was
                    // put away, or a different item is now in the hand.
                    if (isAlreadyLit &&
                        (nearbyDragon == null ||
                         activeLight.Item != heldCarl ||
                         activeLight.Item.RulesetLightSource != activeLight.LightSource))
                    {
                        RemoveDragonLight(hero.Guid);
                        isAlreadyLit = false;
                    }

                    if (nearbyDragon != null && heldCarl != null)
                    {
                        if (!isAlreadyLit)
                        {
                            ApplyDragonLight(partyCharacter, hero, heldCarl);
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
                                // until Carl's weapon material is found.
                                if (!activeLight.WeaponEmissionApplied)
                                {
                                    activeLight.WeaponEmissionApplied =
                                        SetCarlWeaponEmission(activeLight, true);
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

                // Remove lights from heroes who left the active party/location.
                List<ulong> trackedHeroGuids = new List<ulong>(LitWeapons.Keys);
                foreach (ulong heroGuid in trackedHeroGuids)
                {
                    if (!partyHeroGuids.Contains(heroGuid))
                        RemoveDragonLight(heroGuid);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError(LogPrefix + "Update failed: " + ex);
            }
        }

        private static GameLocationCharacter FindTrueDragonWithinRange(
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

                if (monster == null || !IsTrueDragon(monster))
                    continue;

                object dragonPosition = ReadMember(candidate, "LocationPosition");
                if (dragonPosition == null)
                    continue;

                int dragonX;
                int dragonY;
                int dragonZ;

                if (!TryReadCoordinate(dragonPosition, "x", out dragonX) ||
                    !TryReadCoordinate(dragonPosition, "y", out dragonY) ||
                    !TryReadCoordinate(dragonPosition, "z", out dragonZ))
                    continue;

                int dx = sourceX - dragonX;
                int dy = sourceY - dragonY;
                int dz = sourceZ - dragonZ;
                int distanceSquared = dx * dx + dy * dy + dz * dz;

                if (distanceSquared <= maxDistanceSquared)
                    return candidate;
            }

            return null;
        }

        private static bool IsTrueDragon(RulesetCharacterMonster monster)
        {
            if (monster == null || monster.MonsterDefinition == null)
                return false;

            string family =
                ReadMemberString(monster.MonsterDefinition, "CharacterFamily") ??
                ReadMemberString(monster.MonsterDefinition, "characterFamily");

            if (!string.Equals(family, "Dragon", StringComparison.OrdinalIgnoreCase))
                return false;

            string monsterName =
                ReadMemberString(monster.MonsterDefinition, "Name") ??
                ReadMemberString(monster.MonsterDefinition, "name") ??
                string.Empty;

            // Explicit impostors and dragon-like creatures are not True Dragons.
            if (string.Equals(monsterName, "GreenDragon_MasterOfConjuration_Fake",
                    StringComparison.OrdinalIgnoreCase) ||
                string.Equals(monsterName, "Conjuration_TheID_TheBeast",
                    StringComparison.OrdinalIgnoreCase))
                return false;

            if (monsterName.IndexOf("Wyvern", StringComparison.OrdinalIgnoreCase) >= 0 ||
                monsterName.IndexOf("Drake", StringComparison.OrdinalIgnoreCase) >= 0)
                return false;

            return true;
        }

        private static bool ApplyDragonLight(
            GameLocationCharacter character,
            RulesetCharacterHero hero,
            RulesetItem item)
        {
            if (character == null || hero == null || item == null)
                return false;

            if (item.RulesetLightSource != null)
            {
                Debug.LogWarning(LogPrefix +
                    "Carl already has a RulesetLightSource; leaving the existing light untouched.");
                return false;
            }

            LightSourceForm lightForm = GetOrCreateDragonLightForm();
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
                "CarlsDragonlight",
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

                LitWeapons[hero.Guid] = new ActiveBladeLight
                {
                    Hero = hero,
                    Character = character,
                    Item = item,
                    LightSource = lightSource,
                    GraphicsRefreshPending = !refreshed
                };

                Debug.Log(LogPrefix + hero.Name +
                    " | Carl detected a True Dragon within 90 feet; blade light activated " +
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

        private static void RemoveDragonLight(ulong heroGuid)
        {
            ActiveBladeLight activeLight;
            if (!LitWeapons.TryGetValue(heroGuid, out activeLight))
                return;

            // Turn off the weapon's own emissive material before removing its
            // temporary dragon light source.
            if (activeLight.WeaponEmissionApplied)
            {
                SetCarlWeaponEmission(activeLight, false);
                activeLight.WeaponEmissionApplied = false;
            }

            LitWeapons.Remove(heroGuid);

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
                " | no True Dragon within 90 feet or Carl is no longer held; blade light removed.");
        }

        private static LightSourceForm GetOrCreateDragonLightForm()
        {
            if (dragonLightForm != null)
                return dragonLightForm;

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
                SetMember(clonedForm, "color", new Color(1.0f, 0.96f, 0.82f, 1.0f));

            if (!configured)
            {
                Debug.LogError(LogPrefix +
                    "Could not configure Carl's native light-source form.");
                return null;
            }

            dragonLightForm = clonedForm as LightSourceForm;
            if (dragonLightForm == null)
                return null;

            if (!dragonLightPrefabLogged)
            {
                Debug.Log(LogPrefix +
                    "Greater Amulet light template graphics prefab GUID: " +
                    dragonLightForm.GraphicsPrefabAssetGUID);
                dragonLightPrefabLogged = true;
            }

            return dragonLightForm;
        }

        /// <summary>
        /// Toggles emission on Carl's actual equipped weapon material instances.
        /// Solasta keeps these separately from the character's armor materials.
        /// </summary>
        private static bool SetCarlWeaponEmission(ActiveBladeLight activeLight, bool enabled)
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

            Material[] materials;
            if (!graphicsCharacter.WieldedItemMaterials.TryGetValue(weaponSlot, out materials) ||
                materials == null || materials.Length == 0)
                return false;

            int changedMaterials = 0;
            List<string> materialNames = new List<string>();

            foreach (Material material in materials)
            {
                // Carl's ghost overlay has no emission property, so it is skipped.
                if (material == null || !material.HasProperty("_EmissionColor"))
                    continue;

                if (enabled)
                {
                    material.EnableKeyword("_EMISSION_ON");
                    material.SetColor("_EmissionColor", CarlBladeEmissionColor);
                }
                else
                {
                    material.DisableKeyword("_EMISSION_ON");
                    material.SetColor("_EmissionColor", Color.black);
                }

                changedMaterials++;
                materialNames.Add(material.name);
            }

            if (changedMaterials == 0)
                return false;

            Debug.Log(LogPrefix + activeLight.Hero.Name +
                " | Carl weapon emission " + (enabled ? "ENABLED" : "DISABLED") +
                " | slot=" + weaponSlot +
                " | materialCount=" + changedMaterials +
                " | materials=" + string.Join(", ", materialNames.ToArray()) +
                (enabled ? " | color=" + CarlBladeEmissionColor : string.Empty));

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
        /// Logs where Solasta actually instantiated Carl's light relative to
        /// the equipped weapon and its EffectDummy attachment point.
        /// This runs once after the graphics refresh has had time to complete.
        /// </summary>
        private static bool LogWeaponAttachment(ActiveBladeLight activeLight)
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
                    "Attachment diagnostic: Carl is not currently present in the rendered " +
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

                bool hasEmissionColor = material.HasProperty("_EmissionColor");
                string emissionColor = hasEmissionColor
                    ? material.GetColor("_EmissionColor").ToString()
                    : "<property missing>";
                bool hasEmissionMap = material.HasProperty("_EmissionMap");
                Texture emissionMap = hasEmissionMap ? material.GetTexture("_EmissionMap") : null;

                details.Add("[" + i + "]=" + material.name +
                    " | shader=" + (material.shader == null ? "<null>" : material.shader.name) +
                    " | hasEmissionColor=" + hasEmissionColor +
                    " | emissionMap=" + (emissionMap == null ? "<none>" : emissionMap.name) +
                    " | _EMISSION_ON=" + material.IsKeywordEnabled("_EMISSION_ON") +
                    " | _EMISSION=" + material.IsKeywordEnabled("_EMISSION") +
                    " | emissionColor=" + emissionColor);
            }

            return details.Count == 0 ? "<empty>" : string.Join(" || ", details.ToArray());
        }

        private static string DescribeWeaponRendererMaterials(GameObject weaponObject)
        {
            if (weaponObject == null)
                return "<weapon model unavailable>";

            MeshRenderer[] renderers = weaponObject.GetComponentsInChildren<MeshRenderer>(true);
            if (renderers == null || renderers.Length == 0)
                return "<no MeshRenderer components>";

            List<string> details = new List<string>();
            foreach (MeshRenderer renderer in renderers)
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

                    bool hasEmissionColor = material.HasProperty("_EmissionColor");
                    string emissionColor = hasEmissionColor
                        ? material.GetColor("_EmissionColor").ToString()
                        : "<property missing>";
                    bool hasEmissionMap = material.HasProperty("_EmissionMap");
                    Texture emissionMap = hasEmissionMap ? material.GetTexture("_EmissionMap") : null;

                    details.Add(renderer.name + "[" + i + "]=" + material.name +
                        " | shader=" + (material.shader == null ? "<null>" : material.shader.name) +
                        " | hasEmissionColor=" + hasEmissionColor +
                        " | emissionMap=" + (emissionMap == null ? "<none>" : emissionMap.name) +
                        " | _EMISSION_ON=" + material.IsKeywordEnabled("_EMISSION_ON") +
                        " | emissionColor=" + emissionColor);
                }
            }

            return details.Count == 0 ? "<no non-null renderer materials>" :
                string.Join(" || ", details.ToArray());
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
