using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace CrystalTech
{
    /// <summary>
    /// 从地图上的透晶材料堆搬取材料，装入佩戴者身上的透晶谐振核心。
    /// 每次装载量受自动装载上限限制（不会超过燃料槽设定的目标值）。
    /// </summary>
    public class JobDriver_LoadResonanceCore : JobDriver
    {
        private const int LoadTicks = 60;

        private Thing Material => job.targetA.Thing;

        private static int MaxLoadable(Comp_CrystalResonanceCore core)
        {
            int remainingToTarget = core.AutoLoadTarget - core.StoredMaterial;
            return Mathf.Min(core.RemainingCapacity, remainingToTarget);
        }

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            Comp_CrystalResonanceCore core = Comp_CrystalResonanceCore.FindCore(pawn);
            Thing material = Material;
            if (core == null || !core.Enabled || material == null || material.Destroyed)
            {
                return false;
            }
            int canTake = Mathf.Min(MaxLoadable(core), material.stackCount);
            if (canTake <= 0)
            {
                return false;
            }
            int reservable = pawn.Map.reservationManager.CanReserveStack(pawn, material, 1);
            if (reservable <= 0)
            {
                return false;
            }
            return pawn.Reserve(material, job, 1, Mathf.Min(canTake, reservable), null, errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDestroyedOrNull(TargetIndex.A);
            this.FailOnDespawnedOrNull(TargetIndex.A);
            this.FailOn(delegate
            {
                Comp_CrystalResonanceCore core = Comp_CrystalResonanceCore.FindCore(pawn);
                return core == null || !core.NeedsAutoLoad || MaxLoadable(core) <= 0;
            });

            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.ClosestTouch);

            Toil loadToil = Toils_General.Wait(LoadTicks);
            loadToil.WithProgressBarToilDelay(TargetIndex.A);
            loadToil.handlingFacing = true;
            loadToil.tickIntervalAction = delegate (int delta)
            {
                Thing material = Material;
                if (material != null && material.Spawned)
                {
                    pawn.rotationTracker.FaceTarget(material);
                }
            };
            yield return loadToil;

            Toil transferToil = ToilMaker.MakeToil("LoadResonanceCore");
            transferToil.initAction = delegate
            {
                Comp_CrystalResonanceCore core = Comp_CrystalResonanceCore.FindCore(pawn);
                Thing material = Material;
                if (core == null || material == null || material.Destroyed)
                {
                    return;
                }
                int take = core.LoadFromStack(material, MaxLoadable(core));
                if (take > 0)
                {
                    Messages.Message(
                        "CrystalTech_ResonanceCoreLoaded".Translate(pawn.LabelShortCap, take, core.StoredMaterial, core.MaxStored),
                        pawn, MessageTypeDefOf.PositiveEvent);
                }
            };
            transferToil.defaultCompleteMode = ToilCompleteMode.Instant;
            yield return transferToil;
        }
    }
}
