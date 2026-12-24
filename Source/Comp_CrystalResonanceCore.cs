using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace CrystalTech
{
    public class CompProperties_CrystalResonanceCore : CompProperties
    {
        public int maxStored = 30;
        public int dailyConsumption = 2;
        public HediffDef hediff;

        public CompProperties_CrystalResonanceCore()
        {
            compClass = typeof(Comp_CrystalResonanceCore);
        }
    }

    /// <summary>
    /// 透晶谐振核心：预装透晶材料作为能源，每日消耗固定数量，维持 CrystalResonanceCoreHediff。
    /// 库存不足时自动从佩戴者背包扣除；两者皆空则移除状态并提示。
    /// </summary>
    public class Comp_CrystalResonanceCore : ThingComp
    {
        private const int TicksPerDay = 60000;
        private const int TickInterval = 60;

        private int storedMaterial;
        private int ticksSinceConsumption;
        private bool enabled = true;
        private int autoLoadTarget = -1;

        public CompProperties_CrystalResonanceCore Props => (CompProperties_CrystalResonanceCore)props;

        public Pawn Wearer => (parent as Apparel)?.Wearer;

        public int StoredMaterial => storedMaterial;

        public int MaxStored => Props.maxStored;

        public int DailyConsumption => Props.dailyConsumption;

        public int RemainingCapacity => Mathf.Max(0, Props.maxStored - storedMaterial);

        public bool Enabled => enabled;

        public int AutoLoadTarget => Mathf.Clamp(autoLoadTarget < 0 ? Props.maxStored : autoLoadTarget, 0, Props.maxStored);

        public bool NeedsAutoLoad => enabled && StoredMaterial < AutoLoadTarget;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref storedMaterial, "storedMaterial", 0);
            Scribe_Values.Look(ref ticksSinceConsumption, "ticksSinceConsumption", 0);
            Scribe_Values.Look(ref enabled, "enabled", true);
            Scribe_Values.Look(ref autoLoadTarget, "autoLoadTarget", -1);
        }

        public void SetEnabled(bool value)
        {
            if (enabled == value)
            {
                return;
            }
            enabled = value;
            if (!enabled)
            {
                RemoveResonanceHediff(Wearer);
            }
        }

        public void SetAutoLoadTarget(int value)
        {
            autoLoadTarget = Mathf.Clamp(value, 0, Props.maxStored);
        }

        public override void CompTick()
        {
            base.CompTick();
            Pawn wearer = Wearer;
            if (wearer == null || wearer.Dead || wearer.health == null || Props.hediff == null)
            {
                return;
            }
            if (!wearer.IsHashIntervalTick(TickInterval))
            {
                return;
            }
            if (!enabled)
            {
                RemoveResonanceHediff(wearer);
                return;
            }

            Hediff existing = wearer.health.hediffSet.GetFirstHediffOfDef(Props.hediff);
            int total = storedMaterial + CountBackpackMaterial(wearer);
            if (total < Mathf.Max(1, Props.dailyConsumption))
            {
                if (existing != null)
                {
                    RemoveResonanceHediff(wearer);
                    NotifyDepleted(wearer);
                }
                return;
            }

            if (existing == null)
            {
                AddResonanceHediff(wearer);
                DoActivationEffect(wearer);
            }

            ticksSinceConsumption += TickInterval;
            if (ticksSinceConsumption >= TicksPerDay)
            {
                ticksSinceConsumption -= TicksPerDay;
                ConsumeDaily(wearer);
            }
        }

        private void ConsumeDaily(Pawn wearer)
        {
            int need = Mathf.Max(1, Props.dailyConsumption);
            int total = storedMaterial + CountBackpackMaterial(wearer);
            if (total < need)
            {
                RemoveResonanceHediff(wearer);
                NotifyDepleted(wearer);
                return;
            }

            int fromStore = Mathf.Min(storedMaterial, need);
            storedMaterial -= fromStore;
            need -= fromStore;
            if (need > 0)
            {
                TakeFromBackpack(wearer, need);
            }
            DoDailyEffect(wearer);
        }

        public void AddResonanceHediff(Pawn wearer)
        {
            if (wearer == null || wearer.health == null || Props.hediff == null)
            {
                return;
            }
            if (wearer.health.hediffSet.HasHediff(Props.hediff))
            {
                return;
            }
            Hediff hediff = wearer.health.AddHediff(Props.hediff);
            HediffComp_RemoveIfApparelDropped droppedComp = hediff.TryGetComp<HediffComp_RemoveIfApparelDropped>();
            if (droppedComp != null)
            {
                droppedComp.wornApparel = parent as Apparel;
            }
        }

        public void RemoveResonanceHediff(Pawn wearer)
        {
            if (wearer == null || wearer.health == null || Props.hediff == null)
            {
                return;
            }
            Hediff hediff = wearer.health.hediffSet.GetFirstHediffOfDef(Props.hediff);
            if (hediff != null)
            {
                wearer.health.RemoveHediff(hediff);
            }
        }

        private void NotifyDepleted(Pawn wearer)
        {
            if (wearer.Faction != Faction.OfPlayer || !PawnUtility.ShouldSendNotificationAbout(wearer))
            {
                return;
            }
            Messages.Message("CrystalTech_ResonanceCoreDepleted".Translate(wearer.LabelShortCap), wearer, MessageTypeDefOf.NegativeEvent);
        }

        /// <summary>从材料堆取出材料装入核心，返回实际装入数量。</summary>
        public int LoadFromStack(Thing stack, int requested)
        {
            if (stack == null || stack.Destroyed)
            {
                return 0;
            }
            int take = Mathf.Min(Mathf.Min(requested, RemainingCapacity), stack.stackCount);
            if (take <= 0)
            {
                return 0;
            }
            stack.stackCount -= take;
            if (stack.stackCount <= 0)
            {
                stack.Destroy();
            }
            storedMaterial += take;
            return take;
        }

        private static int CountBackpackMaterial(Pawn wearer)
        {
            ThingOwner<Thing> inv = wearer.inventory?.innerContainer;
            if (inv == null)
            {
                return 0;
            }
            int total = 0;
            for (int i = 0; i < inv.Count; i++)
            {
                Thing t = inv[i];
                if (t != null && t.def == CrystalTechDefOf.CrystalMaterial)
                {
                    total += t.stackCount;
                }
            }
            return total;
        }

        private static int TakeFromBackpack(Pawn wearer, int amount)
        {
            int taken = 0;
            ThingOwner<Thing> inv = wearer.inventory?.innerContainer;
            if (inv == null)
            {
                return 0;
            }
            for (int i = inv.Count - 1; i >= 0 && taken < amount; i--)
            {
                Thing t = inv[i];
                if (t == null || t.def != CrystalTechDefOf.CrystalMaterial)
                {
                    continue;
                }
                int take = Mathf.Min(t.stackCount, amount - taken);
                t.stackCount -= take;
                taken += take;
                if (t.stackCount <= 0)
                {
                    t.Destroy();
                }
            }
            return taken;
        }

        public static Comp_CrystalResonanceCore FindCore(Pawn pawn)
        {
            if (pawn == null || pawn.apparel == null)
            {
                return null;
            }
            List<Apparel> worn = pawn.apparel.WornApparel;
            for (int i = 0; i < worn.Count; i++)
            {
                Comp_CrystalResonanceCore comp = worn[i].TryGetComp<Comp_CrystalResonanceCore>();
                if (comp != null)
                {
                    return comp;
                }
            }
            return null;
        }

        private static void SpawnCrystalDust(Pawn pawn, int count, float scale)
        {
            Map map = pawn.Map;
            if (map == null || !pawn.Position.ShouldSpawnMotesAt(map))
            {
                return;
            }
            for (int i = 0; i < count; i++)
            {
                FleckCreationData data = new FleckCreationData
                {
                    def = FleckDefOf.DustPuffThick,
                    spawnPosition = pawn.DrawPos + new Vector3(Rand.Range(-0.35f, 0.35f), 0f, Rand.Range(-0.35f, 0.35f)),
                    scale = scale * Rand.Range(0.8f, 1.25f),
                    rotationRate = Rand.Range(-60f, 60f),
                    velocityAngle = Rand.Range(0f, 360f),
                    velocitySpeed = Rand.Range(0.4f, 0.8f),
                    instanceColor = new Color(0.55f, 0.8f, 1f, 1f)
                };
                map.flecks.CreateFleck(data);
            }
        }

        private static void DoActivationEffect(Pawn wearer)
        {
            if (wearer.Map == null)
            {
                return;
            }
            SpawnCrystalDust(wearer, 8, 1.3f);
            SoundDefOf.EnergyShield_Reset.PlayOneShot(SoundInfo.InMap(new TargetInfo(wearer.Position, wearer.Map)));
        }

        private static void DoDailyEffect(Pawn wearer)
        {
            if (wearer.Map == null)
            {
                return;
            }
            SpawnCrystalDust(wearer, 2, 0.8f);
            SoundDefOf.Power_OnSmall.PlayOneShot(SoundInfo.InMap(new TargetInfo(wearer.Position, wearer.Map)));
        }

        public override float CompGetSpecialApparelScoreOffset()
        {
            return 10f + storedMaterial * 2f;
        }

        public override IEnumerable<Gizmo> CompGetWornGizmosExtra()
        {
            foreach (Gizmo g in base.CompGetWornGizmosExtra())
            {
                yield return g;
            }

            Pawn wearer = Wearer;
            if (wearer == null || Find.Selector.SingleSelectedThing != wearer)
            {
                yield break;
            }

            yield return new Gizmo_ResonanceFuelLevel(this);

            yield return new Command_Toggle
            {
                defaultLabel = "CrystalTech_ResonanceToggleLabel".Translate(),
                defaultDesc = "CrystalTech_ResonanceToggleDesc".Translate(AutoLoadTarget, Props.dailyConsumption),
                icon = ContentFinder<Texture2D>.Get(enabled ? "UI/Commands/CrystalLoadMaterial" : "UI/Commands/CrystalLoadMaterialOff"),
                isActive = () => enabled,
                toggleAction = delegate
                {
                    SetEnabled(!enabled);
                },
                defaultIconColor = enabled ? Color.white : new Color(0.55f, 0.6f, 0.65f, 0.85f),
                Order = 10.1f
            };
        }
    }

    /// <summary>谐振核心燃料槽（仿原版 Gizmo_SetFuelLevel）：显示当前储能并可拖动设置自动装载上限。</summary>
    public class Gizmo_ResonanceFuelLevel : Gizmo_Slider
    {
        private readonly Comp_CrystalResonanceCore core;
        private static bool draggingBar;

        public Gizmo_ResonanceFuelLevel(Comp_CrystalResonanceCore core)
        {
            this.core = core;
        }

        protected override float Target
        {
            get
            {
                return core.MaxStored > 0 ? (float)core.AutoLoadTarget / core.MaxStored : 0f;
            }
            set
            {
                core.SetAutoLoadTarget(Mathf.RoundToInt(value * core.MaxStored));
            }
        }

        protected override float ValuePercent => core.MaxStored > 0 ? (float)core.StoredMaterial / core.MaxStored : 0f;

        protected override string Title => "CrystalTech_ResonanceGaugeTitle".Translate();

        protected override bool IsDraggable => true;

        protected override string BarLabel => core.StoredMaterial + " / " + core.MaxStored;

        protected override bool DraggingBar
        {
            get
            {
                return draggingBar;
            }
            set
            {
                draggingBar = value;
            }
        }

        protected override int Increments => Mathf.Max(1, core.MaxStored);

        protected override Color BarColor => new Color(0.3f, 0.7f, 0.95f);

        protected override Color BarHighlightColor => new Color(0.42f, 0.82f, 1f);

        protected override Color BarDragColor => new Color(0.55f, 0.95f, 1f);

        protected override string GetTooltip()
        {
            return "CrystalTech_ResonanceGaugeTip".Translate(core.StoredMaterial, core.MaxStored, core.AutoLoadTarget, core.DailyConsumption);
        }
    }
}
