using RimWorld;
using Verse;
using Verse.AI;

namespace CrystalTech
{
    /// <summary>
    /// 搬运工作：穿戴透晶谐振核心的殖民者会自动把地图上的透晶材料搬进核心，
    /// 直到燃料槽设定的自动装载上限（仿原版穿梭机自动加注）。
    /// </summary>
    public class WorkGiver_CrystalResonanceLoad : WorkGiver_Scanner
    {
        public override ThingRequest PotentialWorkThingRequest => ThingRequest.ForDef(CrystalTechDefOf.CrystalMaterial);

        public override PathEndMode PathEndMode => PathEndMode.ClosestTouch;

        public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            if (t == null || t.Destroyed || !t.Spawned || t.def != CrystalTechDefOf.CrystalMaterial)
            {
                return false;
            }
            Comp_CrystalResonanceCore core = Comp_CrystalResonanceCore.FindCore(pawn);
            if (core == null || !core.NeedsAutoLoad)
            {
                return false;
            }
            if (t.Map != pawn.Map || t.IsForbidden(pawn))
            {
                return false;
            }
            if (!pawn.CanReserve(t, 1, -1, null, forced))
            {
                return false;
            }
            if (!pawn.CanReach(t, PathEndMode.ClosestTouch, Danger.Deadly))
            {
                return false;
            }
            return true;
        }

        public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            return JobMaker.MakeJob(CrystalTechDefOf.CrystalLoadCoreJob, t);
        }
    }
}
