using HarmonyLib;
using RimWorld;
using Verse;
using System;
using System.Collections.Generic;

namespace CrystalTech
{
    public static class PowerOverlapUtility
    {
        public const string PackageId = "Maiya.CrystalTech";

        public static readonly HashSet<Building> KnownPoweredBuildings = new HashSet<Building>();
        public static readonly HashSet<CompPower> ConflictConnectorComps = new HashSet<CompPower>();
        public static readonly HashSet<CompPower> ConflictSkippedComps = new HashSet<CompPower>();

        public static bool IsOurPoweredDef(ThingDef def)
        {
            if (def == null || def.IsFrame || def.IsBlueprint) return false;
            if (def.modContentPack == null) return false;
            if (!string.Equals(def.modContentPack.PackageId, PackageId, StringComparison.OrdinalIgnoreCase)) return false;
            return def.EverTransmitsPower;
        }

        public static bool IsOurPowerBuildable(BuildableDef def)
        {
            if (!(def is ThingDef thingDef)) return false;
            if (thingDef.IsFrame || thingDef.IsBlueprint)
            {
                return IsOurPoweredDef(thingDef.entityDefToBuild as ThingDef);
            }
            return IsOurPoweredDef(thingDef);
        }

        private static bool IsMarkedConflict(CompPower comp)
        {
            return comp != null && (ConflictConnectorComps.Contains(comp) || ConflictSkippedComps.Contains(comp));
        }

        private static bool RawTransmitsPower(Building building)
        {
            if (building == null || building.def == null || !building.def.EverTransmitsPower) return false;
            if (IsOurPoweredDef(building.def))
            {
                CompPower powerComp = building.PowerComp;
                if (powerComp == null || powerComp.Props == null || !powerComp.Props.transmitsPower) return false;
                return !IsMarkedConflict(powerComp);
            }
            return building.TransmitsPowerNow;
        }

        public static bool HasOtherPowerTransmitter(Building self)
        {
            if (self == null || !self.Spawned || self.Map == null || self.def == null) return false;
            foreach (IntVec3 cell in self.OccupiedRect())
            {
                List<Thing> things = self.Map.thingGrid.ThingsListAt(cell);
                for (int i = 0; i < things.Count; i++)
                {
                    Thing thing = things[i];
                    if (thing == self) continue;
                    if (!(thing is Building building)) continue;
                    if (building.Destroyed || !building.Spawned || building.def == null) continue;
                    if (RawTransmitsPower(building)) return true;
                }
            }
            return false;
        }

        public static bool IsOurConflictBuilding(Building building)
        {
            if (building == null || building.def == null || !IsOurPoweredDef(building.def)) return false;
            CompPower powerComp = building.PowerComp;
            if (IsMarkedConflict(powerComp)) return true;
            return HasOtherPowerTransmitter(building);
        }

        public static void MarkConflictConnector(CompPower comp)
        {
            if (comp != null) ConflictConnectorComps.Add(comp);
        }

        public static void ClearConflictComp(CompPower comp)
        {
            if (comp == null) return;
            ConflictConnectorComps.Remove(comp);
            ConflictSkippedComps.Remove(comp);
        }
    }

    [HarmonyPatch(typeof(GenSpawn), nameof(GenSpawn.SpawningWipes))]
    public static class GenSpawn_SpawningWipes_PowerOverlapPatch
    {
        static bool Prefix(BuildableDef newEntDef, BuildableDef oldEntDef, ref bool __result)
        {
            if (!PowerOverlapUtility.IsOurPowerBuildable(newEntDef)) return true;
            if (!(oldEntDef is ThingDef oldDef)) return true;
            if (oldDef.IsFrame || oldDef.IsBlueprint) return true;
            if (oldDef.building == null || !oldDef.building.isPowerConduit) return true;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(Building), "TransmitsPowerNow", MethodType.Getter)]
    public static class Building_TransmitsPowerNow_PowerOverlapPatch
    {
        static bool Prefix(Building __instance, ref bool __result)
        {
            if (__instance == null || __instance.def == null) return true;
            if (!PowerOverlapUtility.IsOurPoweredDef(__instance.def)) return true;
            if (PowerOverlapUtility.IsOurConflictBuilding(__instance))
            {
                __result = false;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(GridsUtility), nameof(GridsUtility.GetTransmitter))]
    public static class GridsUtility_GetTransmitter_PowerOverlapPatch
    {
        static bool Prefix(IntVec3 c, Map map, ref Building __result)
        {
            if (map == null) return true;
            List<Thing> things = map.thingGrid.ThingsListAt(c);
            for (int i = 0; i < things.Count; i++)
            {
                Thing thing = things[i];
                if (thing == null || thing.def == null || !thing.def.EverTransmitsPower) continue;
                if (thing is Building building && PowerOverlapUtility.IsOurConflictBuilding(building)) continue;
                __result = thing as Building;
                return false;
            }
            __result = null;
            return false;
        }
    }

