using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace CrystalTech
{
    /// <summary>
    /// 针灸治疗：走到非敌对目标旁施针 90 ticks，结束后挂上透晶针灸疗程。
    /// 全程不造成伤害、不施加麻痹或流血。
    /// </summary>
    public class JobDriver_Acupuncture : JobDriver
    {
        private const int WaitTicks = 90;

        private Pawn Patient => job.targetA.Pawn;

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            Pawn patient = Patient;
            if (patient == null || patient.Dead || !patient.Spawned)
            {
                return false;
            }
            return pawn.Reserve(patient, job, 1, -1, null, errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
            this.FailOnAggroMentalState(TargetIndex.A);
            this.FailOn(delegate
            {
                Pawn patient = Patient;
                return patient == null || patient.Dead || !patient.Spawned || patient.health == null;
            });

            Pawn target = Patient;
            PathEndMode pathEndMode = target == pawn
                ? PathEndMode.OnCell
                : (target.InBed() ? PathEndMode.InteractionCell : PathEndMode.ClosestTouch);

            yield return Toils_Goto.GotoThing(TargetIndex.A, pathEndMode);

            Toil waitToil = Toils_General.Wait(WaitTicks);
            waitToil.WithProgressBarToilDelay(TargetIndex.A);
            waitToil.PlaySustainerOrSound(SoundDefOf.Interact_Tend);
            waitToil.handlingFacing = true;
            waitToil.tickIntervalAction = delegate (int delta)
            {
                Pawn patient = Patient;
                if (patient != null && pawn != patient)
                {
                    pawn.rotationTracker.FaceTarget(patient);
                }
            };
            yield return waitToil;

            Toil applyToil = ToilMaker.MakeToil("ApplyAcupuncture");
            applyToil.initAction = delegate
            {
                Pawn patient = Patient;
                if (patient == null || patient.Dead || patient.health == null)
                {
                    return;
                }
                if (!patient.health.hediffSet.HasHediff(CrystalTechDefOf.CrystalAcupuncture))
                {
                    patient.health.AddHediff(CrystalTechDefOf.CrystalAcupuncture);
                }
            };
            applyToil.defaultCompleteMode = ToilCompleteMode.Instant;
            yield return applyToil;
        }
    }
}
