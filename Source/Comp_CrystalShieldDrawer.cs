using UnityEngine;
using Verse;
using RimWorld;

namespace CrystalTech
{
    /// <summary>
    /// Per-facing draw data for the crystal shield. Mirrors the data layout used by
    /// NewRatkinPlus' CompExtraDrawer so the shield can be drawn on the arm or back.
    /// </summary>
    public class CrystalShieldDrawData
    {
        public string graphicPath;

        public Vector3 offsetNorth = Vector3.zero;
        public Vector3 offsetEast = Vector3.zero;
        public Vector3 offsetSouth = Vector3.zero;
        public Vector3 offsetWest = Vector3.zero;

        public float angleNorth = 0f;
        public float angleEast = 0f;
        public float angleSouth = 0f;
        public float angleWest = 0f;
    }

    public class CompProperties_CrystalShieldDrawer : CompProperties
    {
        public Vector2 drawSize = new Vector2(0.75f, 0.75f);

        public CrystalShieldDrawData draftedDrawData;
        public CrystalShieldDrawData backDrawData;

        public CompProperties_CrystalShieldDrawer()
        {
            compClass = typeof(Comp_CrystalShieldDrawer);
        }
    }

    /// <summary>
    /// Draws the crystal shield as a worn extra: on the arm when drafted/aggro,
    /// on the back while standing otherwise. Adapted from NewRatkinPlus
    /// CompExtraDrawer, without its gene-scale and ideology-icon features.
    /// </summary>
    [StaticConstructorOnStartup]
    public class Comp_CrystalShieldDrawer : ThingComp
    {
        private Graphic draftedGraphic;
        private Graphic backGraphic;

        public CompProperties_CrystalShieldDrawer Props =>
            (CompProperties_CrystalShieldDrawer)props;

        private Apparel Apparel => parent as Apparel;

        private Pawn Wearer => Apparel?.Wearer;

        private bool ShouldShowOnArm
        {
            get
            {
                Pawn wearer = Wearer;
                if (wearer == null || !wearer.Spawned || wearer.Dead || wearer.Downed)
                {
                    return false;
                }

                return wearer.Drafted ||
                       wearer.InAggroMentalState ||
                       (wearer.CurJob != null && wearer.CurJob.def.alwaysShowWeapon) ||
                       (wearer.mindState.duty != null && wearer.mindState.duty.def.alwaysShowWeapon);
            }
        }

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            LoadGraphics();
        }

        public override void Notify_Equipped(Pawn pawn)
        {
            base.Notify_Equipped(pawn);
            LoadGraphics();
        }

        public override void Notify_ColorChanged()
        {
            base.Notify_ColorChanged();
            draftedGraphic = null;
            backGraphic = null;
            LoadGraphics();
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                LoadGraphics();
            }
        }

        private Shader ResolveShader()
        {
            Apparel apparel = Apparel;
            if (apparel == null)
            {
                return ShaderDatabase.Cutout;
            }

            ThingStyleDef styleDef = apparel.StyleDef;
            if (styleDef?.graphicData?.shaderType != null)
            {
                return WornShader(styleDef.graphicData.shaderType.Shader);
            }

            if (apparel.def.graphicData?.shaderType != null)
            {
                return WornShader(apparel.def.graphicData.shaderType.Shader);
            }

            if ((styleDef == null && apparel.def.apparel.useWornGraphicMask) ||
                (styleDef != null && styleDef.UseWornGraphicMask))
            {
                return ShaderDatabase.CutoutComplex;
            }

            return ShaderDatabase.Cutout;
        }

        // The apparel's Transparent shader is meant for the item icon, but it
        // does not write depth, so a worn extra can draw over the pawn oddly.
        // Worn shield textures are hard-alpha, so Cutout is the correct one.
        private static Shader WornShader(Shader shader)
        {
            if (shader == ShaderDatabase.Transparent)
            {
                return ShaderDatabase.Cutout;
            }
            return shader;
        }

        private void LoadGraphics()
        {
            if (draftedGraphic != null && backGraphic != null)
            {
                return;
            }

            if (parent == null || parent.def == null)
            {
                return;
            }

            Vector2 size = Props.drawSize;
            if (size == Vector2.zero)
            {
                size = parent.def.graphicData?.drawSize ?? Vector2.one;
            }
            if (size == Vector2.zero)
            {
                size = Vector2.one;
            }

            Shader shader = ResolveShader();
            string draftedPath = Props.draftedDrawData?.graphicPath;
            string backPath = Props.backDrawData?.graphicPath;

            if (draftedPath.NullOrEmpty())
            {
                return;
            }

            draftedGraphic = GraphicDatabase.Get<Graphic_Multi>(
                draftedPath, shader, size, Color.white);

            if (!backPath.NullOrEmpty())
            {
                backGraphic = GraphicDatabase.Get<Graphic_Multi>(
                    backPath, shader, size, Color.white);
            }
            else
            {
                backGraphic = draftedGraphic;
            }
        }

        public override void CompDrawWornExtras()
        {
            base.CompDrawWornExtras();

            Pawn wearer = Wearer;
            if (wearer == null || !wearer.Spawned)
            {
                return;
            }

            if (draftedGraphic == null || backGraphic == null)
            {
                LoadGraphics();
                return;
            }

            Vector3 rootLoc = wearer.DrawPos;

            if (ShouldShowOnArm)
            {
                CrystalShieldDrawData data = Props.draftedDrawData;
                if (data == null)
                {
                    return;
                }
                switch (wearer.Rotation.AsInt)
                {
                    case 0:
                        DrawExtra(draftedGraphic.MatNorth, rootLoc + data.offsetNorth, data.angleNorth);
                        break;
                    case 1:
                        DrawExtra(draftedGraphic.MatEast, rootLoc + data.offsetEast, data.angleEast);
                        break;
                    case 2:
                        DrawExtra(draftedGraphic.MatSouth, rootLoc + data.offsetSouth, data.angleSouth);
                        break;
                    case 3:
                        DrawExtra(draftedGraphic.MatWest, rootLoc + data.offsetWest, data.angleWest);
                        break;
                }
            }
            else if (!wearer.Dead && wearer.GetPosture() == PawnPosture.Standing)
            {
                CrystalShieldDrawData data = Props.backDrawData;
                if (data == null)
                {
                    return;
                }
                switch (wearer.Rotation.AsInt)
                {
                    case 0:
                        DrawExtra(backGraphic.MatNorth, rootLoc + data.offsetNorth, data.angleNorth);
                        break;
                    case 1:
                        DrawExtra(backGraphic.MatEast, rootLoc + data.offsetEast, data.angleEast);
                        break;
                    case 2:
                        DrawExtra(backGraphic.MatSouth, rootLoc + data.offsetSouth, data.angleSouth);
                        break;
                    case 3:
                        DrawExtra(backGraphic.MatWest, rootLoc + data.offsetWest, data.angleWest);
                        break;
                }
            }
        }

        private void DrawExtra(Material mat, Vector3 drawLoc, float angle)
        {
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            block.SetColor(ShaderPropertyIDs.Color, parent.DrawColor);
            block.SetColor(ShaderPropertyIDs.ColorTwo, parent.DrawColorTwo);

            Vector2 size = Props.drawSize;
            Matrix4x4 matrix = Matrix4x4.TRS(
                drawLoc,
                Quaternion.AngleAxis(angle, Vector3.up),
                new Vector3(size.x, 1f, size.y));

            Graphics.DrawMesh(MeshPool.plane10, matrix, mat, 0, null, 0, block);
        }
    }
}