    [HarmonyPatch(typeof(CompPower), nameof(CompPower.PostSpawnSetup))]
    public static class CompPower_PostSpawnSetup_PowerOverlapPatch
    {
        static bool Prefix(CompPower __instance, bool respawningAfterLoad)
        {
            if (__instance == null || !(__instance.parent is Building building)) return true;
            if (!building.Spawned || building.def == null || !PowerOverlapUtility.IsOurPoweredDef(building.def)) return true;

            PowerOverlapUtility.KnownPoweredBuildings.Add(building);

            if (__instance.Props == null || !__instance.Props.transmitsPower) return true;
            bool savedConnectorMode = building.PowerComp != null && building.PowerComp.connectParent != null;
            if (!savedConnectorMode && !PowerOverlapUtility.HasOtherPowerTransmitter(building)) return true;

            Map map = building.Map;
            if (map == null) return true;

            map.mapDrawer.MapMeshDirty(building.Position, MapMeshFlagDefOf.PowerGrid, true, false);
            if (__instance == building.PowerComp)
            {
                PowerOverlapUtility.MarkConflictConnector(__instance);
                map.powerNetManager.Notify_ConnectorWantsConnect(__instance);
            }
            else
            {
                PowerOverlapUtility.ConflictSkippedComps.Add(__instance);
            }
            __instance.SetUpPowerVars();
            return false;
        }
    }

    [HarmonyPatch(typeof(CompPower), nameof(CompPower.PostDeSpawn))]
    public static class CompPower_PostDeSpawn_PowerOverlapPatch
    {
        static bool Prefix(CompPower __instance, Map map, DestroyMode mode)
        {
            if (__instance == null || !(__instance.parent is Building building)) return true;
            if (building.def == null || !PowerOverlapUtility.IsOurPoweredDef(building.def)) return true;

            PowerOverlapUtility.KnownPoweredBuildings.Remove(building);

            bool wasConnector = PowerOverlapUtility.ConflictConnectorComps.Contains(__instance);
            bool wasSkipped = PowerOverlapUtility.ConflictSkippedComps.Contains(__instance);
            if (!wasConnector && !wasSkipped) return true;

            PowerOverlapUtility.ClearConflictComp(__instance);

            Map parentMap = map ?? building.Map;
            if (parentMap != null)
            {
                parentMap.mapDrawer.MapMeshDirty(building.Position, MapMeshFlagDefOf.PowerGrid, true, false);
                if (wasConnector && __instance == building.PowerComp && (mode != DestroyMode.WillReplace || building.BeingTransportedOnGravship))
                {
                    parentMap.powerNetManager.Notify_ConnectorDespawned(__instance);
                }
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(PowerNetManager), nameof(PowerNetManager.UpdatePowerNetsAndConnections_First))]
    public static class PowerNetManager_Update_PowerOverlapPatch
    {
        static void Postfix(PowerNetManager __instance)
        {
            Map map = __instance?.map;
            if (map == null || PowerOverlapUtility.KnownPoweredBuildings.Count == 0) return;

            foreach (Building building in PowerOverlapUtility.KnownPoweredBuildings)
            {
                if (building == null || !building.Spawned || building.Map != map || building.def == null) continue;
                if (!PowerOverlapUtility.IsOurPoweredDef(building.def)) continue;

                CompPower powerComp = building.PowerComp;
                if (powerComp == null || powerComp.Props == null || !powerComp.Props.transmitsPower) continue;
                if (PowerOverlapUtility.ConflictConnectorComps.Contains(powerComp) || PowerOverlapUtility.ConflictSkippedComps.Contains(powerComp)) continue;
                if (!PowerOverlapUtility.HasOtherPowerTransmitter(building)) continue;

                PowerOverlapUtility.MarkConflictConnector(powerComp);
                map.mapDrawer.MapMeshDirty(building.Position, MapMeshFlagDefOf.PowerGrid, true, false);
                if (powerComp.connectParent == null && powerComp.PowerNet == null)
                {
                    PowerConnectionMaker.TryConnectToAnyPowerNet(powerComp, null);
                }
            }
        }
    }
}
