using RimWorld;
using Verse;

namespace CrystalTech
{
    /// <summary>
    /// 透晶谐振：仅作为增益状态的载体（与超凡速补 SoapHigh 同用 Hediff_High）。
    /// 生命周期由 Comp_CrystalResonanceCore 驱动，脱装备由 HediffComp_RemoveIfApparelDropped 自动移除。
    /// </summary>
    public class Hediff_ResonanceCore : Hediff_High
    {
    }
}
