using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace CrystalTech
{
    public class CompProperties_CrystalDivineNeedle : CompProperties
    {
        public CompProperties_CrystalDivineNeedle()
        {
            compClass = typeof(Comp_CrystalDivineNeedle);
        }
    }

    /// <summary>
    /// 透晶神针：在装备栏提供“针灸”治疗 gizmo（对非敌对目标零伤害施针）。
    /// 必须继承 CompEquippable，因为 Pawn_EquipmentTracker.GetGizmos() 只收集 CompEquippable.CompGetEquippedGizmosExtra()。
    /// </summary>
    public class Comp_CrystalDivineNeedle : CompEquippable
    {
        public override IEnumerable<Gizmo> CompGetEquippedGizmosExtra()
        {
            foreach (Gizmo g in base.CompGetEquippedGizmosExtra())
            {
                yield return g;
            }

            Pawn holder = Holder;
            if (holder == null || holder.Faction != Faction.OfPlayer)
            {
                yield break;
            }

            Command_Target cmd = new Command_Target
            {
                defaultLabel = "CrystalTech_AcupunctureCommandLabel".Translate(),
                defaultDesc = "CrystalTech_AcupunctureCommandDesc".Translate(),
                icon = ContentFinder<Texture2D>.Get("UI/Commands/CrystalAcupuncture"),
                targetingParams = new TargetingParameters
                {
                    canTargetPawns = true,
                    canTargetAnimals = true,
                    canTargetHumans = true,
                    canTargetMechs = false,
                    canTargetBuildings = false,
                    canTargetItems = false,
                    canTargetLocations = false,
                    canTargetSelf = false,
                    canTargetFires = false,
                    canTargetPlants = false,
                    canTargetEntities = false,
                    validator = delegate (TargetInfo t)
                    {
                        Pawn p = t.Thing as Pawn;
                        return p != null
                            && p != holder
                            && !p.Dead
                            && p.Spawned
                            && p.health != null
                            && !p.RaceProps.IsMechanoid
                            && !p.HostileTo(holder)
                            && !p.health.hediffSet.HasHediff(CrystalTechDefOf.CrystalAcupuncture);
                    }
                },
                action = delegate (LocalTargetInfo target)
                {
                    Pawn targetPawn = target.Pawn;
                    if (targetPawn == null)
                    {
                        return;
                    }
                    Job job = JobMaker.MakeJob(CrystalTechDefOf.CrystalAcupunctureJob, targetPawn);
                    holder.jobs.TryTakeOrderedJob(job, JobTag.Misc);
                },
                Order = 10f
            };
            yield return cmd;
        }
    }
}
