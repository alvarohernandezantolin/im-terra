using System;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Edición de la rasante (spec 006c, RF-5).</summary>
    static partial class Program
    {
        static bool GradeSame(GradeLine a, GradeLine b)
        {
            if (a.Vertices.Count != b.Vertices.Count) return false;
            for (int i = 0; i < a.Vertices.Count; i++)
            {
                var x = a.Vertices[i]; var y = b.Vertices[i];
                if (!(Near(x.Pk, y.Pk, 1e-9) && Near(x.Elevation, y.Elevation, 1e-9) && x.Curve == y.Curve && Near(x.Parameter, y.Parameter, 1e-9)
                    && Near(x.Tangent, y.Tangent, 1e-9) && Near(x.Sag, y.Sag, 1e-9) && x.HasExit == y.HasExit && Near(x.ExitParameter, y.ExitParameter, 1e-9) && Near(x.ExitTangent, y.ExitTangent, 1e-9)))
                    return false;
            }
            return true;
        }

        static bool GradeThrows(Action a) { try { a(); return false; } catch (ArgumentException) { return true; } }

        /// <summary>T3.1 (RF-5): insertar, borrar, mover, cambiar acuerdo, punto de paso, desplazar e invertir.</summary>
        static void TestGradeEdit()
        {
            var g = GradeSimple(1000, 1500);
            var orig = g.Clone();

            var ins = GradeEdit.Insert(g, 150, 100.5);
            Check(ins.Vertices.Count == 5 && Near(ins.Vertices[2].Pk, 150, 0) && GradeSame(g, orig), "insertar: nuevo vértice y la original intacta");
            Check(GradeThrows(() => GradeEdit.Insert(g, 100, 3)), "insertar en un PK ocupado: error");
            Check(GradeEdit.Delete(ins, 2).Vertices.Count == 4 && GradeThrows(() => GradeEdit.Delete(g, 0)) && GradeThrows(() => GradeEdit.Delete(g, 3)), "borrar interior; los extremos no");

            var mv = GradeEdit.Move(g, 1, 90, 103);
            Check(Near(mv.Vertices[1].Pk, 90, 0) && Near(mv.Vertices[1].Elevation, 103, 0) && Near(mv.Vertices[1].Tangent, GradeCurves.TangentFromKv(1000, mv.SlopeIn(1), mv.SlopeOut(1)), 1e-9), "mover recalcula la tangente");
            Check(GradeThrows(() => GradeEdit.Move(g, 1, 250, null)), "mover más allá del vecino: error");

            // cambiar el acuerdo por Kv, radio, tangente y flecha
            var byT = GradeEdit.SetCurve(g, 1, GradeCurve.Parabolic, GradeCurveBy.Tangent, 20);
            Check(Near(byT.Vertices[1].Tangent, 20, 1e-9) && Near(byT.Vertices[1].Parameter, GradeCurves.KvFromTangent(20, g.SlopeIn(1), g.SlopeOut(1)), 1e-6), "por tangente");
            var byF = GradeEdit.SetCurve(g, 1, GradeCurve.Parabolic, GradeCurveBy.Sag, 0.3);
            Check(Near(byF.Vertices[1].Sag, 0.3, 1e-9), "por flecha (parabólico)");
            var byFc = GradeEdit.SetCurve(g, 1, GradeCurve.Circular, GradeCurveBy.Sag, 0.3);
            Check(Near(byFc.Vertices[1].Sag, 0.3, 2e-3), "por flecha (circular, aproximada)");
            var byR = GradeEdit.SetCurve(g, 1, GradeCurve.Circular, GradeCurveBy.Parameter, 800);
            Check(byR.Vertices[1].Curve == GradeCurve.Circular && Near(byR.Vertices[1].Tangent, GradeCurves.TangentFromRadius(800, g.SlopeIn(1), g.SlopeOut(1)), 1e-9), "por radio");
            Check(GradeEdit.SetCurve(g, 1, GradeCurve.None, GradeCurveBy.Parameter, 0).Vertices[1].Tangent == 0, "quitar el acuerdo");
            Check(GradeThrows(() => GradeEdit.SetCurve(g, 0, GradeCurve.Parabolic, GradeCurveBy.Parameter, 100)) && GradeThrows(() => GradeEdit.SetCurve(g, 1, GradeCurve.Parabolic, GradeCurveBy.Parameter, -5)), "extremo o valor no positivo: error");
            var flat = GradeSimple(0, 0); flat.Vertices[1].Elevation = 100; flat.Vertices[2].Elevation = 100;
            Check(GradeThrows(() => GradeEdit.SetCurve(flat, 1, GradeCurve.Parabolic, GradeCurveBy.Parameter, 100)), "Δi = 0: error");

            // punto de paso: la cota en el PK dado sale la pedida
            double target = GradeQuery.ElevationAt(GradeEdit.SetCurve(g, 1, GradeCurve.Parabolic, GradeCurveBy.Parameter, 700), 90);
            var pp = GradeEdit.SetCurveThroughPoint(g, 1, 90, target);
            Check(Near(pp.Vertices[1].Parameter, 700, 1e-6) && Near(GradeQuery.ElevationAt(pp, 90), target, 1e-9), "punto de paso recupera Kv = 700");
            Check(GradeThrows(() => GradeEdit.SetCurveThroughPoint(g, 1, 90, 50)), "punto de paso del lado contrario: error");
            Check(GradeThrows(() => GradeEdit.SetCurveThroughPoint(g, 1, 90, target + 3)), "punto de paso que no cabe: error");

            // desplazar PK y cotas conmutan; invertir dos veces = original
            var a = GradeEdit.ShiftElevation(GradeEdit.ShiftPk(g, 1000), -50);
            var b = GradeEdit.ShiftPk(GradeEdit.ShiftElevation(g, -50), 1000);
            Check(GradeSame(a, b) && Near(a.StartPk, 1000, 0) && Near(GradeQuery.ElevationAt(a, 1150), GradeQuery.ElevationAt(g, 150) - 50, 1e-9), "desplazar PK y cotas conmutan");
            var rev = GradeEdit.Reverse(g);
            Check(Near(GradeQuery.ElevationAt(rev, 300 - 130), GradeQuery.ElevationAt(g, 130), 1e-9) && Near(GradeQuery.SlopeAt(rev, 300 - 130), -GradeQuery.SlopeAt(g, 130), 1e-9), "invertir: misma cota en el punto espejado");
            Check(GradeSame(GradeEdit.Reverse(rev), g), "invertir dos veces = original");
            var asym = GradeCircAsym();
            Check(GradeSame(GradeEdit.Reverse(GradeEdit.Reverse(asym)), asym), "invertir dos veces con acuerdo asimétrico");
        }
    }
}
